# -*- coding: utf-8 -*-
"""Quiddre Shield 1.2 - 极客环境：多版本 Python 检测 / PATH 体检与修复"""
import os, sys, shutil, subprocess, ctypes, datetime, hashlib
from qs_core import *

SYSENV = r"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"

def _n(raw):
    return len(path_parts(raw))

def path_raw(hive, sub):
    try:
        with winreg.OpenKey(hive, sub, 0, winreg.KEY_READ) as k:
            return str(winreg.QueryValueEx(k, "Path")[0])
    except Exception:
        return ""

def path_parts(raw):
    if not raw:
        return []
    return [s for s in raw.split(";") if s.strip()]

def path_issues(raw):
    seen = {}
    dup = []
    gone = []
    weird = []
    empt = 0
    parts = raw.split(";") if raw else []
    for s in parts:
        if not s.strip():
            empt += 1
            continue
        if '"' in s or s != s.strip():
            weird.append(s)
        e = os.path.expandvars(s.strip().strip('"'))
        k = e.rstrip("\\").lower()
        if k in seen:
            dup.append(s.strip())
        else:
            seen[k] = 1
        if not os.path.isdir(e):
            gone.append(s.strip())
    return {"n": len(parts) - empt, "empty": empt, "dup": dup, "gone": gone, "weird": weird}

def path_clean(raw):
    keep = []
    seen = set()
    for s in raw.split(";"):
        t = s.strip().strip('"').strip()
        if not t:
            continue
        e = os.path.expandvars(t)
        k = e.rstrip("\\").lower()
        if k in seen:
            continue
        seen.add(k)
        if not os.path.isdir(e):
            continue
        keep.append(t)
    return ";".join(keep)

def is_admin():
    try:
        return bool(ctypes.windll.shell32.IsUserAnAdmin())
    except Exception:
        return False

def broadcast():
    try:
        ctypes.windll.user32.SendMessageTimeoutW(0xFFFF, 0x001A, 0, ctypes.c_wchar_p("Environment"),
                                                 0x0002, 2000, None)
    except Exception:
        pass

def _set_path(hive, sub, val):
    with winreg.OpenKey(hive, sub, 0, winreg.KEY_SET_VALUE) as k:
        winreg.SetValueEx(k, "Path", 0, winreg.REG_EXPAND_SZ, val)

def _pe_bit(p):
    try:
        with open(p, "rb") as f:
            f.seek(0x3C)
            off = int.from_bytes(f.read(4), "little")
            f.seek(off + 4)
            m = int.from_bytes(f.read(2), "little")
            return 64 if m == 0x8664 else 32
    except Exception:
        return 0

def _ver(p):
    try:
        r = subprocess.run([p, "-c", "import sys;print(sys.version.split()[0])"],
                           capture_output=True, text=True, timeout=9, creationflags=0x08000000)
        s = [x for x in (r.stdout or "").splitlines() if x.strip()]
        return s[-1].strip() if s else ""
    except Exception:
        return ""

def _reg_py():
    out = []
    if not winreg:
        return out
    for hive, tag in ((winreg.HKEY_LOCAL_MACHINE, "HKLM"), (winreg.HKEY_CURRENT_USER, "HKCU")):
        for arch in ("", r"\WOW6432Node"):
            try:
                root = winreg.OpenKey(hive, r"SOFTWARE" + arch + r"\Python\PythonCore")
            except OSError:
                continue
            i = 0
            while True:
                try:
                    v = winreg.EnumKey(root, i)
                except OSError:
                    break
                i += 1
                try:
                    with winreg.OpenKey(root, v + r"\InstallPath") as k:
                        d = str(winreg.QueryValueEx(k, "")[0])
                    exe = os.path.join(d, "python.exe")
                    if os.path.isfile(exe):
                        out.append({"path": exe, "ver": v, "bit": _pe_bit(exe), "reg": tag})
                except OSError:
                    pass
    return out

def pythons():
    home = os.environ.get("USERPROFILE", "")
    la = os.environ.get("LOCALAPPDATA", "")
    roots = ["C:\\", r"C:\Program Files", r"C:\Program Files (x86)",
             os.path.join(la, "Programs", "Python"), r"C:\ProgramData", home]
    cand = []
    for r in roots:
        try:
            for n in os.listdir(r):
                ln = n.lower()
                if ln.startswith("python") or ln.startswith("anaconda") or ln.startswith("miniconda"):
                    cand.append(os.path.join(r, n))
        except OSError:
            pass
    cand.append(os.path.join(la, r"Microsoft\WindowsApps"))
    out = []
    seen = set()
    for d in cand:
        exe = os.path.join(d, "python.exe")
        if not os.path.isfile(exe):
            continue
        k = os.path.normcase(os.path.abspath(exe))
        if k in seen:
            continue
        seen.add(k)
        try:
            sz = os.path.getsize(exe)
        except OSError:
            sz = 0
        if sz < 2048:
            out.append({"path": exe, "ver": "商店占位", "bit": 0})
            continue
        out.append({"path": exe, "ver": _ver(exe), "bit": _pe_bit(exe)})
    for r in _reg_py():
        k = os.path.normcase(os.path.abspath(r["path"]))
        if k in seen:
            for o in out:
                if os.path.normcase(os.path.abspath(o["path"])) == k and not o.get("ver"):
                    o["ver"] = r["ver"]
            continue
        seen.add(k)
        out.append(r)
    out.sort(key=lambda x: str(x.get("ver")))
    return out

def path_fix(do=True):
    rep = []
    bk = os.path.join(HOME, "path_backup_" + datetime.datetime.now().strftime("%Y%m%d_%H%M%S") + ".txt")
    u = path_raw(winreg.HKEY_CURRENT_USER, r"Environment")
    s = path_raw(winreg.HKEY_LOCAL_MACHINE, SYSENV)
    with open(bk, "w", encoding="utf-8") as f:
        f.write("[HKCU Path]\n" + u + "\n\n[HKLM Path]\n" + s + "\n")
    rep.append("备份：" + bk)
    nu = path_clean(u)
    rep.append("用户 PATH：%d -> %d 项" % (_n(u), _n(nu)))
    if nu and nu != u and do:
        _set_path(winreg.HKEY_CURRENT_USER, r"Environment", nu)
        broadcast()
        os.environ["PATH"] = nu + ";" + path_clean(s)
        rep.append("用户 PATH 已重写")
    elif nu == u:
        rep.append("用户 PATH 没有可修的地方")
    if is_admin():
        ns = path_clean(s)
        if ns and ns != s and do:
            _set_path(winreg.HKEY_LOCAL_MACHINE, SYSENV, ns)
            broadcast()
            rep.append("系统 PATH：%d -> %d 项，已重写" % (_n(s), _n(ns)))
        elif ns == s:
            rep.append("系统 PATH 干净")
    else:
        rep.append("非管理员，系统 PATH 跳过（用户 PATH 已够用）")
    log("修 PATH\n" + "\n".join(rep))
    return "\n".join(rep)

def env_report():
    L = []
    pys = pythons()
    L.append("Python 解释器：%d 个" % len(pys))
    for p in pys:
        b = ("%d 位" % p["bit"]) if p.get("bit") else "无法识别"
        tag = ("  [" + p["reg"] + "]") if p.get("reg") else ""
        L.append("   %-9s %-7s %s%s" % (p.get("ver") or "?", b, p["path"], tag))
    if len(pys) >= 2:
        L.append("   多个版本并存；命令行敲 python 用的是 PATH 里最靠前的那个")
    L.append("")
    u = path_raw(winreg.HKEY_CURRENT_USER, r"Environment")
    s = path_raw(winreg.HKEY_LOCAL_MACHINE, SYSENV)
    for tag, raw in (("用户 PATH", u), ("系统 PATH", s)):
        i = path_issues(raw)
        L.append("%s：%d 项   空项 %d   重复 %d   失效 %d   带引号/空格 %d"
                 % (tag, i["n"], i["empty"], len(i["dup"]), len(i["gone"]), len(i["weird"])))
        for x in i["gone"][:6]:
            L.append("   失效  " + x)
        for x in i["dup"][:4]:
            L.append("   重复  " + x)
        for x in i["weird"][:3]:
            L.append("   脏    " + x)
    low = os.path.expandvars(u + ";" + s).lower()
    miss = [p for p in pys if os.path.dirname(p["path"]).lower() not in low]
    if miss:
        L.append("")
        L.append("这些没进 PATH，命令行调不到：")
        for p in miss:
            L.append("   " + p["path"])
    L.append("")
    L.append("修 PATH 只重写用户那一份；系统那份要管理员权限才动，动之前两份都备份到 " + HOME)
    return "\n".join(L)

def env_selftest():
    out = []
    try:
        o = hashlib.sha1(b"x").hexdigest()[:8]
        be = "openssl" if "_hashlib" in sys.modules else "builtin"
        out.append("hash %s 后端 %s" % (o, be))
    except Exception:
        out.append("hash 失败")
    pys = pythons()
    out.append("python %d 个：%s" % (len(pys), " / ".join((p.get("ver") or "?") for p in pys) or "-"))
    iu = path_issues(path_raw(winreg.HKEY_CURRENT_USER, r"Environment"))
    out.append("user PATH %d 项，重复 %d，失效 %d" % (iu["n"], len(iu["dup"]), len(iu["gone"])))
    return out

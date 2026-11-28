# -*- coding: utf-8 -*-
"""Quiddre Shield 1.2 - 大文件 / 查重 / 微信QQ搬家 / 极客环境"""
import os, sys, time, hashlib, shutil, subprocess, ctypes, datetime
from qs_core import *

MB = 1048576
GB = 1073741824
SYSENV = r"SYSTEM\CurrentControlSet\Control\Session Manager\Environment"
MOVABLE = ("WeChat Files", "xwechat_files", "Tencent Files")
GUARD = ("wechat.exe", "weixin.exe", "wechatapp.exe", "wechatweb.exe",
         "qq.exe", "qqprotect.exe", "tim.exe", "qqnt.exe")

def big_files(roots, min_mb=200, limit=400, prog=None):
    th = min_mb * MB
    out = []
    def f(p):
        try:
            sz = os.stat(p).st_size
        except OSError:
            return
        if sz >= th:
            out.append((sz, p))
    walk(roots, f, prog)
    out.sort(key=lambda x: -x[0])
    return out[:limit]

def qhash(p, sz):
    h = hashlib.sha1()
    h.update(str(sz).encode())
    try:
        with open(p, "rb") as f:
            h.update(f.read(65536))
            if sz > 131072:
                f.seek(-65536, 2)
                h.update(f.read(65536))
    except OSError:
        return ""
    return h.hexdigest()

def fhash(p):
    h = hashlib.sha1()
    try:
        with open(p, "rb") as f:
            while True:
                b = f.read(1048576)
                if not b:
                    break
                h.update(b)
    except OSError:
        return ""
    return h.hexdigest()

def dup_scan(roots, min_mb=1, limit=300, prog=None):
    th = min_mb * MB
    by = {}
    def f(p):
        try:
            sz = os.stat(p).st_size
        except OSError:
            return
        if sz >= th:
            by.setdefault(sz, []).append(p)
    walk(roots, f, prog)
    same = {s: ps for s, ps in by.items() if len(ps) > 1}
    grp = {}
    for sz, ps in same.items():
        for p in ps:
            grp.setdefault((sz, qhash(p, sz)), []).append(p)
    res = []
    for (sz, q), ps in grp.items():
        if len(ps) < 2:
            continue
        full = {}
        for p in ps:
            full.setdefault(fhash(p), []).append(p)
        for k, ps2 in full.items():
            if len(ps2) > 1:
                ps2.sort(key=lambda x: os.path.getmtime(x))
                res.append((sz, ps2))
    res.sort(key=lambda x: -x[0])
    return res[:limit]

def busy():
    if psutil:
        for p in psutil.process_iter(["name"]):
            try:
                if (p.info.get("name") or "").lower() in GUARD:
                    return p.info.get("name").lower()
            except Exception:
                pass
        return ""
    try:
        o = subprocess.run(["tasklist", "/FO", "CSV"], capture_output=True, text=True,
                           creationflags=0x08000000, timeout=20).stdout.lower()
        for n in GUARD:
            if n in o:
                return n
    except Exception:
        pass
    return ""

def folder_size(p):
    t = 0
    n = 0
    for r, ds, fs in os.walk(p, onerror=lambda e: None):
        for f in fs:
            try:
                t += os.path.getsize(os.path.join(r, f))
                n += 1
            except OSError:
                pass
    return t, n

def is_reparse(p):
    try:
        return bool(os.stat(p, follow_symlinks=False).st_file_attributes & 0x400)
    except Exception:
        return False

def move_targets():
    docs = os.path.join(os.environ.get("USERPROFILE", ""), "Documents")
    out = []
    for nm, lab in (("WeChat Files", "微信 3.x 记录"), ("xwechat_files", "微信 4.x 记录"),
                    ("Tencent Files", "QQ 记录")):
        p = os.path.join(docs, nm)
        if not os.path.isdir(p):
            continue
        t, n = folder_size(p)
        st = "已搬走(链接)" if is_reparse(p) else ("有备份待还原" if os.path.isdir(p + "_qs_old") else "本机")
        out.append({"label": lab, "path": p, "size": t, "files": n, "state": st})
    return out

def spare_drive():
    for r in drives():
        if r[0].lower() != "c" and shutil.disk_usage(r).free > 1024 * MB:
            return r
    return ""

def _junction(link, target):
    try:
        r = subprocess.run(["cmd", "/c", "mklink", "/J", os.path.abspath(link), os.path.abspath(target)],
                           capture_output=True, text=True, creationflags=0x08000000, timeout=30)
        return r.returncode == 0 and os.path.isdir(link) and is_reparse(link)
    except Exception:
        return False

def migrate(src, dst_root, prog=None):
    src = os.path.abspath(src)
    house = os.path.abspath(dst_root)
    if os.path.basename(src) not in MOVABLE:
        raise RuntimeError("只支持微信/QQ 的记录目录")
    if not os.path.isdir(src):
        raise RuntimeError("源目录不存在：" + src)
    if not os.path.isdir(house):
        raise RuntimeError("目标盘不存在：" + house)
    if os.path.splitdrive(house)[0].lower() == os.path.splitdrive(src)[0].lower():
        raise RuntimeError("目标盘不能和源盘相同")
    nm = busy()
    if nm:
        raise RuntimeError("先把 %s 关掉再搬" % nm)
    bos = src + "_qs_old"
    if os.path.exists(bos):
        raise RuntimeError("已有备份目录，先还原：" + bos)
    if is_reparse(src):
        raise RuntimeError("这个目录已经是链接，不用再搬")
    need, nfile = folder_size(src)
    free = shutil.disk_usage(house).free
    if free < need * 1.1:
        raise RuntimeError("目标盘不够：需要 %.1f GB，剩 %.1f GB" % (need / GB, free / GB))
    dst = os.path.join(house, "QuiddreMoved", os.path.basename(src))
    if os.path.exists(dst):
        raise RuntimeError("目标已有同名目录：" + dst)
    os.makedirs(dst, exist_ok=True)
    if prog:
        prog("开始复制，共 %d 个文件" % nfile)
    cfile = 0
    for r, ds, fs in os.walk(src, onerror=lambda e: None):
        rel = os.path.relpath(r, src)
        dr = dst if rel == "." else os.path.join(dst, rel)
        try:
            os.makedirs(dr, exist_ok=True)
        except OSError:
            continue
        for f in fs:
            try:
                shutil.copy2(os.path.join(r, f), os.path.join(dr, f))
                cfile += 1
            except Exception:
                pass
            if prog and cfile % 800 == 0:
                prog("复制 %d/%d" % (cfile, nfile))
    dsize, dfile = folder_size(dst)
    if dfile < nfile or dsize < need * 0.99:
        shutil.rmtree(dst, ignore_errors=True)
        raise RuntimeError("校验失败，已删副本：文件 %d/%d，大小 %.1f/%.1f MB" % (dfile, nfile, dsize / MB, need / MB))
    if prog:
        prog("校验通过，切换目录")
    try:
        os.rename(src, bos)
    except OSError as e:
        shutil.rmtree(dst, ignore_errors=True)
        raise RuntimeError("原目录改名失败（可能被占用）：%s" % e)
    if not _junction(src, dst):
        os.rename(bos, src)
        shutil.rmtree(dst, ignore_errors=True)
        raise RuntimeError("建链接失败，已完整回退")
    log("搬家 %s -> %s" % (src, dst))
    return dst, dsize

def unmigrate(src):
    src = os.path.abspath(src)
    bos = src + "_qs_old"
    if not os.path.isdir(bos):
        raise RuntimeError("没有备份目录：" + bos)
    nm = busy()
    if nm:
        raise RuntimeError("先把 %s 关掉" % nm)
    if is_reparse(src):
        subprocess.run(["cmd", "/c", "rmdir", "/q", src], capture_output=True,
                       creationflags=0x08000000, timeout=30)
        if is_reparse(src):
            raise RuntimeError("链接删不掉，可能被占用")
    elif os.path.isdir(src):
        raise RuntimeError("源路径已经是真实目录，不用还原")
    os.rename(bos, src)
    log("还原 %s" % src)
    return src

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

def path_raw(hive, sub):
    try:
        with winreg.OpenKey(hive, sub, 0, winreg.KEY_READ) as k:
            return str(winreg.QueryValueEx(k, "Path")[0])
    except Exception:
        return ""

def path_parts(raw):
    return [s for s in raw.split(";") if s.strip()] if raw else []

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

def path_fix(do=True):
    rep = []
    bk = os.path.join(HOME, "path_backup_" + datetime.datetime.now().strftime("%Y%m%d_%H%M%S") + ".txt")
    u = path_raw(winreg.HKEY_CURRENT_USER, r"Environment")
    s = path_raw(winreg.HKEY_LOCAL_MACHINE, SYSENV)
    with open(bk, "w", encoding="utf-8") as f:
        f.write("[HKCU Path]\n" + u + "\n\n[HKLM Path]\n" + s + "\n")
    rep.append("备份：" + bk)
    nu = path_clean(u)
    n1 = len(path_parts(u))
    n2 = len(path_parts(nu))
    rep.append("用户 PATH：" + str(n1) + " -> " + str(n2) + " 项")
    if nu and nu != u:
        if do:
            _set_path(winreg.HKEY_CURRENT_USER, r"Environment", nu)
            broadcast()
            os.environ["PATH"] = nu + ";" + path_clean(s)
            rep.append("用户 PATH 已重写")
    else:
        rep.append("用户 PATH 没有可修的地方")
    if is_admin():
        ns = path_clean(s)
        if ns and ns != s and do:
            _set_path(winreg.HKEY_LOCAL_MACHINE, SYSENV, ns)
            broadcast()
            s1 = len(path_parts(s))
            s2 = len(path_parts(ns))
            rep.append("系统 PATH：" + str(s1) + " -> " + str(s2) + " 项，已重写")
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
        L.append("   %-9s %-7s %s%s" % (p.get("ver") or "?", b, p["path"],
                                        ("  [" + p["reg"] + "]") if p.get("reg") else ""))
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

def tools_selftest():
    out = []
    pys = pythons()
    out.append("python %d 个：%s" % (len(pys), " / ".join((p.get("ver") or "?") for p in pys) or "-"))
    iu = path_issues(path_raw(winreg.HKEY_CURRENT_USER, r"Environment"))
    out.append("user PATH %d 项，重复 %d，失效 %d" % (iu["n"], len(iu["dup"]), len(iu["gone"])))
    out.append("move targets %d，可搬的目标盘 %s" % (len(move_targets()), spare_drive() or "无"))
    out.append("busy %s" % (busy() or "无"))
    return out

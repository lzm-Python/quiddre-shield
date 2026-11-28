# -*- coding: utf-8 -*-
"""Quiddre Shield 1.4
自启守卫 / 内存清理 / 垃圾清理 / 文件扫描
"""
import os, sys, json, time, threading, queue, ctypes, ctypes.wintypes as wt
import subprocess, datetime, traceback, csv

APP = "Quiddre Shield"
VER = "1.4"
HOME = os.path.join(os.environ.get("LOCALAPPDATA", os.path.expanduser("~")), "QuiddreShield")
os.makedirs(HOME, exist_ok=True)
CFGF = os.path.join(HOME, "config.json")
LOGF = os.path.join(HOME, "log.txt")
BASEF = os.path.join(HOME, "baseline.json")

try:
    import winreg
except Exception:
    winreg = None
try:
    import psutil
except Exception:
    psutil = None

def log(s):
    t = datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    try:
        with open(LOGF, "a", encoding="utf-8") as f:
            f.write(f"{t}  {s}\n")
    except Exception:
        pass

def load_cfg():
    d = {"whitelist": [], "monitor": True, "min_ws_mb": 50, "auto_trim": 0}
    try:
        with open(CFGF, "r", encoding="utf-8") as f:
            d.update(json.load(f))
    except Exception:
        pass
    return d

def save_cfg(c):
    try:
        with open(CFGF, "w", encoding="utf-8") as f:
            json.dump(c, f, ensure_ascii=False, indent=1)
    except Exception:
        pass

CFG = load_cfg()

RUNS = [
    (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM Run"),
    (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", "HKLM RunOnce"),
    (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "HKLM Run32"),
    (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce", "HKLM RunOnce32"),
    (winreg.HKEY_CURRENT_USER, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKCU Run"),
    (winreg.HKEY_CURRENT_USER, r"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", "HKCU RunOnce"),
    (winreg.HKEY_LOCAL_MACHINE, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", "HKLM Policy"),
    (winreg.HKEY_CURRENT_USER, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", "HKCU Policy"),
] if winreg else []

START_DIRS = [
    os.path.join(os.environ.get("APPDATA", ""), r"Microsoft\Windows\Start Menu\Programs\Startup"),
    os.path.join(os.environ.get("PROGRAMDATA", ""), r"Microsoft\Windows\Start Menu\Programs\StartUp"),
]

def read_runs():
    out = {}
    if not winreg:
        return out
    for hive, path, label in RUNS:
        try:
            with winreg.OpenKey(hive, path, 0, winreg.KEY_READ) as k:
                i = 0
                while True:
                    try:
                        n, v, t = winreg.EnumValue(k, i)
                    except OSError:
                        break
                    out[(label, n)] = str(v)
                    i += 1
        except OSError:
            pass
    return out

def read_startup():
    out = {}
    for d in START_DIRS:
        if not d or not os.path.isdir(d):
            continue
        try:
            for n in os.listdir(d):
                p = os.path.join(d, n)
                if os.path.isfile(p):
                    out[("启动文件夹", n)] = p
        except OSError:
            pass
    return out

def del_run(label, name):
    if not winreg:
        return False
    for hive, path, lb in RUNS:
        if lb != label:
            continue
        try:
            with winreg.OpenKey(hive, path, 0, winreg.KEY_ALL_ACCESS) as k:
                winreg.DeleteValue(k, name)
            log(f"已删除自启项 {label}\\{name}")
            return True
        except OSError as e:
            log(f"删除失败 {label}\\{name} {e}")
            return False

def del_startup(name):
    for d in START_DIRS:
        p = os.path.join(d, name)
        try:
            if os.path.isfile(p):
                os.remove(p)
                log(f"已删除启动文件 {p}")
                return True
        except OSError:
            pass
    return False

def target_of(cmd):
    if not cmd:
        return ""
    c = str(cmd).strip()
    if c.startswith('"'):
        i = c.find('"', 1)
        c = c[1:i] if i > 0 else c[1:]
    else:
        m = None
        for ext in (".exe", ".dll", ".sys", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".scr", ".com"):
            j = c.lower().find(ext)
            if j > 0:
                e = j + len(ext)
                m = e if m is None or e < m else m
        c = c[:m] if m else c.split(" ")[0]
    c = c.strip().strip('"')
    try:
        c = os.path.expandvars(c)
        c = os.path.abspath(c)
    except Exception:
        pass
    return c.lower()

def pe_signed(p):
    try:
        if os.path.getsize(p) < 0x40:
            return None
        with open(p, "rb") as f:
            if f.read(2) != b"MZ":
                return None
            f.seek(0x3C)
            off = int.from_bytes(f.read(4), "little")
            f.seek(off)
            if f.read(4) != b"PE\0\0":
                return None
            f.seek(off + 4 + 20)
            magic = int.from_bytes(f.read(2), "little")
            dd = off + 4 + 20 + (96 if magic == 0x10B else 112)
            f.seek(dd + 8 * 4)
            va = int.from_bytes(f.read(4), "little")
            sz = int.from_bytes(f.read(4), "little")
            return sz > 0 and va > 0
    except Exception:
        return None

k32 = ctypes.WinDLL("kernel32", use_last_error=True)
k32.OpenProcess.restype = ctypes.c_void_p
k32.OpenProcess.argtypes = [wt.DWORD, wt.BOOL, wt.DWORD]
k32.CloseHandle.argtypes = [ctypes.c_void_p]
psapi = ctypes.WinDLL("psapi", use_last_error=True)
psapi.EmptyWorkingSet.restype = wt.BOOL
psapi.EmptyWorkingSet.argtypes = [ctypes.c_void_p]
PSQ = 0x0100 | 0x0400

def trim_pid(pid):
    h = k32.OpenProcess(PSQ, False, pid)
    if not h:
        return False
    ok = bool(psapi.EmptyWorkingSet(h))
    k32.CloseHandle(h)
    return ok

CRIT = {"system", "system idle process", "registry", "smss.exe", "csrss.exe", "wininit.exe",
        "services.exe", "lsass.exe", "winlogon.exe", "svchost.exe", "dwm.exe", "explorer.exe",
        "fontdrvhost.exe", "audiodg.exe", "msmpeng.exe"}

def proc_list():
    r = []
    if not psutil:
        return r
    me = os.getpid()
    for p in psutil.process_iter(["pid", "name", "memory_info", "exe"]):
        try:
            i = p.info
            if not i.get("memory_info"):
                continue
            r.append({"pid": i["pid"], "name": i.get("name") or "", "mb": i["memory_info"].rss / 1048576,
                      "exe": i.get("exe") or "", "crit": (i.get("name") or "").lower() in CRIT or i["pid"] == me})
        except Exception:
            continue
    r.sort(key=lambda x: -x["mb"])
    return r

def trim_many(procs):
    before = sum(p["mb"] for p in procs)
    ok = 0
    for p in procs:
        if trim_pid(p["pid"]):
            ok += 1
    time.sleep(0.4)
    after = 0.0
    for p in procs:
        try:
            after += psutil.Process(p["pid"]).memory_info().rss / 1048576
        except Exception:
            pass
    return ok, before - after

def drives():
    out = []
    for d in "CDEFG":
        if os.path.isdir(d + ":\\"):
            out.append(d + ":\\")
    return out

def clean_table():
    T = [
        ("用户临时文件", os.environ.get("TEMP", "")),
        ("系统临时文件", os.path.join(os.environ.get("windir", r"C:\Windows"), "Temp")),
        ("Chrome 缓存", os.path.join(os.environ.get("LOCALAPPDATA", ""), r"Google\Chrome\User Data\Default\Cache")),
        ("Chrome 代码缓存", os.path.join(os.environ.get("LOCALAPPDATA", ""), r"Google\Chrome\User Data\Default\Code Cache")),
        ("Edge 缓存", os.path.join(os.environ.get("LOCALAPPDATA", ""), r"Microsoft\Edge\User Data\Default\Cache")),
        ("用户崩溃转储", os.path.join(os.environ.get("LOCALAPPDATA", ""), "CrashDumps")),
        ("系统崩溃转储", os.path.join(os.environ.get("windir", r"C:\Windows"), "Minidump")),
        ("错误报告队列", r"C:\ProgramData\Microsoft\Windows\WER\ReportQueue"),
        ("错误报告归档", r"C:\ProgramData\Microsoft\Windows\WER\ReportArchive"),
        ("组件安装日志", os.path.join(os.environ.get("windir", r"C:\Windows"), r"Logs\CBS")),
        ("更新下载缓存", os.path.join(os.environ.get("windir", r"C:\Windows"), r"SoftwareDistribution\Download")),
        ("传递优化缓存", os.path.join(os.environ.get("windir", r"C:\Windows"),
                             r"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization")),
    ]
    return [(n, p) for n, p in T if p]

def clean_dir(d, days=1, do=False, stop=None):
    d = os.path.abspath(d)
    if len(d) <= 3 or not os.path.isdir(d):
        return (0, 0, 0, 0)
    cut = time.time() - days * 86400
    tot = 0
    old = 0
    cnt = 0
    gone = 0
    root_ok = d.rstrip("\\") + "\\"
    for r, ds, fs in os.walk(d, onerror=lambda e: None):
        if stop and stop():
            break
        for f in fs:
            p = os.path.join(r, f)
            try:
                st = os.stat(p)
            except OSError:
                continue
            tot += st.st_size
            cnt += 1
            if st.st_mtime < cut:
                old += st.st_size
                if do:
                    fp = os.path.abspath(p)
                    if not fp.lower().startswith(root_ok.lower()):
                        continue
                    try:
                        os.remove(fp)
                        gone += st.st_size
                    except OSError:
                        pass
    return (old, tot, cnt, gone)

SKIP = ("\\windows\\winsxs\\", "\\windows\\servicing\\", "\\windows\\softwaredistribution\\",
        "\\windows\\installer\\", "\\windows\\assembly\\", "\\windows\\microsoft.net\\",
        "\\windows\\prefetch\\", "\\windows\\logs\\", "\\windows\\system32\\logfiles\\",
        "\\windows\\csc\\", "\\windows\\containers\\", "\\system volume information\\",
        "\\$recycle.bin\\", "\\node_modules\\", "\\.git\\", "\\programdata\\package cache\\",
        "\\programdata\\microsoft\\windows defender\\", "\\recovery\\",
        "\\appdata\\local\\packages\\", "\\appdata\\local\\microsoft\\edge\\user data\\",
        "\\appdata\\local\\google\\chrome\\user data\\")
SKIPF = ("pagefile.sys", "hiberfil.sys", "swapfile.sys", "dumpstack.log.tmp")

PE = (".exe", ".dll", ".sys", ".scr", ".cpl", ".ocx", ".drv", ".efi", ".com", ".pif", ".msi")
SC = (".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".bat", ".cmd", ".hta", ".reg", ".lnk", ".jar")
SYSNAME = ("svchost.exe", "lsass.exe", "csrss.exe", "services.exe", "winlogon.exe",
           "explorer.exe", "rundll32.exe", "conhost.exe", "wininit.exe", "smss.exe")
HOT = ("c:\\windows\\temp", "c:\\windows\\tasks", "c:\\users\\public", "c:\\programdata\\",
       "c:\\$recycle.bin", "c:\\windows\\fonts")

def walk(roots, on_file, prog=None, stop=None):
    cnt = 0
    for root in roots:
        stack = [root]
        while stack:
            if stop and stop():
                return cnt
            d = stack.pop()
            try:
                it = os.scandir(d)
            except Exception:
                continue
            with it:
                for e in it:
                    try:
                        if e.is_dir(follow_symlinks=False):
                            p = e.path.lower()
                            if any(s in p + "\\" for s in SKIP):
                                continue
                            if e.stat(follow_symlinks=False).st_file_attributes & 0x400:
                                continue
                            stack.append(e.path)
                        else:
                            if e.name.lower() in SKIPF:
                                continue
                            on_file(e.path)
                            cnt += 1
                            if cnt % 20000 == 0:
                                if stop and stop():
                                    return cnt
                                if prog:
                                    prog(cnt)
                    except Exception:
                        continue
    return cnt

def risk(p, sz, hit):
    s = 0
    w = []
    ext = os.path.splitext(p)[1].lower()
    nm = os.path.basename(p)
    dr = os.path.dirname(p).lower()
    if ext in PE or ext == ".msi":
        sg = pe_signed(p)
        if sg is True:
            s -= 15
        elif sg is False:
            s += 30
            w.append("无数字签名")
        else:
            s += 10
            w.append("非标准 PE")
    if ext in SC:
        s += 20
        w.append("脚本/快捷方式 " + ext)
    inhot = False
    for h in HOT:
        if dr.startswith(h):
            inhot = True
            break
    if inhot:
        if dr.startswith("c:\\windows\\temp") or dr.startswith("c:\\users\\public") or dr.startswith("c:\\windows\\tasks"):
            s += 28
            w.append("落地在高危目录")
        else:
            s += 18
            w.append("落地在公共/程序数据目录")
    elif dr.lower().startswith("c:"):
        if len(dr) <= 3:
            s += 20
            w.append("直接落在盘根")
        elif "\\downloads" in dr:
            s += 12
            w.append("在下载目录")
    else:
        s -= 5
    if nm.lower() in SYSNAME and not (dr.startswith("c:\\windows\\system32") or dr.startswith("c:\\windows\\syswow64")):
        s += 40
        w.append("冒充系统进程 " + nm)
    if any(nm.lower().endswith(a + b) for a in (".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".png", ".txt", ".zip", ".rar")
           for b in (".exe", ".scr", ".bat", ".cmd", ".js", ".vbs", ".ps1")):
        s += 25
        w.append("双扩展名伪装")
    if "\u202e" in nm:
        s += 20
        w.append("文件名含方向控制符")
    if hit:
        s += 45
        w.append("存在开机执行入口")
    return max(0, min(100, s)), " / ".join(w)

def build_baseline(roots, prog=None, stop=None):
    d = {}
    def f(p):
        try:
            st = os.stat(p)
            d[p.lower()] = f"{st.st_size}|{int(st.st_mtime)}"
        except OSError:
            pass
    n = walk(roots, f, prog, stop)
    with open(BASEF, "w", encoding="utf-8") as fh:
        json.dump(d, fh)
    return n, len(d)

def load_baseline():
    try:
        with open(BASEF, "r", encoding="utf-8") as fh:
            return json.load(fh)
    except Exception:
        return {}

def scan_diff(roots, prog=None, stop=None):
    b = load_baseline()
    if not b:
        raise RuntimeError("还没有基线")
    add = []
    chg = []
    def f(p):
        try:
            st = os.stat(p)
            k = p.lower()
            v = f"{st.st_size}|{int(st.st_mtime)}"
            if k in b:
                if b[k] != v:
                    chg.append(p)
                del b[k]
            else:
                add.append(p)
        except OSError:
            pass
    n = walk(roots, f, prog, stop)
    return add, chg, len(b), n

def persist_targets():
    s = set()
    for (lb, nm), v in read_runs().items():
        t = target_of(v)
        if t:
            s.add(t)
    return s

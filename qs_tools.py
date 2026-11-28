# -*- coding: utf-8 -*-
"""Quiddre Shield 1.3 - 大文件 / 查重 / 微信QQ搬家（兼转出极客环境模块）"""
import os, sys, time, hashlib, shutil, subprocess, datetime
from qs_core import *
from qs_env import *

MB = 1048576
GB = 1073741824
MOVABLE = ("WeChat Files", "xwechat_files", "Tencent Files")
GUARD = ("wechat.exe", "weixin.exe", "wechatapp.exe", "wechatweb.exe",
         "qq.exe", "qqprotect.exe", "tim.exe", "qqnt.exe")

def big_files(roots, min_mb=200, limit=400, prog=None, stop=None):
    th = min_mb * MB
    out = []
    def f(p):
        try:
            sz = os.stat(p).st_size
        except OSError:
            return
        if sz >= th:
            out.append((sz, p))
    walk(roots, f, prog, stop)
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

def dup_scan(roots, min_mb=1, limit=300, prog=None, stop=None):
    th = min_mb * MB
    by = {}
    def f(p):
        try:
            sz = os.stat(p).st_size
        except OSError:
            return
        if sz >= th:
            by.setdefault(sz, []).append(p)
    walk(roots, f, prog, stop)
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

tools_selftest = env_selftest

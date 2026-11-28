# -*- coding: utf-8 -*-
"""Quiddre Shield 1.4 - 深度清理"""
import os, glob, shutil, subprocess
from qs_core import *

W = os.environ.get("windir", r"C:\Windows")
LA = os.environ.get("LOCALAPPDATA", "")
AD = os.environ.get("APPDATA", "")
DOC = os.path.join(os.environ.get("USERPROFILE", ""), "Documents")
PF = os.environ.get("ProgramFiles", r"C:\Program Files")
PF86 = os.environ.get("ProgramFiles(x86)", r"C:\Program Files (x86)")

def deep_items():
    L = [
        {"key": "winold", "name": "旧版 Windows 残留", "kind": "hard",
         "targets": [W + ".old", r"C:\$WINDOWS.~BT", r"C:\$WINDOWS.~WS"],
         "level": 2, "note": "整个目录删掉，之后就回退不了旧系统"},
        {"key": "upd", "name": "Windows 更新安装缓存", "kind": "dir",
         "targets": [os.path.join(W, r"SoftwareDistribution\Download")],
         "level": 2, "note": "正在下载或安装更新时不要清"},
        {"key": "dmp", "name": "系统内存转储", "kind": "file",
         "targets": [os.path.join(W, "MEMORY.DMP")],
         "level": 1, "note": "蓝屏分析用的，平时没用"},
        {"key": "cbs", "name": "组件安装旧日志", "kind": "fileglob",
         "targets": [os.path.join(W, r"Logs\CBS\CbsPersist*.log")],
         "level": 1, "note": "只删历史日志，当前日志在写不动它"},
        {"key": "wer", "name": "错误报告归档", "kind": "dir",
         "targets": [r"C:\ProgramData\Microsoft\Windows\WER\ReportArchive",
                     r"C:\ProgramData\Microsoft\Windows\WER\ReportQueue"],
         "level": 1, "note": "崩溃报告，清完不再占用"},
        {"key": "thumb", "name": "缩略图与图标缓存", "kind": "fileglob",
         "targets": [os.path.join(LA, r"Microsoft\Windows\Explorer\thumbcache_*.db"),
                     os.path.join(LA, r"Microsoft\Windows\Explorer\iconcache_*.db")],
         "level": 2, "note": "删完要重启资源管理器才会重建"},
        {"key": "chrome", "name": "Chrome 各账号缓存", "kind": "dir",
         "targets": [os.path.join(LA, r"Google\Chrome\User Data\*\Cache"),
                     os.path.join(LA, r"Google\Chrome\User Data\*\Code Cache"),
                     os.path.join(LA, r"Google\Chrome\User Data\*\GPUCache")],
         "level": 1, "note": "只清缓存，书签和登录状态不动"},
        {"key": "edge", "name": "Edge 各账号缓存", "kind": "dir",
         "targets": [os.path.join(LA, r"Microsoft\Edge\User Data\*\Cache"),
                     os.path.join(LA, r"Microsoft\Edge\User Data\*\Code Cache"),
                     os.path.join(LA, r"Microsoft\Edge\User Data\*\GPUCache")],
         "level": 1, "note": ""},
        {"key": "office", "name": "Office 文件缓存", "kind": "dir",
         "targets": [os.path.join(LA, r"Microsoft\Office\16.0\OfficeFileCache")],
         "level": 1, "note": ""},
        {"key": "adobe", "name": "Adobe 媒体缓存", "kind": "dir",
         "targets": [os.path.join(AD, r"Adobe\Common\Media Cache"),
                     os.path.join(AD, r"Adobe\Common\Media Cache Files")],
         "level": 1, "note": "剪辑软件重新生成，不影响工程"},
        {"key": "jianying", "name": "剪映缓存", "kind": "dir",
         "targets": [os.path.join(LA, r"JianyingPro\User Data\Cache"),
                     os.path.join(LA, r"JianyingPro\User Data\Cache\effect"),
                     os.path.join(LA, r"JianyingPro\User Data\Cache\audio")],
         "level": 1, "note": "草稿不动，只清缓存"},
        {"key": "steam", "name": "Steam 着色器与下载缓存", "kind": "dir",
         "targets": [os.path.join(PF86, r"Steam\steamapps\shadercache"),
                     os.path.join(PF86, r"Steam\steamapps\depotcache"),
                     os.path.join(PF, r"Steam\steamapps\shadercache"),
                     os.path.join(PF, r"Steam\steamapps\depotcache")],
         "level": 1, "note": "已验证游戏文件不受影响"},
        {"key": "wechat", "name": "微信聊天缓存（图片视频）", "kind": "dir",
         "targets": [os.path.join(DOC, r"WeChat Files\*\FileStorage\Cache"),
                     os.path.join(DOC, r"WeChat Files\*\FileStorage\Image"),
                     os.path.join(DOC, r"WeChat Files\*\FileStorage\Video"),
                     os.path.join(DOC, r"xwechat_files\*\cache"),
                     os.path.join(DOC, r"xwechat_files\*\msg\attach")],
         "level": 3, "note": "有聊天记录里的图片视频，删了聊天里点开就没图"},
        {"key": "dism", "name": "组件存储瘦身（DISM）", "kind": "cmd",
         "cmd": "dism /online /cleanup-image /startcomponentcleanup",
         "level": 2, "note": "跑几分钟，删的是被新版本取代的旧组件"},
        {"key": "hiber", "name": "关闭休眠文件", "kind": "cmd",
         "cmd": "powercfg /h off", "level": 2,
         "extra": [os.path.join(W, "hiberfil.sys")],
         "note": "休眠文件等于内存大小，关掉功能才能删，可再开回来"},
        {"key": "vss", "name": "系统还原点（只查看）", "kind": "info",
         "cmd": "vssadmin list shadows", "level": 9,
         "note": "这里不删，要删自己去系统保护里操作"},
    ]
    return L

def _expand(item):
    out = []
    for t in item.get("targets", []):
        if "*" in t:
            out += glob.glob(t)
        elif os.path.exists(t):
            out.append(t)
    return out

def item_size(item, stop=None):
    tot = 0
    cnt = 0
    for p in _expand(item):
        if stop and stop():
            break
        if os.path.isdir(p):
            o, t, c, g = clean_dir(p, 0, False, stop)
            tot += t
            cnt += c
        else:
            try:
                tot += os.path.getsize(p)
                cnt += 1
            except OSError:
                pass
    for x in item.get("extra", []):
        try:
            if os.path.isfile(x):
                tot += os.path.getsize(x)
                cnt += 1
        except OSError:
            pass
    return tot, cnt, len(_expand(item))

def deep_scan(stop=None, prog=None):
    rows = []
    for it in deep_items():
        if stop and stop():
            break
        if it["kind"] == "info":
            rows.append({"key": it["key"], "name": it["name"], "size": -1, "files": -1,
                         "level": it["level"], "note": it["note"]})
            continue
        if prog:
            prog(it["name"])
        sz, cnt, np = item_size(it, stop)
        rows.append({"key": it["key"], "name": it["name"], "size": sz, "files": cnt,
                     "level": it["level"], "note": it["note"]})
    return rows

def clean_one(item, stop=None, prog=None):
    if item["kind"] == "info":
        return 0, "只查看，不动手"
    if item["kind"] == "cmd":
        if prog:
            prog("执行 " + item["cmd"])
        try:
            r = subprocess.run(item["cmd"], shell=True, capture_output=True, text=True,
                               creationflags=0x08000000, timeout=1800)
            tail = ((r.stdout or "") + (r.stderr or "")).strip().splitlines()
            if r.returncode != 0:
                return 0, "失败 %d" % r.returncode
            return 0, (tail[-1][:120] if tail else "完成")
        except Exception as e:
            return 0, "失败 " + str(e)[:80]
    freed = 0
    for p in _expand(item):
        if stop and stop():
            break
        if prog:
            prog("清 " + p)
        if os.path.isdir(p):
            if item["kind"] == "hard":
                try:
                    subprocess.run(["cmd", "/c", "rd", "/s", "/q", p], capture_output=True,
                                   creationflags=0x08000000, timeout=1800)
                except Exception:
                    pass
            else:
                freed += clean_dir(p, 0, True, stop)[3]
        else:
            try:
                freed += os.path.getsize(p)
                os.remove(p)
            except OSError:
                pass
    for x in item.get("extra", []):
        try:
            if os.path.isfile(x):
                freed += os.path.getsize(x)
                os.remove(x)
        except OSError:
            pass
    return freed, ""

def deep_selftest():
    items = deep_items()
    hit = []
    for it in items:
        ps = _expand(it)
        if ps:
            hit.append(it["key"])
    return ["深度项 %d 个，本机命中 %d 个：%s" % (len(items), len(hit), ",".join(hit))]

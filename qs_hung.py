# -*- coding: utf-8 -*-
"""Quiddre Shield 1.3 - 未响应窗口检测"""
import os, ctypes, ctypes.wintypes as wt
from qs_core import *

user32 = ctypes.windll.user32
WNDENUMPROC = ctypes.WINFUNCTYPE(wt.BOOL, wt.HWND, wt.LPARAM)

def hung_windows():
    out = []
    def cb(hwnd, lp):
        try:
            if not user32.IsWindowVisible(hwnd):
                return True
            if not user32.IsHungAppWindow(hwnd):
                return True
            pid = wt.DWORD(0)
            user32.GetWindowThreadProcessId(hwnd, ctypes.byref(pid))
            n = user32.GetWindowTextLengthW(hwnd)
            buf = ctypes.create_unicode_buffer(n + 2)
            user32.GetWindowTextW(hwnd, buf, n + 2)
            out.append({"pid": pid.value, "title": buf.value})
        except Exception:
            pass
        return True
    try:
        user32.EnumWindows(WNDENUMPROC(cb), 0)
    except Exception:
        pass
    return out

def proc_name(pid):
    if not psutil:
        return ""
    try:
        return psutil.Process(pid).name()
    except Exception:
        return ""

def kill_pid(pid):
    if not psutil:
        return False
    try:
        p = psutil.Process(pid)
        p.terminate()
        try:
            p.wait(5)
        except Exception:
            p.kill()
        log("结束未响应进程 %d" % pid)
        return True
    except Exception:
        return False

def hung_selftest():
    w = hung_windows()
    return ["未响应窗口 %d 个%s" % (len(w), ("：" + w[0]["title"]) if w else "")]

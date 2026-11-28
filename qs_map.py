# -*- coding: utf-8 -*-
"""Quiddre Shield 1.4 - 空间地图（squarified treemap）"""
import os
from qs_core import *

MIN_MB = 10
MAX_BLOCKS = 90

class Node:
    __slots__ = ("name", "path", "size", "kids", "isfile", "ext")

    def __init__(self, name, path, size, kids=None, isfile=False):
        self.name = name
        self.path = path
        self.size = size
        self.kids = kids or []
        self.isfile = isfile
        self.ext = os.path.splitext(name)[1].lower()

def scan_dir(path, stop, prog, st):
    total = 0
    kids = []
    try:
        it = os.scandir(path)
    except Exception:
        return 0, []
    minb = st["minb"]
    with it:
        for e in it:
            if stop and stop():
                break
            try:
                if e.is_dir(follow_symlinks=False):
                    p = e.path.lower() + "\\"
                    if any(s in p for s in SKIP):
                        continue
                    if e.stat(follow_symlinks=False).st_file_attributes & 0x400:
                        continue
                    s, k = scan_dir(e.path, stop, prog, st)
                    total += s
                    if s >= minb:
                        kids.append(Node(e.name, e.path, s, k, False))
                else:
                    sz = e.stat(follow_symlinks=False).st_size
                    total += sz
                    if sz >= minb:
                        kids.append(Node(e.name, e.path, sz, [], True))
                    st["n"] += 1
                    if prog and st["n"] % 3000 == 0:
                        prog(st["n"])
            except Exception:
                continue
    return total, kids

def scan_roots(roots, prog=None, stop=None, min_mb=MIN_MB):
    st = {"minb": min_mb * 1048576, "n": 0}
    kids = []
    for r in roots:
        s, k = scan_dir(r, stop, prog, st)
        kids.append(Node(r, r, s, k, False))
    return Node("全部", "", sum(n.size for n in kids), kids, False), st["n"]

def _worst(row, side):
    s = sum(v for v, n in row)
    if s <= 0:
        return 1e18
    mx = max(v for v, n in row)
    mn = min(v for v, n in row)
    a = (side * side * mx) / (s * s)
    b = (s * s) / (side * side * mn) if mn > 0 else 1e18
    return max(a, b)

def _lay(areas, x, y, w, h, out):
    if not areas:
        return
    if len(areas) == 1 or w <= 0.5 or h <= 0.5:
        for v, n in areas:
            out.append((n, x, y, w, h))
        return
    row = [areas[0]]
    rest = areas[1:]
    side = min(w, h)
    while rest:
        if _worst(row + [rest[0]], side) <= _worst(row, side):
            row.append(rest.pop(0))
        else:
            break
    rowsum = sum(v for v, n in row)
    if w >= h:
        rw = rowsum / h if h else 0
        yy = y
        for v, n in row:
            rh = v / rw if rw else 0
            out.append((n, x, yy, rw, rh))
            yy += rh
        _lay(rest, x + rw, y, w - rw, h, out)
    else:
        rh = rowsum / w if w else 0
        xx = x
        for v, n in row:
            rw = v / rh if rh else 0
            out.append((n, xx, y, rw, rh))
            xx += rw
        _lay(rest, x, y + rh, w, h - rh, out)

def squarify(blocks, x, y, w, h):
    if not blocks or w <= 0 or h <= 0:
        return []
    total = float(sum(s for s, n in blocks))
    if total <= 0:
        return []
    area = w * h
    out = []
    _lay([(s / total * area, n) for s, n in blocks], x, y, w, h, out)
    return out

def blocks_of(node, maxn=MAX_BLOCKS):
    kids = sorted(node.kids, key=lambda n: -n.size)
    if len(kids) > maxn:
        head = kids[:maxn]
        rest = kids[maxn:]
        head.append(Node("其他 %d 项" % len(rest), "", sum(n.size for n in rest), [], False))
        return head
    return kids

PAL = {
    "video": (".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".ts", ".m4v"),
    "img": (".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".psd", ".raw", ".cr2", ".nef"),
    "prog": (".exe", ".dll", ".sys", ".msi", ".pak", ".bin", ".dat"),
    "zip": (".zip", ".rar", ".7z", ".tar", ".gz", ".iso", ".cab"),
    "doc": (".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf", ".txt", ".md"),
}

def color_of(n):
    if not n.isfile:
        return "#2c4a60"
    e = n.ext
    for k, exts in PAL.items():
        if e in exts:
            return {"video": "#6b4c9a", "img": "#1f6f78", "prog": "#8e3b45",
                    "zip": "#8a6320", "doc": "#3f5a34"}[k]
    return "#3a4a5a"

def fmt(sz):
    if sz >= 1073741824:
        return "%.2f GB" % (sz / 1073741824)
    if sz >= 1048576:
        return "%.0f MB" % (sz / 1048576)
    if sz >= 1024:
        return "%.0f KB" % (sz / 1024)
    return "%d B" % sz

def map_selftest():
    root, n = scan_roots([os.environ.get("TEMP", "")], min_mb=1)
    r = squarify([(k.size, k) for k in blocks_of(root, 8)], 0, 0, 400, 300)
    cover = sum(w * h for n2, x, y, w, h in r)
    return ["地图扫 %d 个文件，块 %d，覆盖 %.0f%%" % (n, len(r), cover / (400 * 300) * 100)]

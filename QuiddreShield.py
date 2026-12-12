# -*- coding: utf-8 -*-
"""Quiddre Shield 1.4 - 主程序"""
from qs_core import *
from qs_ui import *
from qs_tools import *
from qs_hung import *
from qs_map import *
from qs_deep import *

class Guard(threading.Thread):
    def __init__(self, q):
        super().__init__(daemon=True)
        self.q = q
        self.stop_flag = False
        self.enabled = True

    def run(self):
        base = read_runs()
        bstart = read_startup()
        while not self.stop_flag:
            time.sleep(2)
            if not self.enabled:
                continue
            try:
                cur = read_runs()
            except Exception:
                continue
            for k, v in cur.items():
                if k not in base:
                    self.q.put(("reg", k, v))
                base[k] = v
            for k in list(base.keys()):
                if k not in cur:
                    del base[k]
            try:
                cs = read_startup()
            except Exception:
                cs = {}
            for k, v in cs.items():
                if k not in bstart:
                    self.q.put(("file", k, v))
                bstart[k] = v
            for k in list(bstart.keys()):
                if k not in cs:
                    del bstart[k]
            if self.q.qsize() > 20:
                time.sleep(2)

class App:
    def __init__(self):
        self.root = tk.Tk()
        self.root.title(f"{APP}  {VER}")
        self.root.geometry("1040x700")
        self.root.configure(bg=BG)
        self.root.minsize(940, 620)
        self.q = queue.Queue()
        self.uq = queue.Queue()
        self.stopj = False
        self.hung = []
        self.guard = Guard(self.q)
        self.guard.enabled = CFG.get("monitor", True)
        self.guard.start()
        self.stat = {"blocked": 0, "allowed": 0, "trimmed": 0.0}
        self.pages = {}
        self.navs = {}
        self.cur = ""
        self._style()
        self._layout()
        self.root.after(400, self.pump)
        self.root.after(80, self.drain)
        self.go("auto")
        self.root.after(300, self.refresh_mem)

    def _style(self):
        s = ttk.Style()
        try:
            s.theme_use("clam")
        except Exception:
            pass
        s.configure("Treeview", background=BG, fieldbackground=BG, foreground=TXT,
                    rowheight=28, borderwidth=0, font=(FONT, 9))
        s.configure("Treeview.Heading", background=CARD, foreground=DIM, borderwidth=0,
                    relief="flat", font=(FONT, 9), padding=(6, 6))
        s.map("Treeview", background=[("selected", "#1f2a37")], foreground=[("selected", "#ffffff")])
        s.map("Treeview.Heading", background=[("active", CARD)])
        s.configure("Sbar", background="#2b3442", troughcolor=BG, borderwidth=0, arrowsize=10)
        try:
            s.layout("Sbar", [("Vertical.Scrollbar.trough", {
                "sticky": "ns",
                "children": [("Vertical.Scrollbar.thumb", {"expand": "1", "sticky": "nswe"})]})])
        except Exception:
            pass

    def _sidebar(self):
        sb = tk.Frame(self.root, bg=SIDE, width=196)
        sb.pack(side="left", fill="y")
        sb.pack_propagate(False)

        logo = tk.Canvas(sb, width=196, height=82, bg=SIDE, highlightthickness=0)
        logo.pack(fill="x")
        logo.create_polygon(58, 22, 46, 28, 44, 50, 52, 64, 66, 70, 80, 64, 88, 50, 86, 28,
                            fill="", outline=ACC, width=2)
        logo.create_line(52, 40, 60, 40, fill=ACC, width=2)
        logo.create_line(52, 48, 60, 48, fill=ACC, width=2)
        logo.create_line(64, 44, 76, 44, fill=ACC2, width=2)
        logo.create_text(98, 58, text=APP, fill=TXT, font=(FONT, 12, "bold"), anchor="w")
        logo.create_text(98, 24, text="SHIELD", fill=ACC, font=("Consolas", 8), anchor="w")

        tk.Frame(sb, bg=LINE, height=1).pack(fill="x", padx=14)
        for k, t in (("auto", "自启守卫"), ("mem", "内存"), ("hang", "未响应"),
                     ("map", "空间地图"), ("junk", "垃圾清理"), ("deep", "深度清理"),
                     ("big", "大文件"), ("dup", "查重"),
                     ("move", "搬家"), ("scan", "文件扫描"), ("env", "极客环境"), ("log", "日志")):
            n = Nav(sb, t, lambda kk=k: self.go(kk))
            n.pack(fill="x", padx=(8, 0), pady=0)
            self.navs[k] = n

        foot = tk.Frame(sb, bg=SIDE)
        foot.pack(side="bottom", fill="x", pady=14, padx=16)
        self.lbl_mon = tk.Label(foot, text="监控中", bg=SIDE, fg=ACC, font=(FONT, 9), anchor="w")
        self.lbl_mon.pack(fill="x")
        tk.Label(foot, text=f"{VER}  ·  只在本机运行", bg=SIDE, fg="#4d5866",
                 font=(FONT, 8), anchor="w").pack(fill="x", pady=(2, 0))
        tk.Label(foot, text="© 2026 Quiddre (LZM). All Rights Reserved.", bg=SIDE, fg="#3f4956",
                 font=(FONT, 7), anchor="w", wraplength=190, justify="left").pack(fill="x", pady=(8, 0))
        tk.Label(foot, text="本软件为 Quiddre 生态系统的一部分，遵循开源协议，30年不闭源。", bg=SIDE, fg="#3f4956",
                 font=(FONT, 7), anchor="w", wraplength=190, justify="left").pack(fill="x")

    def _layout(self):
        self._sidebar()
        main = tk.Frame(self.root, bg=BG)
        main.pack(side="left", fill="both", expand=True)
        head = tk.Frame(main, bg=BG, height=72)
        head.pack(fill="x")
        head.pack_propagate(False)
        self.lbl_title = tk.Label(head, text="", bg=BG, fg=TXT, font=(FONT, 15, "bold"), anchor="w")
        self.lbl_title.pack(side="left", padx=(24, 10), pady=(18, 0))
        self.lbl_sub = tk.Label(head, text="", bg=BG, fg=DIM, font=(FONT, 9), anchor="w")
        self.lbl_sub.pack(side="left", pady=(20, 0))
        self.lbl_stat = tk.Label(head, text="", bg=BG, fg=DIM, font=("Consolas", 9), anchor="e")
        self.lbl_stat.pack(side="right", padx=24, pady=(20, 0))

        self.body = tk.Frame(main, bg=BG)
        self.body.pack(fill="both", expand=True, padx=(24, 24), pady=(0, 18))

        self.pages["auto"] = self.page_auto(self.body)
        self.pages["mem"] = self.page_mem(self.body)
        self.pages["hang"] = self.page_hang(self.body)
        self.pages["map"] = self.page_map(self.body)
        self.pages["junk"] = self.page_junk(self.body)
        self.pages["deep"] = self.page_deep(self.body)
        self.pages["big"] = self.page_big(self.body)
        self.pages["dup"] = self.page_dup(self.body)
        self.pages["move"] = self.page_move(self.body)
        self.pages["scan"] = self.page_scan(self.body)
        self.pages["env"] = self.page_env(self.body)
        self.pages["log"] = self.page_log(self.body)

    def post(self, fn, *a, **kw):
        self.uq.put((fn, a, kw))

    def drain(self):
        for _ in range(60):
            try:
                fn, a, kw = self.uq.get_nowait()
            except queue.Empty:
                break
            try:
                fn(*a, **kw)
            except Exception:
                log(traceback.format_exc())
        self.root.after(70, self.drain)

    def stop_job(self):
        self.stopj = True

    def card(self, master):
        f = tk.Frame(master, bg=CARD, highlightbackground=LINE, highlightthickness=1)
        return f

    def toolbar(self, master):
        b = tk.Frame(master, bg=CARD)
        b.pack(fill="x", padx=14, pady=(12, 10))
        return b

    def tree(self, master, cols):
        wrap = tk.Frame(master, bg=CARD)
        wrap.pack(fill="both", expand=True, padx=1, pady=(0, 1))
        tv = ttk.Treeview(wrap, columns=[c[0] for c in cols], show="headings", style="Treeview")
        for k, w, t in cols:
            tv.heading(k, text=t, anchor="w")
            tv.column(k, width=w, anchor="w", stretch=(k == cols[-1][0]))
        sb = ttk.Scrollbar(wrap, orient="vertical", command=tv.yview, style="Sbar")
        tv.configure(yscrollcommand=sb.set)
        tv.pack(side="left", fill="both", expand=True)
        sb.pack(side="right", fill="y")
        tv.tag_configure("odd", background="#0f141a")
        tv.tag_configure("even", background=BG)
        tv.tag_configure("dim", foreground=DIM)
        return tv

    def fill(self, tv, rows, dimtag=None):
        tv.delete(*tv.get_children())
        for i, r in enumerate(rows):
            tags = ["odd" if i % 2 else "even"]
            if dimtag and dimtag(i, r):
                tags.append("dim")
            tv.insert("", "end", values=r, tags=tuple(tags))

    # ------- pages -------
    def page_auto(self, m):
        p = tk.Frame(m, bg=BG)
        c = self.card(p)
        c.pack(fill="both", expand=True)
        t = self.toolbar(c)
        self.btn_mon = Btn(t, "监控：开", self.toggle_mon, "green")
        self.btn_mon.pack(side="left", padx=(0, 8))
        Btn(t, "刷新", self.refresh_auto).pack(side="left", padx=(0, 8))
        Btn(t, "撤销选中", self.revoke, "red").pack(side="left")
        tk.Label(t, text="新写入自启会弹窗；拒绝即删除", bg=CARD, fg=DIM,
                 font=(FONT, 9)).pack(side="right")
        self.tv1 = self.tree(c, [("t", 110, "类型"), ("n", 180, "名称"),
                                 ("c", 380, "命令行"), ("s", 90, "状态")])
        return p

    def page_mem(self, m):
        p = tk.Frame(m, bg=BG)
        c = self.card(p)
        c.pack(fill="both", expand=True)
        t = self.toolbar(c)
        Btn(t, "清理后台", self.do_trim, "green").pack(side="left", padx=(0, 8))
        Btn(t, "刷新", self.refresh_mem).pack(side="left")
        self.lbl_mem = tk.Label(t, text="", bg=CARD, fg=DIM, font=(FONT, 9))
        self.lbl_mem.pack(side="right")
        self.tv2 = self.tree(c, [("n", 190, "进程"), ("p", 70, "PID"),
                                 ("m", 100, "内存 MB"), ("x", 420, "路径")])
        return p

    def page_hang(self, m):
        p = tk.Frame(m, bg=BG)
        c = self.card(p)
        c.pack(fill="both", expand=True)
        t = self.toolbar(c)
        Btn(t, "扫描", self.do_hang, "green").pack(side="left", padx=(0, 8))
        Btn(t, "结束选中", self.kill_hang, "red").pack(side="left")
        self.lbl_h = tk.Label(t, text="", bg=CARD, fg=DIM, font=(FONT, 9))
        self.lbl_h.pack(side="right")
        self.tv7 = self.tree(c, [("p", 70, "PID"), ("n", 180, "进程"),
                                 ("t", 460, "窗口标题"), ("s", 90, "状态")])
        return p

    def do_hang(self):
        self.stopj = False
        self.lbl_h.configure(text="扫描中…")
        def run():
            try:
                w = hung_windows()
                rows = [(x["pid"], proc_name(x["pid"]) or "?", x["title"] or "(无标题)", "未响应") for x in w]
                self.post(self.fill, self.tv7, rows)
                self.post(self.lbl_h.configure, text="%d 个未响应窗口" % len(rows))
                log("未响应窗口 %d 个" % len(rows))
            except Exception:
                self.post(self.lbl_h.configure, text="失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def kill_hang(self):
        sel = self.tv7.selection()
        if not sel:
            messagebox.showinfo(APP, "先扫描并选中一个窗口")
            return
        rows = [self.tv7.item(i, "values") for i in sel]
        pids = []
        for r in rows:
            try:
                pids.append(int(r[0]))
            except Exception:
                pass
        if not pids:
            return
        if not messagebox.askyesno(APP, "结束这 %d 个进程？未保存的数据会丢失" % len(pids)):
            return
        def run():
            ok = 0
            for pid in pids:
                if kill_pid(pid):
                    ok += 1
            self.post(messagebox.showinfo, APP, "已结束 %d 个" % ok)
            self.post(self.do_hang)
        threading.Thread(target=run, daemon=True).start()

    def page_map(self, m):
        p = tk.Frame(m, bg=BG)
        t = self.toolbar(p)
        t.configure(bg=BG)
        Btn(t, "扫描", self.do_map, "green").pack(side="left", padx=(0, 8))
        Btn(t, "返回上级", self.map_up).pack(side="left", padx=(0, 8))
        Btn(t, "停止", self.stop_job).pack(side="left")
        self.lbl_map = tk.Label(t, text="左键钻进目录，右键退回", bg=BG, fg=DIM, font=(FONT, 9))
        self.lbl_map.pack(side="right")
        c = self.card(p)
        c.pack(fill="both", expand=True)
        self.cv = tk.Canvas(c, bg="#080c11", highlightthickness=0)
        self.cv.pack(fill="both", expand=True, padx=1, pady=1)
        self.cv.bind("<Button-1>", self.map_click)
        self.cv.bind("<Button-3>", lambda e: self.map_up())
        self.cv.bind("<Configure>", lambda e: self.map_draw())
        self.map_path = []
        self.map_hits = []
        return p

    def do_map(self):
        self.stopj = False
        self.lbl_map.configure(text="扫描中…")
        def prog(c):
            self.post(self.lbl_map.configure, text="已扫 %d 个文件" % c)
        def run():
            try:
                root, n = scan_roots(drives(), prog, lambda: self.stopj)
                self.post(self.map_set, root, n)
            except Exception:
                self.post(self.lbl_map.configure, text="失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def map_set(self, root, n):
        self.mroot = root
        self.map_path = [root]
        self.map_draw()
        log("空间地图 %d 个文件 %s" % (n, fmt(root.size)))

    def map_draw(self):
        cv = getattr(self, "cv", None)
        if cv is None:
            return
        cv.delete("all")
        self.map_hits = []
        if not getattr(self, "mroot", None):
            return
        cur = self.map_path[-1] if self.map_path else self.mroot
        w = cv.winfo_width()
        h = cv.winfo_height()
        if w < 40 or h < 40:
            return
        blocks = blocks_of(cur)
        if not blocks:
            cv.create_text(w // 2, h // 2, text="这层没有大于 10MB 的东西",
                           fill=DIM, font=(FONT, 10))
            self.lbl_map.configure(text="%s    空" % (cur.path or "全部"))
            return
        for n, x, y, bw, bh in squarify([(b.size, b) for b in blocks], 2, 2, w - 4, h - 4):
            if bw < 1 or bh < 1:
                continue
            cv.create_rectangle(x, y, x + bw, y + bh, fill=color_of(n),
                                outline="#05080b", width=1)
            if bw > 54 and bh > 22:
                nm = n.name
                lim = max(3, int(bw / 7))
                if len(nm) > lim:
                    nm = nm[:lim] + "…"
                cv.create_text(x + 5, y + 3, text=nm, fill="#d7e2ee", font=(FONT, 8), anchor="nw")
                if bh > 40:
                    cv.create_text(x + 5, y + 18, text=fmt(n.size), fill="#8fa3b8",
                                   font=(FONT, 7), anchor="nw")
            self.map_hits.append((x, y, bw, bh, n))
        self.lbl_map.configure(text="%s    %s" % (cur.path or "全部", fmt(cur.size)))

    def map_click(self, e):
        for x, y, w, h, n in self.map_hits:
            if x <= e.x <= x + w and y <= e.y <= y + h:
                if n.isfile:
                    try:
                        os.startfile(os.path.dirname(n.path))
                    except Exception:
                        pass
                    return
                if not n.kids:
                    return
                self.map_path.append(n)
                self.map_draw()
                return

    def map_up(self):
        if len(getattr(self, "map_path", [])) > 1:
            self.map_path.pop()
            self.map_draw()

    def page_deep(self, m):
        p = tk.Frame(m, bg=BG)
        c = self.card(p)
        c.pack(fill="both", expand=True)
        t = self.toolbar(c)
        Btn(t, "扫描", self.do_deep_scan, "green").pack(side="left", padx=(0, 8))
        Btn(t, "清理选中", self.do_deep_clean, "red").pack(side="left", padx=(0, 8))
        Btn(t, "停止", self.stop_job).pack(side="left")
        self.lbl_dp = tk.Label(t, text="", bg=CARD, fg=DIM, font=(FONT, 9))
        self.lbl_dp.pack(side="right")
        self.tv8 = self.tree(c, [("n", 240, "项目"), ("l", 78, "级别"),
                                 ("s", 100, "大小"), ("f", 80, "文件数"), ("r", 400, "说明")])
        self.tv8.configure(selectmode="extended")
        return p

    def do_deep_scan(self):
        self.stopj = False
        self.lbl_dp.configure(text="扫描中…")
        def prog(s):
            self.post(self.lbl_dp.configure, text="检查 " + s)
        def run():
            try:
                rows = deep_scan(lambda: self.stopj, prog)
                out = []
                for r in rows:
                    lv = {1: "安全", 2: "需管理员", 3: "谨慎", 9: "只读"}.get(r["level"], "?")
                    sz = "—" if r["size"] < 0 else fmt(r["size"])
                    cnt = "—" if r["files"] < 0 else r["files"]
                    out.append((r["name"], lv, sz, cnt, r["note"]))
                self.post(self.deep_fill, out, rows)
            except Exception:
                self.post(self.lbl_dp.configure, text="失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def deep_fill(self, out, rows):
        self.drows = rows
        self.fill(self.tv8, out)
        tot = sum(r["size"] for r in rows if r["size"] > 0)
        self.lbl_dp.configure(text="%d 项，可清 %s" % (len(out), fmt(tot)))

    def do_deep_clean(self):
        sel = self.tv8.selection()
        if not sel or not getattr(self, "drows", None):
            messagebox.showinfo(APP, "先扫描并选中要清理的项")
            return
        keys = []
        for i in sel:
            idx = self.tv8.index(i)
            if idx < len(self.drows):
                keys.append(self.drows[idx]["key"])
        items = {it["key"]: it for it in deep_items()}
        todo = [items[k] for k in keys if k in items and items[k]["level"] != 9]
        if not todo:
            messagebox.showinfo(APP, "选中的项里没有能清的")
            return
        risky = [t["name"] for t in todo if t["level"] == 3]
        need = [t["name"] for t in todo if t["level"] == 2]
        msg = "清理 %d 项？" % len(todo)
        if risky:
            msg += "\n\n谨慎项，会丢数据：" + "、".join(risky)
        if need:
            msg += "\n\n需要管理员权限：" + "、".join(need)
            if not is_admin():
                msg += "\n当前不是管理员，这几项会失败"
        if not messagebox.askyesno(APP, msg):
            return
        self.stopj = False
        self.lbl_dp.configure(text="清理中…")
        def prog(s):
            self.post(self.lbl_dp.configure, text=s)
        def run():
            freed = 0
            fails = []
            try:
                for it in todo:
                    if self.stopj:
                        break
                    f, note = clean_one(it, lambda: self.stopj, prog)
                    freed += f
                    if note.startswith("失败"):
                        fails.append(it["name"] + " " + note)
                    log("深度清理 %s 释放 %.1f MB %s" % (it["name"], f / MB, note))
            except Exception:
                log(traceback.format_exc())
            self.post(self.lbl_dp.configure, text="已释 %s" % fmt(freed))
            if fails:
                self.post(messagebox.showwarning, APP, "有 %d 项没成功：\n%s" % (len(fails), "\n".join(fails[:6])))
            else:
                self.post(messagebox.showinfo, APP, "清完了，释放 %s" % fmt(freed))
            self.post(self.do_deep_scan)
        threading.Thread(target=run, daemon=True).start()

    def page_junk(self, m):
        p = tk.Frame(m, bg=BG)
        c = self.card(p)
        c.pack(fill="both", expand=True)
        t = self.toolbar(c)
        Btn(t, "扫描", self.do_scan_junk).pack(side="left", padx=(0, 8))
        Btn(t, "清理", self.do_clean, "green").pack(side="left", padx=(0, 8))
        Btn(t, "停止", self.stop_job).pack(side="left")
        self.lbl_j = tk.Label(t, text="", bg=CARD, fg=DIM, font=(FONT, 9))
        self.lbl_j.pack(side="right")
        self.tv3 = self.tree(c, [("n", 340, "项目"), ("s", 130, "可清 MB"), ("c", 110, "文件数")])
        return p

    def page_scan(self, m):
        p = tk.Frame(m, bg=BG)
        t = self.toolbar(p)
        t.configure(bg=BG)
        Btn(t, "建基线", self.do_base).pack(side="left", padx=(0, 8))
        Btn(t, "体检", self.do_check, "green").pack(side="left", padx=(0, 8))
        Btn(t, "导出报告", self.export).pack(side="left", padx=(0, 8))
        Btn(t, "停止", self.stop_job).pack(side="left")
        self.lbl_s = tk.Label(t, text="", bg=BG, fg=DIM, font=(FONT, 9))
        self.lbl_s.pack(side="right")
        c = self.card(p)
        c.pack(fill="both", expand=True)
        self.txt = tk.Text(c, bg=BG, fg=TXT, bd=0, font=("Consolas", 9), wrap="word",
                           padx=14, pady=12, insertbackground=TXT)
        sb = ttk.Scrollbar(c, orient="vertical", command=self.txt.yview, style="Sbar")
        self.txt.configure(yscrollcommand=sb.set)
        self.txt.pack(side="left", fill="both", expand=True)
        sb.pack(side="right", fill="y")
        return p

    def page_log(self, m):
        p = tk.Frame(m, bg=BG)
        c = self.card(p)
        c.pack(fill="both", expand=True)
        t = self.toolbar(c)
        Btn(t, "刷新", self.load_log).pack(side="left", padx=(0, 8))
        Btn(t, "打开文件夹", lambda: os.startfile(HOME)).pack(side="left")
        self.txtlog = tk.Text(c, bg=BG, fg=DIM, bd=0, font=("Consolas", 9), wrap="word",
                              padx=14, pady=12)
        self.txtlog.pack(fill="both", expand=True)
        return p

    # ------- 1.2 新增页 -------
    def page_big(self, m):
        p = tk.Frame(m, bg=BG)
        t = self.toolbar(p)
        t.configure(bg=BG)
        Btn(t, "扫描大文件", self.do_big, "green").pack(side="left", padx=(0, 8))
        Btn(t, "去清缓存", lambda: self.go("junk")).pack(side="left", padx=(0, 8))
        Btn(t, "打开目录", self.open_sel).pack(side="left", padx=(0, 8))
        Btn(t, "停止", self.stop_job).pack(side="left")
        self.lbl_b = tk.Label(t, text="≥200 MB", bg=BG, fg=DIM, font=(FONT, 9))
        self.lbl_b.pack(side="right")
        c = self.card(p)
        c.pack(fill="both", expand=True)
        self.tv4 = self.tree(c, [("s", 110, "大小 MB"), ("d", 80, "盘"), ("p", 640, "路径")])
        return p

    def open_sel(self):
        for tv, col in ((getattr(self, "tv4", None), 2), (getattr(self, "tv5", None), 3),
                        (getattr(self, "tv6", None), 3)):
            if tv is None:
                continue
            sel = tv.selection()
            if sel:
                v = tv.item(sel[0], "values")
                try:
                    p = str(v[col]).split("  [")[0]
                    os.startfile(os.path.dirname(p))
                except Exception:
                    pass
                return
        messagebox.showinfo(APP, "先选一行")

    def do_big(self):
        self.stopj = False
        self.lbl_b.configure(text="扫描中…")
        def prog(c):
            self.post(self.lbl_b.configure, text="已扫 %d" % c)
        def run():
            try:
                rows = big_files(drives(), 200, 400, prog, lambda: self.stopj)
                out = [("%.0f" % (s / MB), os.path.splitdrive(p)[0], p) for s, p in rows]
                self.post(self.fill, self.tv4, out)
                self.post(self.lbl_b.configure, text="%d 个，共 %.1f GB" % (len(out), sum(s for s, p in rows) / GB))
                log("大文件 %d 个" % len(out))
            except Exception:
                self.post(self.lbl_b.configure, text="失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def page_dup(self, m):
        p = tk.Frame(m, bg=BG)
        t = self.toolbar(p)
        t.configure(bg=BG)
        Btn(t, "扫描重复", self.do_dup, "green").pack(side="left", padx=(0, 8))
        Btn(t, "删多余副本", self.del_dup, "red").pack(side="left", padx=(0, 8))
        Btn(t, "停止", self.stop_job).pack(side="left")
        self.lbl_d = tk.Label(t, text="≥1 MB", bg=BG, fg=DIM, font=(FONT, 9))
        self.lbl_d.pack(side="right")
        c = self.card(p)
        c.pack(fill="both", expand=True)
        self.tv5 = self.tree(c, [("n", 70, "份数"), ("s", 110, "单份 MB"),
                                 ("w", 110, "浪费 MB"), ("p", 540, "保留这份")])
        return p

    def show_dups(self):
        g = getattr(self, "dups", [])
        out = [(len(ps), "%.1f" % (sz / MB), "%.0f" % (sz * (len(ps) - 1) / MB), ps[0])
               for sz, ps in g]
        self.fill(self.tv5, out)
        waste = sum(sz * (len(ps) - 1) for sz, ps in g) / GB
        self.lbl_d.configure(text="%d 组   可省 %.2f GB" % (len(g), waste))

    def do_dup(self):
        self.stopj = False
        self.lbl_d.configure(text="扫描中…")
        def prog(c):
            self.post(self.lbl_d.configure, text="已扫 %d" % c)
        def run():
            try:
                self.dups = dup_scan(drives(), 1, 300, prog, lambda: self.stopj)
                self.post(self.show_dups)
                log("查重 %d 组" % len(self.dups))
            except Exception:
                self.post(self.lbl_d.configure, text="失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def del_dup(self):
        sel = self.tv5.selection()
        if not sel or not getattr(self, "dups", None):
            messagebox.showinfo(APP, "先扫描并选中要处理的组")
            return
        idxs = [self.tv5.index(i) for i in sel]
        n = 0
        for idx in idxs:
            if idx < len(self.dups):
                n += len(self.dups[idx][1]) - 1
        if not messagebox.askyesno(APP, "删掉这 %d 个多余副本？每组保留最早的一份" % n):
            return
        jobs = []
        for idx in idxs:
            if idx < len(self.dups):
                jobs.append((idx, list(self.dups[idx][1][1:])))
        def run():
            gone = 0
            for idx, ps in jobs:
                for p in ps:
                    try:
                        os.remove(p)
                        gone += 1
                        keep = [x for x in self.dups[idx][1] if x != p]
                        self.dups[idx] = (self.dups[idx][0], keep)
                    except OSError:
                        pass
            log("删重复 %d 个" % gone)
            self.dups = [g for g in self.dups if len(g[1]) > 1]
            self.post(messagebox.showinfo, APP, "删了 %d 个" % gone)
            self.post(self.show_dups)
        threading.Thread(target=run, daemon=True).start()

    def page_move(self, m):
        p = tk.Frame(m, bg=BG)
        c = self.card(p)
        c.pack(fill="both", expand=True)
        t = self.toolbar(c)
        Btn(t, "扫描", self.do_mv_scan, "green").pack(side="left", padx=(0, 8))
        Btn(t, "开始搬家", self.do_mv, "green").pack(side="left", padx=(0, 8))
        Btn(t, "还原", self.do_mv_back, "red").pack(side="left")
        self.lbl_mv = tk.Label(t, text="复制 → 校验 → 改链接", bg=CARD, fg=DIM, font=(FONT, 9))
        self.lbl_mv.pack(side="right")
        self.tv6 = self.tree(c, [("n", 170, "项目"), ("s", 110, "大小 GB"),
                                 ("f", 90, "文件数"), ("p", 480, "路径")])
        return p

    def do_mv_scan(self):
        def run():
            try:
                mt = move_targets()
                rows = [(t["label"], "%.2f" % (t["size"] / GB), t["files"],
                         t["path"] + "  [" + t["state"] + "]") for t in mt]
                sd = spare_drive() or "无"
                self.post(self.mv_fill, mt, rows, sd)
            except Exception:
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def mv_fill(self, mt, rows, sd):
        self.mvt = mt
        self.fill(self.tv6, rows, lambda i, r: r[3].find("[已搬走") >= 0)
        self.lbl_mv.configure(text="%d 项，目标盘 %s" % (len(rows), sd))

    def do_mv(self):
        sel = self.tv6.selection()
        if not sel:
            messagebox.showinfo(APP, "先扫描并选中一项")
            return
        idx = self.tv6.index(sel[0])
        items = getattr(self, "mvt", [])
        if idx >= len(items):
            return
        it = items[idx]
        dst = spare_drive()
        if not dst:
            messagebox.showwarning(APP, "没有第二个可用的盘")
            return
        if busy():
            messagebox.showwarning(APP, "微信或 QQ 还开着，先关掉再搬")
            return
        if not messagebox.askyesno(APP, "把\n%s\n搬到 %sQuiddreMoved\n\n复制完会逐文件校验，原目录改名留作备份，"
                                        "原位置改成链接。微信/QQ 必须处于关闭状态。继续？" % (it["path"], dst)):
            return
        self.lbl_mv.configure(text="复制中…")
        def prog(s):
            self.post(self.lbl_mv.configure, text=s)
        def run():
            try:
                d, sz = migrate(it["path"], dst, prog)
                self.post(self.lbl_mv.configure, text="完成 " + d)
                self.post(messagebox.showinfo, APP, "搬完了\n%s\n\n原目录备份：%s_qs_old" % (d, it["path"]))
            except Exception as e:
                self.post(self.lbl_mv.configure, text="失败")
                self.post(messagebox.showwarning, APP, str(e))
                log("搬家失败 " + str(e))
            self.post(self.do_mv_scan)
        threading.Thread(target=run, daemon=True).start()

    def do_mv_back(self):
        sel = self.tv6.selection()
        if not sel:
            messagebox.showinfo(APP, "先扫描并选中要还原的一项")
            return
        idx = self.tv6.index(sel[0])
        items = getattr(self, "mvt", [])
        if idx >= len(items):
            return
        it = items[idx]
        if not messagebox.askyesno(APP, "拆掉链接，把备份目录改回原名：\n" + it["path"]):
            return
        try:
            messagebox.showinfo(APP, "已还原\n" + unmigrate(it["path"]))
        except Exception as e:
            messagebox.showwarning(APP, str(e))
        self.do_mv_scan()

    def page_env(self, m):
        p = tk.Frame(m, bg=BG)
        t = self.toolbar(p)
        t.configure(bg=BG)
        Btn(t, "检查", self.do_env, "green").pack(side="left", padx=(0, 8))
        Btn(t, "修复 PATH", self.do_fix_path, "green").pack(side="left", padx=(0, 8))
        Btn(t, "备份目录", lambda: os.startfile(HOME)).pack(side="left")
        c = self.card(p)
        c.pack(fill="both", expand=True)
        self.txtenv = tk.Text(c, bg=BG, fg=TXT, bd=0, font=("Consolas", 9), wrap="word",
                              padx=14, pady=12, insertbackground=TXT)
        sb = ttk.Scrollbar(c, orient="vertical", command=self.txtenv.yview, style="Sbar")
        self.txtenv.configure(yscrollcommand=sb.set)
        self.txtenv.pack(side="left", fill="both", expand=True)
        sb.pack(side="right", fill="y")
        return p

    def txtset(self, w, s):
        w.configure(state="normal")
        w.delete("1.0", "end")
        w.insert("end", s)
        w.configure(state="disabled")

    def do_env(self):
        self.txtset(self.txtenv, "扫描中…\n")
        def run():
            try:
                s = env_report()
                self.post(self.txtset, self.txtenv, s)
                log("极客环境检查")
            except Exception:
                self.post(self.txtset, self.txtenv, traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def do_fix_path(self):
        i = path_issues(path_raw(winreg.HKEY_CURRENT_USER, r"Environment"))
        if not messagebox.askyesno(APP, "会重写用户 PATH：删空项、去重复、踢掉不存在的目录。\n"
                                        "改之前先把两份 PATH 备份到程序目录。\n\n"
                                        "现在 %d 项，重复 %d，失效 %d。继续？"
                                        % (i["n"], len(i["dup"]), len(i["gone"]))):
            return
        try:
            s = path_fix(True)
            self.do_env()
            messagebox.showinfo(APP, s)
        except Exception as e:
            messagebox.showwarning(APP, "改失败：" + str(e))
            log("修 PATH 失败 " + str(e))

    def go(self, k):
        for p in self.pages.values():
            p.pack_forget()
        self.pages[k].pack(fill="both", expand=True)
        for n, v in self.navs.items():
            v.active(n == k)
        self.cur = k
        T = {"auto": ("自启守卫", "任何程序写入开机自启都会在这里被拦下"),
             "mem": ("内存", "把后台进程的工作集压出去，数字立刻下来"),
             "hang": ("未响应", "窗口超过 5 秒不处理消息就列在这里，可一键结束"),
             "map": ("空间地图", "面积就是占用，点方块往里钻，红的越大越该看它"),
             "junk": ("垃圾清理", "只删一天前的临时文件，回收站整盘清"),
             "deep": ("深度清理", "系统残留、更新缓存、软件大缓存，按级别分开放手"),
             "big": ("大文件", "把每个盘里 200MB 以上的东西全揪出来"),
             "dup": ("查重", "同样的内容留一份，其余的删掉"),
             "move": ("搬家", "微信/QQ 记录搬到 D 盘，原位置改成链接"),
             "scan": ("文件扫描", "先建基线，再对比出 C 到 G 的每一个新增文件"),
             "env": ("极客环境", "查多版本 Python，顺手把 PATH 修干净"),
             "log": ("日志", "拦截、删除、清理、搬家都记在这里")}
        a, b = T.get(k, ("", ""))
        self.lbl_title.configure(text=a)
        self.lbl_sub.configure(text="   " + b)
        if k == "log":
            self.load_log()
        self.upd()

    def load_log(self):
        try:
            with open(LOGF, "r", encoding="utf-8") as f:
                s = f.readlines()[-200:]
            self.txtlog.delete("1.0", "end")
            self.txtlog.insert("end", "".join(s) or "还没有记录")
        except Exception:
            pass

    def upd(self):
        self.lbl_stat.configure(
            text=f"拦截 {self.stat['blocked']}   放行 {self.stat['allowed']}   释放 {self.stat['trimmed']:.0f} MB")

    def toggle_mon(self):
        self.guard.enabled = not self.guard.enabled
        CFG["monitor"] = self.guard.enabled
        save_cfg(CFG)
        on = self.guard.enabled
        self.btn_mon.configure(text="监控：开" if on else "监控：关",
                               bg=ACC if on else "#21262d", fg="#06110a" if on else TXT)
        self.btn_mon.base = ACC if on else "#21262d"
        self.lbl_mon.configure(text="监控中" if on else "已暂停", fg=ACC if on else WARN)

    def refresh_auto(self):
        try:
            runs = read_runs()
            rows = [(lb, nm, v, "注册表") for (lb, nm), v in sorted(runs.items())]
            rows += [(lb, nm, p, "启动项") for (lb, nm), p in sorted(read_startup().items())]
            self.fill(self.tv1, rows, lambda i, r: r[0].startswith("启动"))
        except Exception:
            log(traceback.format_exc())

    def revoke(self):
        sel = self.tv1.selection()
        if not sel:
            messagebox.showinfo(APP, "先选中要撤销的条目")
            return
        if not messagebox.askyesno(APP, f"撤销 {len(sel)} 条自启？"):
            return
        for i in sel:
            v = self.tv1.item(i, "values")
            if not v:
                continue
            if v[3] == "启动项":
                del_startup(v[1])
            else:
                del_run(v[0], v[1])
        self.refresh_auto()

    def pump(self):
        try:
            while True:
                kind, k, v = self.q.get_nowait()
                self.ask(kind, k, v)
        except queue.Empty:
            pass
        self.root.after(400, self.pump)

    def ask(self, kind, k, v):
        key = f"{k[0]}|{k[1]}"
        if key in CFG.get("whitelist", []):
            self.stat["allowed"] += 1
            self.upd()
            return
        extra = target_of(v) if kind == "reg" else v
        d = Dlg(self.root, k, v, extra)
        self.root.wait_window(d)
        if d.res == "deny":
            if kind == "reg":
                del_run(k[0], k[1])
            else:
                del_startup(k[1])
            self.stat["blocked"] += 1
            log(f"拦截 {key}  {v}")
        elif d.res == "always":
            if key not in CFG["whitelist"]:
                CFG["whitelist"].append(key)
                save_cfg(CFG)
            self.stat["allowed"] += 1
        else:
            self.stat["allowed"] += 1
        self.upd()
        self.refresh_auto()

    def refresh_mem(self):
        def run():
            try:
                ps = proc_list()
                rows = [(p["name"], p["pid"], "%.0f" % p["mb"], p["exe"]) for p in ps]
                self.post(self.fill, self.tv2, rows)
                self.post(self.lbl_mem.configure, text="%d 个进程" % len(rows))
                self.post(self.mark_crit)
            except Exception:
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def mark_crit(self):
        for item in self.tv2.get_children():
            v = self.tv2.item(item, "values")
            try:
                if v[0].lower() in CRIT:
                    self.tv2.item(item, tags=("odd" if self.tv2.index(item) % 2 else "even", "dim"))
            except Exception:
                pass
        self.upd()

    def do_trim(self):
        cand = [p for p in proc_list() if not p["crit"] and p["mb"] >= CFG.get("min_ws_mb", 50)]
        if not cand:
            messagebox.showinfo(APP, "没有可清理的后台进程")
            return
        tot = sum(p["mb"] for p in cand)
        if not messagebox.askyesno(APP, "清理 %d 个后台进程，共占 %.0f MB？" % (len(cand), tot)):
            return
        self.lbl_mem.configure(text="清理中…")
        def run():
            try:
                ok, freed = trim_many(cand)
                self.stat["trimmed"] += max(0, freed)
                log("清内存 %d 个，%.0f MB" % (ok, freed))
                self.post(messagebox.showinfo, APP, "已清理 %d 个进程，释放约 %.0f MB" % (ok, freed))
                self.refresh_mem()
            except Exception:
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def do_scan_junk(self):
        self.stopj = False
        self.lbl_j.configure(text="扫描中…")
        def run():
            rows = []
            try:
                for n, p in clean_table():
                    if self.stopj:
                        break
                    old, tot, cnt, _ = clean_dir(p, 1, False, lambda: self.stopj)
                    rows.append((n, f"{old/MB:.1f}", cnt))
                for d in drives():
                    if self.stopj:
                        break
                    rb = d + "$Recycle.Bin"
                    if os.path.isdir(rb):
                        old, tot, cnt, _ = clean_dir(rb, 0, False, lambda: self.stopj)
                        rows.append((d + " 回收站", f"{old/MB:.1f}", cnt))
                    for nm in ("temp", "tmp"):
                        p = os.path.join(d, nm)
                        if os.path.isdir(p):
                            old, tot, cnt, _ = clean_dir(p, 1, False, lambda: self.stopj)
                            if cnt:
                                rows.append((d + nm, f"{old/MB:.1f}", cnt))
                total = 0.0
                for r in rows:
                    try:
                        total += float(r[1])
                    except Exception:
                        pass
                self.post(self.fill, self.tv3, rows)
                self.post(self.lbl_j.configure, text="可清 %.2f GB    %d 项" % (total / 1024, len(rows)))
            except Exception:
                self.post(self.lbl_j.configure, text="扫描失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def do_clean(self):
        if not self.tv3.get_children():
            messagebox.showinfo(APP, "先扫描")
            return
        if not messagebox.askyesno(APP, "确认清理？回收站会被清空，临时文件只删一天前的"):
            return
        self.stopj = False
        self.lbl_j.configure(text="清理中…")
        def run():
            gone = 0
            try:
                for n, p in clean_table():
                    if self.stopj:
                        break
                    gone += clean_dir(p, 1, True, lambda: self.stopj)[3]
                for d in drives():
                    if self.stopj:
                        break
                    rb = d + "$Recycle.Bin"
                    if os.path.isdir(rb):
                        try:
                            subprocess.run(["powershell", "-NoProfile", "-Command",
                                            f"Clear-RecycleBin -DriveLetter {d[0]} -Force -EA SilentlyContinue"],
                                           creationflags=0x08000000, timeout=60)
                            log(f"清空 {d} 回收站")
                        except Exception:
                            pass
                    for nm in ("temp", "tmp"):
                        p = os.path.join(d, nm)
                        if os.path.isdir(p):
                            gone += clean_dir(p, 1, True, lambda: self.stopj)[3]
                self.post(self.lbl_j.configure, text="已释 %.2f GB" % (gone / GB))
                log("清理 %.2f GB" % (gone / GB))
                self.do_scan_junk()
            except Exception:
                self.post(self.lbl_j.configure, text="清理失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def do_base(self):
        if not messagebox.askyesno(APP, "建立基线会全盘扫描，需要几分钟，且应在系统干净时做。继续？"):
            return
        self.stopj = False
        self.lbl_s.configure(text="扫描中…")
        def prog(c):
            self.post(self.lbl_s.configure, text="已扫 %d" % c)
        def run():
            try:
                n, m = build_baseline(drives(), prog, lambda: self.stopj)
                self.post(self.lbl_s.configure, text="基线完成：%d 个文件" % m)
                log("基线 %d" % m)
            except Exception:
                self.post(self.lbl_s.configure, text="基线失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def do_check(self):
        self.stopj = False
        self.txtset(self.txt, "扫描中…\n")
        self.lbl_s.configure(text="扫描中…")
        def prog(c):
            self.post(self.lbl_s.configure, text="已扫 %d" % c)
        def run():
            try:
                add, chg, rem, n = scan_diff(drives(), prog, lambda: self.stopj)
                tg = persist_targets()
                res = []
                for p in add + chg:
                    if self.stopj:
                        break
                    try:
                        sz = os.stat(p).st_size
                    except OSError:
                        sz = 0
                    s, why = risk(p, sz, p.lower() in tg)
                    res.append((s, p, why))
                res.sort(reverse=True)
                self.last = res
                lines = ["新增 %d    变更 %d    消失 %d    共扫 %d 个文件" % (len(add), len(chg), rem, n), ""]
                for s, p, why in res[:150]:
                    if s >= 40:
                        lines.append("[%3d] %s" % (s, p))
                        lines.append("       " + why)
                self.post(self.txtset, self.txt, "\n".join(lines) + "\n")
                self.post(self.lbl_s.configure, text="新增 %d / 变更 %d / 高风险 %d"
                          % (len(add), len(chg), sum(1 for x in res if x[0] >= 60)))
                log("体检 新增%d 变更%d" % (len(add), len(chg)))
            except Exception as e:
                self.post(self.lbl_s.configure, text="失败")
                self.post(self.txtset, self.txt, "出错：%s\n" % e)
        threading.Thread(target=run, daemon=True).start()

    def export(self):
        if not getattr(self, "last", None):
            messagebox.showinfo(APP, "先体检")
            return
        p = os.path.join(HOME, "报告_" + datetime.datetime.now().strftime("%Y%m%d_%H%M%S") + ".csv")
        with open(p, "w", newline="", encoding="utf-8-sig") as f:
            w = csv.writer(f)
            w.writerow(["分数", "路径", "原因"])
            for s, pa, why in self.last:
                w.writerow([s, pa, why])
        messagebox.showinfo(APP, "已导出\n" + p)

    def run(self):
        self.root.mainloop()

def selftest():
    out = []
    try:
        out.append(f"cfg {CFGF}")
        out.append(f"runs {len(read_runs())}")
        out.append(f"startup {len(read_startup())}")
        out.append(f"drives {drives()}")
        out.append(f"trim self {trim_pid(os.getpid())}")
        out.append(f"procs {len(proc_list()) if psutil else 'no psutil'}")
        t = os.environ.get("TEMP", "")
        o, tot, c, _ = clean_dir(t, 1, False)
        out.append(f"temp {tot/1048576:.1f}MB files {c} old {o/1048576:.1f}MB")
        d = os.path.join(os.environ.get("TEMP", ""), "qs_test")
        os.makedirs(d, exist_ok=True)
        with open(os.path.join(d, "a.txt"), "w") as f:
            f.write("x")
        n = walk([d], lambda p: None)
        out.append(f"walk {n}")
        out.append(f"risk {risk(os.path.join(d, 'fake.exe'), 100, False)}")
        os.remove(os.path.join(d, "a.txt"))
        os.rmdir(d)
    except Exception:
        out.append(traceback.format_exc())
    try:
        out += tools_selftest()
    except Exception:
        out.append(traceback.format_exc())
    try:
        out += hung_selftest()
    except Exception:
        out.append(traceback.format_exc())
    try:
        out += map_selftest()
    except Exception:
        out.append(traceback.format_exc())
    try:
        out += deep_selftest()
    except Exception:
        out.append(traceback.format_exc())
    txt = "\n".join(out)
    print(txt)
    log("SELFTEST\n" + txt)
    return 0

def main():
    if "--selftest" in sys.argv:
        return selftest()
    if not HAS_TK:
        print("缺少 tkinter")
        return 1
    App().run()
    return 0

if __name__ == "__main__":
    sys.exit(main())

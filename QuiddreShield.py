# -*- coding: utf-8 -*-
"""Quiddre Shield 1.2 - 主程序"""
from qs_core import *
from qs_ui import *
from qs_tools import *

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
        for k, t in (("auto", "自启守卫"), ("mem", "内存"), ("junk", "垃圾清理"),
                     ("big", "大文件"), ("dup", "查重"), ("move", "搬家"),
                     ("scan", "文件扫描"), ("env", "极客环境"), ("log", "日志")):
            n = Nav(sb, t, lambda kk=k: self.go(kk))
            n.pack(fill="x", padx=(8, 0), pady=0)
            self.navs[k] = n

        foot = tk.Frame(sb, bg=SIDE)
        foot.pack(side="bottom", fill="x", pady=14, padx=16)
        self.lbl_mon = tk.Label(foot, text="监控中", bg=SIDE, fg=ACC, font=(FONT, 9), anchor="w")
        self.lbl_mon.pack(fill="x")
        tk.Label(foot, text=f"{VER}  ·  只在本机运行", bg=SIDE, fg="#4d5866",
                 font=(FONT, 8), anchor="w").pack(fill="x", pady=(2, 0))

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
        self.pages["junk"] = self.page_junk(self.body)
        self.pages["big"] = self.page_big(self.body)
        self.pages["dup"] = self.page_dup(self.body)
        self.pages["move"] = self.page_move(self.body)
        self.pages["scan"] = self.page_scan(self.body)
        self.pages["env"] = self.page_env(self.body)
        self.pages["log"] = self.page_log(self.body)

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

    def page_junk(self, m):
        p = tk.Frame(m, bg=BG)
        c = self.card(p)
        c.pack(fill="both", expand=True)
        t = self.toolbar(c)
        Btn(t, "扫描", self.do_scan_junk).pack(side="left", padx=(0, 8))
        Btn(t, "清理", self.do_clean, "green").pack(side="left")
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
        Btn(t, "导出报告", self.export).pack(side="left")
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
        Btn(t, "打开目录", self.open_sel).pack(side="left")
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
        self.lbl_b.configure(text="扫描中…")
        def run():
            try:
                rows = big_files(drives(), 200, 400, lambda c: self.lbl_b.configure(text="已扫 %d" % c))
                out = [("%.0f" % (s / MB), os.path.splitdrive(p)[0], p) for s, p in rows]
                self.fill(self.tv4, out)
                self.lbl_b.configure(text="%d 个，共 %.1f GB" % (len(out), sum(s for s, p in rows) / GB))
                log("大文件 %d 个" % len(out))
            except Exception:
                self.lbl_b.configure(text="失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def page_dup(self, m):
        p = tk.Frame(m, bg=BG)
        t = self.toolbar(p)
        t.configure(bg=BG)
        Btn(t, "扫描重复", self.do_dup, "green").pack(side="left", padx=(0, 8))
        Btn(t, "删多余副本", self.del_dup, "red").pack(side="left")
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
        self.lbl_d.configure(text="扫描中…")
        def run():
            try:
                self.dups = dup_scan(drives(), 1, 300, lambda c: self.lbl_d.configure(text="已扫 %d" % c))
                self.show_dups()
                log("查重 %d 组" % len(self.dups))
            except Exception:
                self.lbl_d.configure(text="失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def del_dup(self):
        sel = self.tv5.selection()
        if not sel or not getattr(self, "dups", None):
            messagebox.showinfo(APP, "先扫描并选中要处理的组")
            return
        n = 0
        for i in sel:
            idx = self.tv5.index(i)
            if idx < len(self.dups):
                n += len(self.dups[idx][1]) - 1
        if not messagebox.askyesno(APP, "删掉这 %d 个多余副本？每组保留最早的一份" % n):
            return
        gone = 0
        for i in sel:
            idx = self.tv5.index(i)
            if idx >= len(self.dups):
                continue
            for p in self.dups[idx][1][1:]:
                try:
                    os.remove(p)
                    gone += 1
                except OSError:
                    pass
        log("删重复 %d 个" % gone)
        messagebox.showinfo(APP, "删了 %d 个" % gone)
        self.dups = [g for g in self.dups if len(g[1]) > 1]
        self.show_dups()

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
        try:
            self.mvt = move_targets()
            rows = [(t["label"], "%.2f" % (t["size"] / GB), t["files"],
                     t["path"] + "  [" + t["state"] + "]") for t in self.mvt]
            self.fill(self.tv6, rows, lambda i, r: r[3].find("[已搬走") >= 0)
            self.lbl_mv.configure(text="%d 项，目标盘 %s" % (len(rows), spare_drive() or "无"))
        except Exception:
            log(traceback.format_exc())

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
        def run():
            try:
                d, sz = migrate(it["path"], dst, lambda s: self.lbl_mv.configure(text=s))
                self.lbl_mv.configure(text="完成 " + d)
                messagebox.showinfo(APP, "搬完了\n%s\n\n原目录备份：%s_qs_old" % (d, it["path"]))
            except Exception as e:
                self.lbl_mv.configure(text="失败")
                messagebox.showwarning(APP, str(e))
                log("搬家失败 " + str(e))
            self.do_mv_scan()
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

    def do_env(self):
        self.txtenv.delete("1.0", "end")
        self.txtenv.insert("end", "扫描中…\n")
        def run():
            try:
                s = env_report()
                self.txtenv.delete("1.0", "end")
                self.txtenv.insert("end", s)
                log("极客环境检查")
            except Exception:
                self.txtenv.delete("1.0", "end")
                self.txtenv.insert("end", traceback.format_exc())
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
             "junk": ("垃圾清理", "只删一天前的临时文件，回收站整盘清"),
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
        rows = [(p["name"], p["pid"], f"{p['mb']:.0f}", p["exe"]) for p in proc_list()]
        self.fill(self.tv2, rows, lambda i, r: False)
        self.lbl_mem.configure(text=f"{len(rows)} 个进程")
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
        if not messagebox.askyesno(APP, f"清理 {len(cand)} 个后台进程，共占 {tot:.0f} MB？"):
            return
        ok, freed = trim_many(cand)
        self.stat["trimmed"] += max(0, freed)
        self.refresh_mem()
        messagebox.showinfo(APP, f"已清理 {ok} 个进程，释放约 {freed:.0f} MB")
        log(f"清内存 {ok} 个，{freed:.0f} MB")

    def do_scan_junk(self):
        rows = []
        for n, p in clean_table():
            old, tot, cnt, _ = clean_dir(p, 1, False)
            rows.append((n, f"{old/1048576:.1f}", cnt))
        for d in drives():
            rb = d + "$Recycle.Bin"
            if os.path.isdir(rb):
                old, tot, cnt, _ = clean_dir(rb, 0, False)
                rows.append((d + " 回收站", f"{old/1048576:.1f}", cnt))
            for nm in ("temp", "tmp"):
                p = os.path.join(d, nm)
                if os.path.isdir(p):
                    old, tot, cnt, _ = clean_dir(p, 1, False)
                    if cnt:
                        rows.append((d + nm, f"{old/1048576:.1f}", cnt))
        self.fill(self.tv3, rows)
        total = 0.0
        for r in rows:
            try:
                total += float(r[1])
            except Exception:
                pass
        self.lbl_j.configure(text=f"可清 {total/1024:.2f} GB    {len(rows)} 项")
        self.upd()

    def do_clean(self):
        if not self.tv3.get_children():
            messagebox.showinfo(APP, "先扫描")
            return
        if not messagebox.askyesno(APP, "确认清理？回收站会被清空，临时文件只删一天前的"):
            return
        gone = 0
        for n, p in clean_table():
            gone += clean_dir(p, 1, True)[3]
        for d in drives():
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
                    gone += clean_dir(p, 1, True)[3]
        messagebox.showinfo(APP, f"本次删除约 {gone/1073741824:.2f} GB")
        self.do_scan_junk()

    def do_base(self):
        if not messagebox.askyesno(APP, "建立基线会全盘扫描，需要几分钟，且应在系统干净时做。继续？"):
            return
        def run():
            try:
                n, m = build_baseline(drives(), lambda c: self.lbl_s.configure(text=f"已扫 {c}"))
                self.lbl_s.configure(text=f"基线完成：{m} 个文件")
                log(f"基线 {m}")
            except Exception:
                self.lbl_s.configure(text="基线失败")
                log(traceback.format_exc())
        threading.Thread(target=run, daemon=True).start()

    def do_check(self):
        self.txt.delete("1.0", "end")
        self.lbl_s.configure(text="扫描中…")
        def run():
            try:
                add, chg, rem, n = scan_diff(drives(), lambda c: self.lbl_s.configure(text=f"已扫 {c}"))
                tg = persist_targets()
                res = []
                for p in add + chg:
                    try:
                        sz = os.stat(p).st_size
                    except OSError:
                        sz = 0
                    s, why = risk(p, sz, p.lower() in tg)
                    res.append((s, p, why))
                res.sort(reverse=True)
                self.last = res
                self.txt.delete("1.0", "end")
                self.txt.insert("end", f"新增 {len(add)}    变更 {len(chg)}    消失 {rem}    共扫 {n} 个文件\n\n")
                for s, p, why in res[:150]:
                    if s >= 40:
                        self.txt.insert("end", f"[{s:3d}] {p}\n       {why}\n")
                self.lbl_s.configure(text=f"新增 {len(add)} / 变更 {len(chg)} / 高风险 {sum(1 for x in res if x[0]>=60)}")
                log(f"体检 新增{len(add)} 变更{len(chg)}")
            except Exception as e:
                self.lbl_s.configure(text="失败")
                self.txt.insert("end", f"出错：{e}\n")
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

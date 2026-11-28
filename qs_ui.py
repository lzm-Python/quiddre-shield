try:
    import tkinter as tk
    from tkinter import ttk, messagebox
    HAS_TK = True
except Exception:
    HAS_TK = False

BG = "#0d1117"
SIDE = "#080b10"
CARD = "#161b22"
LINE = "#242c37"
TXT = "#e6edf3"
DIM = "#8b949e"
ACC = "#3fb950"
ACC2 = "#2ea043"
WARN = "#d29922"
RED = "#f85149"
BLUE = "#58a6ff"
FONT = "Microsoft YaHei UI"

class Btn(tk.Label):
    def __init__(self, master, text, cmd=None, kind="ghost", w=None):
        self.kind = kind
        bg, fg = {
            "ghost": ("#21262d", TXT),
            "green": (ACC, "#06110a"),
            "red": ("#b62324", "#ffffff"),
        }.get(kind, ("#21262d", TXT))
        super().__init__(master, text=text, bg=bg, fg=fg, font=(FONT, 9),
                         padx=14, pady=6, cursor="hand2")
        if w:
            self.configure(width=w)
        self.base = bg
        self.cmd = cmd
        self.bind("<Button-1>", self._click)
        self.bind("<Enter>", lambda e: self.configure(bg=self._mix(bg, 18)))
        self.bind("<Leave>", lambda e: self.configure(bg=self.base))

    @staticmethod
    def _mix(c, d):
        try:
            c = c.lstrip("#")
            r, g, b = int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16)
            return "#%02x%02x%02x" % (min(255, r + d), min(255, g + d), min(255, b + d))
        except Exception:
            return "#21262d"

    def _click(self, e):
        if self.cmd:
            self.cmd()

class Nav(tk.Frame):
    def __init__(self, master, text, cmd):
        super().__init__(master, bg=SIDE, cursor="hand2")
        self.bar = tk.Frame(self, bg=SIDE, width=3)
        self.bar.pack(side="left", fill="y")
        self.lab = tk.Label(self, text=text, bg=SIDE, fg=DIM, font=(FONT, 10),
                            anchor="w", padx=14, pady=11)
        self.lab.pack(side="left", fill="x", expand=True)
        self.cmd = cmd
        self.on = False
        for w in (self, self.lab):
            w.bind("<Button-1>", lambda e: self.cmd())
            w.bind("<Enter>", lambda e: self._hover(True))
            w.bind("<Leave>", lambda e: self._hover(False))

    def _hover(self, v):
        if not self.on:
            c = "#11161d" if v else SIDE
            self.configure(bg=c)
            self.lab.configure(bg=c)

    def active(self, v):
        self.on = v
        c = "#111820" if v else SIDE
        self.configure(bg=c)
        self.lab.configure(bg=c, fg=(TXT if v else DIM))
        self.bar.configure(bg=(ACC if v else SIDE))

class Dlg(tk.Toplevel):
    def __init__(self, master, key, raw, extra):
        super().__init__(master)
        self.title("Quiddre Shield - 自启拦截")
        self.configure(bg=CARD)
        self.resizable(False, False)
        self.res = "deny"
        self.wm_attributes("-topmost", True)
        w, h = 660, 320
        x = (self.winfo_screenwidth() - w) // 2
        y = (self.winfo_screenheight() - h) // 2
        self.geometry(f"{w}x{h}+{x}+{y}")
        tk.Frame(self, bg=WARN, height=3).pack(fill="x")
        head = tk.Frame(self, bg=CARD)
        head.pack(fill="x", padx=20, pady=(16, 0))
        tk.Label(head, text="拦截到开机自启写入", bg=CARD, fg=TXT,
                 font=(FONT, 14, "bold")).pack(side="left")
        tk.Label(head, text=key[0], bg="#2d2416", fg=WARN, font=(FONT, 9),
                 padx=8, pady=2).pack(side="right")
        tk.Label(self, text=key[1], bg=CARD, fg=DIM, font=(FONT, 10),
                 anchor="w").pack(fill="x", padx=20, pady=(6, 0))
        tk.Frame(self, bg=LINE, height=1).pack(fill="x", padx=20, pady=10)
        tk.Label(self, text="命令", bg=CARD, fg=DIM, font=(FONT, 9), anchor="w").pack(fill="x", padx=20)
        box = tk.Text(self, height=2, bg=BG, fg=TXT, bd=0, font=("Consolas", 9), wrap="word")
        box.pack(fill="x", padx=20, pady=(4, 8))
        box.insert("1.0", raw)
        box.configure(state="disabled")
        tk.Label(self, text="落地目标", bg=CARD, fg=DIM, font=(FONT, 9), anchor="w").pack(fill="x", padx=20)
        lb = tk.Label(self, text=extra or "未解析", bg=BG, fg=BLUE, font=("Consolas", 9),
                      anchor="w", pady=6, padx=8)
        lb.pack(fill="x", padx=20, pady=(4, 0))
        bar = tk.Frame(self, bg=CARD)
        bar.pack(fill="x", side="bottom", padx=20, pady=16)
        for t, k, c in (("允许一次", "once", "ghost"), ("永久允许", "always", "green"), ("拒绝并清除", "deny", "red")):
            Btn(bar, t, lambda kk=k: self._done(kk), kind=c).pack(side="left", padx=(0, 8))
        tk.Label(bar, text="拒绝会立刻删除这条自启", bg=CARD, fg=DIM,
                 font=(FONT, 9)).pack(side="right")
        self.transient(master)
        self.grab_set()
        self.focus_force()

    def _done(self, v):
        self.res = v
        self.destroy()

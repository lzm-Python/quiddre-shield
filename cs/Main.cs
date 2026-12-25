using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QS
{
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [STAThread]
        static void Main(string[] args)
        {
            Core.LoadCfg();
            if (args.Length > 0 && args[0] == "--selftest") { SelfTest.Run(); return; }
            if (args.Length > 1 && args[0] == "--shot")
            {
                MainForm.NoTray = true;
                try
                {
                    if (args.Length > 3 && args[3] == "light") { Theme.IsDark = false; Theme.P = Theme.L; }
                    MainForm f = new MainForm();
                    f.Show();
                    if (args.Length > 2) { f.GoPage(args[2]); }
                    for (int i = 0; i < 80; i++) { Application.DoEvents(); Thread.Sleep(50); }
                    if (args.Length > 2 && args[2] == "map")
                    {
                        string root = Environment.GetEnvironmentVariable("QSMAPROOT");
                        if (string.IsNullOrEmpty(root))
                        {
                            string[] ds = Core.Drives().ToArray();
                            if (ds.Length > 0) root = ds[0];
                        }
                        if (!string.IsNullOrEmpty(root)) f.ScanRootForShot(root);
                    }
                    Bitmap bmp = new Bitmap(f.Width, f.Height);
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        IntPtr hdc = g.GetHdc();
                        bool ok = PrintWindow(f.Handle, hdc, 2);
                        g.ReleaseHdc(hdc);
                        if (!ok)
                        {
                            g.CopyFromScreen(f.Left, f.Top, 0, 0, new Size(f.Width, f.Height));
                        }
                    }
                    bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                    f.Close();
                }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1] + ".err.txt", ex.ToString());
                }
                return;
            }
            if (args.Length > 0 && args[0].StartsWith("--page=")) MainForm.StartPage = args[0].Substring(7);
            if (args.Length > 0 && args[0] == "--tray") MainForm.StartHidden = true;
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    class DBPanel : Panel
    {
        public DBPanel()
        {
            DoubleBuffered = true; ResizeRedraw = true;
            SetStyle(ControlStyles.SupportsTransparentBackColor, true);
        }
    }

    class GuardDlg : Form
    {
        public string Result = "deny";
        public GuardDlg(string key, string raw, string target)
        {
            Pal p = Theme.P;
            Text = "Quiddre Shield - 自启拦截";
            BackColor = p.Card;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false; MinimizeBox = false;
            TopMost = true;
            ClientSize = new Size(660, 340);

            Panel top = new Panel();
            top.BackColor = p.Warn;
            top.Dock = DockStyle.Top; top.Height = 3;
            Controls.Add(top);

            Label h = new Label();
            h.Text = "拦截到开机自启写入";
            h.ForeColor = p.Text;
            h.Font = new Font("Microsoft YaHei UI", 14, FontStyle.Bold);
            h.SetBounds(20, 18, 380, 30);
            Controls.Add(h);

            Label k = new Label();
            k.Text = key;
            k.ForeColor = p.Warn;
            k.BackColor = p.Card2;
            k.TextAlign = ContentAlignment.MiddleCenter;
            k.SetBounds(460, 20, 180, 24);
            Controls.Add(k);

            Label cmd = new Label();
            cmd.Text = "命令";
            cmd.ForeColor = p.Dim;
            cmd.SetBounds(20, 58, 200, 18);
            Controls.Add(cmd);

            TextBox box = new TextBox();
            box.Multiline = true; box.ReadOnly = true;
            box.BackColor = p.Card2;
            box.ForeColor = p.Text;
            box.BorderStyle = BorderStyle.None;
            box.Font = new Font("Consolas", 9);
            box.SetBounds(20, 78, 620, 56);
            box.Text = raw;
            Controls.Add(box);

            Label tg = new Label();
            tg.Text = "落地目标";
            tg.ForeColor = p.Dim;
            tg.SetBounds(20, 142, 200, 18);
            Controls.Add(tg);

            Label tv = new Label();
            tv.Text = target.Length == 0 ? "未解析" : target;
            tv.ForeColor = p.Acc;
            tv.BackColor = p.Card2;
            tv.Font = new Font("Consolas", 9);
            tv.Padding = new Padding(6, 6, 6, 6);
            tv.SetBounds(20, 162, 620, 30);
            Controls.Add(tv);

            Pill once = Mk("允许一次", 20, 260, 96);
            Pill always = Mk("永久允许", 124, 260, 96);
            Pill deny = Mk("拒绝并清除", 228, 260, 118);
            deny.Kind = 2;
            Controls.Add(once); Controls.Add(always); Controls.Add(deny);

            Label note = new Label();
            note.Text = "拒绝会立刻删除这条自启";
            note.ForeColor = p.Dim;
            note.SetBounds(366, 268, 280, 22);
            Controls.Add(note);

            once.Click += delegate { Result = "once"; Close(); };
            always.Click += delegate { Result = "always"; Close(); };
            deny.Click += delegate { Result = "deny"; Close(); };
        }

        Pill Mk(string t, int x, int y, int w)
        {
            Pill b = new Pill();
            b.Text = t; b.SetBounds(x, y, w, 34);
            return b;
        }
    }

    // 底部状态栏（自绘）
    class StatusBar : Control
    {
        public string Msg = "就绪";
        public StatusBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = new Font("Microsoft YaHei UI", 8.5f);
            Height = 30;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Theme.P;
            using (SolidBrush b = new SolidBrush(p.Card)) g.FillRectangle(b, ClientRectangle);
            using (Pen pen = new Pen(p.Line)) g.DrawLine(pen, 0, 0, Width, 0);
            TextRenderer.DrawText(g, Msg, Font, new Rectangle(16, 0, Width - 200, Height), p.Weak,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            Font fb = new Font("Microsoft YaHei UI", 8.5f, FontStyle.Bold);
            TextRenderer.DrawText(g, "v" + Core.VER, Font, new Rectangle(Width - 92, 0, 76, Height), p.Weak,
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            fb.Dispose();
        }
    }

    partial class MainForm : Form
    {
        public static string StartPage = "";

        // 主题色（每套配色重建时刷新，名字保持旧代码不变）
        Color BG, SIDE, CARD, LINE, TXT, DIM, ACC, WARN, RED, BLUE, GRID, DANGERBG, SELROW;
        Bitmap IC_CORE, IC_APP, IC_BAD;

        static readonly Font FN = new Font("Microsoft YaHei UI", 9);
        static readonly Font FNB = new Font("Microsoft YaHei UI", 9, FontStyle.Bold);
        static readonly Font FH = new Font("Microsoft YaHei UI", 12, FontStyle.Bold);

        DBPanel root;
        Panel host;
        StatusBar status;
        GlassCard sideCard, contentCard;
        TitleBar titleBar;
        Bitmap glow;
        Dictionary<string, Panel> pages = new Dictionary<string, Panel>();
        Dictionary<string, NavItem> navs = new Dictionary<string, NavItem>();
        List<NavItem> navList = new List<NavItem>();
        Panel navPanel;
        string cur = "";
        volatile bool stopFlag;

        // 控制器
        List<Core.Proc> memProcs = new List<Core.Proc>();
        List<DeepItem> deepItems = new List<DeepItem>();
        List<Tools.Big> bigList = new List<Tools.Big>();
        List<Tools.DupGroup> dupList = new List<Tools.DupGroup>();
        List<Tools.MoveTarget> mvList = new List<Tools.MoveTarget>();

        // 地图
        DBPanel cvs;
        Node mapRoot, mapCur;
        List<Block> mapBlocks = new List<Block>();
        Label mapInfo;
        Stack<Node> mapStack = new Stack<Node>();

        // 日志/表格页
        RichTextBox rtbEnv, rtbLog;
        long guardCount = 0;

        public MainForm()
        {
            Core.LoadCfg();
            Text = Core.APP + "  " + Core.VER;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = new Size(1200, 720);
            MinimumSize = new Size(1000, 660);
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw, true);

            ApplyPalette();
            BuildShell();
            BuildPages();
            Go(StartPage.Length > 0 && pages.ContainsKey(StartPage) ? StartPage : "guard");
            StartGuard();
        }

        void ApplyPalette()
        {
            Pal p = Theme.P;
            BG = p.Bg; SIDE = p.Card; CARD = p.Card; LINE = p.Line; TXT = p.Text; DIM = p.Dim;
            ACC = p.Acc; WARN = p.Warn; RED = p.Danger; BLUE = p.Acc;
            GRID = p.Card2; DANGERBG = p.DangerBg; SELROW = p.Sel;
            BackColor = p.Bg;
            if (IC_CORE != null) { IC_CORE.Dispose(); IC_APP.Dispose(); IC_BAD.Dispose(); }
            IC_CORE = MkDot(p.Weak);
            IC_APP = MkDot(p.Text);
            IC_BAD = MkTri(p.Danger);
        }

        // ---------- 外壳 ----------
        void BuildShell()
        {
            SuspendLayout();
            if (glow != null) { glow.Dispose(); glow = null; }
            Controls.Clear();

            root = new DBPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = Theme.P.Bg;
            root.Paint += RootPaint;
            root.Resize += delegate { LayoutShell(); };
            Controls.Add(root);

            titleBar = new TitleBar();
            titleBar.Host = this;
            titleBar.Dock = DockStyle.Top;
            titleBar.OnToggle = ToggleTheme;
            Controls.Add(titleBar);

            sideCard = new GlassCard();
            sideCard.Radius = 16;
            root.Controls.Add(sideCard);

            contentCard = new GlassCard();
            contentCard.Radius = 16;
            root.Controls.Add(contentCard);

            status = new StatusBar();
            status.Dock = DockStyle.Bottom;
            contentCard.Controls.Add(status);

            host = new DBPanel();
            host.Dock = DockStyle.Fill;
            host.BackColor = Color.Transparent;
            contentCard.Controls.Add(host);

            BuildSide();
            LayoutShell();
            ResumeLayout();
        }

        void LayoutShell()
        {
            if (root == null || sideCard == null) return;
            int pad = 16, gap = 14, sideW = 212;
            sideCard.SetBounds(pad, 0, sideW, Math.Max(60, root.Height - pad));
            contentCard.SetBounds(pad + sideW + gap, 0,
                Math.Max(200, root.Width - (pad + sideW + gap) - pad), Math.Max(60, root.Height - pad));
        }

        void RootPaint(object s, PaintEventArgs e)
        {
            if (root.Width <= 0 || root.Height <= 0) return;
            if (glow == null || glow.Width != root.Width || glow.Height != root.Height)
            {
                if (glow != null) glow.Dispose();
                glow = Draw.Glow(root.Width, root.Height, Theme.P);
            }
            e.Graphics.DrawImageUnscaled(glow, 0, 0);
            if (sideCard != null && sideCard.Width > 0)
            {
                Color sh = Theme.P.Dark ? Color.FromArgb(190, 0, 0, 0) : Color.FromArgb(100, 30, 58, 138);
                Draw.Shadow(e.Graphics, sideCard.Bounds, 16, sh, 12);
                Draw.Shadow(e.Graphics, contentCard.Bounds, 16, sh, 12);
            }
        }

        void ToggleTheme()
        {
            Theme.IsDark = !Theme.IsDark;
            Theme.P = Theme.IsDark ? Theme.D : Theme.L;
            Rebuild();
        }

        void Rebuild()
        {
            string keep = cur;
            stopFlag = true;
            foreach (Control c in Controls) c.Dispose();
            ApplyPalette();
            BuildShell();
            BuildPages();
            Go(keep.Length == 0 ? "guard" : keep);
        }

        // ---------- 侧栏 ----------
        void BuildSide()
        {
            DBPanel brand = new DBPanel();
            brand.Dock = DockStyle.Top;
            brand.Height = 78;
            brand.BackColor = Color.Transparent;
            brand.Paint += LogoPaint;
            sideCard.Controls.Add(brand);

            Label t1 = new Label();
            t1.Text = "Quiddre Shield";
            t1.ForeColor = TXT; t1.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            t1.BackColor = Color.Transparent;
            t1.SetBounds(64, 24, 140, 22);
            brand.Controls.Add(t1);
            Label t2 = new Label();
            t2.Text = "只观察 · 只弹窗";
            t2.ForeColor = DIM; t2.Font = new Font("Microsoft YaHei UI", 8f);
            t2.BackColor = Color.Transparent;
            t2.SetBounds(66, 46, 140, 16);
            brand.Controls.Add(t2);

            Label foot = new Label();
            foot.Text = "本机离线 · 无云端回传";
            foot.Dock = DockStyle.Bottom;
            foot.Height = 28;
            foot.ForeColor = Theme.P.Weak;
            foot.Font = new Font("Microsoft YaHei UI", 8f);
            foot.TextAlign = ContentAlignment.MiddleLeft;
            foot.Padding = new Padding(18, 0, 0, 0);
            foot.BackColor = Color.Transparent;
            sideCard.Controls.Add(foot);

            navPanel = new Panel();
            navPanel.Dock = DockStyle.Fill;
            navPanel.BackColor = Color.Transparent;
            sideCard.Controls.Add(navPanel);

            string[] items = { "一键体检|check", "自启守卫|guard", "内存|mem", "未响应|hang", "空间地图|map", "垃圾清理|junk",
                "深度清理|deep", "大文件|big", "查重|dup", "搬家|move", "文件扫描|scan",
                "占用排查|occ", "服务驱动|svc", "极客环境|env", "日志|log" };
            navList.Clear(); navs.Clear();
            foreach (string it in items)
            {
                string[] sp = it.Split('|');
                NavItem b = new NavItem();
                b.Text = sp[0];
                b.Key = sp[1];
                string key = sp[1];
                b.Click += delegate { Go(key); };
                navPanel.Controls.Add(b);
                navs[key] = b;
                navList.Add(b);
            }
            navPanel.Resize += delegate { LayoutNav(); };

            sideCard.Controls.SetChildIndex(navPanel, 0);
            sideCard.Controls.SetChildIndex(foot, 1);
            sideCard.Controls.SetChildIndex(brand, 2);
        }

        void LayoutNav()
        {
            if (navPanel == null) return;
            int y = 6;
            foreach (NavItem b in navList)
            {
                b.SetBounds(10, y, Math.Max(60, navPanel.Width - 20), 32);
                y += 34;
            }
        }

        void LogoPaint(object s, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(18, 21, 38, 38);
            using (Pen pen = new Pen(p.Acc, 2.4f)) g.DrawEllipse(pen, r);
            using (Pen pen = new Pen(p.Acc, 2.4f)) g.DrawLine(pen, r.X + 28, r.Y + 28, r.X + 37, r.Y + 38);
            PointF[] pts = new PointF[] {
                new PointF(37, 29), new PointF(46, 33), new PointF(46, 40),
                new PointF(37, 49), new PointF(28, 40), new PointF(28, 33)
            };
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddPolygon(pts);
                RectangleF bb = path.GetBounds();
                using (LinearGradientBrush lb = new LinearGradientBrush(bb, p.Acc, p.Acc2, 45f))
                    g.FillPath(lb, path);
            }
        }

        // ---------- 页 ----------
        Panel NewPage(string key)
        {
            DBPanel pg = new DBPanel();
            pg.Dock = DockStyle.Fill;
            pg.BackColor = Color.Transparent;
            pg.Visible = false;
            pages[key] = pg;
            host.Controls.Add(pg);
            return pg;
        }

        Panel Header(Panel pg, string title, string desc)
        {
            DBPanel h = new DBPanel();
            h.Dock = DockStyle.Top;
            h.Height = 74;
            h.BackColor = Color.Transparent;
            h.Paint += HeadPaint;
            pg.Controls.Add(h);
            _hdr = h;
            Label a = new Label();
            a.Text = title; a.ForeColor = TXT; a.Font = FH;
            a.SetBounds(18, 16, 400, 26);
            a.BackColor = Color.Transparent;
            h.Controls.Add(a);
            Label b = new Label();
            b.Text = desc; b.ForeColor = DIM; b.Font = new Font("Microsoft YaHei UI", 8.5f);
            b.SetBounds(20, 44, 860, 20);
            b.BackColor = Color.Transparent;
            h.Controls.Add(b);
            return h;
        }

        void HeadPaint(object s, PaintEventArgs e)
        {
            Panel h = s as Panel;
            if (h == null) return;
            Pal p = Theme.P;
            using (Pen pen = new Pen(Color.FromArgb(46, p.Acc)))
                e.Graphics.DrawLine(pen, 22, h.Height - 1, h.Width - 22, h.Height - 1);
        }

        Panel Body(Panel pg, out Panel bar)
        {
            DBPanel bp = new DBPanel();
            bp.Dock = DockStyle.Top;
            bp.Height = 48;
            bp.BackColor = Color.Transparent;
            bar = bp;
            pg.Controls.Add(bp);

            DBPanel body = new DBPanel();
            body.Dock = DockStyle.Fill;
            body.BackColor = Color.Transparent;
            body.Padding = new Padding(16, 0, 16, 14);
            body.Paint += delegate(object s, PaintEventArgs e)
            {
                Panel bd = s as Panel;
                if (bd == null || bd.Width < 30) return;
                Rectangle rr = new Rectangle(bd.Padding.Left, bd.Padding.Top,
                    bd.Width - bd.Padding.Horizontal - 1, bd.Height - bd.Padding.Vertical - 1);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath gp = Draw.Round(rr, 12))
                using (Pen pen = new Pen(Color.FromArgb(70, Theme.P.Stroke2)))
                    e.Graphics.DrawPath(pen, gp);
            };
            pg.Controls.Add(body);
            pg.Controls.SetChildIndex(body, 0); pg.Controls.SetChildIndex(bp, 1); pg.Controls.SetChildIndex(_hdr, 2);
            return body;
        }

        Panel _hdr;

        Pill Btn(Panel bar, string text, EventHandler h, bool green)
        {
            Pill b = new Pill();
            b.Text = text;
            b.Kind = green ? 1 : 0;
            b.Font = FN;
            int w = TextRenderer.MeasureText(text, FN).Width + 30;
            if (w < 76) w = 76;
            int x = 16;
            foreach (Control c in bar.Controls) if (c.Right + 8 > x) x = c.Right + 8;
            b.SetBounds(x, (bar.Height - 30) / 2, w, 30);
            b.Click += h;
            bar.Controls.Add(b);
            return b;
        }

        DataGridView Grid(Panel body)
        {
            DataGridView g = new DataGridView();
            g.Dock = DockStyle.Fill;
            g.BackgroundColor = GRID;
            g.BorderStyle = BorderStyle.None;
            g.GridColor = LINE;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.MultiSelect = false;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeight = 34;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowTemplate.Height = 30;
            g.Font = FN;
            g.ShowCellToolTips = true;
            g.AllowUserToResizeColumns = true;
            try
            {
                typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(g, true, null);
            }
            catch { }

            DataGridViewCellStyle hs = new DataGridViewCellStyle();
            hs.BackColor = GRID; hs.ForeColor = Theme.P.Weak;
            hs.SelectionBackColor = GRID; hs.SelectionForeColor = Theme.P.Weak;
            hs.Font = new Font("Microsoft YaHei UI", 8.5f);
            hs.Padding = new Padding(8, 0, 8, 0); hs.Alignment = DataGridViewContentAlignment.MiddleLeft;
            g.ColumnHeadersDefaultCellStyle = hs;

            DataGridViewCellStyle cs = new DataGridViewCellStyle();
            cs.BackColor = GRID; cs.ForeColor = TXT;
            cs.SelectionBackColor = SELROW; cs.SelectionForeColor = TXT;
            cs.Font = FN;
            cs.Padding = new Padding(8, 0, 8, 0); cs.Alignment = DataGridViewContentAlignment.MiddleLeft;
            g.DefaultCellStyle = cs;

            g.SizeChanged += delegate { RoundGrid(g, 12); };
            RoundGrid(g, 12);

            ScrollLite sbl = new ScrollLite();
            sbl.G = g;
            sbl.Dock = DockStyle.Right;
            sbl.Width = 10;
            body.Controls.Add(g);
            body.Controls.Add(sbl);
            sbl.BringToFront();

            g.ScrollBars = ScrollBars.None;
            g.RowsAdded += delegate(object s, DataGridViewRowsAddedEventArgs e)
            {
                for (int r = e.RowIndex; r < e.RowIndex + e.RowCount && r < g.Rows.Count; r++)
                    foreach (DataGridViewColumn col in g.Columns)
                        if (col.Tag is bool && (bool)col.Tag)
                            g.Rows[r].Cells[col.Index].Style.Alignment = DataGridViewContentAlignment.MiddleRight;
                sbl.Sync();
            };
            g.Scroll += delegate { sbl.Sync(); };
            g.MouseWheel += delegate(object s, MouseEventArgs e)
            {
                try
                {
                    int t = g.FirstDisplayedScrollingRowIndex - (e.Delta > 0 ? 3 : -3);
                    if (t < 0) t = 0;
                    if (t > g.Rows.Count - 1) t = Math.Max(0, g.Rows.Count - 1);
                    g.FirstDisplayedScrollingRowIndex = t;
                }
                catch { }
                sbl.Sync();
            };
            return g;

        }

        void RoundGrid(Control g, int rad)
        {
            try
            {
                using (GraphicsPath p = Draw.Round(new Rectangle(0, 0, g.Width, g.Height), rad))
                    g.Region = new Region(p);
            }
            catch { }
        }

        void Col(DataGridView g, string name, string head, int w, bool fill)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.Name = name; c.HeaderText = head;
            c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            c.FillWeight = Math.Max(10, w);
            c.MinimumWidth = Math.Min(w, 44);
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            bool num = head == "PID" || head.IndexOf("MB") >= 0 || head.IndexOf("/s") >= 0
                || head.IndexOf("大小") >= 0 || head.IndexOf("数量") >= 0 || head.IndexOf("个") >= 0
                || head.IndexOf("数") >= 0 || head.IndexOf("尺寸") >= 0;
            c.Tag = num;
            g.Columns.Add(c);
            if (num) { g.Columns[c.Index].CellTemplate.Style.Alignment = DataGridViewContentAlignment.MiddleRight; g.Columns[c.Index].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight; }
        }

        void Row(DataGridView g, params string[] cells)
        {
            g.Rows.Add(cells);
        }

        void Go(string key)
        {
            GoPage(key);
        }

        public void GoPage(string key)
        {
            foreach (KeyValuePair<string, Panel> kv in pages) kv.Value.Visible = false;
            if (!pages.ContainsKey(key)) return;
            pages[key].Visible = true;
            pages[key].BringToFront();
            cur = key;
            foreach (NavItem b in navList) { b.On = false; b.Invalidate(); }
            NavItem me;
            if (navs.TryGetValue(key, out me)) { me.On = true; me.Invalidate(); }
            if (key == "env" && rtbEnv != null && rtbEnv.Text.Length == 0)
                Bg(delegate { string t = Env.Report(); UI(delegate { rtbEnv.Text = t; }); });
            if (key == "check" && gCheck != null && gCheck.Rows.Count == 0 && !chkBusy) RunCheck();
        }

        public void SetStatus(string s) { try { if (status != null) { status.Msg = s; status.Invalidate(); } } catch { } }

        // 截图辅助：同步扫一个根并铺块，只给 --shot 用
        public bool ScanRootForShot(string root)
        {
            long files;
            Node r = Map.ScanRoots(new List<string> { root }, null, delegate { return false; }, out files);
            mapRoot = r;
            List<Node> sk = new List<Node>();
            mapCur = AutoIn(r, sk);
            mapStack.Clear();
            foreach (Node q in sk) mapStack.Push(q);
            Redraw();
            Application.DoEvents();
            return mapBlocks.Count > 0;
        }

        void UI(Action a)
        {
            if (IsDisposed) return;
            if (InvokeRequired) BeginInvoke(a);
            else a();
        }

        void Bg(Action work)
        {
            stopFlag = false;
            Thread t = new Thread(delegate ()
            {
                try { work(); }
                catch (Exception e) { UI(delegate { SetStatus("出错：" + e.Message); }); }
            });
            t.IsBackground = true;
            t.Start();
        }

        bool Stopped() { return stopFlag; }

        Panel TextPage(Panel body, out RichTextBox rtb)
        {
            rtb = new RichTextBox();
            RichTextBox t = rtb;
            t.Dock = DockStyle.Fill;
            t.BackColor = GRID;
            t.ForeColor = TXT;
            t.BorderStyle = BorderStyle.None;
            t.Font = new Font("Consolas", 9);
            t.ReadOnly = true;
            t.WordWrap = false;
            t.Resize += delegate { RoundGrid(t, 12); };
            body.Controls.Add(t);
            RoundGrid(t, 12);
            return body;
        }

        // 无边框窗体的拖拽缩放
        const int WM_NCHITTEST = 0x84;
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && WindowState == FormWindowState.Normal)
            {
                base.WndProc(ref m);
                if ((int)m.Result == 1)
                {
                    Point p = PointToClient(Cursor.Position);
                    int b = 7;
                    bool l = p.X <= b, r = p.X >= ClientSize.Width - b;
                    bool t = p.Y <= b, bo = p.Y >= ClientSize.Height - b;
                    if (t && l) m.Result = (IntPtr)13;
                    else if (t && r) m.Result = (IntPtr)14;
                    else if (bo && l) m.Result = (IntPtr)16;
                    else if (bo && r) m.Result = (IntPtr)17;
                    else if (l) m.Result = (IntPtr)10;
                    else if (r) m.Result = (IntPtr)11;
                    else if (t) m.Result = (IntPtr)12;
                    else if (bo) m.Result = (IntPtr)15;
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            try { MaximizedBounds = Screen.FromControl(this).WorkingArea; } catch { }
        }
    }
}

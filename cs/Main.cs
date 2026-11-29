using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace QS
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Core.LoadCfg();
            if (args.Length > 0 && args[0] == "--selftest") { SelfTest.Run(); return; }
            if (args.Length > 1 && args[0] == "--shot")
            {
                MainForm f = new MainForm();
                f.Show();
                if (args.Length > 2) { f.GoPage(args[2]); }
                for (int i = 0; i < 60; i++) { Application.DoEvents(); Thread.Sleep(50); }
                Bitmap bmp = new Bitmap(f.Width, f.Height);
                f.DrawToBitmap(bmp, new Rectangle(0, 0, f.Width, f.Height));
                bmp.Save(args[1], System.Drawing.Imaging.ImageFormat.Png);
                f.Close();
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    class DBPanel : Panel
    {
        public DBPanel() { DoubleBuffered = true; ResizeRedraw = true; }
    }

    class GuardDlg : Form
    {
        public string Result = "deny";
        public GuardDlg(string key, string raw, string target)
        {
            Text = "Quiddre Shield - 自启拦截";
            BackColor = Color.FromArgb(0x16, 0x1b, 0x22);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false; MinimizeBox = false;
            TopMost = true;
            ClientSize = new Size(660, 340);

            Panel top = new Panel();
            top.BackColor = Color.FromArgb(0xd2, 0x99, 0x22);
            top.Dock = DockStyle.Top; top.Height = 3;
            Controls.Add(top);

            Label h = new Label();
            h.Text = "拦截到开机自启写入";
            h.ForeColor = Color.FromArgb(0xe6, 0xed, 0xf3);
            h.Font = new Font("Microsoft YaHei UI", 14, FontStyle.Bold);
            h.SetBounds(20, 18, 380, 30);
            Controls.Add(h);

            Label k = new Label();
            k.Text = key;
            k.ForeColor = Color.FromArgb(0xd2, 0x99, 0x22);
            k.BackColor = Color.FromArgb(0x2d, 0x24, 0x16);
            k.TextAlign = ContentAlignment.MiddleCenter;
            k.SetBounds(470, 20, 170, 24);
            Controls.Add(k);

            Label cmd = new Label();
            cmd.Text = "命令";
            cmd.ForeColor = Color.FromArgb(0x8b, 0x94, 0x9e);
            cmd.SetBounds(20, 58, 200, 18);
            Controls.Add(cmd);

            TextBox box = new TextBox();
            box.Multiline = true; box.ReadOnly = true;
            box.BackColor = Color.FromArgb(0x0d, 0x11, 0x17);
            box.ForeColor = Color.FromArgb(0xe6, 0xed, 0xf3);
            box.BorderStyle = BorderStyle.None;
            box.Font = new Font("Consolas", 9);
            box.SetBounds(20, 78, 620, 56);
            box.Text = raw;
            Controls.Add(box);

            Label tg = new Label();
            tg.Text = "落地目标";
            tg.ForeColor = Color.FromArgb(0x8b, 0x94, 0x9e);
            tg.SetBounds(20, 142, 200, 18);
            Controls.Add(tg);

            Label tv = new Label();
            tv.Text = target.Length == 0 ? "未解析" : target;
            tv.ForeColor = Color.FromArgb(0x58, 0xa6, 0xff);
            tv.BackColor = Color.FromArgb(0x0d, 0x11, 0x17);
            tv.Font = new Font("Consolas", 9);
            tv.Padding = new Padding(6, 6, 6, 6);
            tv.SetBounds(20, 162, 620, 30);
            Controls.Add(tv);

            Button once = Mk("允许一次", 20, 260, 96);
            Button always = Mk("永久允许", 124, 260, 96);
            Button deny = Mk("拒绝并清除", 228, 260, 110);
            Controls.Add(once); Controls.Add(always); Controls.Add(deny);

            Label note = new Label();
            note.Text = "拒绝会立刻删除这条自启";
            note.ForeColor = Color.FromArgb(0x8b, 0x94, 0x9e);
            note.SetBounds(360, 264, 280, 22);
            Controls.Add(note);

            once.Click += delegate { Result = "once"; Close(); };
            always.Click += delegate { Result = "always"; Close(); };
            deny.Click += delegate { Result = "deny"; Close(); };
        }

        Button Mk(string t, int x, int y, int w)
        {
            Button b = new Button();
            b.Text = t; b.SetBounds(x, y, w, 34);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.ForeColor = Color.White;
            b.BackColor = t.StartsWith("拒绝") ? Color.FromArgb(0xb6, 0x23, 0x24) : Color.FromArgb(0x21, 0x26, 0x2d);
            return b;
        }
    }

    partial class MainForm : Form
    {
        static readonly Color BG = Color.FromArgb(0x0d, 0x11, 0x17);
        static readonly Color SIDE = Color.FromArgb(0x08, 0x0b, 0x10);
        static readonly Color CARD = Color.FromArgb(0x16, 0x1b, 0x22);
        static readonly Color LINE = Color.FromArgb(0x24, 0x2c, 0x37);
        static readonly Color TXT = Color.FromArgb(0xe6, 0xed, 0xf3);
        static readonly Color DIM = Color.FromArgb(0x8b, 0x94, 0x9e);
        static readonly Color ACC = Color.FromArgb(0x3f, 0xb9, 0x50);
        static readonly Color WARN = Color.FromArgb(0xd2, 0x99, 0x22);
        static readonly Color RED = Color.FromArgb(0xf8, 0x51, 0x49);
        static readonly Color BLUE = Color.FromArgb(0x58, 0xa6, 0xff);

        static readonly Font FN = new Font("Microsoft YaHei UI", 9);
        static readonly Font FNB = new Font("Microsoft YaHei UI", 9, FontStyle.Bold);
        static readonly Font FH = new Font("Microsoft YaHei UI", 11, FontStyle.Bold);

        Panel host;
        Label status;
        Dictionary<string, Panel> pages = new Dictionary<string, Panel>();
        Dictionary<string, Label> navs = new Dictionary<string, Label>();
        List<Label> navList = new List<Label>();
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
            ClientSize = new Size(1040, 700);
            MinimumSize = new Size(940, 620);
            BackColor = BG;
            StartPosition = FormStartPosition.CenterScreen;

            host = new Panel();
            host.Dock = DockStyle.Fill;
            host.BackColor = BG;
            Controls.Add(host);

            BuildSide();

            status = new Label();
            status.Dock = DockStyle.Bottom;
            status.Height = 26;
            status.BackColor = CARD;
            status.ForeColor = DIM;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Padding = new Padding(14, 0, 0, 0);
            status.Text = "就绪";
            Controls.Add(status);

            BuildPages();
            Controls.SetChildIndex(host, 0); Controls.SetChildIndex(status, 1); Controls.SetChildIndex(sbBar, 2);

            Go("guard");
            StartGuard();
        }

        Panel sbBar;

        // ---------- 侧栏 ----------
        void BuildSide()
        {
            Panel sb = new Panel();
            sbBar = sb;
            sb.Dock = DockStyle.Left;
            sb.Width = 214;
            sb.BackColor = SIDE;
            Controls.Add(sb);

            DBPanel logo = new DBPanel();
            logo.Dock = DockStyle.Top;
            logo.Height = 92;
            logo.BackColor = SIDE;
            logo.Paint += LogoPaint;
            sb.Controls.Add(logo);

            Label t1 = new Label();
            t1.Text = "Quiddre Shield";
            t1.ForeColor = TXT; t1.Font = new Font("Microsoft YaHei UI", 11, FontStyle.Bold);
            t1.BackColor = Color.Transparent;
            t1.SetBounds(66, 26, 140, 22);
            logo.Controls.Add(t1);
            Label t2 = new Label();
            t2.Text = "只观察 · 只弹窗";
            t2.ForeColor = DIM; t2.Font = new Font("Microsoft YaHei UI", 8);
            t2.BackColor = Color.Transparent;
            t2.SetBounds(68, 48, 140, 18);
            logo.Controls.Add(t2);

            string[] items = { "自启守卫|guard", "内存|mem", "未响应|hang", "空间地图|map", "垃圾清理|junk",
                "深度清理|deep", "大文件|big", "查重|dup", "搬家|move", "文件扫描|scan", "极客环境|env", "日志|log" };
            Panel nav = new Panel();
            nav.Dock = DockStyle.Fill;
            nav.BackColor = SIDE;
            sb.Controls.Add(nav);

            List<Label> made = new List<Label>();
            foreach (string it in items)
            {
                string[] sp = it.Split('|');
                Label b = new Label();
                b.Text = "    " + sp[0];
                b.TextAlign = ContentAlignment.MiddleLeft;
                b.Dock = DockStyle.Top;
                b.Height = 38;
                b.BackColor = SIDE;
                b.ForeColor = DIM;
                b.Font = FN;
                b.Cursor = Cursors.Hand;
                string key = sp[1];
                b.Click += delegate { Go(key); };
                made.Add(b);
                navs[key] = b;
                navList.Add(b);
            }
            for (int i2 = made.Count - 1; i2 >= 0; i2--) nav.Controls.Add(made[i2]);

            Label foot = new Label();
            foot.Text = Core.VER + "  ·  只在本机运行";
            foot.Dock = DockStyle.Bottom;
            foot.Height = 26;
            foot.ForeColor = Color.FromArgb(0x4d, 0x58, 0x66);
            foot.Font = new Font("Microsoft YaHei UI", 8);
            foot.TextAlign = ContentAlignment.MiddleLeft;
            foot.Padding = new Padding(16, 0, 0, 0);
            sb.Controls.Add(foot);

            sb.Controls.SetChildIndex(nav, 0); sb.Controls.SetChildIndex(foot, 1); sb.Controls.SetChildIndex(logo, 2);
        }

        void LogoPaint(object s, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(18, 24, 40, 40);
            using (Pen p = new Pen(ACC, 2)) g.DrawEllipse(p, r);
            // Q 尾巴
            using (Pen p = new Pen(ACC, 2)) g.DrawLine(p, r.X + 30, r.Y + 32, r.X + 40, r.Y + 42);
            // 盾
            PointF[] pts = new PointF[] {
                new PointF(38, 32), new PointF(48, 36), new PointF(48, 44),
                new PointF(38, 54), new PointF(28, 44), new PointF(28, 36)
            };
            using (SolidBrush b = new SolidBrush(Color.FromArgb(0x5f, 0xd8, 0x9a))) g.FillPolygon(b, pts);
            using (Pen p = new Pen(Color.FromArgb(0x0d, 0x11, 0x17), 1)) g.DrawPolygon(p, pts);
        }

        // ---------- 页 ----------
        Panel NewPage(string key)
        {
            Panel pg = new Panel();
            pg.Dock = DockStyle.Fill;
            pg.BackColor = BG;
            pg.Visible = false;
            pages[key] = pg;
            host.Controls.Add(pg);
            return pg;
        }

        Panel Header(Panel pg, string title, string desc)
        {
            Panel h = new Panel();
            h.Dock = DockStyle.Top;
            h.Height = 64;
            h.BackColor = BG;
            pg.Controls.Add(h);
            _hdr = h;
            Label a = new Label();
            a.Text = title; a.ForeColor = TXT; a.Font = FH;
            a.SetBounds(16, 12, 400, 24);
            a.BackColor = Color.Transparent;
            h.Controls.Add(a);
            Label b = new Label();
            b.Text = desc; b.ForeColor = DIM; b.Font = new Font("Microsoft YaHei UI", 8);
            b.SetBounds(18, 38, 820, 20);
            b.BackColor = Color.Transparent;
            h.Controls.Add(b);
            return h;
        }

        Panel Body(Panel pg, out Panel bar)
        {
            bar = new Panel();
            bar.Dock = DockStyle.Top;
            bar.Height = 44;
            bar.BackColor = BG;
            pg.Controls.Add(bar);
            Panel body = new Panel();
            body.Dock = DockStyle.Fill;
            body.BackColor = BG;
            body.Padding = new Padding(14, 0, 14, 12);
            pg.Controls.Add(body);
            pg.Controls.SetChildIndex(body, 0); pg.Controls.SetChildIndex(bar, 1); pg.Controls.SetChildIndex(_hdr, 2);
            return body;
        }

        Panel _hdr;

        Label Btn(Panel bar, string text, EventHandler h, bool green)
        {
            Label b = new Label();
            b.Text = text;
            b.TextAlign = ContentAlignment.MiddleCenter;
            b.SetBounds(0, 4, 96, 32);
            b.BackColor = green ? ACC : Color.FromArgb(0x21, 0x26, 0x2d);
            b.ForeColor = green ? Color.FromArgb(0x06, 0x11, 0x0a) : TXT;
            b.Font = FN;
            b.Cursor = Cursors.Hand;
            b.Click += h;
            int x = 4;
            foreach (Control c in bar.Controls) if (c.Right + 6 > x) x = c.Right + 6;
            b.Left = x;
            bar.Controls.Add(b);
            return b;
        }

        DataGridView Grid(Panel body)
        {
            DataGridView g = new DataGridView();
            g.Dock = DockStyle.Fill;
            g.BackgroundColor = BG;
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
            g.ColumnHeadersHeight = 28;
            g.RowTemplate.Height = 24;
            g.Font = FN;
            DataGridViewCellStyle hs = new DataGridViewCellStyle();
            hs.BackColor = CARD; hs.ForeColor = DIM; hs.SelectionBackColor = CARD; hs.SelectionForeColor = DIM;
            hs.Font = FN;
            g.ColumnHeadersDefaultCellStyle = hs;
            DataGridViewCellStyle cs = new DataGridViewCellStyle();
            cs.BackColor = BG; cs.ForeColor = TXT;
            cs.SelectionBackColor = Color.FromArgb(0x1f, 0x2a, 0x36); cs.SelectionForeColor = TXT;
            cs.Font = FN;
            g.DefaultCellStyle = cs;
            body.Controls.Add(g);
            return g;
        }

        void Col(DataGridView g, string name, string head, int w, bool fill)
        {
            DataGridViewTextBoxColumn c = new DataGridViewTextBoxColumn();
            c.Name = name; c.HeaderText = head; c.Width = w;
            if (fill) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            c.SortMode = DataGridViewColumnSortMode.NotSortable;
            g.Columns.Add(c);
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
            if (pages.ContainsKey(key)) pages[key].Visible = true;
            pages[key].BringToFront();
            cur = key;
            foreach (Label b in navList) { b.BackColor = SIDE; b.ForeColor = DIM; b.Font = FN; }
            Label me = navs[key];
            me.BackColor = Color.FromArgb(0x11, 0x18, 0x20);
            me.ForeColor = TXT;
            me.Font = FNB;
            if (key == "env" && rtbEnv != null && rtbEnv.Text.Length == 0)
                Bg(delegate { string t = Env.Report(); UI(delegate { rtbEnv.Text = t; }); });
        }

        void SetStatus(string s) { try { if (status != null) status.Text = s; } catch { } }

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
            rtb.Dock = DockStyle.Fill;
            rtb.BackColor = Color.FromArgb(0x0a, 0x0e, 0x13);
            rtb.ForeColor = TXT;
            rtb.BorderStyle = BorderStyle.None;
            rtb.Font = new Font("Consolas", 9);
            rtb.ReadOnly = true;
            rtb.WordWrap = false;
            body.Controls.Add(rtb);
            return body;
        }

    }
}

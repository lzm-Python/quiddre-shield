using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace QS
{
    // 一套配色（深/浅各一）
    class Pal
    {
        public bool Dark;
        public string Name;
        public Color Bg;        // 窗体底色
        public Color Card;      // 卡片底
        public Color Card2;     // 表格容器底
        public Color Stroke;    // 卡片描边
        public Color Stroke2;   // 强描边/表头下缘
        public Color Text;
        public Color Dim;
        public Color Weak;
        public Color Line;      // 行分隔
        public Color Acc;       // 青
        public Color Acc2;      // 紫
        public Color AccInk;    // 主按钮文字
        public Color Danger;
        public Color DangerBg;
        public Color Warn;
        public Color Sel;       // 选中行
        public Color BtnBg;
        public Color BtnHover;
        public Color BtnOff;
        public Color Hover;     // 导航悬停
        public Color SideSel;   // 侧栏选中底
    }

    static class Theme
    {
        public static readonly Pal D = new Pal();
        public static readonly Pal L = new Pal();
        public static Pal P = D;
        public static bool IsDark = true;

        static Theme()
        {
            D.Dark = true; D.Name = "暗";
            D.Bg = C(0x06, 0x0a, 0x13);
            D.Card = C(0x0c, 0x13, 0x22);
            D.Card2 = C(0x0a, 0x11, 0x1e);
            D.Stroke = C(0x1c, 0x2b, 0x42);
            D.Stroke2 = C(0x24, 0x37, 0x4f);
            D.Text = C(0xe8, 0xee, 0xfb);
            D.Dim = C(0x8f, 0xa0, 0xbd);
            D.Weak = C(0x5d, 0x6c, 0x87);
            D.Line = C(0x16, 0x23, 0x3a);
            D.Acc = C(0x22, 0xd3, 0xee);
            D.Acc2 = C(0xa7, 0x8b, 0xfa);
            D.AccInk = C(0x03, 0x10, 0x18);
            D.Danger = C(0xfb, 0x71, 0x85);
            D.DangerBg = C(0x24, 0x11, 0x1c);
            D.Warn = C(0xff, 0xc8, 0x57);
            D.Sel = C(0x12, 0x22, 0x2f);
            D.BtnBg = C(0x11, 0x1c, 0x2e);
            D.BtnHover = C(0x17, 0x28, 0x3f);
            D.BtnOff = C(0x0e, 0x17, 0x26);
            D.Hover = C(0x12, 0x1e, 0x31);
            D.SideSel = C(0x0f, 0x24, 0x33);

            L.Dark = false; L.Name = "晴";
            L.Bg = C(0xe6, 0xed, 0xf7);
            L.Card = C(0xfd, 0xfe, 0xff);
            L.Card2 = C(0xf5, 0xf9, 0xfd);
            L.Stroke = C(0xff, 0xff, 0xff);
            L.Stroke2 = C(0xc6, 0xd5, 0xe6);
            L.Text = C(0x0f, 0x17, 0x2a);
            L.Dim = C(0x5b, 0x6b, 0x83);
            L.Weak = C(0x93, 0xa1, 0xb5);
            L.Line = C(0xe4, 0xeb, 0xf3);
            L.Acc = C(0x06, 0xb6, 0xd4);
            L.Acc2 = C(0x7c, 0x5c, 0xf5);
            L.AccInk = C(0xff, 0xff, 0xff);
            L.Danger = C(0xdc, 0x26, 0x26);
            L.DangerBg = C(0xfd, 0xec, 0xec);
            L.Warn = C(0xb4, 0x53, 0x09);
            L.Sel = C(0xe6, 0xf7, 0xfb);
            L.BtnBg = C(0xff, 0xff, 0xff);
            L.BtnHover = C(0xf2, 0xf8, 0xfd);
            L.BtnOff = C(0xf4, 0xf7, 0xfb);
            L.Hover = C(0xf1, 0xf7, 0xfd);
            L.SideSel = C(0xe9, 0xf9, 0xfd);
        }

        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }
    }

    // 绘制工具：圆角、阴影、光晕底
    static class Draw
    {
        public static GraphicsPath Round(Rectangle r, int rad)
        {
            GraphicsPath p = new GraphicsPath();
            if (rad <= 0) { p.AddRectangle(r); return p; }
            int d = rad * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void Fill(Graphics g, Rectangle r, int rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad))
            using (SolidBrush b = new SolidBrush(c))
                g.FillPath(b, p);
        }

        public static void Stroke(Graphics g, Rectangle r, int rad, Color c)
        {
            using (GraphicsPath p = Round(r, rad))
            using (Pen pen = new Pen(c, 1f))
                g.DrawPath(pen, p);
        }

        // 柔和投影：向内收缩的多层描边叠加
        public static void Shadow(Graphics g, Rectangle r, int rad, Color c, int spread)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = spread; i >= 1; i--)
            {
                int a = (int)(c.A * (1.0 - (double)i / (spread + 1)) * 0.30);
                if (a <= 0) continue;
                Color cc = Color.FromArgb(a, c);
                Rectangle rr = new Rectangle(r.X - i, r.Y - i + 3, r.Width + i * 2, r.Height + i * 2);
                using (GraphicsPath p = Round(rr, rad + i))
                using (Pen pen = new Pen(cc, 1f))
                    g.DrawPath(pen, p);
            }
            g.SmoothingMode = old;
        }

        // 卡片：投影 + 填充 + 描边 + 顶部高光
        public static void Card(Graphics g, Rectangle r, int rad, Pal p)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color sh = p.Dark ? Color.FromArgb(170, 0, 0, 0) : Color.FromArgb(90, 30, 58, 138);
            Shadow(g, r, rad, sh, 14);
            Fill(g, r, rad, p.Card);
            Stroke(g, r, rad, p.Stroke);
            if (!p.Dark)
            {
                // 亮色卡面顶部一道白高光
                using (GraphicsPath path = Round(new Rectangle(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), rad - 1))
                using (LinearGradientBrush lb = new LinearGradientBrush(
                    new Rectangle(r.X, r.Y, r.Width, Math.Max(8, r.Height / 3)),
                    Color.FromArgb(200, 255, 255, 255), Color.FromArgb(0, 255, 255, 255),
                    LinearGradientMode.Vertical))
                {
                    g.FillPath(lb, path);
                }
            }
        }

        // 窗体底：深/浅两套径向光晕
        public static Bitmap Glow(int w, int h, Pal p)
        {
            Bitmap b = new Bitmap(Math.Max(1, w), Math.Max(1, h), PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush bg = new SolidBrush(p.Bg)) g.FillRectangle(bg, 0, 0, w, h);
                if (p.Dark)
                {
                    Radial(g, new PointF(w * 0.10f, -h * 0.12f), Math.Max(w, h) * 0.72f, Color.FromArgb(72, 0x22, 0xd3, 0xee));
                    Radial(g, new PointF(w * 1.02f, -h * 0.04f), Math.Max(w, h) * 0.66f, Color.FromArgb(70, 0xa7, 0x8b, 0xfa));
                    Radial(g, new PointF(w * 0.55f, h * 1.26f), Math.Max(w, h) * 0.62f, Color.FromArgb(38, 0x38, 0xbd, 0xf8));
                }
                else
                {
                    Radial(g, new PointF(w * 0.08f, -h * 0.14f), Math.Max(w, h) * 0.70f, Color.FromArgb(140, 0x22, 0xd3, 0xee));
                    Radial(g, new PointF(w * 1.04f, -h * 0.06f), Math.Max(w, h) * 0.64f, Color.FromArgb(140, 0x6d, 0x5c, 0xe7));
                    Radial(g, new PointF(w * 0.46f, h * 1.26f), Math.Max(w, h) * 0.58f, Color.FromArgb(96, 0x38, 0xbd, 0xf8));
                }
            }
            return b;
        }

        static void Radial(Graphics g, PointF c, float rad, Color col)
        {
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddEllipse(c.X - rad, c.Y - rad, rad * 2, rad * 2);
                using (PathGradientBrush br = new PathGradientBrush(path))
                {
                    br.CenterPoint = c;
                    br.CenterColor = col;
                    br.SurroundColors = new Color[] { Color.FromArgb(0, col) };
                    br.SetSigmaBellShape(0.55f);
                    g.FillPath(br, path);
                }
            }
        }

        // 文字带轻微阴影（深色下用，提升表格可读性）
        public static void Txt(Graphics g, string s, Font f, Color c, int x, int y)
        {
            using (SolidBrush b = new SolidBrush(c)) g.DrawString(s, f, b, x, y);
        }
    }

    // 圆角卡片面板
    class GlassCard : Panel
    {
        public int Radius = 16;
        public GlassCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.P.Card;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Theme.P;
            BackColor = p.Card;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Draw.Fill(g, r, Radius, p.Card);
            Draw.Stroke(g, r, Radius, p.Stroke);
        }
    }

    // 自绘主按钮（保留 Label 的 Text/Enabled/Click 语义）
    class Pill : Label
    {
        public int Kind = 0; // 0 普通 1 主色 2 危险描边
        public int Radius = 9;
        public Pill()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            TextAlign = ContentAlignment.MiddleCenter;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9);
        }
        bool hot;
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.P.Card)) e.Graphics.FillRectangle(b, ClientRectangle);
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { hot = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { hot = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
            bool on = Enabled;
            Color fill, fore;
            if (!on) { fill = p.BtnOff; fore = p.Weak; }
            else if (Kind == 1) { fill = p.Acc; fore = p.AccInk; }
            else if (Kind == 2) { fill = hot ? p.DangerBg : p.Card; fore = p.Danger; }
            else { fill = hot ? p.BtnHover : p.BtnBg; fore = p.Text; }
            Draw.Fill(g, r, Radius, fill);
            if (Kind != 1) Draw.Stroke(g, r, Radius, on ? p.Stroke2 : p.Line);
            if (Kind == 1 && on)
            {
                // 主按钮：青→紫渐变 + 微光
                using (GraphicsPath path = Draw.Round(r, Radius))
                using (LinearGradientBrush lb = new LinearGradientBrush(
                    new Rectangle(0, 0, Math.Max(4, Width), Math.Max(4, Height)),
                    p.Acc, p.Acc2, 8f))
                {
                    g.FillPath(lb, path);
                }
            }
            TextRenderer.DrawText(g, Text, Font, r, fore,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    // 细滚动条（配 DataGridView 的自定义滚动）
    class ScrollLite : Control
    {
        public DataGridView G;
        bool drag;
        int grab;
        public ScrollLite()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Width = 10;
            Cursor = Cursors.Hand;
        }
        int Total { get { return G == null ? 0 : G.Rows.Count; } }
        int Shown { get { return G == null ? 0 : G.DisplayedRowCount(false); } }
        int First { get { return G == null || G.Rows.Count == 0 ? 0 : Math.Max(0, G.FirstDisplayedScrollingRowIndex); } }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.P.Card2)) e.Graphics.FillRectangle(b, ClientRectangle);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int total = Total, shown = Shown;
            if (total <= shown || total == 0) return;
            int track = Height - 8;
            int th = Math.Max(28, (int)((double)shown / total * track));
            int maxtop = track - th;
            int top = 4 + (int)((double)First / Math.Max(1, total - shown) * maxtop);
            Rectangle r = new Rectangle(2, top, Width - 4, th);
            Draw.Fill(g, r, (Width - 4) / 2, Color.FromArgb(drag ? 190 : 120, p.Acc));
            using (SolidBrush b = new SolidBrush(Color.FromArgb(drag ? 90 : 40, p.Acc)))
                g.FillRectangle(b, 2, 4, Width - 4, track);
        }
        void Jump(int y)
        {
            if (G == null) return;
            int total = Total, shown = Shown;
            if (total <= shown) return;
            int track = Height - 8;
            int th = Math.Max(28, (int)((double)shown / total * track));
            int maxtop = track - th;
            double pos = (double)(y - grab - 4) / Math.Max(1, maxtop);
            if (pos < 0) pos = 0;
            if (pos > 1) pos = 1;
            int idx = (int)(pos * (total - shown));
            try { G.FirstDisplayedScrollingRowIndex = Math.Max(0, Math.Min(total - shown, idx)); } catch { }
            Invalidate();
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int total = Total, shown = Shown;
            if (total <= shown) return;
            int track = Height - 8;
            int th = Math.Max(28, (int)((double)shown / total * track));
            int maxtop = track - th;
            int top = 4 + (int)((double)First / Math.Max(1, total - shown) * maxtop);
            if (e.Y >= top && e.Y <= top + th) { grab = e.Y - top; drag = true; }
            else { grab = th / 2; drag = true; Jump(e.Y); }
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) Jump(e.Y); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; Invalidate(); }
        public void Sync() { Invalidate(); }
    }

    // 侧栏导航项
    class NavItem : Control
    {
        public bool On;
        public string Key;
        public NavItem()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw
                | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            Font = new Font("Microsoft YaHei UI", 9);
            Height = 32;
        }
        bool hot;
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Theme.P.Card)) e.Graphics.FillRectangle(b, ClientRectangle);
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Theme.P;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle r = new Rectangle(0, 1, Width - 1, Height - 3);
            if (On)
            {
                Draw.Fill(g, r, 9, p.SideSel);
                Draw.Stroke(g, r, 9, Color.FromArgb(70, p.Acc));
                using (SolidBrush b = new SolidBrush(p.Acc)) g.FillRectangle(b, 0, r.Y + 6, 3, r.Height - 12);
            }
            else if (hot)
            {
                Draw.Fill(g, r, 9, p.Hover);
            }
            Color fg = On ? p.Text : (hot ? p.Text : p.Dim);
            Font f = On ? new Font(Font, FontStyle.Bold) : Font;
            TextRenderer.DrawText(g, Text, f, new Rectangle(14, r.Y, Width - 20, r.Height), fg,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (f != Font) f.Dispose();
        }
    }

    // 自绘标题条
    class TitleBar : Control
    {
        public Form Host;
        public Action OnToggle;
        int hot = -1;
        bool drag;
        Point dragOff;
        public TitleBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 34;
        }
        Rectangle[] Rects()
        {
            int w = 34, h = 24, y = (Height - h) / 2;
            return new Rectangle[] {
                new Rectangle(Width - 3*w - 8, y, w, h),
                new Rectangle(Width - 2*w - 8, y, w, h),
                new Rectangle(Width - 1*w - 8, y, w, h)
            };
        }
        Rectangle ThemeRect()
        {
            int h = 22, y = (Height - h) / 2;
            return new Rectangle(Width - 3 * 34 - 8 - 58, y, 50, h);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int nh = -1;
            Rectangle[] rs = Rects();
            for (int i = 0; i < rs.Length; i++) if (rs[i].Contains(e.Location)) nh = i;
            if (ThemeRect().Contains(e.Location)) nh = 9;
            if (nh != hot) { hot = nh; Invalidate(); }
            if (drag && Host != null && e.Button == MouseButtons.Left)
                Host.Location = new Point(Cursor.Position.X - dragOff.X, Cursor.Position.Y - dragOff.Y);
            else if (drag)
                drag = false;
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; drag = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Rectangle[] rs = Rects();
            if (rs[0].Contains(e.Location)) { if (Host != null) Host.WindowState = FormWindowState.Minimized; return; }
            if (rs[1].Contains(e.Location))
            {
                if (Host != null) Host.WindowState = Host.WindowState == FormWindowState.Maximized
                    ? FormWindowState.Normal : FormWindowState.Maximized;
                return;
            }
            if (rs[2].Contains(e.Location)) { if (Host != null) Host.Close(); return; }
            if (ThemeRect().Contains(e.Location)) { if (OnToggle != null) OnToggle(); return; }
            if (Host != null)
            {
                drag = true;
                dragOff = new Point(Cursor.Position.X - Host.Left, Cursor.Position.Y - Host.Top);
            }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; base.OnMouseUp(e); }
        protected override void OnDoubleClick(EventArgs e)
        {
            if (Host != null)
                Host.WindowState = Host.WindowState == FormWindowState.Maximized
                    ? FormWindowState.Normal : FormWindowState.Maximized;
            base.OnDoubleClick(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Pal p = Theme.P;
            using (SolidBrush b = new SolidBrush(p.Bg)) g.FillRectangle(b, ClientRectangle);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // 标志块
            using (SolidBrush b = new SolidBrush(p.Acc)) g.FillRectangle(b, 16, (Height - 10) / 2, 3, 10);
            Font fb = new Font("Microsoft YaHei UI", 8, FontStyle.Bold);
            TextRenderer.DrawText(g, "QUIDDRE SHIELD", fb, new Rectangle(26, 0, 200, Height), p.Dim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            fb.Dispose();
            // 版本胶囊
            Font fv = new Font("Microsoft YaHei UI", 8);
            string ver = "v" + Core.VER;
            Size sz = TextRenderer.MeasureText(g, ver, fv, new Size(200, 20), TextFormatFlags.NoPadding);
            Rectangle pr = new Rectangle(146, (Height - 18) / 2, sz.Width + 16, 18);
            Draw.Fill(g, pr, 9, p.Dark ? Color.FromArgb(22, p.Acc) : Color.FromArgb(28, p.Acc));
            Draw.Stroke(g, pr, 9, Color.FromArgb(70, p.Acc));
            TextRenderer.DrawText(g, ver, fv, pr, p.Acc,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            fv.Dispose();
            // 明暗切换
            Rectangle tr = ThemeRect();
            bool hotT = hot == 9;
            if (hotT) Draw.Fill(g, tr, 11, p.Dark ? Color.FromArgb(26, p.Acc) : Color.FromArgb(230, p.Hover));
            Draw.Stroke(g, tr, 11, Color.FromArgb(hotT ? 130 : 70, p.Acc));
            Font ft = new Font("Microsoft YaHei UI", 8f);
            TextRenderer.DrawText(g, p.Dark ? "晴" : "暗", ft, tr, p.Acc,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            ft.Dispose();

            // 窗口按钮
            Rectangle[] rs = Rects();
            for (int i = 0; i < 3; i++)
            {
                if (hot == i) Draw.Fill(g, rs[i], 6, p.Dark ? Color.FromArgb(18, 255, 255, 255) : p.Hover);
                Color lc = hot == i ? p.Text : p.Weak;
                using (Pen pen = new Pen(lc, 1f))
                {
                    Rectangle r = rs[i];
                    int cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
                    if (i == 0) g.DrawLine(pen, cx - 5, cy, cx + 5, cy);
                    else if (i == 1) g.DrawRectangle(pen, cx - 4, cy - 4, 8, 8);
                    else { g.DrawLine(pen, cx - 4, cy - 4, cx + 4, cy + 4); g.DrawLine(pen, cx + 4, cy - 4, cx - 4, cy + 4); }
                }
            }
        }
    }
}

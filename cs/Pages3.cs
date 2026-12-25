using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace QS
{
    partial class MainForm
    {
        DataGridView gCheck;
        DBPanel heroCheck;
        string chkHead = "还没体检";
        string chkSub = "点上面的「开始体检」，十几秒出结果";
        int chkBad = 0;
        bool chkBusy = false;

        void BuildCheck()
        {
            Panel pg = NewPage("check");
            Header(pg, "一键体检", "把各页的关键数字合成一句话；双击任何一行直接跳到那一页");

            Panel bar; Panel body = Body(pg, out bar);
            Btn(bar, "开始体检", delegate { RunCheck(); }, true);
            Btn(bar, "以管理员重启", delegate { Elevate(); }, false);

            heroCheck = new DBPanel();
            heroCheck.Dock = DockStyle.Top;
            heroCheck.Height = 96;
            heroCheck.BackColor = Color.Transparent;
            heroCheck.Paint += CheckHeroPaint;

            gCheck = Grid(body);
            Col(gCheck, "name", "项目", 120, false);
            Col(gCheck, "val", "结果", 300, false);
            Col(gCheck, "judg", "判断", 60, false);
            Col(gCheck, "tip", "说明", 420, true);
            gCheck.CellDoubleClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                string key = gCheck.Rows[e.RowIndex].Tag as string;
                if (key != null && key.Length > 0 && pages.ContainsKey(key)) GoPage(key);
            };

            body.Controls.Add(heroCheck);
        }

        void CheckHeroPaint(object s, PaintEventArgs e)
        {
            Panel p = s as Panel;
            if (p == null || p.Width < 80) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rr = new Rectangle(0, 2, p.Width - 1, p.Height - 8);
            Color acc = chkBad > 0 ? RED : ACC;
            using (GraphicsPath gp = Draw.Round(rr, 12))
            {
                using (SolidBrush b = new SolidBrush(Color.FromArgb(Theme.IsDark ? 30 : 22, acc))) g.FillPath(b, gp);
                using (Pen pen = new Pen(Color.FromArgb(110, acc), 1f)) g.DrawPath(pen, gp);
            }
            using (Font f = new Font("Microsoft YaHei UI", 16f, FontStyle.Bold))
            using (SolidBrush b = new SolidBrush(TXT))
                g.DrawString(chkHead, f, b, 22, 16);
            using (SolidBrush b = new SolidBrush(DIM))
                g.DrawString(chkSub, FN, b, 24, 56);
        }

        void RunCheck()
        {
            if (chkBusy) return;
            chkBusy = true;
            chkHead = "正在体检";
            chkSub = "服务、自启、临时文件、PATH 都要扫一遍，十几秒";
            chkBad = 0;
            if (heroCheck != null) heroCheck.Invalidate();
            SetStatus("体检中…");

            Bg(delegate
            {
                CheckResult r = Checks.Run();
                UI(delegate
                {
                    chkBusy = false;
                    chkHead = r.Head;
                    chkSub = r.Sub;
                    chkBad = r.Bad;
                    heroCheck.Invalidate();

                    gCheck.Rows.Clear();
                    foreach (CheckRow x in r.Rows)
                    {
                        int i = gCheck.Rows.Add(x.Name, x.Value, x.Judg, x.Tip);
                        DataGridViewRow row = gCheck.Rows[i];
                        row.Tag = x.Page;
                        Color fg = TXT;
                        if (x.Judg == "注意") fg = RED;
                        else if (x.Judg == "留意") fg = WARN;
                        else fg = DIM;
                        row.Cells["judg"].Style.ForeColor = fg;
                        row.Cells["judg"].Style.Font = FNB;
                        if (x.Judg == "注意") row.Cells["judg"].Style.BackColor = DANGERBG;
                        row.Cells["name"].Style.ForeColor = TXT;
                        row.Cells["val"].Style.ForeColor = TXT;
                        row.Cells["tip"].Style.ForeColor = DIM;
                        row.Cells["tip"].ToolTipText = x.Tip.Length > 0 ? x.Tip : x.Value;
                    }
                    SetStatus("体检完成：" + r.Head);
                });
            });
        }

        void Elevate()
        {
            if (Checks.IsAdmin())
            {
                SetStatus("当前已经是管理员权限，不用再提");
                return;
            }
            try
            {
                ProcessStartInfo si = new ProcessStartInfo(Application.ExecutablePath);
                si.UseShellExecute = true;
                si.Verb = "runas";
                si.Arguments = "--page=check";
                Process.Start(si);
                Application.Exit();
            }
            catch
            {
                SetStatus("提权被取消，或系统拒绝了请求");
            }
        }

        public static bool StartHidden = false;
        public static bool NoTray = false;
        bool trayTold = false;

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!NoTray) Tray.Start(this);
            if (StartHidden) Hide();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && Core.TrayOn && !NoTray)
            {
                e.Cancel = true;
                Hide();
                if (!trayTold)
                {
                    trayTold = true;
                    Tray.Balloon("已缩到托盘，右键托盘图标可以巡查、提权或退出");
                }
                return;
            }
            Tray.Shutdown();
            base.OnFormClosing(e);
        }
    }
}

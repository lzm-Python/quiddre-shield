using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QS
{
    static class Tray
    {
        public static NotifyIcon Ic;
        static System.Windows.Forms.Timer tm;
        static MainForm frm;
        static List<string> last = new List<string>();
        static readonly string SnapF = Path.Combine(Core.HOME, "guard.snap");
        public static string Last = "还没巡查";
        static bool busy;

        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string NAME = "QuiddreShield";

        public static void Start(MainForm f)
        {
            frm = f;
            try
            {
                Ic = new NotifyIcon();
                try { Ic.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
                catch { Ic.Icon = SystemIcons.Shield; }
                if (Ic.Icon == null) Ic.Icon = SystemIcons.Shield;
                Ic.Text = Core.APP + " " + Core.VER;
                Ic.Visible = true;
                Ic.DoubleClick += delegate { Open(); };
                Ic.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Open(); };

                ContextMenuStrip m = new ContextMenuStrip();
                m.Font = new Font("Microsoft YaHei UI", 9f);
                m.ShowImageMargin = false;
                m.Items.Add("打开界面", null, delegate { Open(); });
                m.Items.Add("立即巡查", null, delegate { Patrol(true); });
                m.Items.Add("一键体检", null, delegate { Open(); if (frm != null) frm.GoPage("check"); });
                ToolStripMenuItem au = new ToolStripMenuItem("开机自启");
                au.Click += delegate { Balloon(ToggleAuto()); };
                m.Items.Add(au);
                m.Items.Add(new ToolStripSeparator());
                m.Items.Add("退出", null, delegate { Quit(); });
                m.Opening += delegate { au.Checked = AutoOn(); };
                Ic.ContextMenuStrip = m;

                LoadSnap();

                if (Core.Patrol)
                {
                    tm = new System.Windows.Forms.Timer();
                    tm.Interval = Math.Max(5, Core.PatrolMin) * 60000;
                    tm.Tick += delegate { Patrol(false); };
                    tm.Start();

                    // 启动两分钟后先跑一次，看看从上次到现在有没有新东西
                    System.Windows.Forms.Timer first = new System.Windows.Forms.Timer();
                    first.Interval = 120000;
                    first.Tick += delegate { first.Stop(); first.Dispose(); Patrol(false); };
                    first.Start();
                }
            }
            catch { }
        }

        public static void Shutdown()
        {
            try { if (tm != null) tm.Stop(); } catch { }
            try { if (Ic != null) { Ic.Visible = false; Ic.Dispose(); Ic = null; } } catch { }
        }

        public static void Open()
        {
            if (frm == null) return;
            try
            {
                frm.Show();
                if (frm.WindowState == FormWindowState.Minimized) frm.WindowState = FormWindowState.Normal;
                frm.Activate();
                frm.BringToFront();
            }
            catch { }
        }

        public static void Quit()
        {
            try { if (Ic != null) Ic.Visible = false; } catch { }
            Application.Exit();
        }

        public static void Balloon(string msg)
        {
            try { if (Ic != null) Ic.ShowBalloonTip(4000, Core.APP, msg, ToolTipIcon.Info); } catch { }
        }

        public static void Patrol(bool manual)
        {
            if (busy) return;
            busy = true;
            if (manual) Balloon("正在巡查…");

            Thread t = new Thread(delegate ()
            {
                string txt = Scan();
                Last = txt;
                Core.Log("巡查 " + txt);
                busy = false;

                try
                {
                    if (frm != null && frm.IsHandleCreated)
                        frm.BeginInvoke((MethodInvoker)delegate
                        {
                            if (manual || txt != "没发现新情况") Balloon("巡查：" + txt);
                            frm.SetStatus("巡查：" + txt);
                            try
                            {
                                if (Ic != null)
                                {
                                    string tip = Core.APP + " · " + txt;
                                    Ic.Text = tip.Length > 60 ? tip.Substring(0, 60) : tip;
                                }
                            }
                            catch { }
                        });
                }
                catch { }
            });
            t.IsBackground = true;
            t.Start();
        }

        // 不加 UI 的巡查，托盘定时器和自检共用
        public static string Scan()
        {
            LoadSnap();
            List<string> msgs = new List<string>();
            try
            {
                List<SvcItem> sv = Svc.All();
                int bad = 0;
                foreach (SvcItem it in sv) if (it.Risk.Length > 0) bad++;
                if (bad > 0) msgs.Add(bad + " 个服务标红");

                List<AutoItem> au = Guard.All(sv);
                Dictionary<string, string> now = new Dictionary<string, string>();
                foreach (AutoItem a in au) now[a.Src + "|" + a.Name + "|" + a.Cmd] = a.Name;
                if (last.Count > 0)
                {
                    List<string> add = new List<string>();
                    foreach (KeyValuePair<string, string> kv in now)
                        if (!last.Contains(kv.Key)) add.Add(kv.Value);
                    if (add.Count > 0)
                    {
                        int show = Math.Min(3, add.Count);
                        msgs.Add("新增 " + add.Count + " 个自启项：" + string.Join("、", add.GetRange(0, show).ToArray()));
                    }
                }
                last = new List<string>(now.Keys);
                SaveSnap();

                int hw = Hung.Windows().Count;
                if (hw > 0) msgs.Add(hw + " 个窗口没响应");

                try
                {
                    string root = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    string drv = Path.GetPathRoot(root);
                    DriveInfo di = new DriveInfo(drv);
                    if (di.TotalSize > 0 && di.TotalFreeSpace * 100.0 / di.TotalSize < 10)
                        msgs.Add(drv.TrimEnd('\\') + " 盘只剩 " + Core.Fmt(di.TotalFreeSpace));
                }
                catch { }
            }
            catch (Exception e) { msgs.Add("巡查出错：" + e.Message); }
            return msgs.Count == 0 ? "没发现新情况" : string.Join("；", msgs.ToArray());
        }

        static bool loaded;

        static void LoadSnap()
        {
            if (loaded) return;
            loaded = true;
            try
            {
                if (!File.Exists(SnapF)) return;
                foreach (string l in File.ReadAllLines(SnapF, Encoding.UTF8))
                    if (l.Trim().Length > 0) last.Add(l);
            }
            catch { }
        }

        static void SaveSnap()
        {
            try
            {
                Directory.CreateDirectory(Core.HOME);
                File.WriteAllLines(SnapF, last.ToArray(), Encoding.UTF8);
            }
            catch { }
        }

        public static bool AutoOn()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RUN, false))
                {
                    if (k == null) return false;
                    return k.GetValue(NAME) != null;
                }
            }
            catch { return false; }
        }

        public static string ToggleAuto()
        {
            try
            {
                if (AutoOn())
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RUN, true))
                        if (k != null) k.DeleteValue(NAME, false);
                    Core.White.Remove("HKCU Run|" + NAME);
                    Core.SaveCfg();
                    Core.Log("自启 关闭");
                    return "已取消开机自启";
                }
                string self = Application.ExecutablePath;
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RUN))
                    k.SetValue(NAME, "\"" + self + "\" --tray");
                if (!Core.White.Contains("HKCU Run|" + NAME))
                {
                    Core.White.Add("HKCU Run|" + NAME);
                    Core.SaveCfg();
                }
                Core.Log("自启 开启 " + self);
                return "已开启开机自启：登录后静默进托盘";
            }
            catch (Exception e) { return "写注册表失败：" + e.Message; }
        }
    }
}

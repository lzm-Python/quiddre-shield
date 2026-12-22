using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace QS
{
    public partial class MainForm
    {
        void BuildDeep()
        {
            Panel pg = NewPage("deep");
            Header(pg, "深度清理", "16 项分级：安全 / 需管理员 / 谨慎 / 只读；可多选");
            Panel bar; Panel body = Body(pg, out bar);
            gDeep = Grid(body);
            gDeep.MultiSelect = true;
            Col(gDeep, "n", "项目", 230, false);
            Col(gDeep, "lv", "级别", 90, false);
            Col(gDeep, "sz", "体积", 100, false);
            Col(gDeep, "cnt", "文件数", 80, false);
            Col(gDeep, "hit", "命中", 60, false);
            Col(gDeep, "note", "说明", 360, true);
            Btn(bar, "扫描", delegate { ScanDeep(); }, false);
            Btn(bar, "清理选中", delegate { CleanDeep(); }, true);
            Btn(bar, "停止", delegate { stopFlag = true; SetStatus("已请求停止"); }, false);
            FillDeep(false);
        }

        string Lv(int lv)
        {
            if (lv == 1) return "安全";
            if (lv == 2) return "需管理员";
            if (lv == 3) return "谨慎";
            return "只读";
        }

        void FillDeep(bool sized)
        {
            if (deepItems.Count == 0) deepItems = Deep.Items();
            gDeep.Rows.Clear();
            foreach (DeepItem it in deepItems)
            {
                string sz = it.Kind == "info" ? "只查看" : (sized ? Core.Fmt(it.Size) : "-");
                string cnt = it.Kind == "info" ? "-" : (sized ? it.Files.ToString() : "-");
                string hit = it.Kind == "info" ? "-" : (sized ? it.Hits.ToString() : "-");
                gDeep.Rows.Add(new string[] { it.Name, Lv(it.Level), sz, cnt, hit, it.Note });
            }
        }

        void ScanDeep()
        {
            SetStatus("扫深度清理项…");
            Bg(delegate
            {
                Deep.Scan(deepItems, delegate (string n) { UI(delegate { SetStatus("扫 " + n); }); }, Stopped);
                UI(delegate { FillDeep(true); SetStatus("扫描完成"); });
            });
        }

        void CleanDeep()
        {
            List<DeepItem> todo = new List<DeepItem>();
            foreach (DataGridViewRow r in gDeep.SelectedRows)
            {
                int i = r.Index;
                if (i >= 0 && i < deepItems.Count && deepItems[i].Kind != "info") todo.Add(deepItems[i]);
            }
            if (todo.Count == 0) { SetStatus("先选中要清的项"); return; }
            string ask = "将清理 " + todo.Count + " 项：\r\n";
            foreach (DeepItem it in todo) ask += "  " + it.Name + "  [" + Lv(it.Level) + "]\r\n";
            ask += "\r\n谨慎项里的微信图片视频删了聊天里就没了。继续？";
            if (MessageBox.Show(ask, Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            Bg(delegate
            {
                long freed = 0;
                foreach (DeepItem it in todo)
                {
                    if (Stopped()) break;
                    UI(delegate { SetStatus("清 " + it.Name); });
                    freed += Deep.Clean(it, Stopped, null);
                }
                Core.Log("深度清理 释放 " + Core.Fmt(freed));
                UI(delegate { SetStatus("释放 " + Core.Fmt(freed) + "，重新统计…"); });
                Deep.Scan(deepItems, null, Stopped);
                UI(delegate { FillDeep(true); SetStatus("清理完成，释放 " + Core.Fmt(freed)); });
            });
        }

        DataGridView gBig;
        void BuildBig()
        {
            Panel pg = NewPage("big");
            Header(pg, "大文件", "C 到 G 全盘找 ≥200 MB 的文件，按大小排序");
            Panel bar; Panel body = Body(pg, out bar);
            gBig = Grid(body);
            Col(gBig, "sz", "大小", 110, false);
            Col(gBig, "p", "路径", 700, true);
            Btn(bar, "扫描", delegate
            {
                SetStatus("扫大文件…");
                Bg(delegate
                {
                    List<Tools.Big> ls = Tools.BigFiles(Core.Drives(), 200, 400, delegate (long n) { UI(delegate { SetStatus("已扫 " + n); }); }, Stopped);
                    UI(delegate
                    {
                        bigList = ls;
                        gBig.Rows.Clear();
                        foreach (Tools.Big b in ls) gBig.Rows.Add(new string[] { Core.Fmt(b.Size), b.Path });
                        SetStatus("≥200MB 的文件 " + ls.Count + " 个");
                    });
                });
            }, false);
            Btn(bar, "打开所在目录", delegate { OpenBig(); }, false);
            Btn(bar, "停止", delegate { stopFlag = true; SetStatus("已请求停止"); }, false);
        }

        void OpenBig()
        {
            if (gBig.SelectedRows.Count == 0) return;
            Process.Start("explorer.exe", "/select,\"" + Convert.ToString(gBig.SelectedRows[0].Cells[1].Value) + "\"");
        }

        DataGridView gDup;
        void BuildDup()
        {
            Panel pg = NewPage("dup");
            Header(pg, "查重", "同尺寸 → 首尾 64KB 快哈希 → 全文件 SHA1，三档过滤后每组留最早一份");
            Panel bar; Panel body = Body(pg, out bar);
            gDup = Grid(body);
            gDup.MultiSelect = true;
            Col(gDup, "grp", "组", 60, false);
            Col(gDup, "sz", "大小", 100, false);
            Col(gDup, "p", "文件", 640, true);
            Col(gDup, "keep", "保留", 70, false);
            Btn(bar, "扫描", delegate { ScanDup(); }, true);
            Btn(bar, "删选中", delegate { DelDup(); }, false);
            Btn(bar, "停止", delegate { stopFlag = true; SetStatus("已请求停止"); }, false);
        }

        void ScanDup()
        {
            SetStatus("扫重复文件…");
            Bg(delegate
            {
                List<Tools.DupGroup> gs = Tools.DupScan(Core.Drives(), 1, 300, delegate (long n) { UI(delegate { SetStatus("已扫 " + n); }); }, Stopped);
                UI(delegate
                {
                    dupList = gs;
                    gDup.Rows.Clear();
                    long waste = 0;
                    for (int i = 0; i < gs.Count; i++)
                    {
                        Tools.DupGroup gp = gs[i];
                        waste += gp.Size * (gp.Files.Count - 1);
                        for (int j = 0; j < gp.Files.Count; j++)
                            gDup.Rows.Add(new string[] { (i + 1).ToString(), Core.Fmt(gp.Size), gp.Files[j], j == 0 ? "留" : "" });
                    }
                    SetStatus("重复组 " + gs.Count + "，可省 " + Core.Fmt(waste));
                });
            });
        }

        void DelDup()
        {
            List<string> todo = new List<string>();
            foreach (DataGridViewRow r in gDup.SelectedRows)
            {
                string keep = Convert.ToString(r.Cells[3].Value);
                if (keep == "留") continue;
                todo.Add(Convert.ToString(r.Cells[2].Value));
            }
            if (todo.Count == 0) { SetStatus("选中的行都是保留份"); return; }
            if (MessageBox.Show("删除 " + todo.Count + " 个重复文件（不进回收站）？", Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            long freed = 0;
            foreach (string p in todo)
            {
                try { long sz = new FileInfo(p).Length; File.Delete(p); freed += sz; Core.Log("删重复 " + p); }
                catch { }
            }
            SetStatus("删了 " + todo.Count + " 个，释放 " + Core.Fmt(freed));
            ScanDup();
        }

        DataGridView gMove;
        void BuildMove()
        {
            Panel pg = NewPage("move");
            Header(pg, "搬家", "把微信/QQ 记录搬到别的盘：复制 → 校验 → 原名备份 → 原地建 junction，可还原");
            Panel bar; Panel body = Body(pg, out bar);
            gMove = Grid(body);
            Col(gMove, "n", "项目", 180, false);
            Col(gMove, "p", "路径", 460, true);
            Col(gMove, "sz", "大小", 100, false);
            Col(gMove, "cnt", "文件数", 90, false);
            Col(gMove, "st", "状态", 120, false);
            Btn(bar, "扫描", delegate { FillMove(); }, false);
            Btn(bar, "搬到空闲盘", delegate { DoMove(); }, true);
            Btn(bar, "还原", delegate { UndoMove(); }, false);
        }

        void FillMove()
        {
            mvList = Tools.MoveTargets();
            gMove.Rows.Clear();
            foreach (Tools.MoveTarget m in mvList)
                gMove.Rows.Add(new string[] { m.Label, m.Path, Core.Fmt(m.Size), m.Files.ToString(), m.State });
            SetStatus("可搬项 " + mvList.Count + " 个");
        }

        void DoMove()
        {
            if (gMove.SelectedRows.Count == 0) { SetStatus("先选中一行"); return; }
            int i = gMove.SelectedRows[0].Index;
            if (i < 0 || i >= mvList.Count) return;
            Tools.MoveTarget m = mvList[i];
            string dst = Tools.SpareDrive();
            if (dst.Length == 0) { SetStatus("没有其他有空间的盘"); return; }
            if (MessageBox.Show("把 " + m.Label + " 搬到 " + dst + "？\r\n客户端要先关掉。", Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            SetStatus("搬家 " + m.Label + " …");
            Bg(delegate
            {
                try
                {
                    string nd = Tools.Migrate(m.Path, dst, delegate (string s) { UI(delegate { SetStatus(s); }); }, Stopped);
                    Core.Log("搬家完成 " + nd);
                    UI(delegate { SetStatus("已搬到 " + nd); FillMove(); });
                }
                catch (Exception e)
                {
                    UI(delegate { SetStatus("搬家失败：" + e.Message); MessageBox.Show(e.Message, Core.APP); });
                    Core.Log("搬家失败 " + e.Message);
                }
            });
        }

        void UndoMove()
        {
            if (gMove.SelectedRows.Count == 0) { SetStatus("先选中一行"); return; }
            int i = gMove.SelectedRows[0].Index;
            if (i < 0 || i >= mvList.Count) return;
            Tools.MoveTarget m = mvList[i];
            if (MessageBox.Show("把 " + m.Label + " 还原回原处？", Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            try
            {
                Tools.Unmigrate(m.Path);
                SetStatus("已还原 " + m.Path);
                FillMove();
            }
            catch (Exception e) { SetStatus("还原失败：" + e.Message); }
        }

        DataGridView gScan;
        void BuildScan()
        {
            Panel pg = NewPage("scan");
            Header(pg, "文件扫描", "建基线后体检：新增/变更/消失，按 PE 签名、落地目录、双扩展名、自启命中打分");
            Panel bar; Panel body = Body(pg, out bar);
            gScan = Grid(body);
            Col(gScan, "risk", "风险", 70, false);
            Col(gScan, "f", "文件", 560, true);
            Col(gScan, "why", "理由", 320, true);
            Btn(bar, "建基线", delegate { DoBase(); }, false);
            Btn(bar, "体检", delegate { DoScan(); }, true);
            Btn(bar, "导出 CSV", delegate { ExportCsv(); }, false);
            Btn(bar, "停止", delegate { stopFlag = true; SetStatus("已请求停止"); }, false);
        }

        void DoBase()
        {
            if (MessageBox.Show("全盘建基线要跑几分钟，现在开始？", Core.APP, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            SetStatus("建基线…");
            Bg(delegate
            {
                long[] r = Core.BuildBaseline(Core.Drives(), delegate (long n) { UI(delegate { SetStatus("已扫 " + n); }); }, Stopped);
                Core.Log("建基线 " + r[0] + " 个文件");
                UI(delegate { SetStatus("基线完成，文件 " + r[0] + " 个"); });
            });
        }

        void DoScan()
        {
            SetStatus("体检…");
            Bg(delegate
            {
                List<string> add = new List<string>();
                List<string> chg = new List<string>();
                int gone;
                HashSet<string> hits = Core.PersistTargets();
                Core.ScanDiff(Core.Drives(), add, chg, out gone, delegate (long n) { UI(delegate { SetStatus("已扫 " + n); }); }, Stopped);
                UI(delegate
                {
                    gScan.Rows.Clear();
                    List<string[]> rows = new List<string[]>();
                    foreach (string p in add)
                    {
                        try
                        {
                            long sz = new FileInfo(p).Length;
                            string why;
                            int sc = Core.Risk(p, sz, hits.Contains(p.ToLower()), out why);
                            rows.Add(new string[] { sc.ToString(), p, why });
                        }
                        catch { }
                    }
                    rows.Sort(delegate (string[] a, string[] b) { return int.Parse(b[0]).CompareTo(int.Parse(a[0])); });
                    foreach (string[] r in rows) gScan.Rows.Add(r);
                    SetStatus("新增 " + add.Count + "，变更 " + chg.Count + "，消失 " + gone);
                });
            });
        }

        void ExportCsv()
        {
            string p = Path.Combine(Core.HOME, "报告_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
            StringBuilder b = new StringBuilder();
            b.AppendLine("风险,文件,理由");
            foreach (DataGridViewRow r in gScan.Rows)
                b.AppendLine(Convert.ToString(r.Cells[0].Value) + ",\"" + Convert.ToString(r.Cells[1].Value) + "\",\"" + Convert.ToString(r.Cells[2].Value) + "\"");
            try
            {
                File.WriteAllText(p, b.ToString(), Encoding.UTF8);
                MessageBox.Show("已导出\r\n" + p, Core.APP);
            }
            catch (Exception e) { MessageBox.Show(e.Message, Core.APP); }
        }

        void BuildEnv()
        {
            Panel pg = NewPage("env");
            Header(pg, "极客环境", "找本机所有 Python，判 32/64 位；PATH 体检空项/重复/失效，修复前备份");
            Panel bar; Panel body = Body(pg, out bar);
            TextPage(body, out rtbEnv);
            Btn(bar, "体检", delegate
            {
                SetStatus("体检环境…");
                Bg(delegate
                {
                    string t = Env.Report();
                    UI(delegate { rtbEnv.Text = t; SetStatus("体检完成"); });
                });
            }, false);
            Btn(bar, "修 PATH", delegate
            {
                if (MessageBox.Show("重写用户 PATH（会先备份）？", Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                try
                {
                    string r = Env.PathFix(true);
                    rtbEnv.Text = r;
                    SetStatus("PATH 已处理");
                }
                catch (Exception e) { SetStatus("修 PATH 失败：" + e.Message); }
            }, true);
            Btn(bar, "刷新", delegate
            {
                Bg(delegate
                {
                    string t = Env.Report();
                    UI(delegate { rtbEnv.Text = t; });
                });
            }, false);
        }

        void BuildLog()
        {
            Panel pg = NewPage("log");
            Header(pg, "日志", "程序自己的操作记录，存在 " + Core.HOME);
            Panel bar; Panel body = Body(pg, out bar);
            TextPage(body, out rtbLog);
            Btn(bar, "刷新", delegate { LoadLog(); }, false);
            Btn(bar, "打开目录", delegate { Process.Start("explorer.exe", Core.HOME); }, false);
            LoadLog();
        }

        void LoadLog()
        {
            try
            {
                string t = File.Exists(Core.LOGF) ? File.ReadAllText(Core.LOGF, Encoding.UTF8) : "";
                string[] ls = t.Replace("\r\n", "\n").Split('\n');
                if (ls.Length > 400)
                {
                    StringBuilder b = new StringBuilder();
                    for (int i = ls.Length - 400; i < ls.Length; i++) b.AppendLine(ls[i]);
                    t = b.ToString();
                }
                rtbLog.Text = t;
                rtbLog.SelectionStart = rtbLog.TextLength;
            }
            catch { }
        }

        // ---------- 守护线程 ----------
        static Dictionary<string, string> SafeRuns()
        {
            try { return Core.ReadRuns(); } catch { return new Dictionary<string, string>(); }
        }

        static Dictionary<string, string> SafeStart()
        {
            try { return Core.ReadStartup(); } catch { return new Dictionary<string, string>(); }
        }

        string Ask(string key, string cmd, string target)
        {
            string res = "deny";
            Action a = delegate
            {
                using (GuardDlg d = new GuardDlg(key, cmd, target))
                {
                    d.ShowDialog(this);
                    res = d.Result;
                }
            };
            try { Invoke(a); } catch { return "once"; }
            return res;
        }

        void StartGuard()
        {
            Thread t = new Thread(delegate ()
            {
                while (!IsHandleCreated) Thread.Sleep(200);
                Dictionary<string, string> baseRuns = SafeRuns();
                Dictionary<string, string> baseStart = SafeStart();
                while (!IsDisposed)
                {
                    Thread.Sleep(2000);
                    if (IsDisposed) return;
                    if (!Core.Monitor) { baseRuns = SafeRuns(); baseStart = SafeStart(); continue; }
                    List<string[]> news = new List<string[]>();
                    Dictionary<string, string> now = SafeRuns();
                    foreach (KeyValuePair<string, string> kv in now)
                        if (!baseRuns.ContainsKey(kv.Key)) news.Add(new string[] { kv.Key, kv.Value });
                    baseRuns = now;
                    Dictionary<string, string> st = SafeStart();
                    foreach (KeyValuePair<string, string> kv in st)
                        if (!baseStart.ContainsKey(kv.Key)) news.Add(new string[] { kv.Key, kv.Value });
                    baseStart = st;
                    foreach (string[] n in news)
                    {
                        if (n[0].IndexOf('|') < 0) continue;
                        string[] sp = n[0].Split('|');
                        if (Core.White.Contains(n[0])) continue;
                        guardCount++;
                        string tgt = sp[0] == "启动文件夹" ? n[1] : Core.TargetOf(n[1]);
                        string res = Ask(sp[0], n[1], tgt);
                        if (res == "deny")
                        {
                            bool ok = sp[0] == "启动文件夹" ? Core.DelStartup(sp[1]) : Core.DelRun(sp[0], sp[1]);
                            Core.Log("拦截 " + n[0] + " " + (ok ? "已清除" : "清除失败"));
                        }
                        else if (res == "always")
                        {
                            Core.White.Add(n[0]);
                            Core.SaveCfg();
                            Core.Log("白名单 " + n[0]);
                        }
                        else Core.Log("放过一次 " + n[0]);
                        UI(delegate { FillGuard(); });
                    }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        // ---------- 占用排查 ----------
        DataGridView gOcc;
        TextBox tbOcc;

        void BuildOcc()
        {
            Panel pg = NewPage("occ");
            Header(pg, "占用排查", "查这个文件被哪个进程握着：删不掉、装不上、改不了的时候用；把文件拖进窗口也行");
            Panel bar; Panel body = Body(pg, out bar);

            DBPanel box = new DBPanel();
            Color ibg = Theme.IsDark ? Color.FromArgb(0x12, 0x1c, 0x2e) : Color.FromArgb(0xff, 0xff, 0xff);
            box.BackColor = ibg;
            box.SetBounds(16, 9, 420, 30);
            box.Paint += delegate(object s, PaintEventArgs e)
            {
                Panel bp2 = s as Panel;
                if (bp2 == null || bp2.Width < 10) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath gp = Draw.Round(new Rectangle(0, 0, bp2.Width - 1, bp2.Height - 1), 8))
                using (Pen pen = new Pen(Theme.P.Stroke2))
                    e.Graphics.DrawPath(pen, gp);
            };
            bar.Controls.Add(box);
            RoundGrid(box, 8);
            tbOcc = new TextBox();
            tbOcc.BorderStyle = BorderStyle.None;
            tbOcc.BackColor = ibg;
            tbOcc.ForeColor = TXT;
            tbOcc.Font = FN;
            tbOcc.SetBounds(10, 6, 400, 20);
            tbOcc.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
            box.Controls.Add(tbOcc);

            Label plh = new Label();
            plh.Text = "把文件拖进来，或粘贴完整路径";
            plh.ForeColor = Theme.P.Dim;
            plh.BackColor = ibg;
            plh.Font = FN;
            plh.AutoSize = false;
            plh.SetBounds(12, 8, 380, 16);
            plh.Enabled = false;
            box.Controls.Add(plh);
            plh.BringToFront();
            tbOcc.Enter += delegate { plh.Visible = false; };
            tbOcc.TextChanged += delegate { plh.Visible = tbOcc.TextLength == 0; };
            Label tip = new Label();
            tip.Text = "完整路径";
            tip.ForeColor = Theme.P.Weak;
            tip.Font = new Font("Microsoft YaHei UI", 8f);
            tip.BackColor = Color.Transparent;
            tip.SetBounds(444, 16, 60, 16);
            bar.Controls.Add(tip);

            gOcc = Grid(body);
            Col(gOcc, "pid", "PID", 64, false);
            Col(gOcc, "proc", "进程", 180, false);
            Col(gOcc, "kind", "类型", 110, false);
            Col(gOcc, "svc", "服务", 150, false);
            Col(gOcc, "app", "应用名", 320, true);
            gOcc.AllowDrop = true;
            gOcc.DragEnter += delegate(object s, DragEventArgs e)
            {
                if (e.Data != null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
                else e.Effect = DragDropEffects.None;
            };
            gOcc.DragDrop += delegate(object s, DragEventArgs e)
            {
                if (e.Data == null || !e.Data.GetDataPresent(DataFormats.FileDrop)) return;
                string[] fs = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (fs == null || fs.Length == 0) return;
                tbOcc.Text = fs[0];
                QueryOcc(fs[0]);
            };

            Btn(bar, "查占用", delegate { QueryOcc(tbOcc.Text.Trim()); }, true);
            Btn(bar, "清空", delegate { gOcc.Rows.Clear(); SetStatus("已清空"); }, false);
            SetStatus("填路径或把文件拖进来再点查");
        }

        void QueryOcc(string path)
        {
            if (path.Length == 0) { SetStatus("先填路径，或把文件拖进表格"); return; }
            if (Directory.Exists(path) && !File.Exists(path)) { SetStatus("这是文件夹，请填里面的具体文件"); return; }
            if (!File.Exists(path)) { SetStatus("路径不存在：" + path); return; }
            SetStatus("查占用：" + path);
            Bg(delegate
            {
                string err;
                List<Occupant> ls = Rm.Who(path, out err);
                UI(delegate
                {
                    gOcc.Rows.Clear();
                    if (ls == null) { SetStatus("查不出来：" + err); return; }
                    int nSvc = 0;
                    foreach (Occupant o in ls)
                    {
                        int idx = gOcc.Rows.Add(o.Pid.ToString(), o.Proc, o.Kind, o.Service, o.App);
                        DataGridViewRow r = gOcc.Rows[idx];
                        Color fg = TXT, bg = GRID;
                        if (o.Kind == "服务" || o.Kind == "关键进程") { fg = DIM; nSvc++; }
                        r.DefaultCellStyle.ForeColor = fg;
                        r.DefaultCellStyle.BackColor = bg;
                        r.DefaultCellStyle.SelectionForeColor = fg;
                        r.DefaultCellStyle.SelectionBackColor = SELROW;
                        foreach (DataGridViewCell c in r.Cells) c.ToolTipText = path;
                    }
                    Core.Log("占用查询 " + path + " 命中 " + ls.Count);
                    SetStatus(ls.Count == 0 ? "没有进程占着这个文件"
                        : ("占用进程 " + ls.Count + " 个" + (nSvc > 0 ? "，其中服务 " + nSvc : "")));
                });
            });
        }

        // ---------- 服务与驱动 ----------
        DataGridView gSvc;
        List<SvcItem> svcList = new List<SvcItem>();

        void BuildSvc()
        {
            Panel pg = NewPage("svc");
            Header(pg, "服务与驱动", "注册表 Services 全量：类型 / 启动方式 / 签名 / 路径；文件缺失、可疑路径、未签名自启标红，Windows 自带且已签名标灰");
            Panel bar; Panel body = Body(pg, out bar);
            gSvc = Grid(body);
            Col(gSvc, "name", "服务名", 190, false);
            Col(gSvc, "disp", "显示名", 230, false);
            Col(gSvc, "kind", "类型", 70, false);
            Col(gSvc, "start", "启动", 70, false);
            Col(gSvc, "sig", "签名", 60, false);
            Col(gSvc, "path", "路径", 400, true);
            Col(gSvc, "risk", "标记", 110, false);
            Btn(bar, "刷新", delegate { FillSvc(); }, false);
            Btn(bar, "停止选中", delegate { SvcStop(); }, false);
            Btn(bar, "禁用选中", delegate { SvcDisable(); }, false);
            Btn(bar, "打开位置", delegate { SvcReveal(); }, false);
            FillSvc();
        }

        void FillSvc()
        {
            SetStatus("读服务列表…");
            Bg(delegate
            {
                List<SvcItem> ls = Svc.All();
                UI(delegate
                {
                    svcList = ls;
                    gSvc.Rows.Clear();
                    int nBad = 0, nSys = 0;
                    foreach (SvcItem it in ls)
                    {
                        int idx = gSvc.Rows.Add(it.Name, it.Display, it.Kind, it.StartLabel, it.Sig, it.Path, it.Risk);
                        DataGridViewRow r = gSvc.Rows[idx];
                        Color fg = TXT, bg = GRID;
                        if (it.Risk.Length > 0) { fg = RED; bg = DANGERBG; nBad++; }
                        else if (it.System) { fg = DIM; nSys++; }
                        r.DefaultCellStyle.ForeColor = fg;
                        r.DefaultCellStyle.BackColor = bg;
                        r.DefaultCellStyle.SelectionForeColor = fg;
                        r.DefaultCellStyle.SelectionBackColor = SELROW;
                        r.Tag = it;
                        if (it.Path.Length > 0) foreach (DataGridViewCell c in r.Cells) c.ToolTipText = it.Path;
                    }
                    SetStatus("服务与驱动 " + ls.Count + " 项：系统 " + nSys + " / 标红 " + nBad);
                    Core.Log("服务列表 " + ls.Count + " 项，标红 " + nBad);
                });
            });
        }

        SvcItem SelSvc()
        {
            if (gSvc == null || gSvc.SelectedRows.Count == 0) { SetStatus("先选中一行"); return null; }
            return gSvc.SelectedRows[0].Tag as SvcItem;
        }

        void SvcStop()
        {
            SvcItem it = SelSvc();
            if (it == null) return;
            if (MessageBox.Show("停止服务 " + it.Name + "？\r\n" + it.Display, Core.APP,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            string r = Svc.Stop(it.Name);
            Core.Log("停服务 " + it.Name + " " + r);
            SetStatus(r);
            FillSvc();
        }

        void SvcDisable()
        {
            SvcItem it = SelSvc();
            if (it == null) return;
            if (MessageBox.Show("把 " + it.Name + " 设为禁用？下次开机不再拉起。\r\n" + it.Display, Core.APP,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            string r = Svc.Disable(it.Name);
            Core.Log("禁用服务 " + it.Name + " " + r);
            SetStatus(r);
            FillSvc();
        }

        void SvcReveal()
        {
            SvcItem it = SelSvc();
            if (it == null) return;
            if (it.Path.Length == 0 || !File.Exists(it.Path)) { SetStatus("文件不存在，没法定位"); return; }
            try { Process.Start("explorer.exe", "/select,\"" + it.Path + "\""); }
            catch { }
        }
    }
}




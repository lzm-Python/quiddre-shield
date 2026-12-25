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
        // ---------- 各页 ----------
        void BuildPages()
        {
            BuildCheck();
            BuildGuard();
            BuildMem();
            BuildHang();
            BuildMap();
            BuildJunk();
            BuildDeep();
            BuildBig();
            BuildDup();
            BuildMove();
            BuildScan();
            BuildOcc();
            BuildSvc();
            BuildEnv();
            BuildLog();
        }

        DataGridView gGuard;
        void BuildGuard()
        {
            Panel pg = NewPage("guard");
            Header(pg, "自启守卫", "注册表 Run/RunOnce、启动文件夹、计划任务、自动启动的服务四处一起看；新写入的当场弹窗，选中的可撤销");
            Panel bar; Panel body = Body(pg, out bar);
            gGuard = Grid(body);
            Col(gGuard, "src", "来源", 96, false);
            Col(gGuard, "name", "名称", 215, false);
            Col(gGuard, "cmd", "内容", 360, true);
            Col(gGuard, "tgt", "落地目标", 265, true);
            Col(gGuard, "st", "状态", 80, false);
            Btn(bar, "刷新", delegate { FillGuard(); }, false);
            Btn(bar, "监控开/关", delegate { Core.Monitor = !Core.Monitor; Core.SaveCfg(); SetStatus(Core.Monitor ? "监控已开" : "监控已关"); }, false);
            Btn(bar, "撤销选中", delegate { RevokeGuard(); }, false);
            Btn(bar, "白名单清空", delegate { Core.White.Clear(); Core.SaveCfg(); SetStatus("白名单已清空"); }, false);
            FillGuard();
        }

        void FillGuard()
        {
            SetStatus("正在读自启项…");
            Bg(delegate
            {
                List<AutoItem> its = Guard.All();
                UI(delegate
                {
                    gGuard.Rows.Clear();
                    int nRun = 0, nStart = 0, nTask = 0, nSvc = 0, nBad = 0;
                    foreach (AutoItem a in its)
                    {
                        int idx = gGuard.Rows.Add(a.Src, a.Name, a.Cmd, a.Target, a.State);
                        DataGridViewRow r = gGuard.Rows[idx];
                        r.Tag = a;
                        Color fg = TXT, bg = GRID;
                        if (a.State == "文件缺失") { fg = RED; bg = DANGERBG; nBad++; }
                        else if (a.Sys) fg = DIM;
                        r.DefaultCellStyle.ForeColor = fg;
                        r.DefaultCellStyle.BackColor = bg;
                        r.DefaultCellStyle.SelectionForeColor = fg;
                        r.DefaultCellStyle.SelectionBackColor = SELROW;
                        foreach (DataGridViewCell c in r.Cells) c.ToolTipText = a.Cmd + "\r\n" + a.Extra;
                        if (a.Kind == "run") nRun++;
                        else if (a.Kind == "startup") nStart++;
                        else if (a.Kind == "task") nTask++;
                        else nSvc++;
                    }
                    SetStatus("自启 " + its.Count + " 项：注册表 " + nRun + " / 启动夹 " + nStart + " / 计划任务 " + nTask
                        + " / 服务 " + nSvc + (nBad > 0 ? "   落地缺失 " + nBad : "")
                        + "   监控" + (Core.Monitor ? "开" : "关") + "   白名单 " + Core.White.Count);
                });
            });
        }

        void RevokeGuard()
        {
            if (gGuard.SelectedRows.Count == 0) { SetStatus("先选一行"); return; }
            AutoItem a = gGuard.SelectedRows[0].Tag as AutoItem;
            if (a == null) return;
            string tip = a.Kind == "svc" ? "把这个服务改成禁用？下一次开机不再拉起。\r\n"
                : (a.Kind == "task" ? "禁用这个计划任务？\r\n" : "删除这条自启？\r\n");
            if (MessageBox.Show(tip + a.Src + "    " + a.Name, Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            string msg = Guard.Disable(a);
            Core.Log(msg);
            SetStatus(msg);
            FillGuard();
        }

        DataGridView gMem;
        List<Core.Proc> memSel = new List<Core.Proc>();
        Pill bKill;
        static bool memRepoll = false;



        static Bitmap MkDot(Color c)
        {
            Bitmap b = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush br = new SolidBrush(c)) g.FillEllipse(br, 3, 3, 10, 10);
            }
            return b;
        }

        static Bitmap MkTri(Color c)
        {
            Bitmap b = new Bitmap(16, 16);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                PointF[] pts = new PointF[] { new PointF(8, 2), new PointF(14, 13), new PointF(2, 13) };
                using (SolidBrush br = new SolidBrush(c)) g.FillPolygon(br, pts);
            }
            return b;
        }

        static bool IsCoreName(string n)
        {
            string l = n.ToLower();
            return l == "memory compression" || l == "secure system";
        }

        static string ProcPath(int pid)
        {
            try
            {
                Process p = Process.GetProcessById(pid);
                string s = p.MainModule.FileName;
                p.Dispose();
                return s;
            }
            catch { return ""; }
        }

        static bool Suspect(string path)
        {
            if (path.Length == 0) return false;
            string lp = path.ToLower();
            return lp.Contains("\\temp\\") || lp.Contains("\\downloads\\") || lp.Contains("\\users\\public\\")
                || lp.Contains("\\appdata\\local\\temp\\") || lp.Contains("\\$recycle.bin");
        }

        void BuildMem()
        {
            Panel pg = NewPage("mem");
            Header(pg, "内存", "对标资源监视器：硬错误/提交/工作集/可共享/专用，按专用降序；悬停看路径，核心灰字禁强杀");
            Panel bar; Panel body = Body(pg, out bar);
            gMem = Grid(body);
            DataGridViewImageColumn ic = new DataGridViewImageColumn();
            ic.Name = "ic";
            ic.HeaderText = "";
            ic.Width = 22;
            ic.ImageLayout = DataGridViewImageCellLayout.Zoom;
            ic.SortMode = DataGridViewColumnSortMode.NotSortable;
            gMem.Columns.Add(ic);
            Col(gMem, "pid", "PID", 64, false);
            Col(gMem, "name", "进程", 160, false);
            Col(gMem, "hard", "硬错误/s", 78, false);
            Col(gMem, "cm", "提交 MB", 86, false);
            Col(gMem, "ws", "工作集 MB", 92, false);
            Col(gMem, "sh", "可共享 MB", 92, false);
            Col(gMem, "pv", "专用 MB", 84, false);
            Col(gMem, "tag", "判定", 62, false);
            gMem.ShowCellToolTips = true;
            Btn(bar, "刷新", delegate { FillMem(); }, false);
            Btn(bar, "压内存", delegate { TrimMem(); }, true);
            bKill = Btn(bar, "强杀", delegate { KillProc(); }, false);
            bKill.Enabled = false;
            bKill.Kind = 2;
            Btn(bar, "停止", delegate { stopFlag = true; SetStatus("已请求停止"); }, false);
            Btn(bar, "只清后台", delegate { TrimBack(); }, false);
            gMem.SelectionChanged += delegate { SyncKill(); };
            FillMem();
        }

        static string MB(long kb)
        {
            if (kb <= 0) return "0";
            return (kb / 1024.0).ToString("0.0");
        }

        void FillMem()
        {
            int keepPid = -1;
            if (gMem.SelectedRows.Count > 0) keepPid = Convert.ToInt32(gMem.SelectedRows[0].Cells[1].Value);
            gMem.Rows.Clear();
            memProcs = Core.Procs();
            Dictionary<int, MemInfo.Row> mm = MemInfo.Snapshot();
            long totCm = 0, totWs = 0;
            bool hasRate = false;
            foreach (Core.Proc p in memProcs)
            {
                MemInfo.Row m;
                if (mm.TryGetValue(p.Pid, out m))
                {
                    p.Mb = m.WsKb / 1024.0;
                    totCm += m.CommitKb;
                    totWs += m.WsKb;
                    if (m.HardPerSec >= 0) hasRate = true;
                }
            }
            memProcs.Sort(delegate(Core.Proc a, Core.Proc b)
            {
                MemInfo.Row ma, mb;
                long pa = mm.TryGetValue(a.Pid, out ma) ? ma.PrivKb : 0;
                long pb = mm.TryGetValue(b.Pid, out mb) ? mb.PrivKb : 0;
                return pb.CompareTo(pa);
            });
            int nCore = 0, nApp = 0, nBad = 0;
            foreach (Core.Proc p in memProcs)
            {
                string path = "";
                string tag;
                Bitmap icon;
                Color fg, bg;
                if (p.Crit || IsCoreName(p.Name))
                {
                    tag = "核心"; icon = IC_CORE;
                    fg = DIM; bg = GRID;
                    nCore++;
                }
                else
                {
                    if (p.Mb >= 30) path = ProcPath(p.Pid);
                    bool sus = Suspect(path);
                    if (sus || p.Mb >= 300)
                    {
                        tag = sus ? "可疑" : "高占用"; icon = IC_BAD;
                        fg = RED; bg = DANGERBG;
                        nBad++;
                    }
                    else
                    {
                        tag = "普通"; icon = IC_APP;
                        fg = TXT; bg = GRID;
                        nApp++;
                    }
                }
                MemInfo.Row m;
                string hard = "—", cm = "—", ws = "—", sh = "—", pv = "—";
                if (mm.TryGetValue(p.Pid, out m))
                {
                    cm = MB(m.CommitKb); ws = MB(m.WsKb); sh = MB(m.ShareKb); pv = MB(m.PrivKb);
                    if (m.HardPerSec >= 0) hard = m.HardPerSec.ToString();
                }
                int idx = gMem.Rows.Add(icon, p.Pid.ToString(), p.Name, hard, cm, ws, sh, pv, tag);
                DataGridViewRow r = gMem.Rows[idx];
                if (path.Length > 0) foreach (DataGridViewCell c in r.Cells) c.ToolTipText = path;
                r.DefaultCellStyle.ForeColor = fg;
                r.DefaultCellStyle.BackColor = bg;
                r.DefaultCellStyle.SelectionForeColor = fg;
                r.DefaultCellStyle.SelectionBackColor = SELROW;
                r.Tag = p;
            }
            if (keepPid > 0)
            {
                foreach (DataGridViewRow r in gMem.Rows)
                    if (Convert.ToInt32(r.Cells[1].Value) == keepPid) { r.Selected = true; break; }
            }
            SyncKill();
            SetStatus("进程 " + memProcs.Count + "：核心 " + nCore + " / 普通 " + nApp + " / 警告 " + nBad
                + "   提交合计 " + Core.Fmt(totCm * 1024) + " / 工作集合计 " + Core.Fmt(totWs * 1024));
            if (!hasRate && !memRepoll)
            {
                memRepoll = true;
                System.Windows.Forms.Timer t = new System.Windows.Forms.Timer();
                t.Interval = 1200;
                t.Tick += delegate { t.Stop(); t.Dispose(); memRepoll = false; FillMem(); };
                t.Start();
            }
        }

        void SyncKill()
        {
            if (bKill == null) return;
            bool core = false;
            bool any = gMem.SelectedRows.Count > 0;
            foreach (DataGridViewRow r in gMem.SelectedRows)
            {
                Core.Proc p = r.Tag as Core.Proc;
                if (p != null && (p.Crit || IsCoreName(p.Name))) core = true;
            }
            bool on = any && !core;
            bKill.Enabled = on;
            bKill.Invalidate();
        }

        void KillProc()
        {
            if (gMem.SelectedRows.Count == 0) { SetStatus("先选中一行"); return; }
            DataGridViewRow r = gMem.SelectedRows[0];
            Core.Proc p = r.Tag as Core.Proc;
            if (p == null) return;
            if (p.Crit || IsCoreName(p.Name)) { SetStatus("核心进程不允许强杀：" + p.Name); return; }
            if (MessageBox.Show("强制结束 " + p.Name + " (" + p.Pid + ")？未保存的数据会丢。", Core.APP,
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            bool ok = false;
            try
            {
                Process pr = Process.GetProcessById(p.Pid);
                pr.Kill();
                ok = pr.WaitForExit(5000);
                pr.Dispose();
            }
            catch { }
            Core.Log("强杀 " + p.Name + " " + p.Pid + " " + (ok ? "成功" : "失败"));
            SetStatus(ok ? "已强杀 " + p.Name : "强杀失败，可能需要管理员");
            FillMem();
        }

        void TrimMem()
        {
            List<Core.Proc> sel = new List<Core.Proc>();
            foreach (DataGridViewRow r in gMem.SelectedRows)
            {
                int pid = Convert.ToInt32(r.Cells[1].Value);
                foreach (Core.Proc p in memProcs) if (p.Pid == pid) sel.Add(p);
            }
            if (sel.Count == 0)
            {
                foreach (Core.Proc p in memProcs) if (!p.Crit && p.Mb >= Core.MinWsMb) sel.Add(p);
            }
            if (sel.Count == 0) { SetStatus("没有可压的进程"); return; }
            SetStatus("压 " + sel.Count + " 个进程…");
            Bg(delegate
            {
                double saved;
                int ok = Core.TrimMany(sel, out saved);
                Core.Log("压内存 " + ok + " 个，省 " + saved.ToString("0") + " MB");
                UI(delegate
                {
                    SetStatus("压了 " + ok + " 个，回收 " + saved.ToString("0") + " MB");
                    FillMem();
                });
            });
        }

        void TrimBack()
        {
            List<Core.Proc> sel = new List<Core.Proc>();
            foreach (Core.Proc p in memProcs) if (!p.Crit && p.Mb >= 30) sel.Add(p);
            if (sel.Count == 0) { SetStatus("没有可压的后台进程"); return; }
            SetStatus("压 " + sel.Count + " 个后台进程…");
            Bg(delegate
            {
                double saved;
                int ok = Core.TrimMany(sel, out saved);
                UI(delegate
                {
                    SetStatus("后台压了 " + ok + " 个，回收 " + saved.ToString("0") + " MB");
                    FillMem();
                });
            });
        }

        DataGridView gHang;
        List<HungWin> hangList = new List<HungWin>();
        void BuildHang()
        {
            Panel pg = NewPage("hang");
            Header(pg, "未响应", "枚举可见窗口，用 IsHungAppWindow 找出卡死的窗，可结束选中进程");
            Panel bar; Panel body = Body(pg, out bar);
            gHang = Grid(body);
            Col(gHang, "pid", "PID", 80, false);
            Col(gHang, "proc", "进程", 200, false);
            Col(gHang, "title", "窗口标题", 500, true);
            Btn(bar, "扫描", delegate
            {
                SetStatus("枚举窗口…");
                Bg(delegate
                {
                    List<HungWin> ls = Hung.Windows();
                    UI(delegate
                    {
                        hangList = ls;
                        gHang.Rows.Clear();
                        foreach (HungWin w in ls) Row(gHang, w.Pid.ToString(), w.Proc, w.Title);
                        SetStatus("未响应窗口 " + ls.Count + " 个");
                    });
                });
            }, false);
            Btn(bar, "结束选中", delegate { KillHang(); }, false);
            SetStatus("点扫描开始");
        }

        void KillHang()
        {
            if (gHang.SelectedRows.Count == 0) { SetStatus("先选中一行"); return; }
            int pid = Convert.ToInt32(gHang.SelectedRows[0].Cells[0].Value);
            string nm = Convert.ToString(gHang.SelectedRows[0].Cells[1].Value);
            if (MessageBox.Show("结束进程 " + nm + " (" + pid + ")？", Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            bool ok = Hung.Kill(pid);
            Core.Log("结束 " + nm + " " + pid + " " + (ok ? "成功" : "失败"));
            SetStatus(ok ? "已结束 " + nm : "结束失败，可能需要管理员");
        }

        int mapOffX = 0, mapOffY = 0;
        int mapContentW = 0, mapContentH = 0;
        int mapSX = 0, mapSY = 0, mapOX = 0, mapOY = 0;
        bool mapDrag = false, mapMoved = false;

        void BuildMap()
        {
            Panel pg = NewPage("map");
            Header(pg, "空间地图", "面积等于字节；按住左键拖动可看到视口外的区域，左键点块钻进下一层，右键退回上一级");
            Panel bar; Panel body = Body(pg, out bar);
            cvs = new DBPanel();
            cvs.Dock = DockStyle.Fill;
            cvs.BackColor = GRID;
            cvs.Paint += MapPaint;
            cvs.MouseClick += MapClick;
            cvs.MouseDown += MapDown;
            cvs.MouseMove += MapMove;
            cvs.MouseUp += MapUp;
            cvs.Cursor = Cursors.Hand;
            cvs.Resize += delegate { if (mapCur != null) Redraw(); RoundGrid(cvs, 12); };
            cvs.Paint += delegate(object s, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Theme.P.Stroke2))
                    using (GraphicsPath gp = Draw.Round(new Rectangle(0, 0, cvs.Width - 1, cvs.Height - 1), 12))
                        e.Graphics.DrawPath(pen, gp);
            };
            body.Controls.Add(cvs);
            RoundGrid(cvs, 12);
            mapInfo = new Label();
            mapInfo.Dock = DockStyle.Bottom;
            mapInfo.Height = 24;
            mapInfo.BackColor = Color.Transparent;
            mapInfo.ForeColor = DIM;
            mapInfo.TextAlign = ContentAlignment.MiddleLeft;
            body.Controls.Add(mapInfo);
            mapInfo.BringToFront();
            Btn(bar, "扫描全盘", delegate { ScanMap(null); }, true);
            Btn(bar, "全量重扫", delegate { ScanMap("full"); }, false);
            Btn(bar, "返回上级", delegate
            {
                if (mapStack.Count > 0) { mapCur = mapStack.Pop(); mapOffX = 0; mapOffY = 0; Redraw(); }
                else SetStatus("已在顶层");
            }, false);
            Btn(bar, "复位视图", delegate { mapOffX = 0; mapOffY = 0; ClampMap(); cvs.Invalidate(); }, false);
            Btn(bar, "停止", delegate { stopFlag = true; SetStatus("已请求停止"); }, false);
        }

        void MapDown(object s, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            mapDrag = true;
            mapMoved = false;
            mapSX = e.X; mapSY = e.Y;
            mapOX = mapOffX; mapOY = mapOffY;
            cvs.Cursor = Cursors.SizeAll;
        }

        void MapMove(object s, MouseEventArgs e)
        {
            if (!mapDrag) return;
            int dx = e.X - mapSX;
            int dy = e.Y - mapSY;
            if (Math.Abs(dx) > 3 || Math.Abs(dy) > 3) mapMoved = true;
            mapOffX = mapOX + dx;
            mapOffY = mapOY + dy;
            ClampMap();
            cvs.Invalidate();
        }

        void MapUp(object s, MouseEventArgs e)
        {
            mapDrag = false;
            cvs.Cursor = Cursors.Hand;
        }

        void ClampMap()
        {
            int vw = cvs.ClientSize.Width, vh = cvs.ClientSize.Height;
            if (mapContentW <= vw) mapOffX = 0;
            else
            {
                if (mapOffX > 0) mapOffX = 0;
                if (mapOffX < vw - mapContentW) mapOffX = vw - mapContentW;
            }
            if (mapContentH <= vh) mapOffY = 0;
            else
            {
                if (mapOffY > 0) mapOffY = 0;
                if (mapOffY < vh - mapContentH) mapOffY = vh - mapContentH;
            }
        }

        // 一层里只有一个大块时自动钻进去，最多两层，免得画出来一整屏同色
        static Node AutoIn(Node root, List<Node> stack)
        {
            Node cur = root;
            for (int i = 0; i < 2; i++)
            {
                if (cur == null || cur.Kids.Count == 0) break;
                Node big = cur.Kids[0];
                long total = 0;
                foreach (Node k in cur.Kids) { total += k.Size; if (k.Size > big.Size) big = k; }
                double share = total > 0 ? (double)big.Size / total : 0;
                if (cur.Kids.Count > 1 && share < 0.9) break;
                stack.Add(cur);
                cur = big;
            }
            return cur;
        }

        void ScanMap(string mode)
        {
            List<string> roots = Core.Drives();
            bool full = mode == "full";
            if (full) foreach (string r in roots) MapCache.Drop(r);
            SetStatus((full ? "全量重扫 " : "扫描盘 ") + string.Join(" ", roots.ToArray()) + "…");
            Bg(delegate
            {
                long files;
                Node root = Map.ScanRoots(roots,
                    delegate (long n)
                    {
                        UI(delegate
                        {
                            SetStatus(full ? ("已扫 " + n + " 个文件")
                                : ("已扫 " + n + " 个文件   有缓存时直接复用未变的目录"));
                        });
                    },
                    Stopped, out files,
                    delegate (Node part)
                    {
                        UI(delegate
                        {
                            bool first = mapRoot == null;
                            mapRoot = part;
                            if (first)
                            {
                                List<Node> sk = new List<Node>();
                                mapCur = AutoIn(part, sk);
                                mapStack.Clear();
                                foreach (Node q in sk) mapStack.Push(q);
                            }
                            Redraw();
                        });
                    });
                UI(delegate
                {
                    mapRoot = root;
                    List<Node> sk2 = new List<Node>();
                    mapCur = AutoIn(root, sk2);
                    mapStack.Clear();
                    foreach (Node q in sk2) mapStack.Push(q);
                    Redraw();
                    Core.Log("空间地图 " + files + " 个文件 " + Core.Fmt((long)root.Size) + (full ? " 全量重扫" : ""));
                });
            });
        }

        void Redraw()
        {
            mapBlocks.Clear();
            int vw = cvs.ClientSize.Width, vh = cvs.ClientSize.Height;
            mapContentW = Math.Max(vw, 300) * 3 / 2;
            mapContentH = Math.Max(vh, 200) * 3 / 2;
            ClampMap();
            if (mapCur != null && vw > 0)
            {
                List<Node> kids = Map.BlocksOf(mapCur);
                mapBlocks = Map.Layout(kids, 0, 0, mapContentW, mapContentH);
            }
            cvs.Invalidate();
            if (mapCur == null) mapInfo.Text = "还没扫描   按住左键可拖动";
            else
                mapInfo.Text = mapCur.Name + "   " + Core.Fmt((long)mapCur.Size) + "   块 " + mapBlocks.Count
                    + (mapCur.IsFile ? "   文件" : "")
                    + "   画布 " + mapContentW + "×" + mapContentH + "   按住左键拖动平移";
        }

        void MapPaint(object s, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (mapCur == null)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (Font f1 = new Font("Microsoft YaHei UI", 12))
                using (Font f2 = new Font("Microsoft YaHei UI", 9))
                using (SolidBrush b1 = new SolidBrush(Theme.P.Dim))
                using (SolidBrush b2 = new SolidBrush(Theme.P.Weak))
                {
                    string a = "尚未扫描";
                    string b = "点左上「扫描全盘」，按字节看整盘占用；之后左键点块钻进下一层，右键退回上一级";
                    SizeF sa = g.MeasureString(a, f1);
                    SizeF sb = g.MeasureString(b, f2);
                    g.DrawString(a, f1, b1, (cvs.Width - sa.Width) / 2, cvs.Height / 2 - 30);
                    g.DrawString(b, f2, b2, (cvs.Width - sb.Width) / 2, cvs.Height / 2 + 2);
                }
            }
            g.TranslateTransform(mapOffX, mapOffY);
            using (Font f = new Font("Microsoft YaHei UI", 8))
            using (SolidBrush t = new SolidBrush(TXT))
            {
                foreach (Block b in mapBlocks)
                {
                    Color c = Map.ColorOf(b.Node);
                    using (SolidBrush br = new SolidBrush(c)) g.FillRectangle(br, b.X, b.Y, b.W - 2, b.H - 2);
                    string nm = b.Node.Name;
                    if (!b.Node.IsFile) { int sl = nm.LastIndexOf('\\'); if (sl >= 0 && sl < nm.Length - 1) nm = nm.Substring(sl + 1); }
                    if (b.W > 70 && b.H > 26)
                        g.DrawString(Core.Fmt(b.Node.Size) + "  " + nm, f, t, b.X + 5, b.Y + 4);
                }
            }
        }

        void MapClick(object s, MouseEventArgs e)
        {
            bool dragged = mapMoved;
            mapMoved = false;
            if (dragged) return;
            if (e.Button == MouseButtons.Right)
            {
                if (mapStack.Count > 0) { mapCur = mapStack.Pop(); Redraw(); }
                return;
            }
            int mx = e.X - mapOffX;
            int my = e.Y - mapOffY;
            foreach (Block b in mapBlocks)
            {
                if (mx >= b.X && mx <= b.X + b.W && my >= b.Y && my <= b.Y + b.H)
                {
                    if (b.Node.IsFile)
                    {
                        try { Process.Start("explorer.exe", "/select,\"" + b.Node.Path + "\""); } catch { }
                    }
                    else if (b.Node.Kids.Count > 0)
                    {
                        mapStack.Push(mapCur);
                        mapCur = b.Node;
                        mapOffX = 0; mapOffY = 0;
                        Redraw();
                    }
                    return;
                }
            }
        }

        DataGridView gJunk;
        List<string[]> junkRows = new List<string[]>();
        void BuildJunk()
        {
            Panel pg = NewPage("junk");
            Header(pg, "垃圾清理", "只清一天前的临时文件、浏览器缓存、崩溃转储、更新缓存；各盘回收站整盘清空");
            Panel bar; Panel body = Body(pg, out bar);
            gJunk = Grid(body);
            Col(gJunk, "n", "项目", 220, false);
            Col(gJunk, "p", "路径", 420, true);
            Col(gJunk, "sz", "可清", 110, false);
            Col(gJunk, "cnt", "文件数", 90, false);
            Btn(bar, "扫描", delegate { ScanJunk(); }, false);
            Btn(bar, "清理选中", delegate { CleanJunk(false); }, true);
            Btn(bar, "扫描并清理", delegate { CleanJunk(true); }, false);
            Btn(bar, "清回收站", delegate { ClearBins(); }, false);
        }

        void ScanJunk()
        {
            SetStatus("扫描临时文件…");
            Bg(delegate
            {
                List<string[]> tb = Core.CleanTable();
                List<string[]> rows = new List<string[]>();
                long tot = 0;
                foreach (string[] t in tb)
                {
                    if (t[1].Length == 0) continue;
                    long[] r = Core.CleanDir(t[1], 1, false, Stopped);
                    tot += r[0];
                    rows.Add(new string[] { t[0], t[1], Core.Fmt(r[0]), r[2].ToString() });
                }
                UI(delegate
                {
                    junkRows = rows;
                    gJunk.Rows.Clear();
                    foreach (string[] r in rows) gJunk.Rows.Add(r);
                    SetStatus("可清 " + Core.Fmt(tot) + "，共 " + rows.Count + " 项");
                });
            });
        }

        void CleanJunk(bool auto)
        {
            bool all = true;
            if (!auto)
            {
                all = gJunk.SelectedRows.Count == 0;
            }
            if (!auto && MessageBox.Show("清理选中的临时文件（一天前的）？", Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            List<string[]> todo = new List<string[]>();
            if (auto) todo = junkRows;
            else if (all) todo = junkRows;
            else
            {
                foreach (DataGridViewRow r in gJunk.SelectedRows)
                    todo.Add(new string[] { Convert.ToString(r.Cells[0].Value), Convert.ToString(r.Cells[1].Value), "", "" });
            }
            if (todo.Count == 0) { ScanJunk(); return; }
            SetStatus("清理中…");
            Bg(delegate
            {
                long freed = 0;
                foreach (string[] t in todo)
                {
                    if (Stopped()) break;
                    if (t[1].Length == 0) continue;
                    freed += Core.CleanDir(t[1], 1, true, Stopped)[3];
                    UI(delegate { SetStatus("清理 " + t[0] + "  已释放 " + Core.Fmt(freed)); });
                }
                Core.Log("垃圾清理 释放 " + Core.Fmt(freed));
                UI(delegate { SetStatus("清理完成，释放 " + Core.Fmt(freed)); ScanJunk(); });
            });
        }

        void ClearBins()
        {
            if (MessageBox.Show("清空 C 到 G 各盘的回收站？不可恢复。", Core.APP, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            SetStatus("清回收站…");
            Bg(delegate
            {
                foreach (string d in Core.Drives())
                {
                    Core.Run("powershell -NoProfile -Command \"Clear-RecycleBin -DriveLetter " + d.Substring(0, 1) + " -Force -ErrorAction SilentlyContinue\"", 60000, true);
                    UI(delegate { SetStatus("清了 " + d + " 回收站"); });
                }
                Core.Log("清空回收站");
                UI(delegate { SetStatus("回收站已清"); });
            });
        }

        DataGridView gDeep;
    }
}


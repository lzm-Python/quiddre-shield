using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace QS
{
    public class DeepItem
    {
        public string Key;
        public string Name;
        public string Kind;      // dir / file / fileglob / hard / cmd / info
        public List<string> Targets = new List<string>();
        public List<string> Extra = new List<string>();
        public string Cmd;
        public int Level;        // 1 安全 2 需管理员 3 谨慎 9 只读
        public string Note;
        public long Size = -1;
        public long Files = -1;
        public int Hits;
    }

    public static class Deep
    {
        public static string W = Environment.GetEnvironmentVariable("windir") ?? @"C:\Windows";
        public static string LA = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        public static string AD = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        public static string DOC = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        public static string PF = Environment.GetEnvironmentVariable("ProgramFiles") ?? @"C:\Program Files";
        public static string PF86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? @"C:\Program Files (x86)";

        public static List<DeepItem> Items()
        {
            List<DeepItem> L = new List<DeepItem>();

            DeepItem a = New("winold", "旧版 Windows 残留", "hard", 2, "整个目录删掉，之后就回退不了旧系统");
            a.Targets.Add(W + ".old");
            a.Targets.Add(@"C:\$WINDOWS.~BT");
            a.Targets.Add(@"C:\$WINDOWS.~WS");
            L.Add(a);

            DeepItem b = New("upd", "Windows 更新安装缓存", "dir", 2, "正在下载或安装更新时不要清");
            b.Targets.Add(Path.Combine(W, @"SoftwareDistribution\Download"));
            L.Add(b);

            DeepItem c = New("dmp", "系统内存转储", "file", 1, "蓝屏分析用的，平时没用");
            c.Targets.Add(Path.Combine(W, "MEMORY.DMP"));
            L.Add(c);

            DeepItem d = New("cbs", "组件安装旧日志", "fileglob", 1, "只删历史日志，当前日志在写不动它");
            d.Targets.Add(Path.Combine(W, @"Logs\CBS\CbsPersist*.log"));
            L.Add(d);

            DeepItem e = New("wer", "错误报告归档", "dir", 1, "崩溃报告，清完不再占用");
            e.Targets.Add(@"C:\ProgramData\Microsoft\Windows\WER\ReportArchive");
            e.Targets.Add(@"C:\ProgramData\Microsoft\Windows\WER\ReportQueue");
            L.Add(e);

            DeepItem f = New("thumb", "缩略图与图标缓存", "fileglob", 2, "删完要重启资源管理器才会重建");
            f.Targets.Add(Path.Combine(LA, @"Microsoft\Windows\Explorer\thumbcache_*.db"));
            f.Targets.Add(Path.Combine(LA, @"Microsoft\Windows\Explorer\iconcache_*.db"));
            L.Add(f);

            DeepItem g = New("chrome", "Chrome 各账号缓存", "dir", 1, "只清缓存，书签和登录状态不动");
            g.Targets.Add(Path.Combine(LA, @"Google\Chrome\User Data\*\Cache"));
            g.Targets.Add(Path.Combine(LA, @"Google\Chrome\User Data\*\Code Cache"));
            g.Targets.Add(Path.Combine(LA, @"Google\Chrome\User Data\*\GPUCache"));
            L.Add(g);

            DeepItem h = New("edge", "Edge 各账号缓存", "dir", 1, "");
            h.Targets.Add(Path.Combine(LA, @"Microsoft\Edge\User Data\*\Cache"));
            h.Targets.Add(Path.Combine(LA, @"Microsoft\Edge\User Data\*\Code Cache"));
            h.Targets.Add(Path.Combine(LA, @"Microsoft\Edge\User Data\*\GPUCache"));
            L.Add(h);

            DeepItem i = New("office", "Office 文件缓存", "dir", 1, "");
            i.Targets.Add(Path.Combine(LA, @"Microsoft\Office\16.0\OfficeFileCache"));
            L.Add(i);

            DeepItem j = New("adobe", "Adobe 媒体缓存", "dir", 1, "剪辑软件重新生成，不影响工程");
            j.Targets.Add(Path.Combine(AD, @"Adobe\Common\Media Cache"));
            j.Targets.Add(Path.Combine(AD, @"Adobe\Common\Media Cache Files"));
            L.Add(j);

            DeepItem k = New("jianying", "剪映缓存", "dir", 1, "草稿不动，只清缓存");
            k.Targets.Add(Path.Combine(LA, @"JianyingPro\User Data\Cache"));
            k.Targets.Add(Path.Combine(LA, @"JianyingPro\User Data\Cache\effect"));
            k.Targets.Add(Path.Combine(LA, @"JianyingPro\User Data\Cache\audio"));
            L.Add(k);

            DeepItem l = New("steam", "Steam 着色器与下载缓存", "dir", 1, "已验证游戏文件不受影响");
            l.Targets.Add(Path.Combine(PF86, @"Steam\steamapps\shadercache"));
            l.Targets.Add(Path.Combine(PF86, @"Steam\steamapps\depotcache"));
            l.Targets.Add(Path.Combine(PF, @"Steam\steamapps\shadercache"));
            l.Targets.Add(Path.Combine(PF, @"Steam\steamapps\depotcache"));
            L.Add(l);

            DeepItem m = New("wechat", "微信聊天缓存（图片视频）", "dir", 3, "有聊天记录里的图片视频，删了聊天里点开就没图");
            m.Targets.Add(Path.Combine(DOC, @"WeChat Files\*\FileStorage\Cache"));
            m.Targets.Add(Path.Combine(DOC, @"WeChat Files\*\FileStorage\Image"));
            m.Targets.Add(Path.Combine(DOC, @"WeChat Files\*\FileStorage\Video"));
            m.Targets.Add(Path.Combine(DOC, @"xwechat_files\*\cache"));
            m.Targets.Add(Path.Combine(DOC, @"xwechat_files\*\msg\attach"));
            L.Add(m);

            DeepItem n = New("dism", "组件存储瘦身（DISM）", "cmd", 2, "跑几分钟，删的是被新版本取代的旧组件");
            n.Cmd = "dism /online /cleanup-image /startcomponentcleanup";
            L.Add(n);

            DeepItem o = New("hiber", "关闭休眠文件", "cmd", 2, "休眠文件等于内存大小，关掉功能才能删，可再开回来");
            o.Cmd = "powercfg /h off";
            o.Extra.Add(Path.Combine(W, "hiberfil.sys"));
            L.Add(o);

            DeepItem q = New("vss", "系统还原点（只查看）", "info", 9, "这里不删，要删自己去系统保护里操作");
            q.Cmd = "vssadmin list shadows";
            L.Add(q);

            return L;
        }

        static DeepItem New(string k, string n, string kind, int lv, string note)
        {
            DeepItem d = new DeepItem();
            d.Key = k; d.Name = n; d.Kind = kind; d.Level = lv; d.Note = note;
            return d;
        }

        public static List<string> Expand(DeepItem it)
        {
            List<string> o = new List<string>();
            foreach (string t in it.Targets)
            {
                if (t.IndexOf('*') >= 0) ExpandSeg("", t.Split('\\'), 0, o);
                else if (File.Exists(t) || Directory.Exists(t)) o.Add(t);
            }
            return o;
        }

        static void ExpandSeg(string prefix, string[] segs, int i, List<string> o)
        {
            if (i >= segs.Length)
            {
                if (prefix.Length > 0 && (File.Exists(prefix) || Directory.Exists(prefix))) o.Add(prefix);
                return;
            }
            string s = segs[i];
            if (prefix.Length == 0)
            {
                ExpandSeg(s, segs, i + 1, o);
                return;
            }
            if (s == "*" || s.Contains("*"))
            {
                string pat = s;
                try
                {
                    foreach (string d in Directory.GetDirectories(prefix, pat)) ExpandSeg(d, segs, i + 1, o);
                }
                catch { }
                if (i == segs.Length - 1)
                {
                    try
                    {
                        foreach (string f in Directory.GetFiles(prefix, pat)) o.Add(f);
                    }
                    catch { }
                }
                return;
            }
            ExpandSeg(prefix + "\\" + s, segs, i + 1, o);
        }

        public static void Measure(DeepItem it, Func<bool> stop)
        {
            long tot = 0, cnt = 0;
            List<string> ps = Expand(it);
            it.Hits = ps.Count;
            foreach (string p in ps)
            {
                if (stop != null && stop()) break;
                if (Directory.Exists(p))
                {
                    long[] r = Core.CleanDir(p, 0, false, stop);
                    tot += r[1]; cnt += r[2];
                }
                else
                {
                    try { tot += new FileInfo(p).Length; cnt++; } catch { }
                }
            }
            foreach (string x in it.Extra)
            {
                try { if (File.Exists(x)) { tot += new FileInfo(x).Length; cnt++; } } catch { }
            }
            it.Size = tot; it.Files = cnt;
        }

        public static void Scan(List<DeepItem> items, Action<string> prog, Func<bool> stop)
        {
            foreach (DeepItem it in items)
            {
                if (stop != null && stop()) return;
                if (it.Kind == "info") continue;
                if (prog != null) prog(it.Name);
                Measure(it, stop);
            }
        }

        // 返回 释放字节, 说明
        public static long Clean(DeepItem it, Func<bool> stop, Action<string> prog)
        {
            if (it.Kind == "info") return 0;
            if (it.Kind == "cmd")
            {
                if (prog != null) prog("执行 " + it.Cmd);
                string outp = Core.Run(it.Cmd, 1800000, true);
                string[] tail = outp.Trim().Split(new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                if (tail.Length > 0) Core.Log("cmd " + it.Key + " -> " + tail[tail.Length - 1].Trim());
                return 0;
            }
            long freed = 0;
            foreach (string p in Expand(it))
            {
                if (stop != null && stop()) break;
                if (prog != null) prog("清 " + p);
                if (Directory.Exists(p))
                {
                    if (it.Kind == "hard") Core.Run("rd /s /q \"" + p + "\"", 1800000, true);
                    else freed += Core.CleanDir(p, 0, true, stop)[3];
                }
                else
                {
                    try { long sz = new FileInfo(p).Length; File.Delete(p); freed += sz; } catch { }
                }
            }
            foreach (string x in it.Extra)
            {
                try { if (File.Exists(x)) { long sz = new FileInfo(x).Length; File.Delete(x); freed += sz; } } catch { }
            }
            return freed;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace QS
{
    public static class Tools
    {
        public class Big
        {
            public long Size;
            public string Path;
        }

        public class DupGroup
        {
            public long Size;
            public List<string> Files = new List<string>();
        }

        public class MoveTarget
        {
            public string Label;
            public string Path;
            public long Size;
            public long Files;
            public string State;
        }

        static readonly string[] MOVABLE = { "WeChat Files", "xwechat_files", "Tencent Files" };
        static readonly string[] GUARD = { "wechat", "weixin", "wechatapp", "wechatweb", "qq", "qqprotect", "tim", "qqnt" };

        public static List<Big> BigFiles(List<string> roots, int minMb, int limit, Action<long> prog, Func<bool> stop)
        {
            long th = (long)minMb * 1048576;
            List<Big> o = new List<Big>();
            Core.Walk(roots, delegate(string p)
            {
                try
                {
                    long sz = new FileInfo(p).Length;
                    if (sz >= th)
                    {
                        Big b = new Big(); b.Size = sz; b.Path = p;
                        o.Add(b);
                    }
                }
                catch { }
            }, prog, stop);
            o.Sort(delegate(Big a, Big b) { return b.Size.CompareTo(a.Size); });
            if (o.Count > limit) o.RemoveRange(limit, o.Count - limit);
            return o;
        }

        public static string QuickHash(string p, long sz)
        {
            try
            {
                MemoryStream ms = new MemoryStream();
                if (sz > 131072)
                {
                    byte[] h2 = new byte[65536];
                    using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        ms.Write(h2, 0, f.Read(h2, 0, 65536));
                        f.Seek(-65536, SeekOrigin.End);
                        ms.Write(h2, 0, f.Read(h2, 0, 65536));
                    }
                }
                else
                {
                    byte[] h2 = new byte[65536];
                    using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        ms.Write(h2, 0, f.Read(h2, 0, 65536));
                }
                byte[] szb = Encoding.ASCII.GetBytes(sz.ToString());
                using (SHA1 h = SHA1.Create())
                {
                    MemoryStream all = new MemoryStream();
                    all.Write(szb, 0, szb.Length);
                    all.Write(ms.ToArray(), 0, (int)ms.Length);
                    return BitConverter.ToString(h.ComputeHash(all.ToArray())).Replace("-", "").ToLower();
                }
            }
            catch { return ""; }
        }

        public static string FullHash(string p, Func<bool> stop)
        {
            try
            {
                using (SHA1 h = SHA1.Create())
                using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] b = new byte[1048576];
                    long total = 0;
                    while (true)
                    {
                        if (stop != null && stop()) return "";
                        int n = f.Read(b, 0, b.Length);
                        if (n <= 0) break;
                        h.TransformBlock(b, 0, n, b, 0);
                        total += n;
                    }
                    h.TransformFinalBlock(b, 0, 0);
                    return BitConverter.ToString(h.Hash).Replace("-", "").ToLower();
                }
            }
            catch { return ""; }
        }

        public static List<DupGroup> DupScan(List<string> roots, int minMb, int limit, Action<long> prog, Func<bool> stop)
        {
            long th = (long)minMb * 1048576;
            Dictionary<long, List<string>> bySize = new Dictionary<long, List<string>>();
            Core.Walk(roots, delegate(string p)
            {
                try
                {
                    long sz = new FileInfo(p).Length;
                    if (sz < th) return;
                    if (!bySize.ContainsKey(sz)) bySize[sz] = new List<string>();
                    bySize[sz].Add(p);
                }
                catch { }
            }, prog, stop);

            Dictionary<string, List<string>> byQ = new Dictionary<string, List<string>>();
            foreach (KeyValuePair<long, List<string>> kv in bySize)
            {
                if (kv.Value.Count < 2) continue;
                foreach (string p in kv.Value)
                {
                    string k = kv.Key + "|" + QuickHash(p, kv.Key);
                    if (!byQ.ContainsKey(k)) byQ[k] = new List<string>();
                    byQ[k].Add(p);
                }
            }

            List<DupGroup> res = new List<DupGroup>();
            foreach (KeyValuePair<string, List<string>> kv in byQ)
            {
                if (kv.Value.Count < 2) continue;
                if (stop != null && stop()) break;
                Dictionary<string, List<string>> byF = new Dictionary<string, List<string>>();
                foreach (string p in kv.Value)
                {
                    string h = FullHash(p, stop);
                    if (h.Length == 0) continue;
                    if (!byF.ContainsKey(h)) byF[h] = new List<string>();
                    byF[h].Add(p);
                }
                foreach (KeyValuePair<string, List<string>> fv in byF)
                {
                    if (fv.Value.Count < 2) continue;
                    fv.Value.Sort(delegate(string a, string b)
                    {
                        try { return File.GetLastWriteTime(a).CompareTo(File.GetLastWriteTime(b)); }
                        catch { return 0; }
                    });
                    DupGroup g = new DupGroup();
                    g.Size = new FileInfo(fv.Value[0]).Length;
                    g.Files = fv.Value;
                    res.Add(g);
                }
            }
            res.Sort(delegate(DupGroup a, DupGroup b) { return b.Size.CompareTo(a.Size); });
            if (res.Count > limit) res.RemoveRange(limit, res.Count - limit);
            return res;
        }

        public static string Busy()
        {
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string n = p.ProcessName.ToLower();
                    foreach (string g in GUARD) if (n == g) return n + ".exe";
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            return "";
        }

        public static long[] FolderSize(string p, Func<bool> stop)
        {
            long[] r = new long[2];
            Stack<string> st = new Stack<string>();
            st.Push(p);
            while (st.Count > 0)
            {
                if (stop != null && stop()) break;
                string d = st.Pop();
                try { foreach (string s in Directory.GetDirectories(d)) st.Push(s); } catch { }
                try
                {
                    foreach (string f in Directory.GetFiles(d))
                    {
                        try { r[0] += new FileInfo(f).Length; r[1]++; } catch { }
                    }
                }
                catch { }
            }
            return r;
        }

        public static bool IsLink(string p)
        {
            try { return (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0; }
            catch { return false; }
        }

        public static List<MoveTarget> MoveTargets()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            List<MoveTarget> o = new List<MoveTarget>();
            string[][] set = { new string[] { "WeChat Files", "微信 3.x 记录" }, new string[] { "xwechat_files", "微信 4.x 记录" }, new string[] { "Tencent Files", "QQ 记录" } };
            foreach (string[] s in set)
            {
                string p = Path.Combine(docs, s[0]);
                if (!Directory.Exists(p)) continue;
                long[] fs = FolderSize(p, null);
                MoveTarget m = new MoveTarget();
                m.Label = s[1]; m.Path = p; m.Size = fs[0]; m.Files = fs[1];
                if (IsLink(p)) m.State = "已搬走(链接)";
                else if (Directory.Exists(p + "_qs_old")) m.State = "有备份待还原";
                else m.State = "本机";
                o.Add(m);
            }
            return o;
        }

        public static string SpareDrive()
        {
            foreach (string r in Core.Drives())
            {
                if (r.ToLower().StartsWith("c")) continue;
                try
                {
                    DriveInfo di = new DriveInfo(r);
                    if (di.AvailableFreeSpace > 1073741824L) return r;
                }
                catch { }
            }
            return "";
        }

        static bool Junction(string link, string target)
        {
            Core.Run("mklink /J \"" + Path.GetFullPath(link) + "\" \"" + Path.GetFullPath(target) + "\"", 30000, true);
            return Directory.Exists(link) && IsLink(link);
        }

        public static string Migrate(string src, string dstRoot, Action<string> prog, Func<bool> stop)
        {
            src = Path.GetFullPath(src);
            string house = Path.GetFullPath(dstRoot);
            string bn = Path.GetFileName(src.TrimEnd('\\'));
            bool okName = false;
            foreach (string m in MOVABLE) if (m == bn) { okName = true; break; }
            if (!okName) throw new Exception("只支持微信/QQ 的记录目录");
            if (!Directory.Exists(src)) throw new Exception("源目录不存在：" + src);
            if (!Directory.Exists(house)) throw new Exception("目标盘不存在：" + house);
            if (Path.GetPathRoot(house).ToLower() == Path.GetPathRoot(src).ToLower()) throw new Exception("目标盘不能和源盘相同");
            string busy = Busy();
            if (busy.Length > 0) throw new Exception("先把 " + busy + " 关掉再搬");
            string bos = src + "_qs_old";
            if (Directory.Exists(bos) || File.Exists(bos)) throw new Exception("已有备份目录，先还原：" + bos);
            if (IsLink(src)) throw new Exception("这个目录已经是链接，不用再搬");
            long[] need = FolderSize(src, stop);
            DriveInfo di = new DriveInfo(house);
            if (di.AvailableFreeSpace < need[0] * 1.1) throw new Exception("目标盘不够：需要 " + (need[0] / Core.GB).ToString("0.0") + " GB，剩 " + (di.AvailableFreeSpace / Core.GB).ToString("0.0") + " GB");
            string dst = Path.Combine(house, "QuiddreMoved", bn);
            if (Directory.Exists(dst)) throw new Exception("目标已有同名目录：" + dst);
            Directory.CreateDirectory(dst);
            if (prog != null) prog("开始复制，共 " + need[1] + " 个文件");
            long cfile = 0;
            Stack<string> st = new Stack<string>();
            st.Push(src);
            while (st.Count > 0)
            {
                if (stop != null && stop()) throw new Exception("已停止，副本保留在 " + dst);
                string d = st.Pop();
                string rel = d.Substring(src.Length).TrimStart('\\');
                string dr = rel.Length == 0 ? dst : Path.Combine(dst, rel);
                try { Directory.CreateDirectory(dr); } catch { continue; }
                try { foreach (string s in Directory.GetDirectories(d)) st.Push(s); } catch { }
                try
                {
                    foreach (string f in Directory.GetFiles(d))
                    {
                        try
                        {
                            File.Copy(f, Path.Combine(dr, Path.GetFileName(f)), true);
                            cfile++;
                        }
                        catch { }
                        if (prog != null && cfile % 800 == 0) prog("复制 " + cfile + "/" + need[1]);
                    }
                }
                catch { }
            }
            long[] got = FolderSize(dst, null);
            if (got[1] < need[1] || got[0] < need[0] * 0.99)
            {
                try { Directory.Delete(dst, true); } catch { }
                throw new Exception("校验失败，已删副本：文件 " + got[1] + "/" + need[1] + "，大小 " + Core.Fmt(got[0]) + "/" + Core.Fmt(need[0]));
            }
            if (prog != null) prog("校验通过，切换目录");
            try { Directory.Move(src, bos); }
            catch (Exception e)
            {
                try { Directory.Delete(dst, true); } catch { }
                throw new Exception("原目录改名失败（可能被占用）：" + e.Message);
            }
            if (!Junction(src, dst))
            {
                try { Directory.Move(bos, src); } catch { }
                try { Directory.Delete(dst, true); } catch { }
                throw new Exception("建链接失败，已完整回退");
            }
            Core.Log("搬家 " + src + " -> " + dst);
            return dst;
        }

        public static void Unmigrate(string src)
        {
            src = Path.GetFullPath(src);
            string bos = src + "_qs_old";
            if (!Directory.Exists(bos)) throw new Exception("没有备份目录：" + bos);
            string busy = Busy();
            if (busy.Length > 0) throw new Exception("先把 " + busy + " 关掉");
            if (IsLink(src))
            {
                Core.Run("rmdir /q \"" + src + "\"", 30000, true);
                if (IsLink(src)) throw new Exception("链接删不掉，可能被占用");
            }
            else if (Directory.Exists(src)) throw new Exception("源路径已经是真实目录，不用还原");
            Directory.Move(bos, src);
            Core.Log("还原 " + src);
        }
    }
}

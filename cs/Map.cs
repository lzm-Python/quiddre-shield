using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace QS
{
    public class Node
    {
        public string Name;
        public string Path;
        public long Size;
        public List<Node> Kids = new List<Node>();
        public bool IsFile;
        public string Ext;
    }

    public class Block
    {
        public Node Node;
        public float X, Y, W, H;
    }

    public class DirMeta
    {
        public long Ticks;
        public long Size;
        public long Files;
    }

    public class MapScan
    {
        public long MinBytes = 10L * 1048576;
        public long Files;
        public int Hits;
        public Dictionary<string, DirMeta> Recs = new Dictionary<string, DirMeta>(StringComparer.OrdinalIgnoreCase);
    }

    public class MapCache
    {
        public string Drive = "";
        public Dictionary<string, DirMeta> Meta = new Dictionary<string, DirMeta>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Node> Blocks = new Dictionary<string, Node>(StringComparer.OrdinalIgnoreCase);

        public static string CacheDir()
        {
            string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "QuiddreShield", "map");
            try { if (!Directory.Exists(d)) Directory.CreateDirectory(d); } catch { }
            return d;
        }

        public static string CacheFile(string drive)
        {
            string k = drive.Replace(":", "").Replace("\\", "").Replace("/", "");
            if (k.Length == 0) k = "root";
            return Path.Combine(CacheDir(), k.ToLower() + ".cache");
        }

        public static void Drop(string drive)
        {
            try
            {
                string f = CacheFile(drive);
                if (File.Exists(f)) File.Delete(f);
            }
            catch { }
        }

        static string ParentOf(string dir)
        {
            if (dir.Length == 0) return null;
            string d = dir.TrimEnd('\\');
            if (d.Length == 2 && d[1] == ':') return null;
            int i = d.LastIndexOf('\\');
            if (i < 0) return null;
            if (i == 2) return d.Substring(0, 3);
            return d.Substring(0, i);
        }

        public static MapCache Load(string drive)
        {
            MapCache c = new MapCache();
            c.Drive = drive;
            string f = CacheFile(drive);
            if (!File.Exists(f)) return c;
            try
            {
                if ((DateTime.Now - File.GetLastWriteTime(f)).TotalHours > 24) return c;
            }
            catch { }
            try
            {
                using (StreamReader sr = new StreamReader(f, Encoding.UTF8))
                {
                    string ln;
                    while ((ln = sr.ReadLine()) != null)
                    {
                        if (ln.Length < 5) continue;
                        string[] sp = ln.Split('\t');
                        if (sp.Length < 3) continue;
                        string tag = sp[0];
                        string p = sp[1];
                        if (tag == "D" && sp.Length >= 5)
                        {
                            DirMeta m = new DirMeta();
                            try
                            {
                                m.Ticks = long.Parse(sp[2]);
                                m.Size = long.Parse(sp[3]);
                                m.Files = long.Parse(sp[4]);
                            }
                            catch { continue; }
                            c.Meta[p] = m;
                        }
                        else if (tag == "N" || tag == "F")
                        {
                            Node n = new Node();
                            n.Path = p;
                            n.Name = (tag == "F") ? Path.GetFileName(p) : p;
                            try { n.Size = long.Parse(sp[2]); } catch { continue; }
                            if (tag == "F")
                            {
                                n.IsFile = true;
                                n.Ext = Path.GetExtension(p).ToLower();
                            }
                            c.Blocks[p] = n;
                        }
                    }
                }
            }
            catch { }
            foreach (KeyValuePair<string, Node> kv in c.Blocks)
            {
                Node n = kv.Value;
                if (kv.Key.Equals(drive, StringComparison.OrdinalIgnoreCase)) continue;
                string par = ParentOf(kv.Key);
                while (par != null)
                {
                    Node pn;
                    if (c.Blocks.TryGetValue(par, out pn)) { pn.Kids.Add(n); break; }
                    par = ParentOf(par);
                }
            }
            return c;
        }

        // 写这一盘的缓存：目录元信息（旧缓存里的 + 本轮扫到的）+ 成块节点
        public static void Save(string drive, Node driveNode, MapScan st, MapCache cache)
        {
            try
            {
                StringBuilder sb = new StringBuilder(1 << 20);
                string pre = drive.TrimEnd('\\');
                Dictionary<string, DirMeta> merge = new Dictionary<string, DirMeta>(StringComparer.OrdinalIgnoreCase);
                if (cache != null)
                {
                    foreach (KeyValuePair<string, DirMeta> kv in cache.Meta)
                        if (kv.Key.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) merge[kv.Key] = kv.Value;
                }
                foreach (KeyValuePair<string, DirMeta> kv in st.Recs)
                    if (kv.Key.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) merge[kv.Key] = kv.Value;
                foreach (KeyValuePair<string, DirMeta> kv in merge)
                {
                    DirMeta m = kv.Value;
                    sb.Append("D\t").Append(kv.Key).Append('\t').Append(m.Ticks).Append('\t')
                        .Append(m.Size).Append('\t').Append(m.Files).Append("\r\n");
                }
                if (driveNode != null) WriteBlocks(sb, driveNode, drive, st.MinBytes);
                File.WriteAllText(CacheFile(drive), sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        static void WriteBlocks(StringBuilder sb, Node n, string rootPath, long min)
        {
            if (n.IsFile) return;
            if (!n.Path.Equals(rootPath, StringComparison.OrdinalIgnoreCase) && n.Size < min) return;
            sb.Append("N\t").Append(n.Path).Append('\t').Append(n.Size).Append("\r\n");
            foreach (Node k in n.Kids)
            {
                if (k.IsFile)
                {
                    if (k.Size < min) continue;
                    sb.Append("F\t").Append(k.Path).Append('\t').Append(k.Size).Append("\r\n");
                }
                else WriteBlocks(sb, k, rootPath, min);
            }
        }
    }

    public static class Map
    {
        public const int MaxBlocks = 90;

        public static Node ScanDir(string path, MapScan st, Action<long> prog, Func<bool> stop, MapCache cache)
        {
            Node nd = new Node();
            nd.Path = path;
            nd.Name = path;
            long total = 0;
            long ticks = 0;
            try { ticks = new DirectoryInfo(path).LastWriteTimeUtc.Ticks; }
            catch { }

            if (cache != null && ticks != 0)
            {
                DirMeta m;
                if (cache.Meta.TryGetValue(path, out m) && m.Ticks == ticks)
                {
                    st.Files += m.Files;
                    st.Hits++;
                    st.Recs[path] = m;
                    Node hit;
                    if (cache.Blocks.TryGetValue(path, out hit)) return hit;
                    nd.Size = m.Size;
                    return nd;
                }
            }

            long nfiles = 0;
            try
            {
                DirectoryInfo di = new DirectoryInfo(path);
                foreach (DirectoryInfo d in di.EnumerateDirectories())
                {
                    if (stop != null && stop()) break;
                    if (Core.Skipped(d.FullName)) continue;
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    Node kid = ScanDir(d.FullName, st, prog, stop, cache);
                    total += kid.Size;
                    if (kid.Size >= st.MinBytes) nd.Kids.Add(kid);
                }
                foreach (FileInfo f in di.EnumerateFiles())
                {
                    if (stop != null && stop()) break;
                    long sz = 0;
                    try { sz = f.Length; } catch { continue; }
                    total += sz;
                    nfiles++;
                    st.Files++;
                    if (prog != null && st.Files % 3000 == 0) prog(st.Files);
                    if (sz >= st.MinBytes)
                    {
                        Node fn = new Node();
                        fn.Name = f.Name;
                        fn.Path = f.FullName;
                        fn.Size = sz;
                        fn.IsFile = true;
                        fn.Ext = f.Extension.ToLower();
                        nd.Kids.Add(fn);
                    }
                }
            }
            catch { }

            nd.Size = total;
            DirMeta rec = new DirMeta();
            rec.Ticks = ticks;
            rec.Size = total;
            rec.Files = nfiles;
            st.Recs[path] = rec;
            return nd;
        }

        public static Node ScanDir(string path, MapScan st, Action<long> prog, Func<bool> stop)
        {
            return ScanDir(path, st, prog, stop, null);
        }

        public static Node ScanRoots(List<string> roots, Action<long> prog, Func<bool> stop, out long files)
        {
            return ScanRoots(roots, prog, stop, out files, null);
        }

        public static Node ScanRoots(List<string> roots, Action<long> prog, Func<bool> stop, out long files, Action<Node> partial)
        {
            MapScan st = new MapScan();
            Node all = new Node();
            all.Name = "全部";
            all.Path = "";
            foreach (string r in roots)
            {
                MapCache cache = MapCache.Load(r);
                Node n = ScanDir(r, st, prog, stop, cache);
                all.Kids.Add(n);
                all.Size += n.Size;
                if (partial != null)
                {
                    Node snap = new Node();
                    snap.Name = all.Name;
                    snap.Path = all.Path;
                    snap.Size = all.Size;
                    snap.Kids = new List<Node>(all.Kids);
                    partial(snap);
                }
                MapCache.Save(r, n, st, cache);
                st.Recs.Clear();
            }
            files = st.Files;
            return all;
        }

        // 按面积铺块，返回铺好的矩形
        public static List<Block> Layout(List<Node> kids, float x, float y, float w, float h)
        {
            List<Block> res = new List<Block>();
            if (kids.Count == 0 || w <= 0 || h <= 0) return res;
            double total = 0;
            foreach (Node n in kids) total += n.Size;
            if (total <= 0) return res;
            List<Node> sorted = new List<Node>(kids);
            sorted.Sort(delegate(Node a, Node b) { return b.Size.CompareTo(a.Size); });
            double area = w * h;
            List<double> areas = new List<double>();
            foreach (Node n in sorted) areas.Add(n.Size / total * area);
            Lay(sorted, areas, x, y, w, h, res);
            return res;
        }

        static double Worst(List<double> row, double side)
        {
            double s = 0;
            foreach (double v in row) s += v;
            if (s <= 0) return 1e18;
            double mx = row[0], mn = row[0];
            foreach (double v in row) { if (v > mx) mx = v; if (v < mn) mn = v; }
            double a = side * side * mx / (s * s);
            double b = mn > 0 ? s * s / (side * side * mn) : 1e18;
            return Math.Max(a, b);
        }

        static void Lay(List<Node> nodes, List<double> areas, float x, float y, float w, float h, List<Block> res)
        {
            if (nodes.Count == 0) return;
            if (nodes.Count == 1 || w <= 0.5f || h <= 0.5f)
            {
                for (int i = 0; i < nodes.Count; i++)
                {
                    Block b = new Block();
                    b.Node = nodes[i]; b.X = x; b.Y = y; b.W = w; b.H = h;
                    res.Add(b);
                }
                return;
            }
            List<double> row = new List<double>();
            row.Add(areas[0]);
            int head = 1;
            double side = Math.Min(w, h);
            while (head < areas.Count)
            {
                List<double> test = new List<double>(row);
                test.Add(areas[head]);
                if (Worst(test, side) <= Worst(row, side)) { row = test; head++; }
                else break;
            }
            double rowsum = 0;
            foreach (double v in row) rowsum += v;
            if (w >= h)
            {
                float rw = h > 0 ? (float)(rowsum / h) : 0;
                float yy = y;
                for (int i = 0; i < row.Count; i++)
                {
                    float rh = rw > 0 ? (float)(row[i] / rw) : 0;
                    Block b = new Block();
                    b.Node = nodes[i]; b.X = x; b.Y = yy; b.W = rw; b.H = rh;
                    res.Add(b);
                    yy += rh;
                }
                Lay(nodes.GetRange(head, nodes.Count - head), areas.GetRange(head, areas.Count - head), x + rw, y, w - rw, h, res);
            }
            else
            {
                float rh = w > 0 ? (float)(rowsum / w) : 0;
                float xx = x;
                for (int i = 0; i < row.Count; i++)
                {
                    float rw = rh > 0 ? (float)(row[i] / rh) : 0;
                    Block b = new Block();
                    b.Node = nodes[i]; b.X = xx; b.Y = y; b.W = rw; b.H = rh;
                    res.Add(b);
                    xx += rw;
                }
                Lay(nodes.GetRange(head, nodes.Count - head), areas.GetRange(head, areas.Count - head), x, y + rh, w, h - rh, res);
            }
        }

        public static List<Node> BlocksOf(Node node)
        {
            List<Node> kids = new List<Node>(node.Kids);
            kids.Sort(delegate(Node a, Node b) { return b.Size.CompareTo(a.Size); });
            if (kids.Count > MaxBlocks)
            {
                List<Node> head = kids.GetRange(0, MaxBlocks);
                List<Node> rest = kids.GetRange(MaxBlocks, kids.Count - MaxBlocks);
                long tail = 0;
                foreach (Node n in rest) tail += n.Size;
                Node o = new Node();
                o.Name = "其他 " + rest.Count + " 项";
                o.Size = tail;
                head.Add(o);
                return head;
            }
            return kids;
        }

        static readonly string[][] PAL = {
            new string[] { "video", ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".ts", ".m4v" },
            new string[] { "img", ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".psd", ".raw", ".cr2", ".nef" },
            new string[] { "prog", ".exe", ".dll", ".sys", ".msi", ".pak", ".bin", ".dat" },
            new string[] { "zip", ".zip", ".rar", ".7z", ".tar", ".gz", ".iso", ".cab" },
            new string[] { "doc", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf", ".txt", ".md" }
        };

        static readonly Dictionary<string, Color> PALD = new Dictionary<string, Color>
        {
            { "video", Color.FromArgb(0x6b, 0x4c, 0x9a) },
            { "img", Color.FromArgb(0x1f, 0x6f, 0x78) },
            { "prog", Color.FromArgb(0x8e, 0x3b, 0x45) },
            { "zip", Color.FromArgb(0x8a, 0x63, 0x20) },
            { "doc", Color.FromArgb(0x3f, 0x5a, 0x34) }
        };

        static readonly Dictionary<string, Color> PALL = new Dictionary<string, Color>
        {
            { "video", Color.FromArgb(0xba, 0xa4, 0xe2) },
            { "img", Color.FromArgb(0x8e, 0xcf, 0xd9) },
            { "prog", Color.FromArgb(0xeb, 0xa6, 0xb0) },
            { "zip", Color.FromArgb(0xe9, 0xc6, 0x8b) },
            { "doc", Color.FromArgb(0xab, 0xca, 0x9b) }
        };

        public static Color ColorOf(Node n)
        {
            bool dark = Theme.IsDark;
            if (!n.IsFile) return dark ? Color.FromArgb(0x2c, 0x4a, 0x60) : Color.FromArgb(0xb6, 0xcd, 0xe0);
            Dictionary<string, Color> pm = dark ? PALD : PALL;
            foreach (string[] p in PAL)
            {
                for (int i = 1; i < p.Length; i++)
                    if (p[i] == n.Ext) return pm[p[0]];
            }
            return dark ? Color.FromArgb(0x3a, 0x4a, 0x5a) : Color.FromArgb(0xc9, 0xda, 0xe7);
        }
    }
}

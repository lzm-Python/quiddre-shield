using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;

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

    public class MapScan
    {
        public long MinBytes = 10L * 1048576;
        public long Files;
    }

    public static class Map
    {
        public const int MaxBlocks = 90;

        public static Node ScanDir(string path, MapScan st, Action<long> prog, Func<bool> stop)
        {
            Node nd = new Node();
            nd.Path = path;
            nd.Name = path;
            long total = 0;
            try
            {
                DirectoryInfo di = new DirectoryInfo(path);
                foreach (DirectoryInfo d in di.EnumerateDirectories())
                {
                    if (stop != null && stop()) break;
                    if (Core.Skipped(d.FullName)) continue;
                    if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    Node kid = ScanDir(d.FullName, st, prog, stop);
                    total += kid.Size;
                    if (kid.Size >= st.MinBytes) nd.Kids.Add(kid);
                }
                foreach (FileInfo f in di.EnumerateFiles())
                {
                    if (stop != null && stop()) break;
                    long sz = 0;
                    try { sz = f.Length; } catch { continue; }
                    total += sz;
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
            return nd;
        }

        public static Node ScanRoots(List<string> roots, Action<long> prog, Func<bool> stop, out long files)
        {
            MapScan st = new MapScan();
            Node all = new Node();
            all.Name = "全部";
            all.Path = "";
            foreach (string r in roots)
            {
                Node n = ScanDir(r, st, prog, stop);
                all.Kids.Add(n);
                all.Size += n.Size;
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



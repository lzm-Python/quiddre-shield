using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace QS
{
    public static class SelfTest
    {
        [DllImport("kernel32.dll")]
        static extern bool AttachConsole(int pid);

        public static void Run()
        {
            StringBuilder o = new StringBuilder();
            try
            {
                o.AppendLine("cfg " + Core.CFGF);
                o.AppendLine("runs " + Core.ReadRuns().Count);
                o.AppendLine("startup " + Core.ReadStartup().Count);
                o.AppendLine("drives " + string.Join(" ", Core.Drives().ToArray()));
                o.AppendLine("trim self " + Core.Trim(Process.GetCurrentProcess().Id));
                o.AppendLine("procs " + Core.Procs().Count);
                string tmp = Environment.GetEnvironmentVariable("TEMP");
                if (tmp != null)
                {
                    long[] r = Core.CleanDir(tmp, 1, false, null);
                    o.AppendLine("temp " + Core.Fmt(r[1]) + " files " + r[2] + " old " + Core.Fmt(r[0]));
                }
                string d = Path.Combine(tmp == null ? "." : tmp, "qs_test");
                Directory.CreateDirectory(d);
                File.WriteAllText(Path.Combine(d, "a.txt"), "x");
                long n = Core.Walk(new List<string> { d }, null, null, null);
                o.AppendLine("walk " + n);
                string why;
                o.AppendLine("risk " + Core.Risk(Path.Combine(d, "fake.exe"), 100, false, out why) + "  " + why);
                File.Delete(Path.Combine(d, "a.txt"));
                Directory.Delete(d);
            }
            catch (Exception e) { o.AppendLine(e.Message); }

            try
            {
                List<PyInfo> pys = Env.Pythons();
                o.AppendLine("python " + pys.Count + " 个：" + string.Join(" / ", Array.ConvertAll(pys.ToArray(), delegate (PyInfo p) { return p.Ver.Length == 0 ? "?" : p.Ver; })));
                Env.Issues iu = Env.PathIssues(Env.PathRaw(true));
                o.AppendLine("user PATH " + iu.N + " 项，重复 " + iu.Dup.Count + "，失效 " + iu.Gone.Count);
            }
            catch (Exception e) { o.AppendLine("env " + e.Message); }

            try { o.AppendLine("未响应窗口 " + Hung.Windows().Count + " 个"); }
            catch (Exception e) { o.AppendLine("hung " + e.Message); }

            try
            {
                long files;
                Node root = Map.ScanRoots(new List<string> { Environment.GetEnvironmentVariable("QSMAPROOT") == null ? Environment.GetEnvironmentVariable("TEMP") : Environment.GetEnvironmentVariable("QSMAPROOT") }, null, null, out files);
                List<Block> bs = Map.Layout(Map.BlocksOf(root), 0, 0, 400, 300);
                double cover = 0;
                foreach (Block b in bs) cover += b.W * b.H;
                o.AppendLine("地图扫 " + files + " 个文件，块 " + bs.Count + "，覆盖 " + (cover / 120000 * 100).ToString("0") + "%");
                o.AppendLine("地图根子节点 " + root.Kids.Count + " 合计 " + root.Size + "，一级子 " + (root.Kids.Count > 0 ? root.Kids[0].Kids.Count : 0));
            }
            catch (Exception e) { o.AppendLine("map " + e.Message); }

            try
            {
                List<DeepItem> its = Deep.Items();
                List<string> hit = new List<string>();
                foreach (DeepItem it in its)
                    if (Deep.Expand(it).Count > 0) hit.Add(it.Key);
                o.AppendLine("深度项 " + its.Count + " 个，本机命中 " + hit.Count + " 个：" + string.Join(",", hit.ToArray()));
            }
            catch (Exception e) { o.AppendLine("deep " + e.Message); }

            try
            {
                List<SvcItem> sv = Svc.All();
                int bad = 0, sys = 0;
                foreach (SvcItem it in sv) { if (it.Risk.Length > 0) bad++; else if (it.System) sys++; }
                o.AppendLine("服务 " + sv.Count + " 项：系统 " + sys + " / 标红 " + bad);
            }
            catch (Exception e) { o.AppendLine("svc " + e.Message); }

            try
            {
                string err;
                List<Occupant> oc = Rm.Who(System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName, out err);
                o.AppendLine("占用查询 " + (oc == null ? ("失败 " + err) : (oc.Count + " 个进程")));
            }
            catch (Exception e) { o.AppendLine("rm " + e.Message); }

            try
            {
                o.AppendLine("hash " + BitConverter.ToString(System.Security.Cryptography.SHA1.Create().ComputeHash(Encoding.ASCII.GetBytes("x"))).Replace("-", "").Substring(0, 8).ToLower() + " 后端 builtin");
            }
            catch { }

            string txt = o.ToString();
            Core.Log("SELFTEST\r\n" + txt);
            try { File.WriteAllText(Path.Combine(Core.HOME, "selftest.txt"), txt, Encoding.UTF8); } catch { }
            try
            {
                if (AttachConsole(-1)) Console.WriteLine(txt);
            }
            catch { }
        }
    }
}



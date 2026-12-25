using System;
using System.Collections.Generic;
using System.IO;

namespace QS
{
    public class CheckRow
    {
        public string Name = "";
        public string Value = "";
        public string Judg = "好";
        public string Tip = "";
        public string Page = "";
    }

    public class CheckResult
    {
        public string Head = "";
        public string Sub = "";
        public List<CheckRow> Rows = new List<CheckRow>();
        public int Bad = 0;
        public int Warn = 0;
    }

    public static class Checks
    {
        public static bool IsAdmin()
        {
            try
            {
                System.Security.Principal.WindowsIdentity id = System.Security.Principal.WindowsIdentity.GetCurrent();
                System.Security.Principal.WindowsPrincipal p = new System.Security.Principal.WindowsPrincipal(id);
                return p.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        static void Add(CheckResult r, string name, string val, string judg, string tip, string page)
        {
            CheckRow x = new CheckRow();
            x.Name = name; x.Value = val; x.Judg = judg; x.Tip = tip; x.Page = page;
            r.Rows.Add(x);
        }

        public static CheckResult Run()
        {
            CheckResult r = new CheckResult();

            // 服务全量只扫一次，自启复用
            List<SvcItem> sv = new List<SvcItem>();
            string svErr = "";
            try { sv = Svc.All(); }
            catch (Exception e) { svErr = e.Message; }
            int badSvc = 0, sysSvc = 0;
            foreach (SvcItem it in sv)
            {
                if (it.Risk.Length > 0) badSvc++;
                else if (it.System) sysSvc++;
            }

            List<AutoItem> au = new List<AutoItem>();
            try { au = Guard.All(sv); }
            catch { }
            int third = 0, miss = 0, tasks = 0, asvc = 0;
            List<string> missName = new List<string>();
            foreach (AutoItem a in au)
            {
                if (!a.Sys) third++;
                if (a.Kind == "task") tasks++;
                if (a.Kind == "svc") asvc++;
                if (a.State == "文件缺失")
                {
                    miss++;
                    if (missName.Count < 3) missName.Add(a.Name);
                }
            }

            Add(r, "自启项", au.Count + " 项（第三方 " + third + "，计划任务 " + tasks + "，服务 " + asvc + "）",
                miss > 0 ? "注意" : (third > 25 ? "留意" : "好"),
                miss > 0 ? miss + " 项落地文件已不存在：" + string.Join("、", missName.ToArray())
                         : (third > 25 ? "第三方自启偏多，看一眼有没有不认识的" : "没有落地缺失，第三方数量正常"),
                "guard");

            Add(r, "服务与驱动", svErr.Length > 0 ? "读不到" : (sv.Count + " 项（系统 " + sysSvc + "）"),
                svErr.Length > 0 ? "留意" : (badSvc > 0 ? "注意" : "好"),
                svErr.Length > 0 ? svErr : (badSvc > 0 ? badSvc + " 项标红，去服务页看具体原因" : "没有标红项"),
                "svc");

            try
            {
                List<Core.Proc> ps = Core.Procs();
                double totMb = 0;
                Core.Proc top = null;
                foreach (Core.Proc p in ps)
                {
                    totMb += p.Mb;
                    if (top == null || p.Mb > top.Mb) top = p;
                }
                Add(r, "进程", ps.Count + " 个，共 " + (totMb / 1024.0).ToString("0.0") + " GB",
                    "好",
                    top != null ? "最大 " + top.Name + " 占 " + Core.Fmt((long)(top.Mb * 1048576)) : "",
                    "mem");
            }
            catch (Exception e) { Add(r, "进程", "读不到", "留意", e.Message, "mem"); }

            try
            {
                int n = Hung.Windows().Count;
                Add(r, "未响应窗口", n + " 个", n > 0 ? "留意" : "好",
                    n > 0 ? "有窗口卡住了，去未响应页看是哪个进程" : "没有卡住的窗口", "hang");
            }
            catch (Exception e) { Add(r, "未响应窗口", "读不到", "留意", e.Message, "hang"); }

            try
            {
                string tmp = Environment.GetEnvironmentVariable("TEMP");
                if (tmp != null && tmp.Length > 0)
                {
                    long[] c = Core.CleanDir(tmp, 1, false, null);
                    string judg = c[0] > 10737418240L ? "注意" : (c[0] > 3221225472L ? "留意" : "好");
                    Add(r, "临时文件", "共 " + Core.Fmt(c[1]) + "，一天以上的 " + Core.Fmt(c[0]),
                        judg, c[0] > 3221225472L ? "占得有点多，垃圾清理页可以顺手清掉" : "占用不大，不用管", "junk");
                }
            }
            catch (Exception e) { Add(r, "临时文件", "读不到", "留意", e.Message, "junk"); }

            try
            {
                List<DeepItem> ds = Deep.Items();
                List<string> hit = new List<string>();
                foreach (DeepItem it in ds)
                {
                    List<string> fs = Deep.Expand(it);
                    if (fs.Count > 0) { hit.Add(it.Key); }
                }
                Add(r, "深度清理", hit.Count + " 项命中", hit.Count > 8 ? "留意" : "好",
                    hit.Count > 0 ? string.Join("、", hit.ToArray()) : "本机没有可清的残留",
                    "deep");
            }
            catch (Exception e) { Add(r, "深度清理", "读不到", "留意", e.Message, "deep"); }

            try
            {
                string root = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                DriveInfo di = new DriveInfo(Path.GetPathRoot(root));
                double pct = di.TotalSize > 0 ? di.TotalFreeSpace * 100.0 / di.TotalSize : 100;
                string judg = pct < 10 ? "注意" : (pct < 20 ? "留意" : "好");
                Add(r, "系统盘 " + Path.GetPathRoot(root).TrimEnd('\\'), Core.Fmt(di.TotalFreeSpace) + " 可用 / " + Core.Fmt(di.TotalSize),
                    judg, pct < 20 ? "只剩 " + pct.ToString("0") + "%，该清一清了" : "空间够用", "map");
            }
            catch (Exception e) { Add(r, "系统盘", "读不到", "留意", e.Message, "map"); }

            try
            {
                Env.Issues iu = Env.PathIssues(Env.PathRaw(true));
                int bad = iu.Gone.Count + iu.Dup.Count;
                Add(r, "用户 PATH", iu.N + " 项，失效 " + iu.Gone.Count + "，重复 " + iu.Dup.Count,
                    bad > 0 ? "留意" : "好",
                    bad > 0 ? "失效的路径会让命令行变慢，去极客环境页处理" : "干净", "env");
            }
            catch (Exception e) { Add(r, "用户 PATH", "读不到", "留意", e.Message, "env"); }

            try
            {
                List<PyInfo> pys = Env.Pythons();
                List<string> vs = new List<string>();
                foreach (PyInfo p in pys) vs.Add(p.Ver.Length == 0 ? "?" : p.Ver);
                Add(r, "Python", pys.Count + " 个", pys.Count > 2 ? "留意" : "好",
                    vs.Count > 0 ? string.Join(" / ", vs.ToArray()) : "本机没装", "env");
            }
            catch (Exception e) { Add(r, "Python", "读不到", "留意", e.Message, "env"); }

            bool adm = IsAdmin();
            Add(r, "当前权限", adm ? "管理员" : "普通用户", adm ? "好" : "留意",
                adm ? "所有功能都能用" : "禁任务、停服务、删 HKLM 下的项会失败，点上方按钮提权", "check");

            foreach (CheckRow x in r.Rows)
            {
                if (x.Judg == "注意") r.Bad++;
                else if (x.Judg == "留意") r.Warn++;
            }
            if (r.Bad == 0 && r.Warn == 0)
            {
                r.Head = "没发现问题";
                r.Sub = "各页都过了一遍，没有需要动手的地方";
            }
            else
            {
                r.Head = (r.Bad + r.Warn) + " 项要看一眼";
                r.Sub = "注意 " + r.Bad + " 项，留意 " + r.Warn + " 项，双击一行跳到对应页";
            }
            return r;
        }
    }
}

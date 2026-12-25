using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace QS
{
    // 一条自启：注册表 Run / 启动文件夹 / 计划任务 / 自动启动的服务
    public class AutoItem
    {
        public string Src = "";     // 显示用的来源
        public string Kind = "";    // run / startup / task / svc
        public string Name = "";
        public string Cmd = "";     // 原始命令行
        public string Target = "";  // 落地 exe
        public string State = "";   // 启用 / 自动 / 文件缺失 …
        public string Extra = "";   // run: 或 task: 任务路径 / svc: 服务名
        public bool Sys = false;    // Windows 自带
        public bool On = true;
    }

    public static class Guard
    {
        public static List<AutoItem> All()
        {
            return All(null);
        }

        // 传进来已经扫好的服务列表就复用，体检页不用扫两遍
        public static List<AutoItem> All(List<SvcItem> svcs)
        {
            List<AutoItem> res = new List<AutoItem>();

            try
            {
                foreach (KeyValuePair<string, string> kv in Core.ReadRuns())
                {
                    string[] sp = kv.Key.Split('|');
                    AutoItem a = new AutoItem();
                    a.Src = sp[0];
                    a.Kind = "run";
                    a.Name = sp.Length > 1 ? sp[1] : kv.Key;
                    a.Cmd = kv.Value;
                    a.Target = Core.TargetOf(kv.Value);
                    a.State = a.Target.Length > 0 && !System.IO.File.Exists(a.Target) ? "文件缺失" : "启用";
                    a.Extra = sp[0];
                    res.Add(a);
                }
            }
            catch { }

            try
            {
                foreach (KeyValuePair<string, string> kv in Core.ReadStartup())
                {
                    string[] sp = kv.Key.Split('|');
                    AutoItem a = new AutoItem();
                    a.Src = sp[0];
                    a.Kind = "startup";
                    a.Name = sp.Length > 1 ? sp[1] : kv.Key;
                    a.Cmd = kv.Value;
                    a.Target = kv.Value;
                    a.State = "启用";
                    res.Add(a);
                }
            }
            catch { }

            try { res.AddRange(Tasks()); } catch { }
            try { res.AddRange(AutoSvcs(svcs)); } catch { }

            res.Sort(delegate(AutoItem a, AutoItem b)
            {
                int sa = a.Sys ? 1 : 0, sb = b.Sys ? 1 : 0;
                if (sa != sb) return sa - sb;
                int ka = Order(a.Kind), kb = Order(b.Kind);
                if (ka != kb) return ka - kb;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return res;
        }

        static int Order(string k)
        {
            if (k == "task") return 0;
            if (k == "run") return 1;
            if (k == "startup") return 2;
            return 3;
        }

        // ---------- 计划任务 ----------

        static object Prop(object o, string n)
        {
            return o.GetType().InvokeMember(n, BindingFlags.GetProperty, null, o, null);
        }

        static object Call(object o, string n, params object[] args)
        {
            // Item 这类是带参数的属性，只给 InvokeMethod 会 DISP_E_MEMBERNOTFOUND
            return o.GetType().InvokeMember(n, BindingFlags.InvokeMethod | BindingFlags.GetProperty, null, o, args);
        }

        public static string LastErr = "";

        public static List<AutoItem> Tasks()
        {
            List<AutoItem> res = new List<AutoItem>();
            LastErr = "";
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service");
                if (t == null) { LastErr = "no progid"; return res; }
                object svc = Activator.CreateInstance(t);
                Call(svc, "Connect", null, null, null, null);
                object root = Call(svc, "GetFolder", "\\");
                Walk(root, res, 0);
            }
            catch (Exception e) { LastErr = e.Message; }
            return res;
        }

        static void Walk(object folder, List<AutoItem> res, int depth)
        {
            if (folder == null || depth > 6) return;
            try
            {
                object tasks = Call(folder, "GetTasks", 1);
                int n = Convert.ToInt32(Prop(tasks, "Count"));
                for (int i = 1; i <= n; i++)
                {
                    try
                    {
                        object task = Call(tasks, "Item", i);
                        AutoItem a = ReadTask(task);
                        if (a != null) res.Add(a);
                    }
                    catch (Exception e)
                    {
                        string m = e.Message;
                        if (e.InnerException != null) m += " / " + e.InnerException.Message;
                        if (LastErr.Length < 400) LastErr += "[" + depth + "/" + i + "] " + m + " ";
                    }
                }
            }
            catch (Exception e) { if (LastErr.Length < 400) LastErr += "[folder] " + e.Message + " "; }
            try
            {
                object subs = Call(folder, "GetFolders", 0);
                int m = Convert.ToInt32(Prop(subs, "Count"));
                for (int i = 1; i <= m; i++)
                {
                    try { Walk(Call(subs, "Item", i), res, depth + 1); }
                    catch { }
                }
            }
            catch { }
        }

        static string Str(object o, string n, ref string log)
        {
            try
            {
                object v = Prop(o, n);
                return v == null ? "" : Convert.ToString(v);
            }
            catch (Exception e)
            {
                string m = e.InnerException != null ? e.InnerException.Message : e.Message;
                log += n + ":" + m + " ";
                return "";
            }
        }

        static AutoItem ReadTask(object task)
        {
            string log = "";
            string path = Str(task, "Path", ref log);
            string on = Str(task, "Enabled", ref log);
            object def = null;
            try { def = Prop(task, "Definition"); }
            catch (Exception e)
            {
                string m = e.InnerException != null ? e.InnerException.Message : e.Message;
                log += "Definition:" + m + " ";
            }
            if (log.Length > 0 && LastErr.Length < 400) LastErr += "{" + log + "}";
            if (def == null) return null;
            if (!HasAutoTrigger(def)) return null;
            string cmd = ActionCmd(def);
            if (cmd.Length == 0) return null;

            AutoItem a = new AutoItem();
            a.Src = "计划任务";
            a.Kind = "task";
            a.Name = Str(task, "Name", ref log);
            if (a.Name.Length == 0)
            {
                int sl = path.LastIndexOf('\\');
                a.Name = (sl >= 0 && sl < path.Length - 1) ? path.Substring(sl + 1) : path;
            }
            a.Cmd = cmd;
            a.Target = Core.TargetOf(cmd);
            a.On = on.Equals("True", StringComparison.OrdinalIgnoreCase);
            a.State = a.On ? "启用" : "已禁用";
            a.Extra = path;
            a.Sys = path.StartsWith("\\Microsoft\\", StringComparison.OrdinalIgnoreCase);
            return a;
        }

        static bool HasAutoTrigger(object def)
        {
            try
            {
                object trs = Prop(def, "Triggers");
                int n = Convert.ToInt32(Prop(trs, "Count"));
                for (int i = 1; i <= n; i++)
                {
                    int ty = Convert.ToInt32(Prop(Call(trs, "Item", i), "Type"));
                    // 7 注册后触发，8 开机，9 登录
                    if (ty == 7 || ty == 8 || ty == 9) return true;
                }
            }
            catch { }
            return false;
        }

        static string ActionCmd(object def)
        {
            try
            {
                object acts = Prop(def, "Actions");
                int n = Convert.ToInt32(Prop(acts, "Count"));
                for (int i = 1; i <= n; i++)
                {
                    object act = Call(acts, "Item", i);
                    int ty = 0;
                    try { ty = Convert.ToInt32(Prop(act, "Type")); } catch { }
                    if (ty != 0) continue;
                    string p = "";
                    string arg = "";
                    try { p = Convert.ToString(Prop(act, "Path")); } catch { }
                    try { arg = Convert.ToString(Prop(act, "Arguments")); } catch { }
                    if (p != null && p.Length > 0) return arg != null && arg.Length > 0 ? p + " " + arg : p;
                }
            }
            catch { }
            return "";
        }

        // ---------- 自动启动的服务 ----------

        public static List<AutoItem> AutoSvcs()
        {
            return AutoSvcs(null);
        }

        public static List<AutoItem> AutoSvcs(List<SvcItem> svcs)
        {
            List<AutoItem> res = new List<AutoItem>();
            if (svcs == null) svcs = Svc.All();
            foreach (SvcItem s in svcs)
            {
                if (s.Kind != "服务" || s.Start != 2) continue;
                AutoItem a = new AutoItem();
                a.Src = "服务自启";
                a.Kind = "svc";
                a.Name = s.Display != null && s.Display.Length > 0 ? s.Display : s.Name;
                a.Cmd = s.ImagePath;
                a.Target = s.Path;
                a.State = s.Sig == "缺失" ? "文件缺失" : "自动";
                a.Extra = s.Name;
                a.Sys = s.System;
                res.Add(a);
            }
            return res;
        }

        // ---------- 撤销 ----------

        public static string Disable(AutoItem a)
        {
            if (a == null) return "没选中";
            if (a.Kind == "run")
                return Core.DelRun(a.Extra, a.Name) ? "已删除自启项 " + a.Name : "删除失败，可能需要管理员";
            if (a.Kind == "startup")
                return Core.DelStartup(a.Name) ? "已删除启动文件 " + a.Name : "删除失败，可能要管理员";
            if (a.Kind == "task") return Schtasks(a.Extra);
            if (a.Kind == "svc") return Svc.Disable(a.Extra);
            return "不认识这种来源";
        }

        static string Schtasks(string path)
        {
            try
            {
                ProcessStartInfo si = new ProcessStartInfo("schtasks.exe", "/Change /TN \"" + path + "\" /DISABLE");
                si.UseShellExecute = false;
                si.CreateNoWindow = true;
                si.RedirectStandardOutput = true;
                si.RedirectStandardError = true;
                Process p = Process.Start(si);
                string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(10000);
                if (p.ExitCode == 0) { Core.Log("已禁用计划任务 " + path); return "已禁用任务 " + path; }
                return "禁用失败：" + o.Trim();
            }
            catch (Exception e) { return "禁用失败：" + e.Message; }
        }
    }
}

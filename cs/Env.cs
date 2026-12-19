using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32;

namespace QS
{
    public class PyInfo
    {
        public string Path;
        public string Ver;
        public int Bit;
        public string Reg;
    }

    public static class Env
    {
        public const string SYSENV = @"SYSTEM\CurrentControlSet\Control\Session Manager\Environment";

        public static string PathRaw(bool user)
        {
            try
            {
                RegistryKey k = (user ? Registry.CurrentUser : Registry.LocalMachine).OpenSubKey(user ? "Environment" : SYSENV, false);
                if (k == null) return "";
                object v = k.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames);
                k.Close();
                return v == null ? "" : v.ToString();
            }
            catch { return ""; }
        }

        public static string[] PathParts(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return new string[0];
            List<string> o = new List<string>();
            foreach (string s in raw.Split(';')) if (s.Trim().Length > 0) o.Add(s);
            return o.ToArray();
        }

        public class Issues
        {
            public int N, Empty;
            public List<string> Dup = new List<string>();
            public List<string> Gone = new List<string>();
            public List<string> Weird = new List<string>();
        }

        public static Issues PathIssues(string raw)
        {
            Issues r = new Issues();
            Dictionary<string, int> seen = new Dictionary<string, int>();
            foreach (string s in raw.Split(';'))
            {
                if (s.Trim().Length == 0) { r.Empty++; continue; }
                r.N++;
                if (s.IndexOf('"') >= 0 || s != s.Trim()) r.Weird.Add(s);
                string e = Environment.ExpandEnvironmentVariables(s.Trim().Trim('"'));
                string k = e.TrimEnd('\\').ToLower();
                if (seen.ContainsKey(k)) r.Dup.Add(s.Trim());
                else seen[k] = 1;
                if (!Directory.Exists(e)) r.Gone.Add(s.Trim());
            }
            return r;
        }

        public static string PathClean(string raw)
        {
            List<string> keep = new List<string>();
            HashSet<string> seen = new HashSet<string>();
            foreach (string s in raw.Split(';'))
            {
                string t = s.Trim().Trim('"').Trim();
                if (t.Length == 0) continue;
                string e = Environment.ExpandEnvironmentVariables(t);
                string k = e.TrimEnd('\\').ToLower();
                if (seen.Contains(k)) continue;
                seen.Add(k);
                if (!Directory.Exists(e)) continue;
                keep.Add(t);
            }
            return string.Join(";", keep.ToArray());
        }

        public static bool IsAdmin()
        {
            try
            {
                WindowsIdentity id = WindowsIdentity.GetCurrent();
                WindowsPrincipal p = new WindowsPrincipal(id);
                return p.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }

        static void Broadcast()
        {
            try
            {
                IntPtr r;
                SendMessageTimeout(new IntPtr(0xFFFF), 0x001A, IntPtr.Zero, "Environment", 0x0002, 2000, out r);
            }
            catch { }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr wParam, string lParam, int flags, int timeout, out IntPtr result);

        static void SetPath(bool user, string val)
        {
            RegistryKey k = (user ? Registry.CurrentUser : Registry.LocalMachine).OpenSubKey(user ? "Environment" : SYSENV, true);
            if (k == null) throw new Exception("打不开注册表键");
            k.SetValue("Path", val, RegistryValueKind.ExpandString);
            k.Close();
        }

        static int PeBit(string p)
        {
            try
            {
                using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] b = new byte[4];
                    f.Seek(0x3C, SeekOrigin.Begin);
                    f.Read(b, 0, 4);
                    int off = BitConverter.ToInt32(b, 0);
                    f.Seek(off + 4, SeekOrigin.Begin);
                    f.Read(b, 0, 2);
                    return BitConverter.ToUInt16(b, 0) == (ushort)0x8664 ? 64 : 32;
                }
            }
            catch { return 0; }
        }

        static string Ver(string p)
        {
            try
            {
                ProcessStartInfo si = new ProcessStartInfo(p, "-c \"import sys;print(sys.version.split()[0])\"");
                si.UseShellExecute = false;
                si.CreateNoWindow = true;
                si.RedirectStandardOutput = true;
                Process pr = Process.Start(si);
                string s = pr.StandardOutput.ReadToEnd();
                if (!pr.WaitForExit(9000)) { try { pr.Kill(); } catch { } }
                string[] ls = s.Trim().Split(new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                return ls.Length > 0 ? ls[ls.Length - 1].Trim() : "";
            }
            catch { return ""; }
        }

        public static List<PyInfo> Pythons()
        {
            List<PyInfo> o = new List<PyInfo>();
            HashSet<string> seen = new HashSet<string>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] roots = { "C:\\", @"C:\Program Files", @"C:\Program Files (x86)",
                Path.Combine(la, "Programs", "Python"), @"C:\ProgramData", home };
            List<string> cand = new List<string>();
            foreach (string r in roots)
            {
                try
                {
                    foreach (string n in Directory.GetDirectories(r))
                    {
                        string ln = Path.GetFileName(n).ToLower();
                        if (ln.StartsWith("python") || ln.StartsWith("anaconda") || ln.StartsWith("miniconda")) cand.Add(n);
                    }
                }
                catch { }
            }
            cand.Add(Path.Combine(la, @"Microsoft\WindowsApps"));
            foreach (string d in cand)
            {
                string exe = Path.Combine(d, "python.exe");
                if (!File.Exists(exe)) continue;
                string k = Path.GetFullPath(exe).ToLower();
                if (seen.Contains(k)) continue;
                seen.Add(k);
                long sz = 0;
                try { sz = new FileInfo(exe).Length; } catch { }
                PyInfo p = new PyInfo();
                p.Path = exe;
                if (sz < 2048) { p.Ver = "商店占位"; p.Bit = 0; }
                else { p.Ver = Ver(exe); p.Bit = PeBit(exe); }
                o.Add(p);
            }
            foreach (PyInfo r in RegPythons())
            {
                string k = Path.GetFullPath(r.Path).ToLower();
                if (seen.Contains(k)) continue;
                seen.Add(k);
                o.Add(r);
            }
            o.Sort(delegate(PyInfo a, PyInfo b) { return string.Compare(a.Ver, b.Ver); });
            return o;
        }

        static List<PyInfo> RegPythons()
        {
            List<PyInfo> o = new List<PyInfo>();
            string[][] roots = { new string[] { "HKLM", "" }, new string[] { "HKLM", "WOW6432Node" }, new string[] { "HKCU", "" }, new string[] { "HKCU", "WOW6432Node" } };
            foreach (string[] r in roots)
            {
                try
                {
                    string path = @"SOFTWARE" + (r[1].Length > 0 ? "\\" + r[1] : "") + @"\Python\PythonCore";
                    RegistryKey root = (r[0] == "HKLM" ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(path, false);
                    if (root == null) continue;
                    foreach (string v in root.GetSubKeyNames())
                    {
                        try
                        {
                            RegistryKey k = root.OpenSubKey(v + @"\InstallPath", false);
                            if (k == null) continue;
                            string d = k.GetValue("").ToString();
                            k.Close();
                            string exe = Path.Combine(d, "python.exe");
                            if (!File.Exists(exe)) continue;
                            PyInfo p = new PyInfo();
                            p.Path = exe; p.Ver = v; p.Bit = PeBit(exe); p.Reg = r[0];
                            o.Add(p);
                        }
                        catch { }
                    }
                    root.Close();
                }
                catch { }
            }
            return o;
        }

        public static string PathFix(bool doIt)
        {
            List<string> rep = new List<string>();
            string bk = Path.Combine(Core.HOME, "path_backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
            string u = PathRaw(true);
            string s = PathRaw(false);
            try
            {
                Directory.CreateDirectory(Core.HOME);
                File.WriteAllText(bk, "[HKCU Path]\r\n" + u + "\r\n\r\n[HKLM Path]\r\n" + s, System.Text.Encoding.UTF8);
            }
            catch { }
            rep.Add("备份：" + bk);
            string nu = PathClean(u);
            rep.Add("用户 PATH：" + PathParts(u).Length + " -> " + PathParts(nu).Length + " 项");
            if (nu.Length > 0 && nu != u && doIt)
            {
                SetPath(true, nu);
                Broadcast();
                Environment.SetEnvironmentVariable("PATH", nu + ";" + PathClean(s));
                rep.Add("用户 PATH 已重写");
            }
            else if (nu == u) rep.Add("用户 PATH 没有可修的地方");
            if (IsAdmin())
            {
                string ns = PathClean(s);
                if (ns.Length > 0 && ns != s && doIt)
                {
                    SetPath(false, ns);
                    Broadcast();
                    rep.Add("系统 PATH：" + PathParts(s).Length + " -> " + PathParts(ns).Length + " 项，已重写");
                }
                else if (ns == s) rep.Add("系统 PATH 干净");
            }
            else rep.Add("非管理员，系统 PATH 跳过（用户 PATH 已够用）");
            string txt = string.Join("\r\n", rep.ToArray());
            Core.Log("修 PATH\r\n" + txt);
            return txt;
        }

        public static string Report()
        {
            List<string> L = new List<string>();
            List<PyInfo> pys = Pythons();
            L.Add("Python 解释器：" + pys.Count + " 个");
            foreach (PyInfo p in pys)
                L.Add("   " + (p.Ver.Length == 0 ? "?" : p.Ver) + "   " + (p.Bit > 0 ? p.Bit + " 位" : "无法识别") + "   " + p.Path + (p.Reg != null ? "   [" + p.Reg + "]" : ""));
            if (pys.Count >= 2) L.Add("   多个版本并存；命令行敲 python 用的是 PATH 里最靠前的那个");
            L.Add("");
            string u = PathRaw(true);
            string s = PathRaw(false);
            string[][] set = { new string[] { "用户 PATH", u }, new string[] { "系统 PATH", s } };
            foreach (string[] t in set)
            {
                Issues i = PathIssues(t[1]);
                L.Add(t[0] + "：" + i.N + " 项   空项 " + i.Empty + "   重复 " + i.Dup.Count + "   失效 " + i.Gone.Count + "   带引号/空格 " + i.Weird.Count);
                for (int x = 0; x < i.Gone.Count && x < 6; x++) L.Add("   失效  " + i.Gone[x]);
                for (int x = 0; x < i.Dup.Count && x < 4; x++) L.Add("   重复  " + i.Dup[x]);
                for (int x = 0; x < i.Weird.Count && x < 3; x++) L.Add("   脏    " + i.Weird[x]);
            }
            string low = Environment.ExpandEnvironmentVariables(u + ";" + s).ToLower();
            List<string> miss = new List<string>();
            foreach (PyInfo p in pys)
                if (!low.Contains(Path.GetDirectoryName(p.Path).ToLower())) miss.Add(p.Path);
            if (miss.Count > 0)
            {
                L.Add("");
                L.Add("这些没进 PATH，命令行调不到：");
                foreach (string m in miss) L.Add("   " + m);
            }
            L.Add("");
            L.Add("修 PATH 只重写用户那一份；系统那份要管理员权限才动，动之前两份都备份到 " + Core.HOME);
            return string.Join("\r\n", L.ToArray());
        }
    }
}



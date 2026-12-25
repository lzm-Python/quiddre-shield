using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace QS
{
    public static class Core
    {
        public const string APP = "Quiddre Shield";
        public const string VER = "2.0";

        public static readonly string HOME = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "QuiddreShield");
        public static readonly string CFGF = Path.Combine(HOME, "config.txt");
        public static readonly string LOGF = Path.Combine(HOME, "log.txt");
        public static readonly string BASEF = Path.Combine(HOME, "baseline.txt");

        public const double MB = 1048576.0;
        public const double GB = 1073741824.0;

        public static bool Monitor = true;
        public static int MinWsMb = 50;
        public static List<string> White = new List<string>();

        public static bool TrayOn = true;
        public static bool Patrol = true;
        public static int PatrolMin = 30;

        static readonly object _loglock = new object();

        public static void Log(string s)
        {
            try
            {
                lock (_loglock)
                {
                    Directory.CreateDirectory(HOME);
                    File.AppendAllText(LOGF, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + "\r\n", Encoding.UTF8);
                }
            }
            catch { }
        }

        public static void LoadCfg()
        {
            try
            {
                if (!File.Exists(CFGF)) return;
                foreach (string ln in File.ReadAllLines(CFGF, Encoding.UTF8))
                {
                    int i = ln.IndexOf('=');
                    if (i < 0) continue;
                    string k = ln.Substring(0, i).Trim();
                    string v = ln.Substring(i + 1).Trim();
                    if (k == "monitor") Monitor = v != "0";
                    else if (k == "tray") TrayOn = v != "0";
                    else if (k == "patrol") Patrol = v != "0";
                    else if (k == "pmin") { int t; if (int.TryParse(v, out t) && t >= 5) PatrolMin = t; }
                    else if (k == "minws") { int t; if (int.TryParse(v, out t)) MinWsMb = t; }
                    else if (k == "white")
                    {
                        foreach (string w in v.Split('|'))
                            if (w.Trim().Length > 0 && !White.Contains(w.Trim())) White.Add(w.Trim());
                    }
                }
            }
            catch { }
        }

        public static void SaveCfg()
        {
            try
            {
                Directory.CreateDirectory(HOME);
                StringBuilder b = new StringBuilder();
                b.AppendLine("monitor=" + (Monitor ? "1" : "0"));
                b.AppendLine("tray=" + (TrayOn ? "1" : "0"));
                b.AppendLine("patrol=" + (Patrol ? "1" : "0"));
                b.AppendLine("pmin=" + PatrolMin);
                b.AppendLine("minws=" + MinWsMb);
                b.AppendLine("white=" + string.Join("|", White.ToArray()));
                File.WriteAllText(CFGF, b.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        // ---------- 自启 ----------
        public class RunKey
        {
            public bool HKCU;
            public string Path;
            public string Label;
            public RunKey(bool cu, string p, string l) { HKCU = cu; Path = p; Label = l; }
        }

        public static readonly List<RunKey> Runs = new List<RunKey>
        {
            new RunKey(false, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM Run"),
            new RunKey(false, @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", "HKLM RunOnce"),
            new RunKey(false, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "HKLM Run32"),
            new RunKey(false, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\RunOnce", "HKLM RunOnce32"),
            new RunKey(true, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKCU Run"),
            new RunKey(true, @"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce", "HKCU RunOnce"),
            new RunKey(false, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", "HKLM Policy"),
            new RunKey(true, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", "HKCU Policy"),
        };

        public static string[] StartDirs()
        {
            return new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs\Startup"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                    @"Microsoft\Windows\Start Menu\Programs\StartUp")
            };
        }

        // key = label|name
        public static Dictionary<string, string> ReadRuns()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (RunKey r in Runs)
            {
                try
                {
                    RegistryKey k = (r.HKCU ? Registry.CurrentUser : Registry.LocalMachine).OpenSubKey(r.Path, false);
                    if (k == null) continue;
                    foreach (string n in k.GetValueNames())
                    {
                        object v = k.GetValue(n);
                        d[r.Label + "|" + n] = v == null ? "" : v.ToString();
                    }
                    k.Close();
                }
                catch { }
            }
            return d;
        }

        public static Dictionary<string, string> ReadStartup()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (string dir in StartDirs())
            {
                try
                {
                    foreach (string f in Directory.GetFiles(dir))
                        d["启动文件夹|" + Path.GetFileName(f)] = f;
                }
                catch { }
            }
            return d;
        }

        public static bool DelRun(string label, string name)
        {
            foreach (RunKey r in Runs)
            {
                if (r.Label != label) continue;
                try
                {
                    RegistryKey k = (r.HKCU ? Registry.CurrentUser : Registry.LocalMachine).OpenSubKey(r.Path, true);
                    if (k == null) return false;
                    k.DeleteValue(name, false);
                    k.Close();
                    Log("已删除自启项 " + label + "\\" + name);
                    return true;
                }
                catch (Exception e)
                {
                    Log("删除失败 " + label + "\\" + name + " " + e.Message);
                    return false;
                }
            }
            return false;
        }

        public static bool DelStartup(string name)
        {
            foreach (string dir in StartDirs())
            {
                try
                {
                    string p = Path.Combine(dir, name);
                    if (File.Exists(p))
                    {
                        File.Delete(p);
                        Log("已删除启动文件 " + p);
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }

        public static string TargetOf(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return "";
            string c = cmd.Trim();
            if (c.StartsWith("\""))
            {
                int i = c.IndexOf('"', 1);
                c = i > 0 ? c.Substring(1, i - 1) : c.Substring(1);
            }
            else
            {
                int m = -1;
                string[] exts = { ".exe", ".dll", ".sys", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".scr", ".com" };
                string low = c.ToLower();
                foreach (string e in exts)
                {
                    int j = low.IndexOf(e);
                    if (j > 0)
                    {
                        int end = j + e.Length;
                        if (m < 0 || end < m) m = end;
                    }
                }
                if (m > 0) c = c.Substring(0, m);
                else
                {
                    int sp = c.IndexOf(' ');
                    if (sp > 0) c = c.Substring(0, sp);
                }
            }
            c = c.Trim().Trim('"');
            try
            {
                c = Environment.ExpandEnvironmentVariables(c);
                if (!Path.IsPathRooted(c)) c = Path.GetFullPath(c);
            }
            catch { }
            return c.ToLower();
        }

        // ---------- PE 签名 ----------
        public static bool? PeSigned(string p)
        {
            try
            {
                FileInfo fi = new FileInfo(p);
                if (fi.Length < 0x40) return null;
                using (FileStream f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] b = new byte[4];
                    f.Read(b, 0, 2);
                    if (b[0] != 'M' || b[1] != 'Z') return null;
                    f.Seek(0x3C, SeekOrigin.Begin);
                    f.Read(b, 0, 4);
                    int off = BitConverter.ToInt32(b, 0);
                    if (off <= 0 || off > fi.Length - 4) return null;
                    f.Seek(off, SeekOrigin.Begin);
                    f.Read(b, 0, 4);
                    if (!(b[0] == 'P' && b[1] == 'E')) return null;
                    f.Seek(off + 24, SeekOrigin.Begin);
                    f.Read(b, 0, 2);
                    int magic = BitConverter.ToInt16(b, 0);
                    int dd = off + 24 + (magic == 0x10B ? 96 : 112) + 8 * 4;
                    if (dd + 8 > fi.Length) return null;
                    f.Seek(dd, SeekOrigin.Begin);
                    byte[] q = new byte[8];
                    f.Read(q, 0, 8);
                    return BitConverter.ToInt32(q, 0) > 0 && BitConverter.ToInt32(q, 4) > 0;
                }
            }
            catch { return null; }
        }

        // ---------- 进程 ----------
        [DllImport("psapi.dll", SetLastError = true)]
        static extern bool EmptyWorkingSet(IntPtr h);
        [DllImport("kernel32.dll")]
        static extern IntPtr OpenProcess(int access, bool inherit, int pid);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);

        public class Proc
        {
            public int Pid;
            public string Name;
            public double Mb;
            public bool Crit;
        }

        static readonly string[] CRIT = { "system", "system idle process", "registry", "smss", "csrss",
            "wininit", "services", "lsass", "winlogon", "svchost", "dwm", "explorer", "fontdrvhost",
            "audiodg", "msmpeng" };

        public static List<Proc> Procs()
        {
            List<Proc> r = new List<Proc>();
            int me = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    string n = p.ProcessName;
                    double mb = p.WorkingSet64 / MB;
                    Proc x = new Proc();
                    x.Pid = p.Id; x.Name = n; x.Mb = mb;
                    x.Crit = p.Id == me || Array.IndexOf(CRIT, n.ToLower()) >= 0;
                    r.Add(x);
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
            r.Sort(delegate(Proc a, Proc b) { return b.Mb.CompareTo(a.Mb); });
            return r;
        }

        public static bool Trim(int pid)
        {
            IntPtr h = OpenProcess(0x0100 | 0x0400, false, pid);
            if (h == IntPtr.Zero) return false;
            bool ok = EmptyWorkingSet(h);
            CloseHandle(h);
            return ok;
        }

        public static int TrimMany(List<Proc> ps, out double saved)
        {
            double before = 0;
            foreach (Proc p in ps) before += p.Mb;
            int ok = 0;
            foreach (Proc p in ps) if (Trim(p.Pid)) ok++;
            System.Threading.Thread.Sleep(400);
            double after = 0;
            foreach (Proc p in ps)
            {
                try
                {
                    Process q = Process.GetProcessById(p.Pid);
                    after += q.WorkingSet64 / MB;
                    q.Dispose();
                }
                catch { }
            }
            saved = before - after;
            return ok;
        }

        // ---------- 盘 ----------
        public static List<string> Drives()
        {
            List<string> o = new List<string>();
            foreach (char c in "CDEFG")
                if (Directory.Exists(c + ":\\")) o.Add(c + ":\\");
            return o;
        }

        public static List<string[]> CleanTable()
        {
            string win = Environment.GetEnvironmentVariable("windir") ?? @"C:\Windows";
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            List<string[]> T = new List<string[]>();
            T.Add(new string[] { "用户临时文件", Environment.GetEnvironmentVariable("TEMP") ?? "" });
            T.Add(new string[] { "系统临时文件", Path.Combine(win, "Temp") });
            T.Add(new string[] { "Chrome 缓存", Path.Combine(la, @"Google\Chrome\User Data\Default\Cache") });
            T.Add(new string[] { "Chrome 代码缓存", Path.Combine(la, @"Google\Chrome\User Data\Default\Code Cache") });
            T.Add(new string[] { "Edge 缓存", Path.Combine(la, @"Microsoft\Edge\User Data\Default\Cache") });
            T.Add(new string[] { "用户崩溃转储", Path.Combine(la, "CrashDumps") });
            T.Add(new string[] { "系统崩溃转储", Path.Combine(win, "Minidump") });
            T.Add(new string[] { "错误报告队列", @"C:\ProgramData\Microsoft\Windows\WER\ReportQueue" });
            T.Add(new string[] { "错误报告归档", @"C:\ProgramData\Microsoft\Windows\WER\ReportArchive" });
            T.Add(new string[] { "组件安装日志", Path.Combine(win, @"Logs\CBS") });
            T.Add(new string[] { "更新下载缓存", Path.Combine(win, @"SoftwareDistribution\Download") });
            T.Add(new string[] { "传递优化缓存", Path.Combine(win, @"ServiceProfiles\NetworkService\AppData\Local\Microsoft\Windows\DeliveryOptimization") });
            return T;
        }

        // 返回 旧文件字节, 总字节, 文件数, 已删字节
        public static long[] CleanDir(string dir, int days, bool doIt, Func<bool> stop)
        {
            long[] r = new long[4];
            try { dir = Path.GetFullPath(dir); } catch { return r; }
            if (dir.Length <= 3 || !Directory.Exists(dir)) return r;
            DateTime cut = DateTime.Now.AddDays(-days);
            string root = dir.TrimEnd('\\') + "\\";
            Stack<string> st = new Stack<string>();
            st.Push(dir);
            while (st.Count > 0)
            {
                if (stop != null && stop()) break;
                string d = st.Pop();
                string[] subs;
                try { subs = Directory.GetDirectories(d); } catch { subs = new string[0]; }
                foreach (string s in subs) st.Push(s);
                string[] fs;
                try { fs = Directory.GetFiles(d); } catch { fs = new string[0]; }
                foreach (string f in fs)
                {
                    try
                    {
                        FileInfo fi = new FileInfo(f);
                        long sz = fi.Length;
                        r[1] += sz; r[2]++;
                        if (fi.LastWriteTime < cut)
                        {
                            r[0] += sz;
                            if (doIt)
                            {
                                try { fi.Delete(); r[3] += sz; } catch { }
                            }
                        }
                    }
                    catch { }
                }
            }
            return r;
        }

        public static readonly string[] SKIP = { "\\windows\\winsxs\\", "\\windows\\servicing\\",
            "\\windows\\softwaredistribution\\", "\\windows\\installer\\", "\\windows\\assembly\\",
            "\\windows\\microsoft.net\\", "\\windows\\prefetch\\", "\\windows\\logs\\",
            "\\windows\\system32\\logfiles\\", "\\windows\\csc\\", "\\windows\\containers\\",
            "\\system volume information\\", "\\$recycle.bin\\", "\\node_modules\\", "\\.git\\",
            "\\programdata\\package cache\\", "\\programdata\\microsoft\\windows defender\\",
            "\\recovery\\", "\\appdata\\local\\packages\\", "\\appdata\\local\\microsoft\\edge\\user data\\",
            "\\appdata\\local\\google\\chrome\\user data\\" };

        public static readonly string[] SKIPF = { "pagefile.sys", "hiberfil.sys", "swapfile.sys", "dumpstack.log.tmp" };

        public static bool Skipped(string dirPath)
        {
            string p = dirPath.ToLower() + "\\";
            foreach (string s in SKIP) if (p.Contains(s)) return true;
            return false;
        }

        // 遍历，返回文件数
        public static long Walk(List<string> roots, Action<string> onFile, Action<long> prog, Func<bool> stop)
        {
            long cnt = 0;
            foreach (string root in roots)
            {
                Stack<string> st = new Stack<string>();
                st.Push(root);
                while (st.Count > 0)
                {
                    if (stop != null && stop()) return cnt;
                    string d = st.Pop();
                    string[] subs;
                    try { subs = Directory.GetDirectories(d); } catch { subs = new string[0]; }
                    foreach (string s in subs)
                    {
                        if (Skipped(s)) continue;
                        try
                        {
                            FileAttributes a = File.GetAttributes(s);
                            if ((a & FileAttributes.ReparsePoint) != 0) continue;
                        }
                        catch { continue; }
                        st.Push(s);
                    }
                    string[] fs;
                    try { fs = Directory.GetFiles(d); } catch { fs = new string[0]; }
                    foreach (string f in fs)
                    {
                        string nm = Path.GetFileName(f).ToLower();
                        bool skip = false;
                        foreach (string s in SKIPF) if (nm == s) { skip = true; break; }
                        if (skip) continue;
                        cnt++;
                        if (onFile != null) onFile(f);
                        if (cnt % 20000 == 0)
                        {
                            if (stop != null && stop()) return cnt;
                            if (prog != null) prog(cnt);
                        }
                    }
                }
            }
            return cnt;
        }

        // ---------- 风险打分 ----------
        static readonly string[] PE = { ".exe", ".dll", ".sys", ".scr", ".cpl", ".ocx", ".drv", ".efi", ".com", ".pif", ".msi" };
        static readonly string[] SC = { ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".bat", ".cmd", ".hta", ".reg", ".lnk", ".jar" };
        static readonly string[] SYSNAME = { "svchost.exe", "lsass.exe", "csrss.exe", "services.exe", "winlogon.exe",
            "explorer.exe", "rundll32.exe", "conhost.exe", "wininit.exe", "smss.exe" };
        static readonly string[] HOT = { "c:\\windows\\temp", "c:\\windows\\tasks", "c:\\users\\public",
            "c:\\programdata\\", "c:\\$recycle.bin", "c:\\windows\\fonts" };

        public static int Risk(string path, long sz, bool hit, out string why)
        {
            int s = 0;
            List<string> w = new List<string>();
            string ext = Path.GetExtension(path).ToLower();
            string nm = Path.GetFileName(path);
            string dr = Path.GetDirectoryName(path) == null ? "" : Path.GetDirectoryName(path).ToLower();
            bool isPe = false;
            foreach (string e in PE) if (e == ext) { isPe = true; break; }
            if (isPe)
            {
                bool? sg = PeSigned(path);
                if (sg == true) s -= 15;
                else if (sg == false) { s += 30; w.Add("无数字签名"); }
                else { s += 10; w.Add("非标准 PE"); }
            }
            foreach (string e in SC) if (e == ext) { s += 20; w.Add("脚本/快捷方式 " + ext); break; }
            bool inhot = false;
            foreach (string h in HOT) if (dr.StartsWith(h)) { inhot = true; break; }
            if (inhot)
            {
                if (dr.StartsWith("c:\\windows\\temp") || dr.StartsWith("c:\\users\\public") || dr.StartsWith("c:\\windows\\tasks"))
                { s += 28; w.Add("落地在高危目录"); }
                else { s += 18; w.Add("落地在公共/程序数据目录"); }
            }
            else if (dr.StartsWith("c:"))
            {
                if (dr.Length <= 3) { s += 20; w.Add("直接落在盘根"); }
                else if (dr.Contains("\\downloads")) { s += 12; w.Add("在下载目录"); }
            }
            else s -= 5;
            string low = nm.ToLower();
            foreach (string sn in SYSNAME)
                if (low == sn && !(dr.StartsWith("c:\\windows\\system32") || dr.StartsWith("c:\\windows\\syswow64")))
                { s += 40; w.Add("冒充系统进程 " + nm); break; }
            string[] docx = { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".jpg", ".png", ".txt", ".zip", ".rar" };
            string[] runx = { ".exe", ".scr", ".bat", ".cmd", ".js", ".vbs", ".ps1" };
            foreach (string a in docx)
            {
                bool brk = false;
                foreach (string b in runx)
                    if (low.EndsWith(a + b)) { s += 25; w.Add("双扩展名伪装"); brk = true; break; }
                if (brk) break;
            }
            if (nm.IndexOf('\u202e') >= 0) { s += 20; w.Add("文件名含方向控制符"); }
            if (hit) { s += 45; w.Add("存在开机执行入口"); }
            if (s < 0) s = 0; if (s > 100) s = 100;
            why = string.Join(" / ", w.ToArray());
            return s;
        }

        // ---------- 基线 ----------
        public static long[] BuildBaseline(List<string> roots, Action<long> prog, Func<bool> stop)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            long n = Walk(roots, delegate(string p)
            {
                try
                {
                    FileInfo fi = new FileInfo(p);
                    d[p.ToLower()] = fi.Length + "|" + (long)(fi.LastWriteTimeUtc - new DateTime(1970, 1, 1)).TotalSeconds;
                }
                catch { }
            }, prog, stop);
            StringBuilder b = new StringBuilder();
            foreach (KeyValuePair<string, string> kv in d) b.Append(kv.Key).Append('|').Append(kv.Value).Append("\r\n");
            File.WriteAllText(BASEF, b.ToString(), Encoding.UTF8);
            return new long[] { n, d.Count };
        }

        public static Dictionary<string, string> LoadBaseline()
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            try
            {
                foreach (string ln in File.ReadAllLines(BASEF, Encoding.UTF8))
                {
                    int i = ln.LastIndexOf('|');
                    if (i < 0) continue;
                    int j = ln.LastIndexOf('|', i - 1);
                    if (j < 0) continue;
                    d[ln.Substring(0, j)] = ln.Substring(j + 1);
                }
            }
            catch { }
            return d;
        }

        public static void ScanDiff(List<string> roots, List<string> add, List<string> chg, out int gone,
            Action<long> prog, Func<bool> stop)
        {
            Dictionary<string, string> b = LoadBaseline();
            if (b.Count == 0) throw new Exception("还没有基线");
            Dictionary<string, string> seen = new Dictionary<string, string>();
            Walk(roots, delegate(string p)
            {
                try
                {
                    FileInfo fi = new FileInfo(p);
                    string k = p.ToLower();
                    string v = fi.Length + "|" + (long)(fi.LastWriteTimeUtc - new DateTime(1970, 1, 1)).TotalSeconds;
                    seen[k] = v;
                    if (b.ContainsKey(k))
                    {
                        if (b[k] != v) chg.Add(p);
                    }
                    else add.Add(p);
                }
                catch { }
            }, prog, stop);
            gone = 0;
            foreach (string k in b.Keys) if (!seen.ContainsKey(k.ToLower())) gone++;
        }

        public static HashSet<string> PersistTargets()
        {
            HashSet<string> s = new HashSet<string>();
            foreach (KeyValuePair<string, string> kv in ReadRuns())
            {
                string t = TargetOf(kv.Value);
                if (t.Length > 0) s.Add(t);
            }
            return s;
        }

        public static string Fmt(long sz)
        {
            double s = sz;
            if (s >= GB) return (s / GB).ToString("0.00") + " GB";
            if (s >= MB) return (s / MB).ToString("0") + " MB";
            if (s >= 1024) return (s / 1024).ToString("0") + " KB";
            return sz + " B";
        }

        public static string Run(string cmd, int timeoutMs, bool hide)
        {
            try
            {
                ProcessStartInfo si = new ProcessStartInfo("cmd.exe", "/c " + cmd);
                si.UseShellExecute = false;
                si.CreateNoWindow = hide;
                si.RedirectStandardOutput = true;
                si.RedirectStandardError = true;
                si.StandardOutputEncoding = Encoding.UTF8;
                Process p = Process.Start(si);
                System.Threading.Tasks.Task<string> t1 = p.StandardOutput.ReadToEndAsync();
                System.Threading.Tasks.Task<string> t2 = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs)) { try { p.Kill(); } catch { } }
                StringBuilder sb = new StringBuilder();
                try { sb.Append(t1.Result); } catch { }
                try { sb.Append(t2.Result); } catch { }
                return sb.ToString();
            }
            catch { return ""; }
        }
    }
}

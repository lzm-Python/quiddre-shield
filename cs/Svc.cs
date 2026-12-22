using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace QS
{
    public class SvcItem
    {
        public string Name = "";
        public string Display = "";
        public string ImagePath = "";
        public string Path = "";
        public int Start = 4;
        public int Type = 1;
        public string Kind = "";
        public string StartLabel = "";
        public string Sig = "";
        public string Risk = "";
        public bool System = false;
    }

    public static class Svc
    {
        [StructLayout(LayoutKind.Sequential)]
        struct SERVICE_STATUS
        {
            public uint dwServiceType;
            public uint dwCurrentState;
            public uint dwControlsAccepted;
            public uint dwWin32ExitCode;
            public uint dwServiceSpecificExitCode;
            public uint dwCheckPoint;
            public uint dwWaitHint;
        }

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr OpenSCManager(string machine, string db, uint access);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr OpenService(IntPtr hSCM, string name, uint access);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool ControlService(IntPtr hService, uint control, ref SERVICE_STATUS status);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool ChangeServiceConfig(IntPtr hService, uint serviceType, uint startType,
            uint errorControl, string binaryPath, string loadOrderGroup, IntPtr tagId,
            string dependencies, string startName, string password, string displayName);

        [DllImport("advapi32.dll")]
        static extern bool CloseServiceHandle(IntPtr h);

        const uint SC_MANAGER_ALL = 0xF003F;
        const uint SERVICE_ALL = 0xF01FF;
        const uint SERVICE_CONTROL_STOP = 0x00000001;
        const uint SERVICE_NO_CHANGE = 0xFFFFFFFF;
        const uint SERVICE_DISABLED = 4;

        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
        static extern uint SHLoadIndirectString(string src, StringBuilder outBuf, uint cchOutBuf, IntPtr reserved);

        // 服务的显示名常写成 @%SystemRoot%\...dll,-123 这种间接字符串，解析成真名
        public static string Resolve(string s)
        {
            if (string.IsNullOrEmpty(s) || s[0] != '@') return s;
            try
            {
                StringBuilder sb = new StringBuilder(700);
                uint r = SHLoadIndirectString(s, sb, (uint)sb.Capacity, IntPtr.Zero);
                if (r == 0 && sb.Length > 0) return sb.ToString();
            }
            catch { }
            return s;
        }

        public static string Clean(string imagePath)
        {
            if (string.IsNullOrEmpty(imagePath)) return "";
            string s = imagePath.Trim();
            s = Environment.ExpandEnvironmentVariables(s);
            s = s.Replace("\\SystemRoot\\", Environment.GetEnvironmentVariable("SystemRoot") + "\\");
            if (s.StartsWith("\\??\\")) s = s.Substring(4);
            if (s.StartsWith("\\\\?\\")) s = s.Substring(4);
            s = s.Trim();
            if (s.StartsWith("\""))
            {
                int q = s.IndexOf('"', 1);
                if (q > 1) s = s.Substring(1, q - 1);
            }
            string ls = s.ToLower();
            int e = ls.IndexOf(".exe");
            if (e > 0) s = s.Substring(0, e + 4).Trim();
            else
            {
                int y = ls.IndexOf(".sys");
                if (y > 0) s = s.Substring(0, y + 4).Trim();
                else
                {
                    int d = ls.IndexOf(".dll");
                    if (d > 0) s = s.Substring(0, d + 4).Trim();
                    else
                    {
                        int sp = s.IndexOf(' ');
                        if (sp > 0) s = s.Substring(0, sp);
                    }
                }
            }
            return Abs(s);
        }

        // 服务里写相对路径的，都是相对系统目录
        static string Abs(string s)
        {
            if (s.Length == 0) return s;
            if (s.Length >= 2 && s[1] == ':') return s;
            if (s.StartsWith("\\\\")) return s;
            string w = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return w + "\\" + s.TrimStart('\\');
        }

        static bool BadDir(string path)
        {
            if (path.Length == 0) return false;
            string lp = path.ToLower();
            return lp.Contains("\\temp\\") || lp.Contains("\\downloads\\") || lp.Contains("\\users\\public\\")
                || lp.Contains("\\$recycle.bin") || lp.Contains("\\appdata\\") || lp.Contains("\\programdata\\temp\\")
                || lp.Contains("\\desktop\\") || lp.Contains("\\documents\\");
        }

        public static List<SvcItem> All()
        {
            List<SvcItem> res = new List<SvcItem>();
            string windir = Environment.GetFolderPath(Environment.SpecialFolder.Windows).ToLower();
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services"))
            {
                if (k == null) return res;
                foreach (string nm in k.GetSubKeyNames())
                {
                    try
                    {
                        using (RegistryKey sk = k.OpenSubKey(nm))
                        {
                            if (sk == null) continue;
                            object dn = sk.GetValue("DisplayName");
                            object ip = sk.GetValue("ImagePath");
                            object st = sk.GetValue("Start");
                            object ty = sk.GetValue("Type");
                            if (ip == null) continue;

                            SvcItem it = new SvcItem();
                            it.Name = nm;
                            string disp = dn == null ? nm : Resolve(Convert.ToString(dn));
                            if (disp.StartsWith("@")) disp = nm;
                            it.Display = disp;
                            it.ImagePath = Convert.ToString(ip);
                            it.Path = Clean(it.ImagePath);
                            try { it.Start = st == null ? 4 : Convert.ToInt32(st); } catch { it.Start = 4; }
                            try { it.Type = ty == null ? 1 : Convert.ToInt32(ty); } catch { it.Type = 1; }

                            bool drv = (it.Type & 1) != 0 || (it.Type & 2) != 0;
                            it.Kind = drv ? "驱动" : "服务";
                            switch (it.Start)
                            {
                                case 0: it.StartLabel = "引导"; break;
                                case 1: it.StartLabel = "系统"; break;
                                case 2: it.StartLabel = "自动"; break;
                                case 3: it.StartLabel = "手动"; break;
                                default: it.StartLabel = "禁用"; break;
                            }

                            bool sysDir = it.Path.Length > 0 && it.Path.ToLower().StartsWith(windir);
                            it.System = sysDir;
                            if (it.Path.Length == 0) it.Risk = it.Start <= 2 ? "路径为空" : "";
                            else if (!File.Exists(it.Path))
                            {
                                it.Sig = "缺失";
                                it.Risk = it.Start <= 2 ? "文件缺失" : "";
                            }
                            else if (BadDir(it.Path)) it.Risk = "可疑路径";
                            else
                            {
                                bool? sig = Core.PeSigned(it.Path);
                                if (sig == true) it.Sig = "有";
                                else if (sig == false)
                                {
                                    // 系统目录里的文件多数靠 catalog 签名，PE 本身没内嵌证书，不据此判风险
                                    it.Sig = sysDir ? "catalog" : "无";
                                    if (!sysDir && it.Start <= 2) it.Risk = "未签名自启";
                                }
                                else it.Sig = "?";
                            }
                            res.Add(it);
                        }
                    }
                    catch { }
                }
            }
            res.Sort(delegate(SvcItem a, SvcItem b)
            {
                int ra = a.Risk.Length > 0 ? 0 : 1;
                int rb = b.Risk.Length > 0 ? 0 : 1;
                if (ra != rb) return ra - rb;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return res;
        }

        static IntPtr SvcHandle(string name, out IntPtr scm)
        {
            scm = OpenSCManager(null, null, SC_MANAGER_ALL);
            if (scm == IntPtr.Zero) return IntPtr.Zero;
            IntPtr h = OpenService(scm, name, SERVICE_ALL);
            return h;
        }

        public static string Stop(string name)
        {
            IntPtr scm = IntPtr.Zero;
            IntPtr h = SvcHandle(name, out scm);
            if (h == IntPtr.Zero) { if (scm != IntPtr.Zero) CloseServiceHandle(scm); return "打不开服务，可能需要管理员"; }
            try
            {
                SERVICE_STATUS st = new SERVICE_STATUS();
                if (!ControlService(h, SERVICE_CONTROL_STOP, ref st))
                    return "停止失败：" + new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message;
                return "已发送停止";
            }
            finally
            {
                CloseServiceHandle(h);
                if (scm != IntPtr.Zero) CloseServiceHandle(scm);
            }
        }

        public static string Disable(string name)
        {
            IntPtr scm = IntPtr.Zero;
            IntPtr h = SvcHandle(name, out scm);
            if (h == IntPtr.Zero) { if (scm != IntPtr.Zero) CloseServiceHandle(scm); return "打不开服务，可能需要管理员"; }
            try
            {
                if (!ChangeServiceConfig(h, SERVICE_NO_CHANGE, SERVICE_DISABLED, SERVICE_NO_CHANGE,
                    null, null, IntPtr.Zero, null, null, null, null))
                    return "改启动方式失败：" + new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error()).Message;
                return "已设为禁用，下次开机不再拉起";
            }
            finally
            {
                CloseServiceHandle(h);
                if (scm != IntPtr.Zero) CloseServiceHandle(scm);
            }
        }
    }
}

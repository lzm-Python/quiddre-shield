using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace QS
{
    public class HungWin
    {
        public IntPtr Hwnd;
        public int Pid;
        public string Proc;
        public string Title;
    }

    public static class Hung
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);

        [DllImport("user32.dll")]
        static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")]
        static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        static extern bool IsHungAppWindow(IntPtr h);
        [DllImport("user32.dll")]
        static extern int GetWindowThreadProcessId(IntPtr h, out int pid);

        public static List<HungWin> Windows()
        {
            List<HungWin> o = new List<HungWin>();
            EnumProc cb = delegate(IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h)) return true;
                StringBuilder sb = new StringBuilder(512);
                int n = GetWindowTextW(h, sb, 512);
                if (n == 0) return true;
                if (!IsHungAppWindow(h)) return true;
                int pid;
                GetWindowThreadProcessId(h, out pid);
                HungWin w = new HungWin();
                w.Hwnd = h; w.Pid = pid; w.Title = sb.ToString(); w.Proc = ProcName(pid);
                o.Add(w);
                return true;
            };
            EnumWindows(cb, IntPtr.Zero);
            return o;
        }

        public static string ProcName(int pid)
        {
            try
            {
                Process p = Process.GetProcessById(pid);
                string n = p.ProcessName;
                p.Dispose();
                return n;
            }
            catch { return "?"; }
        }

        public static bool Kill(int pid)
        {
            try
            {
                Process p = Process.GetProcessById(pid);
                p.Kill();
                if (!p.WaitForExit(5000))
                {
                    return false;
                }
                p.Dispose();
                return true;
            }
            catch { return false; }
        }
    }
}

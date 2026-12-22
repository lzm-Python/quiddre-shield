using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace QS
{
    public class Occupant
    {
        public int Pid;
        public string Proc = "";
        public string App = "";
        public string Service = "";
        public string Kind = "";
        public string Path = "";
    }

    // 用 Windows Restart Manager 查“这个文件被谁占着”，不需要遍历句柄、不需要管理员
    public static class Rm
    {
        [StructLayout(LayoutKind.Sequential)]
        struct FILETIME_T
        {
            public uint Lo;
            public uint Hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct RM_UNIQUE_PROCESS
        {
            public int dwProcessId;
            public FILETIME_T ProcessStartTime;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct RM_PROCESS_INFO
        {
            public RM_UNIQUE_PROCESS Process;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
            public string strAppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
            public string strServiceShortName;
            public int ApplicationType;
            public uint AppStatus;
            public uint TSSessionId;
            [MarshalAs(UnmanagedType.Bool)]
            public bool bRestartable;
        }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmStartSession(out uint pSessionHandle, int dwSessionFlags, string strSessionKey);

        [DllImport("rstrtmgr.dll")]
        static extern int RmEndSession(uint pSessionHandle);

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmRegisterResources(uint pSessionHandle,
            uint nFiles, string[] rgsFilenames,
            uint nApplications, RM_UNIQUE_PROCESS[] rgApplications,
            uint nServices, string[] rgsServiceNames);

        [DllImport("rstrtmgr.dll")]
        static extern int RmGetList(uint dwSessionHandle,
            out uint pnProcInfoNeeded, ref uint pnProcInfo,
            [In, Out] RM_PROCESS_INFO[] rgAffectedApps, ref uint lpdwRebootReasons);

        const int ERROR_MORE_DATA = 234;

        static string KindOf(int t)
        {
            switch (t)
            {
                case 1: return "主窗口";
                case 2: return "后台窗口";
                case 3: return "服务";
                case 4: return "资源管理器";
                case 5: return "控制台";
                case 100: return "关键进程";
                default: return "未知";
            }
        }

        public static List<Occupant> Who(string path, out string err)
        {
            err = "";
            List<Occupant> res = new List<Occupant>();
            uint handle = 0;
            int r = RmStartSession(out handle, 0, Guid.NewGuid().ToString("N"));
            if (r != 0) { err = "会话启动失败 " + r; return null; }
            try
            {
                string[] files = new string[] { path };
                r = RmRegisterResources(handle, 1, files, 0, null, 0, null);
                if (r != 0) { err = "登记资源失败 " + r; return null; }

                uint need = 0, count = 0, reasons = 0;
                RM_PROCESS_INFO[] infos = new RM_PROCESS_INFO[1];
                r = RmGetList(handle, out need, ref count, infos, ref reasons);
                if (r == ERROR_MORE_DATA)
                {
                    count = need;
                    infos = new RM_PROCESS_INFO[need];
                    r = RmGetList(handle, out need, ref count, infos, ref reasons);
                }
                if (r != 0 && r != ERROR_MORE_DATA) { err = "取列表失败 " + r; return null; }

                for (uint i = 0; i < count && i < infos.Length; i++)
                {
                    Occupant o = new Occupant();
                    o.Pid = infos[i].Process.dwProcessId;
                    o.App = infos[i].strAppName;
                    o.Service = infos[i].strServiceShortName;
                    o.Kind = KindOf(infos[i].ApplicationType);
                    try
                    {
                        Process p = Process.GetProcessById(o.Pid);
                        o.Proc = p.ProcessName;
                        p.Dispose();
                    }
                    catch { o.Proc = "?"; }
                    res.Add(o);
                }
                return res;
            }
            finally
            {
                RmEndSession(handle);
            }
        }
    }
}

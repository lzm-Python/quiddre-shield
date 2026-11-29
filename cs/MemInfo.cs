using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace QS
{
    // 对标资源监视器的进程内存取数：一次 NtQuerySystemInformation 拿全表
    public static class MemInfo
    {
        public class Row
        {
            public long CommitKb;
            public long WsKb;
            public long ShareKb;
            public long PrivKb;
            public long Hard;
            public int HardPerSec = -1;
        }

        [DllImport("ntdll.dll")]
        static extern int NtQuerySystemInformation(int cls, IntPtr buf, int len, out int retLen);

        static Dictionary<int, long> prevHard = new Dictionary<int, long>();
        static long prevMs = 0;
        static readonly Stopwatch clk = Stopwatch.StartNew();

        public static Dictionary<int, Row> Snapshot()
        {
            Dictionary<int, Row> map = new Dictionary<int, Row>();
            IntPtr buf = IntPtr.Zero;
            int size = 1 << 21;
            int ret = 0;
            for (int i = 0; i < 6; i++)
            {
                buf = Marshal.AllocHGlobal(size);
                ret = NtQuerySystemInformation(5, buf, size, out ret);
                if (ret == 0) break;
                Marshal.FreeHGlobal(buf);
                buf = IntPtr.Zero;
                size *= 2;
            }
            if (buf == IntPtr.Zero) return map;

            bool x64 = IntPtr.Size == 8;
            int oWs = x64 ? 144 : 104;
            int oCommit = x64 ? 184 : 124;
            int oPid = x64 ? 80 : 68;

            long now = clk.ElapsedMilliseconds;
            long span = prevMs == 0 ? 0 : now - prevMs;
            Dictionary<int, long> cur = new Dictionary<int, long>();

            try
            {
                IntPtr p = buf;
                for (int n = 0; n < 5000; n++)
                {
                    int next = Marshal.ReadInt32(p, 0);
                    int pid = x64 ? (int)Marshal.ReadInt64(p, oPid) : Marshal.ReadInt32(p, oPid);
                    long privWs = Marshal.ReadInt64(p, 8);
                    int hard = Marshal.ReadInt32(p, 16);
                    long ws = Marshal.ReadInt64(p, oWs);
                    long commit = Marshal.ReadInt64(p, oCommit);
                    if (pid > 0 && !map.ContainsKey(pid))
                    {
                        Row r = new Row();
                        r.PrivKb = privWs / 1024;
                        r.WsKb = ws / 1024;
                        r.CommitKb = commit / 1024;
                        r.ShareKb = r.WsKb - r.PrivKb;
                        if (r.ShareKb < 0) r.ShareKb = 0;
                        r.Hard = hard;
                        long ph;
                        if (span > 0 && prevHard.TryGetValue(pid, out ph))
                        {
                            long d = hard - ph;
                            if (d < 0) d = 0;
                            r.HardPerSec = (int)(d * 1000 / span);
                        }
                        map[pid] = r;
                        cur[pid] = hard;
                    }
                    if (next == 0) break;
                    p = new IntPtr(p.ToInt64() + next);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
            prevHard = cur;
            prevMs = now;
            return map;
        }
    }
}

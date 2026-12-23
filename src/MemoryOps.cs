using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;

namespace DeltaTweakKit
{
    public enum MemoryArea
    {
        WorkingSet,
        StandbyList,
        StandbyListLowPriority,
        ModifiedPageList,
        ModifiedFileCache,
        RegistryCache,
        CombinedPageList
    }

    public class MemoryAreaResult
    {
        public MemoryArea Area;
        public bool Ok;
        public int Status;
        public string Detail;
    }

    public class MemorySnapshot
    {
        public long TotalBytes;
        public long AvailBytes;

        /// <summary>
        /// 提交上限（物理内存 + 页面文件），也就是任务管理器里的「虚拟内存」总量
        /// </summary>
        public long TotalPageFileBytes;

        /// <summary>
        /// 还能提交的虚拟内存量
        /// </summary>
        public long AvailPageFileBytes;

        public long UsedBytes { get { return TotalBytes - AvailBytes; } }

        public long UsedPageFileBytes { get { return TotalPageFileBytes - AvailPageFileBytes; } }
    }

    public static class MemoryOps
    {
        private const int InfoClassFileCache = 21;
        private const int InfoClassMemoryList = 80;
        private const int InfoClassCombinePhysicalMemory = 130;
        private const int InfoClassRegistryReconciliation = 155;

        private const int MemoryEmptyWorkingSets = 2;
        private const int MemoryFlushModifiedList = 3;
        private const int MemoryPurgeStandbyList = 4;
        private const int MemoryPurgeLowPriorityStandbyList = 5;

        private const int StatusSuccess = 0;
        private const int StatusInfoLengthMismatch = unchecked((int)0xC0000004);

        private const uint TokenAdjustPrivileges = 0x0020;
        private const uint TokenQuery = 0x0008;
        private const uint SePrivilegeEnabled = 0x00000002;
        private const int ErrorNotAllAssigned = 1300;

        private const uint ProcessSetQuota = 0x0100;
        private const uint ProcessQueryInformation = 0x0400;

        private const string PrivilegeProfileSingleProcess = "SeProfileSingleProcessPrivilege";
        private const string PrivilegeIncreaseQuota = "SeIncreaseQuotaPrivilege";

        [StructLayout(LayoutKind.Sequential)]
        private struct Luid
        {
            public uint LowPart;
            public int HighPart;
        }

        // LUID 的对齐是 4，用两个 32 位字段表示，避免 C# 默认把 long 对齐到 8。
        [StructLayout(LayoutKind.Sequential)]
        private struct TokenPrivileges
        {
            public uint PrivilegeCount;
            public Luid Luid;
            public uint Attributes;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatusEx
        {
            public uint Length;
            public uint MemoryLoad;
            public ulong TotalPhys;
            public ulong AvailPhys;
            public ulong TotalPageFile;
            public ulong AvailPageFile;
            public ulong TotalVirtual;
            public ulong AvailVirtual;
            public ulong AvailExtendedVirtual;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryCombineInformationEx
        {
            public IntPtr Handle;
            public IntPtr PagesCombined;
            public long Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SystemFileCacheInformation
        {
            public long CurrentSize;
            public long PeakSize;
            public uint PageFaultCount;
            public long MinimumWorkingSet;
            public long MaximumWorkingSet;
            public long CurrentSizeIncludingTransitionInPages;
            public long PeakSizeIncludingTransitionInPages;
            public uint TransitionRePurposeCount;
            public uint Flags;
        }

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(int systemInformationClass,
            IntPtr systemInformation, uint systemInformationLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetSystemFileCacheSize(IntPtr minimumFileCacheSize,
            IntPtr maximumFileCacheSize, int flags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint desiredAccess, bool inheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessWorkingSetSize(IntPtr processHandle,
            IntPtr minimumWorkingSetSize, IntPtr maximumWorkingSetSize);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess,
            out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string systemName, string name, ref Luid luid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr tokenHandle, bool disableAllPrivileges,
            ref TokenPrivileges newState, int bufferLength, IntPtr previousState, IntPtr returnLength);

        public static IList<MemoryArea> AllAreas()
        {
            return new List<MemoryArea> {
                MemoryArea.WorkingSet,
                MemoryArea.StandbyList,
                MemoryArea.StandbyListLowPriority,
                MemoryArea.ModifiedPageList,
                MemoryArea.ModifiedFileCache,
                MemoryArea.RegistryCache,
                MemoryArea.CombinedPageList
            };
        }

        public static string GetAreaName(MemoryArea area)
        {
            switch (area)
            {
                case MemoryArea.WorkingSet: return "工作集";
                case MemoryArea.StandbyList: return "备用列表";
                case MemoryArea.StandbyListLowPriority: return "备用列表（低优先级）";
                case MemoryArea.ModifiedPageList: return "已修改页列表";
                case MemoryArea.ModifiedFileCache: return "已修改文件缓存";
                case MemoryArea.RegistryCache: return "注册表缓存";
                case MemoryArea.CombinedPageList: return "合并页列表";
                default: return null;
            }
        }

        public static bool IsDefaultChecked(MemoryArea area)
        {
            // 低优先级备用列表与「备用列表」作用重叠，默认只留更彻底的那项
            return area != MemoryArea.StandbyListLowPriority;
        }

        /// <summary>
        /// 清理项的通俗说明，给界面上看不懂术语的用户看
        /// </summary>
        /// <param name="area">清理项</param>
        /// <returns>一句话说明该清理项释放的是什么内存；未知清理项返回 null</returns>
        public static string GetAreaDescription(MemoryArea area)
        {
            switch (area)
            {
                case MemoryArea.WorkingSet: return "让所有程序释放暂时用不到的内存";
                case MemoryArea.StandbyList: return "清空已关闭程序留下的缓存页，腾内存最有效";
                case MemoryArea.StandbyListLowPriority: return "只清最不常用的缓存页，效果温和";
                case MemoryArea.ModifiedPageList: return "把还没写进硬盘的内存页先写回硬盘";
                case MemoryArea.ModifiedFileCache: return "收缩系统文件缓存占用的内存";
                case MemoryArea.RegistryCache: return "把注册表缓存刷出内存";
                case MemoryArea.CombinedPageList: return "清理内存页合并列表";
                default: return null;
            }
        }

        public static MemorySnapshot ReadMemory()
        {
            var status = new MemoryStatusEx();
            status.Length = (uint)Marshal.SizeOf(typeof(MemoryStatusEx));

            var snapshot = new MemorySnapshot();
            if (GlobalMemoryStatusEx(ref status))
            {
                snapshot.TotalBytes = (long)status.TotalPhys;
                snapshot.AvailBytes = (long)status.AvailPhys;
                snapshot.TotalPageFileBytes = (long)status.TotalPageFile;
                snapshot.AvailPageFileBytes = (long)status.AvailPageFile;
            }
            return snapshot;
        }

        /// <summary>
        /// 把字节数格式化成带单位的 GB 文本
        /// </summary>
        /// <param name="bytes">字节数</param>
        /// <returns>形如「15.36 GB」的文本，保留两位小数</returns>
        /// <remarks>
        /// 保留两位小数：内存占用的变化常常在几十 MB 量级，一位小数时同一秒内看不出变化，
        /// 定时刷新后数字像是没动
        ///
        /// 本方法变更记录：
        /// 2026-12-23  DeltaTweakKit项目组  小数位由一位改为两位
        /// </remarks>
        public static string FormatBytes(long bytes)
        {
            return (bytes / 1073741824.0).ToString("F2", CultureInfo.InvariantCulture) + " GB";
        }

        /// <summary>
        /// 把「部分占总量」的比例格式化成百分比文本
        /// </summary>
        /// <param name="part">部分值，通常是已用字节数</param>
        /// <param name="total">总量，为 0 时无法计算</param>
        /// <returns>形如「89.8%」的文本；总量为 0 时返回「--%」</returns>
        /// <remarks>
        /// 保留一位小数：整数百分比在占用接近满载时几乎不动，看不出清理前后的差别
        ///
        /// 本方法变更记录：
        /// 2026-12-23  DeltaTweakKit项目组  初始版本，内存占用文字补上百分比
        /// </remarks>
        public static string FormatPercent(long part, long total)
        {
            if (total <= 0) return "--%";
            return (part * 100.0 / total).ToString("F1", CultureInfo.InvariantCulture) + "%";
        }

        public static string DescribeNtStatus(int status)
        {
            switch (status)
            {
                case StatusSuccess: return "成功";
                case unchecked((int)0xC0000001): return "操作失败";
                case unchecked((int)0xC0000002): return "系统未实现该功能";
                case StatusInfoLengthMismatch: return "长度不匹配";
                case unchecked((int)0xC000000D): return "参数无效";
                case unchecked((int)0xC0000022): return "权限不足";
                case unchecked((int)0xC00000BB): return "系统不支持";
                default: return "错误码 0x" + status.ToString("X8");
            }
        }

        public static string FormatResultLine(MemoryAreaResult result)
        {
            string name = GetAreaName(result.Area);
            if (result.Ok)
            {
                string line = "✅ " + name + "：成功";
                if (!string.IsNullOrEmpty(result.Detail)) line += "（" + result.Detail + "）";
                return line;
            }

            string reason = DescribeNtStatus(result.Status);
            string text = "❌ " + name + "：失败（" + reason;
            if (!reason.Contains("0x")) text += "，0x" + result.Status.ToString("X8");
            text += "）";
            if (!string.IsNullOrEmpty(result.Detail)) text += "；" + result.Detail;
            return text;
        }

        public static string FormatDelta(MemorySnapshot before, MemorySnapshot after)
        {
            long diff = after.AvailBytes - before.AvailBytes;
            string sign = diff >= 0 ? "+" : "-";
            return "可用内存：" + FormatBytes(before.AvailBytes) + " → " + FormatBytes(after.AvailBytes)
                + "（" + sign + FormatBytes(Math.Abs(diff)) + "）";
        }

        public static MemoryAreaResult Clean(MemoryArea area)
        {
            try
            {
                switch (area)
                {
                    case MemoryArea.WorkingSet:
                        return CleanMemoryList(area, MemoryEmptyWorkingSets);
                    case MemoryArea.StandbyList:
                        return CleanMemoryList(area, MemoryPurgeStandbyList);
                    case MemoryArea.StandbyListLowPriority:
                        return CleanMemoryList(area, MemoryPurgeLowPriorityStandbyList);
                    case MemoryArea.ModifiedPageList:
                        return CleanMemoryList(area, MemoryFlushModifiedList);
                    case MemoryArea.ModifiedFileCache:
                        return CleanFileCache(area);
                    case MemoryArea.RegistryCache:
                        return MakeResult(area,
                            NtSetSystemInformation(InfoClassRegistryReconciliation, IntPtr.Zero, 0), null);
                    case MemoryArea.CombinedPageList:
                        return CleanCombinedPageList(area);
                    default:
                        return MakeResult(area, unchecked((int)0xC000000D), "未知的清理项");
                }
            }
            catch (Exception ex)
            {
                return MakeResult(area, unchecked((int)0xC0000001), ex.Message);
            }
        }

        /// <summary>
        /// 当前正在运行的进程名列表（不含 .exe 扩展名），去重并按名称排序
        /// </summary>
        /// <returns>进程名列表；读取失败的进程直接跳过，不影响其余进程</returns>
        public static IList<string> GetRunningProcessNames()
        {
            var names = new List<string>();
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    names.Add(process.ProcessName);
                }
                catch
                {
                    // 进程在枚举过程中退出时会抛异常，属正常情况，跳过即可
                }
                finally
                {
                    process.Dispose();
                }
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);

            var result = new List<string>();
            string last = null;
            foreach (var name in names)
            {
                if (!string.Equals(name, last, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(name);
                    last = name;
                }
            }
            return result;
        }

        /// <summary>
        /// 执行一项清理；清理「工作集」且有排除名单时改为逐个进程收缩，跳过名单里的进程
        /// </summary>
        /// <param name="area">清理项</param>
        /// <param name="excludedProcesses">不处理的进程名列表，可为 null 或空</param>
        /// <returns>清理结果；排除名单为空时与 <see cref="Clean(MemoryArea)"/> 行为一致</returns>
        public static MemoryAreaResult Clean(MemoryArea area, IList<string> excludedProcesses)
        {
            if (area == MemoryArea.WorkingSet && excludedProcesses != null && excludedProcesses.Count > 0)
                return CleanWorkingSetExcept(excludedProcesses);
            return Clean(area);
        }

        /// <summary>
        /// 逐个进程收缩工作集，跳过排除名单里的进程
        /// </summary>
        /// <param name="excludedProcesses">不处理的进程名列表，大小写不敏感</param>
        /// <returns>清理结果，Detail 里给出已处理、已跳过与无权限的进程数量</returns>
        /// <remarks>
        /// 系统级的「清空工作集」命令会连排除名单里的进程一起处理，无法跳过，
        /// 所以有排除名单时必须改成按进程单独收缩
        /// </remarks>
        private static MemoryAreaResult CleanWorkingSetExcept(IList<string> excludedProcesses)
        {
            int win32Error;
            if (!EnablePrivilege(PrivilegeIncreaseQuota, out win32Error))
                return MakeResult(MemoryArea.WorkingSet, win32Error,
                    "无法启用 " + PrivilegeIncreaseQuota + "（需要管理员权限）");

            var excluded = new HashSet<string>(excludedProcesses, StringComparer.OrdinalIgnoreCase);
            int trimmed = 0;
            int skipped = 0;
            int denied = 0;

            foreach (var process in Process.GetProcesses())
            {
                string name;
                int pid;
                try
                {
                    name = process.ProcessName;
                    pid = process.Id;
                }
                catch
                {
                    // 进程在枚举过程中退出，视为不存在即可
                    continue;
                }
                finally
                {
                    process.Dispose();
                }

                if (excluded.Contains(name))
                {
                    skipped++;
                    continue;
                }

                IntPtr handle = OpenProcess(ProcessSetQuota | ProcessQueryInformation, false, pid);
                if (handle == IntPtr.Zero)
                {
                    denied++;
                    continue;
                }

                try
                {
                    // 上下限都传 -1 表示让系统把该进程的工作集压到最小
                    if (SetProcessWorkingSetSize(handle, new IntPtr(-1), new IntPtr(-1))) trimmed++;
                    else denied++;
                }
                finally
                {
                    CloseHandle(handle);
                }
            }

            string detail = "已收缩 " + trimmed + " 个进程，跳过排除 " + skipped + " 个";
            if (denied > 0) detail += "，无权限 " + denied + " 个";

            if (trimmed == 0 && denied > 0)
                return MakeResult(MemoryArea.WorkingSet, unchecked((int)0xC0000022), detail);
            return MakeResult(MemoryArea.WorkingSet, StatusSuccess, detail);
        }

        private static MemoryAreaResult CleanMemoryList(MemoryArea area, int command)
        {
            int win32Error;
            if (!EnablePrivilege(PrivilegeProfileSingleProcess, out win32Error))
                return MakeResult(area, win32Error,
                    "无法启用 " + PrivilegeProfileSingleProcess + "（需要管理员权限）");

            IntPtr buffer = Marshal.AllocHGlobal(4);
            try
            {
                Marshal.WriteInt32(buffer, command);
                return MakeResult(area,
                    NtSetSystemInformation(InfoClassMemoryList, buffer, 4), null);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static MemoryAreaResult CleanCombinedPageList(MemoryArea area)
        {
            int win32Error;
            if (!EnablePrivilege(PrivilegeProfileSingleProcess, out win32Error))
                return MakeResult(area, win32Error,
                    "无法启用 " + PrivilegeProfileSingleProcess + "（需要管理员权限）");

            int size = Marshal.SizeOf(typeof(MemoryCombineInformationEx));
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                for (int i = 0; i < size; i++) Marshal.WriteByte(buffer, i, 0);
                return MakeResult(area,
                    NtSetSystemInformation(InfoClassCombinePhysicalMemory, buffer, (uint)size), null);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        private static MemoryAreaResult CleanFileCache(MemoryArea area)
        {
            if (IntPtr.Size != 8)
                return MakeResult(area, unchecked((int)0xC00000BB), "仅支持 64 位系统");

            int win32Error;
            if (!EnablePrivilege(PrivilegeIncreaseQuota, out win32Error))
                return MakeResult(area, win32Error,
                    "无法启用 " + PrivilegeIncreaseQuota + "（需要管理员权限）");

            int size = Marshal.SizeOf(typeof(SystemFileCacheInformation));
            IntPtr buffer = Marshal.AllocHGlobal(size);
            int status;
            try
            {
                var info = new SystemFileCacheInformation();
                info.MinimumWorkingSet = -1L;
                info.MaximumWorkingSet = -1L;
                Marshal.StructureToPtr(info, buffer, false);
                status = NtSetSystemInformation(InfoClassFileCache, buffer, (uint)size);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }

            if (status == StatusSuccess)
            {
                SetSystemFileCacheSize(new IntPtr(-1), new IntPtr(-1), 0);
                return MakeResult(area, StatusSuccess, null);
            }

            // 结构体大小随 Windows 版本变化，长度不匹配时改用公开的 SetSystemFileCacheSize。
            if (status == StatusInfoLengthMismatch
                && SetSystemFileCacheSize(new IntPtr(-1), new IntPtr(-1), 0))
                return MakeResult(area, StatusSuccess, "已通过 SetSystemFileCacheSize 收缩文件缓存");

            return MakeResult(area, status, null);
        }

        private static bool EnablePrivilege(string name, out int win32Error)
        {
            IntPtr token;
            if (!OpenProcessToken(GetCurrentProcess(), TokenAdjustPrivileges | TokenQuery, out token))
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }

            try
            {
                var luid = new Luid();
                if (!LookupPrivilegeValue(null, name, ref luid))
                {
                    win32Error = Marshal.GetLastWin32Error();
                    return false;
                }

                var privileges = new TokenPrivileges();
                privileges.PrivilegeCount = 1;
                privileges.Luid = luid;
                privileges.Attributes = SePrivilegeEnabled;

                if (!AdjustTokenPrivileges(token, false, ref privileges, 0, IntPtr.Zero, IntPtr.Zero))
                {
                    win32Error = Marshal.GetLastWin32Error();
                    return false;
                }

                // AdjustTokenPrivileges 返回成功也可能没分配到特权，必须再看一次错误码。
                win32Error = Marshal.GetLastWin32Error();
                return win32Error != ErrorNotAllAssigned;
            }
            finally
            {
                CloseHandle(token);
            }
        }

        private static MemoryAreaResult MakeResult(MemoryArea area, int status, string detail)
        {
            var result = new MemoryAreaResult();
            result.Area = area;
            result.Ok = status == StatusSuccess;
            result.Status = status;
            result.Detail = detail;
            return result;
        }
    }
}

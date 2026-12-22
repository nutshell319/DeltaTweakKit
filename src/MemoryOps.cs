using System;
using System.Collections.Generic;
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

        public long UsedBytes { get { return TotalBytes - AvailBytes; } }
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
            return area == MemoryArea.WorkingSet || area == MemoryArea.StandbyList;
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
            }
            return snapshot;
        }

        public static string FormatBytes(long bytes)
        {
            return (bytes / 1073741824.0).ToString("F1", CultureInfo.InvariantCulture) + " GB";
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

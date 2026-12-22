/// <summary>
/// 只读系统体检的补充检测项：显卡驱动、显示模式、内存条、系统盘空间、页面文件、
/// 电源计划、GPU 调度、游戏模式、开机自启、系统更新与磁盘状态
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-22
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  初始版本，体检从三项扩到十四项
/// </remarks>
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DeltaTweakKit
{
    /// <summary>
    /// 一张显卡的驱动信息
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class GpuDriverInfo
    {
        /// <summary>
        /// 显卡名称
        /// </summary>
        public string Name;

        /// <summary>
        /// 驱动版本号，WMI 原始格式，例如 31.0.15.6614
        /// </summary>
        public string DriverVersion;

        /// <summary>
        /// 驱动发布日期；WMI 读不到或格式无效时为 <see cref="DateTime.MinValue"/>
        /// </summary>
        public DateTime DriverDate;
    }

    /// <summary>
    /// 主显示器当前的显示模式与该分辨率下支持的最高刷新率
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class DisplayModeInfo
    {
        /// <summary>
        /// 当前水平分辨率（像素）
        /// </summary>
        public int Width;

        /// <summary>
        /// 当前垂直分辨率（像素）
        /// </summary>
        public int Height;

        /// <summary>
        /// 当前刷新率（Hz）；读不到时为 0
        /// </summary>
        public int CurrentRefresh;

        /// <summary>
        /// 该分辨率下显卡驱动列出的最高刷新率（Hz）；只列出当前模式时等于当前刷新率
        /// </summary>
        public int MaxRefresh;
    }

    /// <summary>
    /// 一条内存条的插槽与容量信息
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  新增 BankLabel，插槽位置重复时靠它区分
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class MemorySlotInfo
    {
        /// <summary>
        /// 插槽位置，例如 DIMM_A1 或 ChannelA-DIMM0
        /// </summary>
        public string Locator;

        /// <summary>
        /// 通道标签，例如 P0 CHANNEL A；部分主板两条内存的插槽位置完全相同，靠它才能区分
        /// </summary>
        public string BankLabel;

        /// <summary>
        /// 单条容量（字节）；读不到时为 0
        /// </summary>
        public long CapacityBytes;
    }

    /// <summary>
    /// 一个页面文件的路径与已分配大小
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class PageFileInfo
    {
        /// <summary>
        /// 页面文件完整路径，例如 C:\pagefile.sys
        /// </summary>
        public string Name;

        /// <summary>
        /// 已分配大小（MB）
        /// </summary>
        public long AllocatedMegabytes;
    }

    /// <summary>
    /// 一块物理磁盘的型号、状态与容量
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class DiskDriveInfo
    {
        /// <summary>
        /// 磁盘型号
        /// </summary>
        public string Model;

        /// <summary>
        /// WMI 报告的运行状态，正常为 OK
        /// </summary>
        public string Status;

        /// <summary>
        /// 容量（字节）；读不到时为 0
        /// </summary>
        public long SizeBytes;

        /// <summary>
        /// 接口类型，例如 NVMe、SATA、SCSI
        /// </summary>
        public string InterfaceType;
    }

    /// <summary>
    /// 只读系统体检的补充检测项，纯静态方法集合，不可实例化
    /// </summary>
    /// <remarks>
    /// 采集（读 WMI、读注册表、调用 powercfg）与判定分开：
    /// 判定方法只接收内存里的数据，可以脱离真实机器做单元测试。
    /// 所有方法只读取信息，不修改任何设置
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  修掉本机实测暴露的四处取值问题：QFE 日期不是 DMTF 串、电源计划要按名称认出复制出来的节能方案、内存条插槽名重复、游戏模式在 Windows 11 上换了值名
    /// 2026-12-22  DeltaTweakKit项目组  初始版本，新增十一项只读检测
    /// </remarks>
    public static class HealthCheckExtra
    {
        /// <summary>
        /// 显卡驱动检测项的名称
        /// </summary>
        public const string TitleGpuDriver = "显卡驱动";

        /// <summary>
        /// 显示模式检测项的名称
        /// </summary>
        public const string TitleDisplayMode = "显示模式";

        /// <summary>
        /// 内存条检测项的名称
        /// </summary>
        public const string TitleMemoryModules = "内存条";

        /// <summary>
        /// 系统盘空间检测项的名称
        /// </summary>
        public const string TitleDiskSpace = "系统盘空间";

        /// <summary>
        /// 页面文件检测项的名称
        /// </summary>
        public const string TitlePageFile = "页面文件";

        /// <summary>
        /// 电源计划检测项的名称
        /// </summary>
        public const string TitlePowerPlan = "电源计划";

        /// <summary>
        /// GPU 调度检测项的名称
        /// </summary>
        public const string TitleGpuScheduling = "GPU 调度";

        /// <summary>
        /// 游戏模式检测项的名称
        /// </summary>
        public const string TitleGameMode = "游戏模式";

        /// <summary>
        /// 开机自启检测项的名称
        /// </summary>
        public const string TitleStartup = "开机自启";

        /// <summary>
        /// 系统更新检测项的名称
        /// </summary>
        public const string TitleWindowsUpdate = "系统更新";

        /// <summary>
        /// 磁盘状态检测项的名称
        /// </summary>
        public const string TitleDiskHealth = "磁盘状态";

        /// <summary>
        /// 驱动日期超过该月数视为过期
        /// </summary>
        /// <remarks>
        /// 24 个月：显卡厂商通常每月或每季度更新一次驱动，超过两年没更新基本可以确定是旧驱动；
        /// 阈值再短会把「本来就稳定、没必要更新」的情况误报成问题
        /// </remarks>
        private const int GpuDriverStaleMonths = 24;

        /// <summary>
        /// 距上次系统更新超过该天数视为过期
        /// </summary>
        /// <remarks>
        /// 90 天：Windows 的累积更新按月发布，三个月的间隔足以容纳一个跳过的更新周期
        /// </remarks>
        private const int UpdateStaleDays = 90;

        /// <summary>
        /// 系统盘剩余空间低于该字节数视为不足
        /// </summary>
        /// <remarks>
        /// 20 GB：系统盘要留出更新缓存、临时文件与页面文件的余量，
        /// 低于这个数时更新与大型游戏安装都会直接失败
        /// </remarks>
        private const long MinFreeBytes = 20L * 1024 * 1024 * 1024;

        /// <summary>
        /// 系统盘剩余空间低于该百分比视为不足
        /// </summary>
        /// <remarks>
        /// 10%：与 <see cref="MinFreeBytes"/> 取或关系，小容量盘靠百分比兜底、大容量盘靠绝对值兜底
        /// </remarks>
        private const int MinFreePercent = 10;

        /// <summary>
        /// 开机自启项达到该数量时提示精简
        /// </summary>
        /// <remarks>
        /// 8 项：常见装机软件的自启项在 3~6 个之间，超过 8 个时开机时间已经能被明显感觉到
        /// </remarks>
        private const int StartupWarnCount = 8;

        /// <summary>
        /// 调用 powercfg 的最长等待时间，单位毫秒
        /// </summary>
        private const int CommandTimeoutMs = 10000;

        /// <summary>
        /// 枚举显示模式的最大循环次数，防止驱动返回异常数据时死循环
        /// </summary>
        private const int MaxDisplayModes = 4096;

        /// <summary>
        /// 「平衡」电源计划的 GUID
        /// </summary>
        private const string GuidBalanced = "381b4222-f694-41f0-9685-ff5bb260df2e";

        /// <summary>
        /// 「高性能」电源计划的 GUID
        /// </summary>
        private const string GuidHighPerformance = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";

        /// <summary>
        /// 「节能」电源计划的 GUID
        /// </summary>
        private const string GuidPowerSaver = "a1841308-3541-4fab-bc81-f71556f20b4a";

        /// <summary>
        /// 「卓越性能」电源计划的 GUID
        /// </summary>
        private const string GuidUltimatePerformance = "e9a42b02-d5df-448d-aa00-03f14749eb61";

        /// <summary>
        /// 节能类计划的处理建议，内置与自定义计划共用同一段文字
        /// </summary>
        private const string PowerSaverAdvice =
            "，会压低 CPU 频率并限制显卡功耗，游戏中容易掉帧。请在「控制面板 → 电源选项」里改成平衡或高性能。";

        /// <summary>
        /// 枚举显示设置时取当前生效的模式
        /// </summary>
        private const int EnumCurrentSettings = -1;

        /// <summary>
        /// 显示模式结构，与 user32 的 DEVMODEW 一一对应
        /// </summary>
        /// <remarks>
        /// 必须声明完整字段：结构里有一段打印机与显示器共用的联合体，
        /// 少声明任何一段都会让后续字段整体错位，读出的分辨率与刷新率变成垃圾值
        /// </remarks>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmDeviceName;
            public ushort dmSpecVersion;
            public ushort dmDriverVersion;
            public ushort dmSize;
            public ushort dmDriverExtra;
            public uint dmFields;
            public int dmPositionX;
            public int dmPositionY;
            public uint dmDisplayOrientation;
            public uint dmDisplayFixedOutput;
            public short dmColor;
            public short dmDuplex;
            public short dmYResolution;
            public short dmTTOption;
            public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string dmFormName;
            public ushort dmLogPixels;
            public uint dmBitsPerPel;
            public uint dmPelsWidth;
            public uint dmPelsHeight;
            public uint dmDisplayFlags;
            public uint dmDisplayFrequency;
            public uint dmICMMethod;
            public uint dmICMIntent;
            public uint dmMediaType;
            public uint dmDitherType;
            public uint dmReserved1;
            public uint dmReserved2;
            public uint dmPanningWidth;
            public uint dmPanningHeight;
        }

        /// <summary>
        /// 枚举指定显示设备的显示设置
        /// </summary>
        /// <param name="deviceName">显示设备名，例如 \\.\DISPLAY1</param>
        /// <param name="modeNum">模式序号，-1 表示当前生效的模式</param>
        /// <param name="devMode">输出参数，调用前必须填好 dmSize</param>
        /// <returns>读取成功返回 true</returns>
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        /// <summary>
        /// 采集并判定显卡驱动是否过期
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckGpuDriver()
        {
            return AnalyzeGpuDriver(ReadGpuDrivers());
        }

        /// <summary>
        /// 根据显卡驱动信息判定是否过期
        /// </summary>
        /// <param name="drivers">显卡驱动信息，允许为 null 或包含无效条目</param>
        /// <returns>该项体检结论；读不到任何有效驱动日期时为 Unknown</returns>
        /// <remarks>
        /// 多张显卡按最新的驱动日期判定：只要有一张是新的，就说明用户有在维护驱动
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeGpuDriver(IList<GpuDriverInfo> drivers)
        {
            if (drivers == null || drivers.Count == 0)
                return MakeItem(TitleGpuDriver, HealthLevel.Unknown, "无法读取显卡驱动信息。");

            var texts = new List<string>();
            DateTime newest = DateTime.MinValue;
            foreach (var driver in drivers)
            {
                if (driver == null || string.IsNullOrEmpty(driver.Name)) continue;
                string date = driver.DriverDate == DateTime.MinValue
                    ? "驱动日期未知"
                    : driver.DriverDate.ToString("yyyy-MM-dd");
                texts.Add(driver.Name + "（驱动 " + driver.DriverVersion + "，" + date + "）");
                if (driver.DriverDate > newest) newest = driver.DriverDate;
            }

            if (texts.Count == 0)
                return MakeItem(TitleGpuDriver, HealthLevel.Unknown, "无法读取显卡驱动信息。");

            string all = string.Join("；", texts.ToArray());
            if (newest == DateTime.MinValue)
                return MakeItem(TitleGpuDriver, HealthLevel.Unknown, all + "。系统没有提供可靠的驱动日期，无法判断是否需要更新。");

            if (newest.AddMonths(GpuDriverStaleMonths) < DateTime.Now)
                return MakeItem(TitleGpuDriver, HealthLevel.Warn,
                    all + "。最新驱动已发布超过 " + GpuDriverStaleMonths + " 个月，建议到显卡厂商官网更新驱动。");

            return MakeItem(TitleGpuDriver, HealthLevel.Ok, all + "，驱动在有效期内。");
        }

        /// <summary>
        /// 采集并判定主显示器是否跑在最高刷新率
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckDisplayMode()
        {
            return AnalyzeDisplayMode(ReadDisplayMode());
        }

        /// <summary>
        /// 根据显示模式信息判定是否跑在最高刷新率
        /// </summary>
        /// <param name="mode">显示模式信息，允许为 null</param>
        /// <returns>该项体检结论；读不到当前模式或当前刷新率时为 Unknown</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeDisplayMode(DisplayModeInfo mode)
        {
            if (mode == null || mode.Width <= 0 || mode.Height <= 0)
                return MakeItem(TitleDisplayMode, HealthLevel.Unknown, "无法读取当前显示模式。");

            string resolution = mode.Width + "×" + mode.Height;
            if (mode.CurrentRefresh <= 0)
                return MakeItem(TitleDisplayMode, HealthLevel.Unknown,
                    "当前 " + resolution + "，但系统没有提供刷新率，无法判断是否跑在最高刷新率。");

            if (mode.MaxRefresh > mode.CurrentRefresh)
                return MakeItem(TitleDisplayMode, HealthLevel.Warn,
                    "当前 " + resolution + " @ " + mode.CurrentRefresh + " Hz，该分辨率下最高可到 "
                    + mode.MaxRefresh + " Hz。请在「设置 → 系统 → 显示 → 高级显示」里把刷新率调到最高。");

            return MakeItem(TitleDisplayMode, HealthLevel.Ok,
                "当前 " + resolution + " @ " + mode.CurrentRefresh + " Hz，已是该分辨率下的最高刷新率。");
        }

        /// <summary>
        /// 采集并判定内存条数量与总容量
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckMemoryModules()
        {
            return AnalyzeMemoryModules(ReadMemorySlots());
        }

        /// <summary>
        /// 根据内存条信息判定数量与总容量
        /// </summary>
        /// <param name="slots">内存条信息，允许为 null 或空集合</param>
        /// <returns>该项体检结论；读不到内存条时为 Unknown，只有一条时为 Warn</returns>
        /// <remarks>
        /// 只凭条数不能断言单双通道：部分主板单条也能跑双通道（弹性模式），
        /// 所以只提示可能性，不下结论
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeMemoryModules(IList<MemorySlotInfo> slots)
        {
            if (slots == null || slots.Count == 0)
                return MakeItem(TitleMemoryModules, HealthLevel.Unknown, "无法读取内存条信息。");

            long total = 0;
            var texts = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var slot in slots)
            {
                if (slot == null) continue;
                if (slot.CapacityBytes > 0) total += slot.CapacityBytes;

                string label = string.IsNullOrEmpty(slot.BankLabel) ? slot.Locator : slot.BankLabel;
                if (string.IsNullOrEmpty(label)) continue;

                // 个别主板给两条内存报同一个标签，补个序号免得看起来像重复读了同一条
                string unique = label;
                for (int suffix = 2; !seen.Add(unique); suffix++) unique = label + " #" + suffix;

                texts.Add(unique + " " + FormatBytes(slot.CapacityBytes));
            }

            if (texts.Count == 0)
                return MakeItem(TitleMemoryModules, HealthLevel.Unknown, "无法读取内存条信息。");

            string all = string.Join("，", texts.ToArray());
            string head = "共 " + texts.Count + " 条，合计 " + FormatBytes(total) + "（" + all + "）。";

            if (texts.Count == 1)
                return MakeItem(TitleMemoryModules, HealthLevel.Warn,
                    head + "只插了一条内存，带宽可能受限；加一条同规格内存组成双通道通常能提升帧数下限。");

            return MakeItem(TitleMemoryModules, HealthLevel.Ok, head);
        }

        /// <summary>
        /// 采集并判定系统盘剩余空间是否充足
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckDiskSpace()
        {
            string root = Path.GetPathRoot(Environment.SystemDirectory);
            if (string.IsNullOrEmpty(root))
                return MakeItem(TitleDiskSpace, HealthLevel.Unknown, "无法定位系统盘。");

            var drive = new DriveInfo(root);
            if (!drive.IsReady)
                return MakeItem(TitleDiskSpace, HealthLevel.Unknown, "系统盘 " + root + " 未就绪，无法读取容量。");

            return AnalyzeDiskSpace(root, drive.TotalSize, drive.AvailableFreeSpace);
        }

        /// <summary>
        /// 根据系统盘容量判定剩余空间是否充足
        /// </summary>
        /// <param name="root">盘符根路径，例如 C:\</param>
        /// <param name="totalBytes">总容量（字节）</param>
        /// <param name="freeBytes">剩余可用容量（字节）</param>
        /// <returns>该项体检结论；读不到容量时为 Unknown</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeDiskSpace(string root, long totalBytes, long freeBytes)
        {
            if (totalBytes <= 0)
                return MakeItem(TitleDiskSpace, HealthLevel.Unknown, "无法读取系统盘容量。");

            int percent = (int)(freeBytes * 100 / totalBytes);
            string text = "系统盘 " + root + " 剩余 " + FormatBytes(freeBytes) + " / 共 "
                + FormatBytes(totalBytes) + "（" + percent + "%）。";

            if (freeBytes < MinFreeBytes || percent < MinFreePercent)
                return MakeItem(TitleDiskSpace, HealthLevel.Warn,
                    text + "剩余空间偏少，系统更新、临时文件与页面文件都可能因此失败，建议清理到 20 GB 以上。");

            return MakeItem(TitleDiskSpace, HealthLevel.Ok, text + "剩余空间充足。");
        }

        /// <summary>
        /// 采集并判定页面文件是否存在
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckPageFile()
        {
            return AnalyzePageFile(ReadPageFiles());
        }

        /// <summary>
        /// 根据页面文件列表判定是否存在
        /// </summary>
        /// <param name="files">页面文件信息，允许为 null 或空集合</param>
        /// <returns>该项体检结论；没有任何页面文件时为 Warn</returns>
        /// <remarks>
        /// 不对大小做阈值判定：系统托管的页面文件会按内存压力动态伸缩，
        /// 空闲时分配得小是正常现象，按大小报警会一直误报
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzePageFile(IList<PageFileInfo> files)
        {
            if (files == null || files.Count == 0)
                return MakeItem(TitlePageFile, HealthLevel.Warn,
                    "未检测到页面文件。关闭页面文件后内存耗尽会直接导致程序崩溃，建议在「系统属性 → 高级 → 性能 → 虚拟内存」里改成系统托管。");

            long total = 0;
            var texts = new List<string>();
            foreach (var file in files)
            {
                if (file == null) continue;
                if (file.AllocatedMegabytes > 0) total += file.AllocatedMegabytes;
                texts.Add(file.Name + " " + file.AllocatedMegabytes + " MB");
            }

            if (texts.Count == 0)
                return MakeItem(TitlePageFile, HealthLevel.Unknown, "无法读取页面文件信息。");

            return MakeItem(TitlePageFile, HealthLevel.Ok,
                "已启用页面文件（" + string.Join("，", texts.ToArray()) + "），合计 "
                + FormatBytes(total * 1024L * 1024L) + "。");
        }

        /// <summary>
        /// 采集并判定当前电源计划
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  额外取出计划名称，供自定义计划判定
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckPowerPlan()
        {
            string output = RunCommand("powercfg.exe", "/getactivescheme", CommandTimeoutMs);
            string guid = ExtractGuid(output);
            return AnalyzePowerPlan(guid, ExtractPlanName(output, guid));
        }

        /// <summary>
        /// 根据电源计划 GUID 与名称判定是否适合游戏
        /// </summary>
        /// <param name="guid">当前电源计划的 GUID，允许为 null</param>
        /// <param name="name">powercfg 输出的计划名称，允许为 null</param>
        /// <returns>该项体检结论；读不到 GUID 时为 Unknown，节能类计划为 Warn</returns>
        /// <remarks>
        /// 平衡计划不报警：现代 CPU 在平衡计划下同样能跑满睿频，
        /// 只有节能类计划会真正压低频率与功耗。
        /// 用户从内置计划复制出来的方案 GUID 是新的，只能靠名称认，
        /// 只比对 GUID 会把这类节能计划误判成「自定义、正常」
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  新增 name 参数，按名称识别复制出来的节能计划
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzePowerPlan(string guid, string name)
        {
            if (string.IsNullOrEmpty(guid))
                return MakeItem(TitlePowerPlan, HealthLevel.Unknown, "无法读取当前电源计划。");

            string lower = guid.ToLowerInvariant();
            if (lower == GuidUltimatePerformance)
                return MakeItem(TitlePowerPlan, HealthLevel.Ok, "当前为「卓越性能」，延迟最低、功耗最高。");
            if (lower == GuidHighPerformance)
                return MakeItem(TitlePowerPlan, HealthLevel.Ok, "当前为「高性能」，适合游戏。");
            if (lower == GuidBalanced)
                return MakeItem(TitlePowerPlan, HealthLevel.Ok,
                    "当前为「平衡」，日常使用与游戏都够用；若追求最低延迟可改成高性能。");
            if (lower == GuidPowerSaver)
                return MakeItem(TitlePowerPlan, HealthLevel.Warn, "当前为「节能」" + PowerSaverAdvice);

            string label = string.IsNullOrEmpty(name) ? lower : name;
            if (IsPowerSaverName(label))
                return MakeItem(TitlePowerPlan, HealthLevel.Warn, "当前为「" + label + "」" + PowerSaverAdvice);

            return MakeItem(TitlePowerPlan, HealthLevel.Ok,
                "当前为自定义电源计划「" + label + "」，未匹配到系统内置计划。");
        }

        /// <summary>
        /// 采集并判定硬件加速 GPU 调度是否开启
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckGpuScheduling()
        {
            object value = ReadRegistryValue(RegistryHive.LocalMachine, RegistryView.Registry64,
                @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode");
            return AnalyzeGpuScheduling(value != null, ToInt(value));
        }

        /// <summary>
        /// 根据 HwSchMode 取值判定硬件加速 GPU 调度是否开启
        /// </summary>
        /// <param name="present">注册表里是否存在该值</param>
        /// <param name="value">该值的数值；present 为 false 时忽略</param>
        /// <returns>该项体检结论；值缺失时为 Unknown，值为 1 时为 Warn</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeGpuScheduling(bool present, int value)
        {
            if (!present)
                return MakeItem(TitleGpuScheduling, HealthLevel.Unknown,
                    "无法读取硬件加速 GPU 调度的设置（注册表里没有对应项，常见于不支持该特性的显卡或旧版驱动）。");

            if (value == 2)
                return MakeItem(TitleGpuScheduling, HealthLevel.Ok, "硬件加速 GPU 调度已开启。");
            if (value == 1)
                return MakeItem(TitleGpuScheduling, HealthLevel.Warn,
                    "硬件加速 GPU 调度未开启。可在「设置 → 系统 → 显示 → 显卡 → 默认图形设置」里打开。");

            return MakeItem(TitleGpuScheduling, HealthLevel.Unknown,
                "硬件加速 GPU 调度的设置值无法识别（" + value + "）。");
        }

        /// <summary>
        /// 采集并判定游戏模式是否开启
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 两个值名都要试：Windows 10 写 AllowAutoGameMode，Windows 11 改成了 AutoGameModeEnabled，
        /// 只读其中一个在另一版系统上会一直报「读不到」
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  补上 AutoGameModeEnabled，兼容 Windows 11
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckGameMode()
        {
            object value = ReadRegistryValue(RegistryHive.CurrentUser, RegistryView.Default,
                @"Software\Microsoft\GameBar", "AutoGameModeEnabled");
            if (value == null)
            {
                value = ReadRegistryValue(RegistryHive.CurrentUser, RegistryView.Default,
                    @"Software\Microsoft\GameBar", "AllowAutoGameMode");
            }
            return AnalyzeGameMode(value != null, ToInt(value));
        }

        /// <summary>
        /// 根据 AllowAutoGameMode 取值判定游戏模式是否开启
        /// </summary>
        /// <param name="present">注册表里是否存在该值</param>
        /// <param name="value">该值的数值；present 为 false 时忽略</param>
        /// <returns>该项体检结论；值缺失时为 Unknown，值为 0 时为 Warn</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeGameMode(bool present, int value)
        {
            if (!present)
                return MakeItem(TitleGameMode, HealthLevel.Unknown,
                    "无法读取游戏模式设置（注册表里没有对应项，可能是从未打开过游戏模式）。");

            if (value == 1)
                return MakeItem(TitleGameMode, HealthLevel.Ok, "游戏模式已开启。");
            if (value == 0)
                return MakeItem(TitleGameMode, HealthLevel.Warn,
                    "游戏模式未开启。可在「设置 → 游戏 → 游戏模式」里打开，它会暂停后台更新与部分后台任务。");

            return MakeItem(TitleGameMode, HealthLevel.Unknown,
                "游戏模式的设置值无法识别（" + value + "）。");
        }

        /// <summary>
        /// 采集并判定开机自启项是否过多
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckStartup()
        {
            return AnalyzeStartup(ReadStartupEntries());
        }

        /// <summary>
        /// 根据开机自启项列表判定是否过多
        /// </summary>
        /// <param name="names">自启项名称，允许为 null 或空集合</param>
        /// <returns>该项体检结论；数量达到 <see cref="StartupWarnCount"/> 时为 Warn</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeStartup(IList<string> names)
        {
            if (names == null || names.Count == 0)
                return MakeItem(TitleStartup, HealthLevel.Ok, "没有检测到开机自启项。");

            var array = new string[names.Count];
            names.CopyTo(array, 0);

            string head = "共 " + names.Count + " 项开机自启（" + string.Join("、", array) + "）。";
            if (names.Count >= StartupWarnCount)
                return MakeItem(TitleStartup, HealthLevel.Warn,
                    head + "自启项偏多，会拖慢开机并占用后台资源，建议在「任务管理器 → 启动」里关掉不需要的。");

            return MakeItem(TitleStartup, HealthLevel.Ok, head);
        }

        /// <summary>
        /// 采集并判定系统更新是否过期
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckWindowsUpdate()
        {
            return AnalyzeWindowsUpdate(ReadLatestHotfixDate());
        }

        /// <summary>
        /// 根据最近一次更新日期判定系统更新是否过期
        /// </summary>
        /// <param name="latest">最近一次更新的安装日期；没有任何更新记录时为 <see cref="DateTime.MinValue"/></param>
        /// <returns>该项体检结论；读不到更新记录时为 Unknown</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeWindowsUpdate(DateTime latest)
        {
            if (latest == DateTime.MinValue)
                return MakeItem(TitleWindowsUpdate, HealthLevel.Unknown,
                    "无法读取系统更新记录（系统可能关闭了更新服务，或更新记录被清理过）。");

            int days = (int)(DateTime.Now - latest).TotalDays;
            string date = latest.ToString("yyyy-MM-dd");

            if (days > UpdateStaleDays)
                return MakeItem(TitleWindowsUpdate, HealthLevel.Warn,
                    "最近一次更新安装在 " + date + "，距今 " + days + " 天，已超过 " + UpdateStaleDays
                    + " 天。累积更新包含安全修复，建议在「设置 → Windows 更新」里检查更新。");

            return MakeItem(TitleWindowsUpdate, HealthLevel.Ok,
                "最近一次更新安装在 " + date + "，距今 " + days + " 天，系统更新在有效期内。");
        }

        /// <summary>
        /// 采集并判定物理磁盘状态是否正常
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckDiskHealth()
        {
            return AnalyzeDiskHealth(ReadDiskDrives());
        }

        /// <summary>
        /// 根据磁盘信息判定状态是否正常
        /// </summary>
        /// <param name="drives">磁盘信息，允许为 null 或空集合</param>
        /// <returns>该项体检结论；任一块磁盘状态不是 OK 时为 Warn</returns>
        /// <remarks>
        /// WMI 的 Status 只反映控制器层面上报的状态，读不到 SMART 里的寿命与坏块；
        /// 所以只报「不是 OK」这种明确异常，不据此断言磁盘健康
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeDiskHealth(IList<DiskDriveInfo> drives)
        {
            if (drives == null || drives.Count == 0)
                return MakeItem(TitleDiskHealth, HealthLevel.Unknown, "无法读取物理磁盘信息。");

            var texts = new List<string>();
            bool bad = false;
            foreach (var drive in drives)
            {
                if (drive == null || string.IsNullOrEmpty(drive.Model)) continue;
                bool abnormal = !string.IsNullOrEmpty(drive.Status)
                    && !drive.Status.Equals("OK", StringComparison.OrdinalIgnoreCase);
                if (abnormal) bad = true;

                string text = drive.Model;
                if (drive.SizeBytes > 0) text += " " + FormatBytes(drive.SizeBytes);
                // Windows 把 NVMe 与 SATA 盘都报成 SCSI，显示出来只会让用户以为盘是老接口
                if (!string.IsNullOrEmpty(drive.InterfaceType)
                    && !drive.InterfaceType.Equals("SCSI", StringComparison.OrdinalIgnoreCase))
                    text += "（" + drive.InterfaceType + "）";
                text += abnormal ? " 状态 " + drive.Status : " 状态正常";
                texts.Add(text);
            }

            if (texts.Count == 0)
                return MakeItem(TitleDiskHealth, HealthLevel.Unknown, "无法读取物理磁盘信息。");

            string all = string.Join("；", texts.ToArray());
            if (bad)
                return MakeItem(TitleDiskHealth, HealthLevel.Warn,
                    all + "。有磁盘报告异常状态，请立刻备份重要数据并用厂商工具或 CrystalDiskInfo 复查。");

            return MakeItem(TitleDiskHealth, HealthLevel.Ok, all + "。");
        }

        /// <summary>
        /// 读取全部显卡的驱动信息
        /// </summary>
        /// <returns>显卡驱动列表；查询失败时抛出异常，由调用方转成「检测失败」</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static IList<GpuDriverInfo> ReadGpuDrivers()
        {
            var result = new List<GpuDriverInfo>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT Name, DriverVersion, DriverDate FROM Win32_VideoController"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    var info = new GpuDriverInfo();
                    info.Name = Convert.ToString(mo["Name"]);
                    info.DriverVersion = Convert.ToString(mo["DriverVersion"]);
                    info.DriverDate = ToDateTime(mo["DriverDate"]);
                    result.Add(info);
                }
            }
            return result;
        }

        /// <summary>
        /// 读取主显示器当前模式与该分辨率下的最高刷新率
        /// </summary>
        /// <returns>显示模式信息；主显示器不存在或读取失败时返回 null</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static DisplayModeInfo ReadDisplayMode()
        {
            Screen screen = Screen.PrimaryScreen;
            if (screen == null) return null;
            string device = screen.DeviceName;
            if (string.IsNullOrEmpty(device)) return null;

            int size = Marshal.SizeOf(typeof(DEVMODE));

            var current = new DEVMODE();
            current.dmSize = (ushort)size;
            if (!EnumDisplaySettings(device, EnumCurrentSettings, ref current)) return null;

            var info = new DisplayModeInfo();
            info.Width = (int)current.dmPelsWidth;
            info.Height = (int)current.dmPelsHeight;
            info.CurrentRefresh = (int)current.dmDisplayFrequency;
            info.MaxRefresh = info.CurrentRefresh;

            for (int index = 0; index < MaxDisplayModes; index++)
            {
                var mode = new DEVMODE();
                mode.dmSize = (ushort)size;
                if (!EnumDisplaySettings(device, index, ref mode)) break;

                if (mode.dmPelsWidth != current.dmPelsWidth || mode.dmPelsHeight != current.dmPelsHeight) continue;
                int hz = (int)mode.dmDisplayFrequency;
                if (hz > info.MaxRefresh) info.MaxRefresh = hz;
            }

            return info;
        }

        /// <summary>
        /// 读取全部内存条的插槽与容量
        /// </summary>
        /// <returns>内存条列表；查询失败时抛出异常，由调用方转成「检测失败」</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static IList<MemorySlotInfo> ReadMemorySlots()
        {
            var result = new List<MemorySlotInfo>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT DeviceLocator, BankLabel, Capacity FROM Win32_PhysicalMemory"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    var slot = new MemorySlotInfo();
                    slot.Locator = Convert.ToString(mo["DeviceLocator"]);
                    slot.BankLabel = Convert.ToString(mo["BankLabel"]);
                    slot.CapacityBytes = ToLong(mo["Capacity"]);
                    result.Add(slot);
                }
            }
            return result;
        }

        /// <summary>
        /// 读取全部页面文件
        /// </summary>
        /// <returns>页面文件列表；没有页面文件时返回空列表</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static IList<PageFileInfo> ReadPageFiles()
        {
            var result = new List<PageFileInfo>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT Name, AllocatedBaseSize FROM Win32_PageFileUsage"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    var file = new PageFileInfo();
                    file.Name = Convert.ToString(mo["Name"]);
                    file.AllocatedMegabytes = ToLong(mo["AllocatedBaseSize"]);
                    result.Add(file);
                }
            }
            return result;
        }

        /// <summary>
        /// 读取全部开机自启项的名称
        /// </summary>
        /// <returns>去重后的自启项名称列表</returns>
        /// <remarks>
        /// 同一个软件可能同时写在注册表与启动文件夹里，按名称去重才不会把它算成两项
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static IList<string> ReadStartupEntries()
        {
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            CollectRunKey(RegistryHive.CurrentUser, RegistryView.Default,
                @"Software\Microsoft\Windows\CurrentVersion\Run", names, seen);
            CollectRunKey(RegistryHive.LocalMachine, RegistryView.Registry64,
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", names, seen);
            CollectRunKey(RegistryHive.LocalMachine, RegistryView.Registry64,
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", names, seen);

            CollectStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), names, seen);
            CollectStartupFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), names, seen);

            return names;
        }

        /// <summary>
        /// 把一个 Run 键下的值名追加进结果列表
        /// </summary>
        /// <param name="hive">注册表根键</param>
        /// <param name="view">注册表视图，64 位系统上要同时读原生与 WOW6432Node 两个位置</param>
        /// <param name="subPath">Run 键路径</param>
        /// <param name="into">结果列表</param>
        /// <param name="seen">已出现过的名称，用来去重</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static void CollectRunKey(RegistryHive hive, RegistryView view, string subPath,
            IList<string> into, HashSet<string> seen)
        {
            using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
            using (var key = baseKey.OpenSubKey(subPath))
            {
                if (key == null) return;
                foreach (var name in key.GetValueNames())
                {
                    if (string.IsNullOrEmpty(name)) continue;
                    if (seen.Add(name)) into.Add(name);
                }
            }
        }

        /// <summary>
        /// 把一个启动文件夹下的文件名追加进结果列表
        /// </summary>
        /// <param name="folder">启动文件夹路径，允许为空或不存在</param>
        /// <param name="into">结果列表</param>
        /// <param name="seen">已出现过的名称，用来去重</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static void CollectStartupFolder(string folder, IList<string> into, HashSet<string> seen)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            foreach (var file in Directory.GetFiles(folder))
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (string.IsNullOrEmpty(name)) continue;
                if (seen.Add(name)) into.Add(name);
            }
        }

        /// <summary>
        /// 读取最近一次系统更新的安装日期
        /// </summary>
        /// <returns>最近一次更新的安装日期；没有更新记录时返回 <see cref="DateTime.MinValue"/></returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static DateTime ReadLatestHotfixDate()
        {
            DateTime latest = DateTime.MinValue;
            using (var searcher = new ManagementObjectSearcher(
                "SELECT InstalledOn FROM Win32_QuickFixEngineering"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    DateTime installed = ToDateTime(mo["InstalledOn"]);
                    if (installed > latest) latest = installed;
                }
            }
            return latest;
        }

        /// <summary>
        /// 读取全部物理磁盘的型号与状态
        /// </summary>
        /// <returns>磁盘列表；查询失败时抛出异常，由调用方转成「检测失败」</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static IList<DiskDriveInfo> ReadDiskDrives()
        {
            var result = new List<DiskDriveInfo>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT Model, Status, Size, InterfaceType FROM Win32_DiskDrive"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    var drive = new DiskDriveInfo();
                    drive.Model = Convert.ToString(mo["Model"]);
                    drive.Status = Convert.ToString(mo["Status"]);
                    drive.SizeBytes = ToLong(mo["Size"]);
                    drive.InterfaceType = Convert.ToString(mo["InterfaceType"]);
                    result.Add(drive);
                }
            }
            return result;
        }

        /// <summary>
        /// 读取注册表里一个值
        /// </summary>
        /// <param name="hive">注册表根键</param>
        /// <param name="view">注册表视图</param>
        /// <param name="subPath">子键路径</param>
        /// <param name="valueName">值名</param>
        /// <returns>该值；键或值不存在时返回 null</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static object ReadRegistryValue(RegistryHive hive, RegistryView view, string subPath, string valueName)
        {
            using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
            using (var key = baseKey.OpenSubKey(subPath))
            {
                if (key == null) return null;
                return key.GetValue(valueName, null);
            }
        }

        /// <summary>
        /// 从命令输出里找出第一个 GUID
        /// </summary>
        /// <param name="text">命令输出全文，允许为 null</param>
        /// <returns>找到的 GUID 小写字符串；没有找到时返回 null</returns>
        /// <remarks>
        /// 按长度逐位试探而不是按分隔符切词：powercfg 的输出格式随系统语言变化，
        /// 中文系统与英文系统的提示文字完全不同，只有 GUID 本身是固定的
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static string ExtractGuid(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;

            const int guidLength = 36;
            for (int index = 0; index + guidLength <= text.Length; index++)
            {
                string candidate = text.Substring(index, guidLength);
                Guid parsed;
                if (Guid.TryParse(candidate, out parsed)) return candidate.ToLowerInvariant();
            }
            return null;
        }

        /// <summary>
        /// 从 powercfg 输出里取出 GUID 后面括号中的计划名称
        /// </summary>
        /// <param name="text">powercfg 输出全文，允许为 null</param>
        /// <param name="guid">已取到的 GUID，允许为 null</param>
        /// <returns>计划名称；输出里没有括号内容时返回 null</returns>
        /// <remarks>
        /// 半角与全角括号都要认：中文系统上 powercfg 输出的是全角括号，英文系统是半角。
        /// powercfg 的输出按系统 ANSI 代码页编码，默认的读取方式就能正确解码中文名称
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static string ExtractPlanName(string text, string guid)
        {
            if (string.IsNullOrEmpty(text)) return null;

            int start = string.IsNullOrEmpty(guid)
                ? 0
                : text.IndexOf(guid, StringComparison.OrdinalIgnoreCase);
            if (start < 0) start = 0;
            else start += guid.Length;

            int open = -1;
            for (int index = start; index < text.Length; index++)
            {
                if (text[index] == '(' || text[index] == '（') { open = index; break; }
            }
            if (open < 0) return null;

            for (int index = open + 1; index < text.Length; index++)
            {
                if (text[index] == ')' || text[index] == '）')
                    return text.Substring(open + 1, index - open - 1).Trim();
            }
            return null;
        }

        /// <summary>
        /// 判断计划名称是否属于节能类
        /// </summary>
        /// <param name="name">计划名称，允许为 null</param>
        /// <returns>名称里带节能含义时返回 true</returns>
        /// <remarks>
        /// 中文与英文名称都要认：系统语言决定了 powercfg 输出哪种，
        /// 用户自己改过的方案名还可能只在原名上加了后缀
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static bool IsPowerSaverName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return name.IndexOf("节能", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("power saver", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("energy saver", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// 调用一个外部命令并读取它的标准输出
        /// </summary>
        /// <param name="fileName">可执行文件名</param>
        /// <param name="arguments">命令行参数</param>
        /// <param name="timeoutMs">最长等待时间，单位毫秒</param>
        /// <returns>标准输出全文；进程无法启动、返回码非零或超时时返回 null</returns>
        /// <remarks>
        /// 只重定向标准输出不重定向标准错误：两个流都重定向而不读错误流时，
        /// 错误流写满缓冲区会让进程卡死
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static string RunCommand(string fileName, string arguments, int timeoutMs)
        {
            var startInfo = new ProcessStartInfo(fileName, arguments);
            startInfo.UseShellExecute = false;
            startInfo.RedirectStandardOutput = true;
            startInfo.CreateNoWindow = true;

            using (var process = Process.Start(startInfo))
            {
                if (process == null) return null;
                string output = process.StandardOutput.ReadToEnd();
                if (!process.WaitForExit(timeoutMs))
                {
                    try
                    {
                        process.Kill();
                    }
                    catch (Exception)
                    {
                        // 进程在超时瞬间已经自行退出时 Kill 会抛异常，此时无需再处理
                    }
                    return null;
                }
                if (process.ExitCode != 0) return null;
                return output;
            }
        }

        /// <summary>
        /// 把 WMI 返回的对象转成整数
        /// </summary>
        /// <param name="value">WMI 属性值，允许为 null</param>
        /// <returns>对应的整数；为 null 或无法解析时返回 0</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static int ToInt(object value)
        {
            int result;
            if (value == null) return 0;
            return int.TryParse(Convert.ToString(value), out result) ? result : 0;
        }

        /// <summary>
        /// 把 WMI 返回的对象转成长整数
        /// </summary>
        /// <param name="value">WMI 属性值，允许为 null</param>
        /// <returns>对应的长整数；为 null 或无法解析时返回 0</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static long ToLong(object value)
        {
            long result;
            if (value == null) return 0;
            return long.TryParse(Convert.ToString(value), out result) ? result : 0;
        }

        /// <summary>
        /// 把 WMI 返回的日期值转成日期
        /// </summary>
        /// <param name="value">WMI 属性值，允许为 null</param>
        /// <returns>对应的日期；为 null 或格式无法解析时返回 <see cref="DateTime.MinValue"/></returns>
        /// <remarks>
        /// 不同 WMI 类返回日期的方式并不统一：Win32_VideoController 的 DriverDate 是 DMTF 串，
        /// Win32_QuickFixEngineering 的 InstalledOn 却是 en-US 短日期串（形如 10/21/2025），
        /// 也有类直接返回 DateTime 对象，三种都要认
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  补上 DateTime 实例与本地化日期串两种来源
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static DateTime ToDateTime(object value)
        {
            if (value == null) return DateTime.MinValue;
            if (value is DateTime) return (DateTime)value;

            string text = Convert.ToString(value);
            if (string.IsNullOrEmpty(text)) return DateTime.MinValue;

            try
            {
                return ManagementDateTimeConverter.ToDateTime(text);
            }
            catch (ArgumentException)
            {
                // 不是 DMTF 串时退回普通日期解析；解析不了就按「读不到」处理
                DateTime parsed;
                if (DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.None, out parsed)) return parsed;
                if (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed)) return parsed;
                return DateTime.MinValue;
            }
        }

        /// <summary>
        /// 把字节数格式化成带单位的文字
        /// </summary>
        /// <param name="bytes">字节数</param>
        /// <returns>例如 931.5 GB、1.8 TB、512 MB</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 MB";

            double megabytes = bytes / 1024.0 / 1024.0;
            if (megabytes < 1024) return megabytes.ToString("0") + " MB";

            double gigabytes = megabytes / 1024.0;
            if (gigabytes < 1024) return gigabytes.ToString("0.0") + " GB";

            return (gigabytes / 1024.0).ToString("0.0") + " TB";
        }

        /// <summary>
        /// 构造一项体检结论
        /// </summary>
        /// <param name="title">检测项名称</param>
        /// <param name="level">结论分级</param>
        /// <param name="text">给用户看的说明</param>
        /// <returns>体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static HealthItem MakeItem(string title, HealthLevel level, string text)
        {
            var item = new HealthItem();
            item.Title = title;
            item.Level = level;
            item.Text = text;
            return item;
        }
    }
}

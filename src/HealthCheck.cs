/// <summary>
/// 只读系统体检：检查 VC++ 运行库、内存运行频率与显卡 PCIe 链路上限，
/// 全程只读取信息，不修改任何设置
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-22
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  体检扩到十四项，新增流式重载、汇总与报告导出
/// 2026-12-22  DeltaTweakKit项目组  初始版本，完成三项只读检测与结果分级
/// </remarks>
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text;
using Microsoft.Win32;

namespace DeltaTweakKit
{
    /// <summary>
    /// 单项体检的结论分级
    /// </summary>
    public enum HealthLevel
    {
        /// <summary>
        /// 已检测且未发现问题
        /// </summary>
        Ok,

        /// <summary>
        /// 已检测且发现值得处理的问题
        /// </summary>
        Warn,

        /// <summary>
        /// 本机无法检测，或检测结果不足以判断
        /// </summary>
        Unknown
    }

    /// <summary>
    /// 一项体检的结论
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class HealthItem
    {
        /// <summary>
        /// 检测项名称，例如「内存频率」
        /// </summary>
        public string Title;

        /// <summary>
        /// 结论分级
        /// </summary>
        public HealthLevel Level;

        /// <summary>
        /// 给用户看的结论说明，不含项目名前缀
        /// </summary>
        public string Text;
    }

    /// <summary>
    /// 一次体检的汇总计数
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class HealthSummary
    {
        /// <summary>
        /// 已检测且未发现问题的项数
        /// </summary>
        public int Ok;

        /// <summary>
        /// 已检测且发现问题的项数
        /// </summary>
        public int Warn;

        /// <summary>
        /// 本机无法检测的项数
        /// </summary>
        public int Unknown;

        /// <summary>
        /// 总项数
        /// </summary>
        public int Total;
    }

    /// <summary>
    /// 一条已安装程序的卸载登记信息，用于判断 VC++ 运行库是否齐全
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class VcRedistEntry
    {
        /// <summary>
        /// 卸载登记里的显示名称，例如 Visual C++ 2015-2022 Redistributable (x64)
        /// </summary>
        public string DisplayName;

        /// <summary>
        /// 卸载登记里的版本号，例如 14.29.30133
        /// </summary>
        public string DisplayVersion;
    }

    /// <summary>
    /// 一条内存的频率信息
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class MemoryModuleInfo
    {
        /// <summary>
        /// 当前实际运行频率，单位 MHz
        /// </summary>
        public int ConfiguredClockSpeed;

        /// <summary>
        /// SMBIOS 记录的标称频率，单位 MHz
        /// </summary>
        public int Speed;

        /// <summary>
        /// SMBIOS 内存类型编号，26 表示 DDR4，34 表示 DDR5
        /// </summary>
        public int SmbiosMemoryType;
    }

    /// <summary>
    /// 一张显卡的 PCIe 链路信息
    /// </summary>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class PcieLinkRow
    {
        /// <summary>
        /// 显卡名称
        /// </summary>
        public string Name;

        /// <summary>
        /// 显卡的 PCI 总线位置，例如 00000000:01:00.0
        /// </summary>
        public string BusId;

        /// <summary>
        /// 当前链路代数，例如 4 表示 PCIe 4.0
        /// </summary>
        public int GenCurrent;

        /// <summary>
        /// 链路支持的最高代数
        /// </summary>
        public int GenMax;

        /// <summary>
        /// 当前链路宽度，例如 16 表示 x16
        /// </summary>
        public int WidthCurrent;

        /// <summary>
        /// 链路支持的最高宽度
        /// </summary>
        public int WidthMax;
    }

    /// <summary>
    /// 只读系统体检的采集与判定
    /// </summary>
    /// <remarks>
    /// 采集（读注册表、读 WMI、调用 nvidia-smi）与判定分开：
    /// 判定方法只接收内存里的数据，可以脱离真实机器做单元测试。
    /// 补充检测项在 <see cref="HealthCheckExtra"/> 里，由本类的 RunAll 统一串起来
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  RunAll 改为串接 HealthCheckExtra 的十一项，新增流式重载、Summarize 与 FormatReport
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public static class HealthCheck
    {
        /// <summary>
        /// VC++ 运行库检测项的名称
        /// </summary>
        private const string TitleVcRedist = "VC++ 运行库";

        /// <summary>
        /// 内存频率检测项的名称
        /// </summary>
        private const string TitleMemory = "内存频率";

        /// <summary>
        /// PCIe 链路检测项的名称
        /// </summary>
        private const string TitlePcie = "PCIe 链路";

        /// <summary>
        /// SMBIOS 内存类型编号，26 表示 DDR4
        /// </summary>
        private const int Ddr4SmbiosType = 26;

        /// <summary>
        /// SMBIOS 内存类型编号，34 表示 DDR5
        /// </summary>
        private const int Ddr5SmbiosType = 34;

        /// <summary>
        /// DDR4 常见基准频率上限，单位 MHz
        /// </summary>
        /// <remarks>
        /// 用来区分「跑在基准频率内」与「高频档位已生效」：
        /// 高于该值说明 XMP 之类的档位确实生效了，低于或等于该值则不能据此断言档位存在
        /// </remarks>
        private const int Ddr4JedecMax = 3200;

        /// <summary>
        /// DDR5 常见基准频率上限，单位 MHz
        /// </summary>
        /// <remarks>
        /// 含义同 <see cref="Ddr4JedecMax"/>，DDR5 的基准频率整体更高
        /// </remarks>
        private const int Ddr5JedecMax = 5600;

        /// <summary>
        /// 独显 PCIe 链路上限的正常门槛，低于 x8 视为异常偏低
        /// </summary>
        /// <remarks>
        /// x8 及以上是正常水平；上限只有 x4 多半是插错插槽或用了劣质延长线，
        /// 这类硬件问题软件修不了，只能提示用户检查
        /// </remarks>
        private const int PcieFullWidth = 8;

        /// <summary>
        /// 调用 nvidia-smi 的最长等待时间，单位毫秒
        /// </summary>
        /// <remarks>
        /// 驱动异常时 nvidia-smi 可能挂住不返回；体检按钮不能因此一直卡住
        /// </remarks>
        private const int NvidiaSmiTimeoutMs = 10000;

        /// <summary>
        /// 依次执行全部体检项
        /// </summary>
        /// <returns>十四项体检结论，顺序固定；任何一项抛异常都不会影响其他项</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  改接流式重载，覆盖 HealthCheckExtra 的十一项
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static IList<HealthItem> RunAll()
        {
            var items = new List<HealthItem>();
            RunAll(delegate(HealthItem item) { items.Add(item); });
            return items;
        }

        /// <summary>
        /// 依次执行全部体检项，每出一项就回调一次
        /// </summary>
        /// <param name="onItem">每项结论的回调，不能为 null</param>
        /// <exception cref="ArgumentNullException">onItem 为 null 时抛出</exception>
        /// <remarks>
        /// 逐项回调而不是等全部跑完再返回：体检里有几项要跑 WMI 查询与外部进程，
        /// 全部跑完可能要几秒，边跑边显示才能让用户看到进度
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static void RunAll(Action<HealthItem> onItem)
        {
            if (onItem == null) throw new ArgumentNullException("onItem");

            Emit(onItem, HealthCheckExtra.TitleGpuDriver, HealthCheckExtra.CheckGpuDriver);
            Emit(onItem, TitlePcie, CheckPcieLink);
            Emit(onItem, HealthCheckExtra.TitleDisplayMode, HealthCheckExtra.CheckDisplayMode);
            Emit(onItem, TitleMemory, CheckMemorySpeed);
            Emit(onItem, HealthCheckExtra.TitleMemoryModules, HealthCheckExtra.CheckMemoryModules);
            Emit(onItem, HealthCheckExtra.TitleDiskSpace, HealthCheckExtra.CheckDiskSpace);
            Emit(onItem, HealthCheckExtra.TitlePageFile, HealthCheckExtra.CheckPageFile);
            Emit(onItem, HealthCheckExtra.TitlePowerPlan, HealthCheckExtra.CheckPowerPlan);
            Emit(onItem, HealthCheckExtra.TitleGpuScheduling, HealthCheckExtra.CheckGpuScheduling);
            Emit(onItem, HealthCheckExtra.TitleGameMode, HealthCheckExtra.CheckGameMode);
            Emit(onItem, TitleVcRedist, CheckVcRedist);
            Emit(onItem, HealthCheckExtra.TitleStartup, HealthCheckExtra.CheckStartup);
            Emit(onItem, HealthCheckExtra.TitleWindowsUpdate, HealthCheckExtra.CheckWindowsUpdate);
            Emit(onItem, HealthCheckExtra.TitleDiskHealth, HealthCheckExtra.CheckDiskHealth);
        }

        /// <summary>
        /// 统计各分级的项数
        /// </summary>
        /// <param name="items">体检结论，允许为 null 或空集合</param>
        /// <returns>汇总计数；items 为 null 或空集合时各项均为 0</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthSummary Summarize(IList<HealthItem> items)
        {
            var summary = new HealthSummary();
            if (items == null) return summary;

            foreach (var item in items)
            {
                if (item == null) continue;
                summary.Total++;
                if (item.Level == HealthLevel.Ok) summary.Ok++;
                else if (item.Level == HealthLevel.Warn) summary.Warn++;
                else summary.Unknown++;
            }
            return summary;
        }

        /// <summary>
        /// 把一次体检结果排成可导出、可复制的纯文本报告
        /// </summary>
        /// <param name="items">体检结论，允许为 null 或空集合</param>
        /// <param name="time">体检时间</param>
        /// <returns>报告全文；items 为空时只含标题与时间</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static string FormatReport(IList<HealthItem> items, DateTime time)
        {
            var summary = Summarize(items);
            var builder = new StringBuilder();
            builder.AppendLine("DeltaTweakKit 系统体检报告");
            builder.AppendLine("生成时间：" + time.ToString("yyyy-MM-dd HH:mm:ss"));
            builder.AppendLine("结果：正常 " + summary.Ok + " 项，异常 " + summary.Warn
                + " 项，无法检测 " + summary.Unknown + " 项");
            builder.AppendLine("说明：本次体检只读取信息，未修改任何设置。");
            builder.AppendLine();

            if (items != null)
            {
                foreach (var item in items)
                {
                    if (item == null) continue;
                    builder.AppendLine(FormatLine(item));
                }
            }

            return builder.ToString();
        }

        /// <summary>
        /// 执行一项检测并把结论交给回调
        /// </summary>
        /// <param name="onItem">结论回调</param>
        /// <param name="title">检测项名称</param>
        /// <param name="check">检测方法</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static void Emit(Action<HealthItem> onItem, string title, Func<HealthItem> check)
        {
            onItem(SafeRun(title, check));
        }

        /// <summary>
        /// 采集并判定 VC++ 2015-2022（v14）运行库是否齐全
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckVcRedist()
        {
            return AnalyzeVcRedist(ReadVcRedistEntries());
        }

        /// <summary>
        /// 根据已安装程序列表判定 VC++ 运行库是否齐全
        /// </summary>
        /// <param name="entries">已安装程序的卸载登记信息，允许为 null 或包含无关条目</param>
        /// <returns>该项体检结论；两套架构都缺失或其中一套缺失时为 Warn</returns>
        /// <remarks>
        /// 只做提示不代为安装：卸载重装运行库会波及其他软件，必须由用户自己决定
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeVcRedist(IList<VcRedistEntry> entries)
        {
            Version x64 = null;
            Version x86 = null;
            if (entries != null)
            {
                foreach (var entry in entries)
                {
                    if (entry == null || entry.DisplayName == null || entry.DisplayVersion == null) continue;
                    if (entry.DisplayName.IndexOf("Visual C++", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (!entry.DisplayVersion.StartsWith("14.", StringComparison.Ordinal)) continue;

                    Version version;
                    if (!Version.TryParse(entry.DisplayVersion, out version)) continue;
                    if (entry.DisplayName.IndexOf("x64", StringComparison.OrdinalIgnoreCase) >= 0
                        && (x64 == null || version > x64)) x64 = version;
                    if (entry.DisplayName.IndexOf("x86", StringComparison.OrdinalIgnoreCase) >= 0
                        && (x86 == null || version > x86)) x86 = version;
                }
            }

            if (x64 == null && x86 == null)
                return MakeItem(TitleVcRedist, HealthLevel.Warn,
                    "未检测到 VC++ 2015-2022（v14）运行库，依赖它的游戏组件可能无法启动。请从微软官网下载 x64 与 x86 两个安装包都装上。");
            if (x64 == null)
                return MakeItem(TitleVcRedist, HealthLevel.Warn,
                    "缺少 64 位（x64）的 v14 运行库，依赖它的程序可能无法启动。请从微软官网下载 x64 安装包。");
            if (x86 == null)
                return MakeItem(TitleVcRedist, HealthLevel.Warn,
                    "缺少 32 位（x86）的 v14 运行库，依赖它的程序可能无法启动。请从微软官网下载 x86 安装包。");

            if (x64.Minor != x86.Minor)
                return MakeItem(TitleVcRedist, HealthLevel.Ok,
                    "x64 为 14." + x64.Minor + "，x86 为 14." + x86.Minor + "，两套版本不同步。两套运行库相互独立，这在多数机器上无害；只有在确实遇到闪退或异常掉帧并排除其他原因时，才值得统一版本。");

            return MakeItem(TitleVcRedist, HealthLevel.Ok,
                "x64 与 x86 均已安装，版本一致（14." + x64.Minor + "）。");
        }

        /// <summary>
        /// 采集并判定内存是否运行在标称频率
        /// </summary>
        /// <returns>该项体检结论</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckMemorySpeed()
        {
            return AnalyzeMemorySpeed(ReadMemoryModules());
        }

        /// <summary>
        /// 根据内存频率信息判定是否存在降频
        /// </summary>
        /// <param name="modules">内存条信息，允许为 null 或空集合</param>
        /// <returns>该项体检结论；读不到频率或读不到标称频率时为 Unknown</returns>
        /// <remarks>
        /// WMI 读不到 SPD 里是否真的存在性能档位，只能比较当前频率与标称频率；
        /// 因此低于标称时只能列出可能原因，不能断言某个档位一定存在或一定没开
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzeMemorySpeed(IList<MemoryModuleInfo> modules)
        {
            if (modules == null || modules.Count == 0)
                return MakeItem(TitleMemory, HealthLevel.Unknown, "无法读取内存信息。");

            int current = 0;
            int rated = 0;
            int type = 0;
            foreach (var module in modules)
            {
                if (module == null) continue;
                // 多条内存取最低值：只要有一条在降频，整机就跑不到标称频率
                if (module.ConfiguredClockSpeed > 0
                    && (current == 0 || module.ConfiguredClockSpeed < current)) current = module.ConfiguredClockSpeed;
                if (module.Speed > 0 && (rated == 0 || module.Speed < rated)) rated = module.Speed;
                if (type == 0) type = module.SmbiosMemoryType;
            }

            string ddr = type == Ddr5SmbiosType ? "DDR5" : (type == Ddr4SmbiosType ? "DDR4" : "内存");
            int jedecMax = type == Ddr5SmbiosType ? Ddr5JedecMax : Ddr4JedecMax;

            if (current <= 0)
                return MakeItem(TitleMemory, HealthLevel.Unknown, "无法读取内存运行频率。");

            if (rated > 0 && current < rated)
                return MakeItem(TitleMemory, HealthLevel.Warn,
                    ddr + " 实际运行 " + current + " MHz，低于标称 " + rated + " MHz。可能是内存性能档位未启用（BIOS 里可能叫 XMP、A-XMP、EXPO 或 DOCP）、CPU 或主板限频、混插降频；部分品牌机与笔记本不开放该菜单。");

            if (rated > 0 && current >= rated && current <= jedecMax)
                return MakeItem(TitleMemory, HealthLevel.Ok,
                    ddr + " 运行在 " + current + " MHz，已达到标称 " + rated + " MHz，没有降频证据。这条内存或整机可能本来就没有更高档位，BIOS 里找不到相关菜单属正常情况。");

            if (rated > 0)
                return MakeItem(TitleMemory, HealthLevel.Ok,
                    ddr + " 运行在 " + current + " MHz，已达到标称 " + rated + " MHz，高频档位或手动内存设置已生效。");

            if (current <= jedecMax)
                return MakeItem(TitleMemory, HealthLevel.Unknown,
                    ddr + " 运行在 " + current + " MHz，但系统没有提供可靠的标称频率，无法判断是否存在或启用了内存性能档位。");

            return MakeItem(TitleMemory, HealthLevel.Ok,
                ddr + " 运行在 " + current + " MHz，已超过常见基准频率，高频档位或手动内存设置已生效。");
        }

        /// <summary>
        /// 采集并判定独显 PCIe 链路上限是否正常
        /// </summary>
        /// <returns>该项体检结论；没有 nvidia-smi 或查询失败时为 Unknown</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem CheckPcieLink()
        {
            string exePath = FindNvidiaSmi();
            if (exePath == null)
                return MakeItem(TitlePcie, HealthLevel.Unknown,
                    "无法检测：未找到 nvidia-smi（NVIDIA 驱动自带）。A 卡或核显请用 GPU-Z 查看总线接口。");

            string output = RunNvidiaSmi(exePath);
            if (output == null)
                return MakeItem(TitlePcie, HealthLevel.Unknown, "无法检测：nvidia-smi 查询失败或超时。");

            return AnalyzePcie(ParsePcieRows(output));
        }

        /// <summary>
        /// 解析 nvidia-smi 的 CSV 输出
        /// </summary>
        /// <param name="csv">nvidia-smi 标准输出全文，允许为 null 或空字符串</param>
        /// <returns>解析出的显卡行，无法解析的行直接丢弃；没有可解析的行时返回空列表</returns>
        /// <remarks>
        /// 字段顺序固定为名称、总线位置、当前代数、最高代数、当前宽度、最高宽度；
        /// 从末尾往前取这五个字段，名称则用剩下的部分拼回去——
        /// 显卡名称里万一带逗号，按固定下标取字段会整体错位
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static IList<PcieLinkRow> ParsePcieRows(string csv)
        {
            var rows = new List<PcieLinkRow>();
            if (string.IsNullOrEmpty(csv)) return rows;

            foreach (var rawLine in csv.Split('\n'))
            {
                var line = rawLine.Trim();
                if (line.Length == 0) continue;

                var parts = line.Split(',');
                if (parts.Length < 6) continue;

                int offset = parts.Length - 5;
                var row = new PcieLinkRow();
                row.Name = string.Join(",", parts, 0, offset).Trim();
                row.BusId = parts[offset].Trim();
                row.GenCurrent = ParseIntOrZero(parts[offset + 1]);
                row.GenMax = ParseIntOrZero(parts[offset + 2]);
                row.WidthCurrent = ParseIntOrZero(parts[offset + 3]);
                row.WidthMax = ParseIntOrZero(parts[offset + 4]);
                // 宽度上限是判定依据，读不出来这行就没有使用价值
                if (row.WidthMax <= 0) continue;
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>
        /// 根据显卡链路信息判定链路上限是否正常
        /// </summary>
        /// <param name="rows">显卡链路信息，允许为 null 或空集合</param>
        /// <returns>该项体检结论；任一张显卡的链路上限低于 x8 时为 Warn</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static HealthItem AnalyzePcie(IList<PcieLinkRow> rows)
        {
            if (rows == null || rows.Count == 0)
                return MakeItem(TitlePcie, HealthLevel.Unknown, "无法检测：nvidia-smi 没有返回可解析的显卡行。");

            var texts = new List<string>();
            bool low = false;
            foreach (var row in rows)
            {
                if (row == null) continue;
                if (row.WidthMax < PcieFullWidth) low = true;
                texts.Add(row.Name + " 链路上限 PCIe " + row.GenMax + ".0 x" + row.WidthMax
                    + "（当前 " + row.GenCurrent + ".0 x" + row.WidthCurrent + "，空闲时自动降速属正常）");
            }

            if (texts.Count == 0)
                return MakeItem(TitlePcie, HealthLevel.Unknown, "无法检测：nvidia-smi 没有返回可解析的显卡行。");

            string all = string.Join("；", texts.ToArray());
            if (low)
                return MakeItem(TitlePcie, HealthLevel.Warn,
                    all + "。链路上限低于 x8 属于异常偏低，请检查显卡是否插在直连 CPU 的主插槽、是否用了劣质延长线。");
            return MakeItem(TitlePcie, HealthLevel.Ok, all + "，正常。");
        }

        /// <summary>
        /// 把一项体检结论格式化成界面与日志里的一行文字
        /// </summary>
        /// <param name="item">体检结论，不能为 null</param>
        /// <returns>带状态符号、项目名与说明的一行文字</returns>
        /// <exception cref="ArgumentNullException">item 为 null 时抛出</exception>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static string FormatLine(HealthItem item)
        {
            if (item == null) throw new ArgumentNullException("item");
            string mark = item.Level == HealthLevel.Ok ? "✅"
                : (item.Level == HealthLevel.Warn ? "⚠" : "❔");
            return mark + " " + item.Title + "：" + item.Text;
        }

        /// <summary>
        /// 执行一项检测，抛异常时转成「检测失败」结论
        /// </summary>
        /// <param name="title">检测项名称</param>
        /// <param name="check">检测方法</param>
        /// <returns>检测结论；检测抛异常时返回 Unknown 并带上异常信息</returns>
        /// <remarks>
        /// 单项失败不能影响其余项：体检是并列的三项，任何一项读不到都只影响它自己
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static HealthItem SafeRun(string title, Func<HealthItem> check)
        {
            try
            {
                return check();
            }
            catch (Exception ex)
            {
                return MakeItem(title, HealthLevel.Unknown, "检测失败：" + ex.Message);
            }
        }

        /// <summary>
        /// 读取两个卸载登记位置下的全部已安装程序
        /// </summary>
        /// <returns>已安装程序列表；读不到任何登记时返回空列表</returns>
        /// <remarks>
        /// 64 位视图下同时读原生位置与 WOW6432Node 位置，才能拿到 x64 与 x86 两套运行库
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static IList<VcRedistEntry> ReadVcRedistEntries()
        {
            var result = new List<VcRedistEntry>();
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                CollectUninstall(baseKey, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", result);
                CollectUninstall(baseKey, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", result);
            }
            return result;
        }

        /// <summary>
        /// 把一个卸载登记位置下的程序条目追加进结果列表
        /// </summary>
        /// <param name="baseKey">已打开的根键</param>
        /// <param name="subPath">卸载登记键路径</param>
        /// <param name="into">结果列表</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static void CollectUninstall(RegistryKey baseKey, string subPath, IList<VcRedistEntry> into)
        {
            using (var key = baseKey.OpenSubKey(subPath))
            {
                if (key == null) return;
                foreach (var name in key.GetSubKeyNames())
                {
                    using (var item = key.OpenSubKey(name))
                    {
                        if (item == null) continue;
                        var entry = new VcRedistEntry();
                        entry.DisplayName = Convert.ToString(item.GetValue("DisplayName", null));
                        entry.DisplayVersion = Convert.ToString(item.GetValue("DisplayVersion", null));
                        into.Add(entry);
                    }
                }
            }
        }

        /// <summary>
        /// 读取全部内存条的频率信息
        /// </summary>
        /// <returns>内存条列表；查询失败时抛出异常，由调用方转成「检测失败」</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static IList<MemoryModuleInfo> ReadMemoryModules()
        {
            var result = new List<MemoryModuleInfo>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT ConfiguredClockSpeed, Speed, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    var module = new MemoryModuleInfo();
                    module.ConfiguredClockSpeed = ToInt(mo["ConfiguredClockSpeed"]);
                    module.Speed = ToInt(mo["Speed"]);
                    module.SmbiosMemoryType = ToInt(mo["SMBIOSMemoryType"]);
                    result.Add(module);
                }
            }
            return result;
        }

        /// <summary>
        /// 查找 nvidia-smi 可执行文件
        /// </summary>
        /// <returns>可执行文件完整路径；两个常见位置都没有时返回 null</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static string FindNvidiaSmi()
        {
            string system32 = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
            if (File.Exists(system32)) return system32;

            string nvsmi = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                @"NVIDIA Corporation\NVSMI\nvidia-smi.exe");
            if (File.Exists(nvsmi)) return nvsmi;

            return null;
        }

        /// <summary>
        /// 调用 nvidia-smi 查询显卡链路信息
        /// </summary>
        /// <param name="exePath">nvidia-smi 可执行文件完整路径</param>
        /// <returns>标准输出全文；进程无法启动、返回码非零或超时时返回 null</returns>
        /// <remarks>
        /// 只重定向标准输出不重定向标准错误：两个流都重定向而不读错误流时，
        /// 错误流写满缓冲区会让进程卡死
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static string RunNvidiaSmi(string exePath)
        {
            var startInfo = new ProcessStartInfo(exePath,
                "--query-gpu=name,pci.bus_id,pcie.link.gen.current,pcie.link.gen.max,pcie.link.width.current,pcie.link.width.max --format=csv,noheader");
            startInfo.UseShellExecute = false;
            startInfo.RedirectStandardOutput = true;
            startInfo.CreateNoWindow = true;

            using (var process = Process.Start(startInfo))
            {
                if (process == null) return null;
                string output = process.StandardOutput.ReadToEnd();
                if (!process.WaitForExit(NvidiaSmiTimeoutMs))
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
        /// 把文本解析成整数
        /// </summary>
        /// <param name="text">待解析文本，允许为 null 或带空白</param>
        /// <returns>解析出的整数；无法解析时返回 0</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static int ParseIntOrZero(string text)
        {
            int result;
            if (text == null) return 0;
            return int.TryParse(text.Trim(), out result) ? result : 0;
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

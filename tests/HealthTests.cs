using System;
using System.Collections.Generic;
using DeltaTweakKit;

static class HealthTests
{
    static int failures = 0;

    static void Check(bool cond, string name)
    {
        Console.WriteLine((cond ? "PASS  " : "FAIL  ") + name);
        if (!cond) failures++;
    }

    static VcRedistEntry Vc(string name, string version)
    {
        var e = new VcRedistEntry();
        e.DisplayName = name;
        e.DisplayVersion = version;
        return e;
    }

    static MemoryModuleInfo Mem(int current, int rated, int type)
    {
        var m = new MemoryModuleInfo();
        m.ConfiguredClockSpeed = current;
        m.Speed = rated;
        m.SmbiosMemoryType = type;
        return m;
    }

    static PcieLinkRow Row(string name, int genMax, int widthMax)
    {
        var r = new PcieLinkRow();
        r.Name = name;
        r.BusId = "00000000:01:00.0";
        r.GenCurrent = 1;
        r.GenMax = genMax;
        r.WidthCurrent = 1;
        r.WidthMax = widthMax;
        return r;
    }

    static void Main()
    {
        // ---------- VC++ 运行库 ----------
        var both = new List<VcRedistEntry> {
            Vc("Visual C++ 2015-2022 Redistributable (x64) - 14.29.30133", "14.29.30133"),
            Vc("Visual C++ 2015-2022 Redistributable (x86) - 14.29.30133", "14.29.30133")
        };
        Check(HealthCheck.AnalyzeVcRedist(both).Level == HealthLevel.Ok, "两套运行库齐全且版本一致");

        var only64 = new List<VcRedistEntry> { both[0] };
        Check(HealthCheck.AnalyzeVcRedist(only64).Level == HealthLevel.Warn, "缺少 x86 时报警");

        var only86 = new List<VcRedistEntry> { both[1] };
        Check(HealthCheck.AnalyzeVcRedist(only86).Level == HealthLevel.Warn, "缺少 x64 时报警");

        Check(HealthCheck.AnalyzeVcRedist(new List<VcRedistEntry>()).Level == HealthLevel.Warn, "两套都缺时报警");
        Check(HealthCheck.AnalyzeVcRedist(null).Level == HealthLevel.Warn, "列表为 null 时报警");

        var mismatch = new List<VcRedistEntry> {
            Vc("Visual C++ 2015-2022 Redistributable (x64) - 14.29.30133", "14.29.30133"),
            Vc("Visual C++ 2015-2022 Redistributable (x86) - 14.38.33130", "14.38.33130")
        };
        var mismatchItem = HealthCheck.AnalyzeVcRedist(mismatch);
        Check(mismatchItem.Level == HealthLevel.Ok && mismatchItem.Text.Contains("不同步"),
            "版本不同步只做中性提示");

        var otherVersions = new List<VcRedistEntry> {
            Vc("Visual C++ 2013 Redistributable (x64) - 12.0.21005", "12.0.21005"),
            Vc("Microsoft Visual C++ 2010 x86 Redistributable", "10.0.40219")
        };
        Check(HealthCheck.AnalyzeVcRedist(otherVersions).Level == HealthLevel.Warn, "非 v14 运行库不计入");

        var junk = new List<VcRedistEntry> { Vc(null, null), Vc("Visual C++ 2015-2022 (x64)", "不是版本号") };
        Check(HealthCheck.AnalyzeVcRedist(junk).Level == HealthLevel.Warn, "空条目与无法解析的版本被忽略");

        // ---------- 内存频率 ----------
        Check(HealthCheck.AnalyzeMemorySpeed(new List<MemoryModuleInfo> { Mem(2400, 3200, 26) }).Level == HealthLevel.Warn,
            "低于标称频率时报警");
        Check(HealthCheck.AnalyzeMemorySpeed(new List<MemoryModuleInfo> { Mem(3200, 3200, 26) }).Level == HealthLevel.Ok,
            "达到标称频率且在基准范围内时正常");
        Check(HealthCheck.AnalyzeMemorySpeed(new List<MemoryModuleInfo> { Mem(3600, 3600, 26) }).Level == HealthLevel.Ok,
            "高于基准频率时正常");
        Check(HealthCheck.AnalyzeMemorySpeed(new List<MemoryModuleInfo> { Mem(4800, 4800, 34) }).Level == HealthLevel.Ok,
            "DDR5 达到标称频率时正常");
        Check(HealthCheck.AnalyzeMemorySpeed(new List<MemoryModuleInfo> { Mem(3200, 0, 26) }).Level == HealthLevel.Unknown,
            "读不到标称频率时无法判断");
        Check(HealthCheck.AnalyzeMemorySpeed(new List<MemoryModuleInfo> { Mem(0, 3200, 26) }).Level == HealthLevel.Unknown,
            "读不到运行频率时无法判断");
        Check(HealthCheck.AnalyzeMemorySpeed(new List<MemoryModuleInfo>()).Level == HealthLevel.Unknown,
            "读不到内存信息时无法判断");
        Check(HealthCheck.AnalyzeMemorySpeed(null).Level == HealthLevel.Unknown, "列表为 null 时无法判断");
        Check(HealthCheck.AnalyzeMemorySpeed(new List<MemoryModuleInfo> { Mem(3200, 3200, 26), Mem(2400, 3200, 26) }).Level
            == HealthLevel.Warn, "混插时按最低频率判定");

        // ---------- PCIe 链路 ----------
        string csv = "NVIDIA GeForce RTX 5060 Ti, 00000000:01:00.0, 1, 4, 1, 16\r\n"
            + "NVIDIA GeForce RTX 3060, 00000000:02:00.0, 1, 4, 1, 4\r\n";
        var rows = HealthCheck.ParsePcieRows(csv);
        Check(rows.Count == 2, "解析出两行显卡");
        Check(rows.Count == 2 && rows[0].Name == "NVIDIA GeForce RTX 5060 Ti" && rows[0].WidthMax == 16
            && rows[0].GenMax == 4 && rows[1].WidthMax == 4, "解析字段正确");

        var commaName = HealthCheck.ParsePcieRows("GeForce, Special Edition, 0000:01:00.0, 1, 4, 1, 8");
        Check(commaName.Count == 1 && commaName[0].Name == "GeForce, Special Edition" && commaName[0].WidthMax == 8,
            "名称含逗号时不会错位");

        Check(HealthCheck.ParsePcieRows("").Count == 0, "空输出解析出零行");
        Check(HealthCheck.ParsePcieRows(null).Count == 0, "null 输出解析出零行");
        Check(HealthCheck.ParsePcieRows("字段不足, 1, 2").Count == 0, "字段不足的行被丢弃");
        Check(HealthCheck.ParsePcieRows("RTX 5060 Ti, 0000:01:00.0, 1, 4, 1, N/A").Count == 0,
            "宽度上限无法解析的行被丢弃");

        Check(HealthCheck.AnalyzePcie(new List<PcieLinkRow> { Row("RTX 5060 Ti", 4, 16) }).Level == HealthLevel.Ok,
            "链路上限 x16 正常");
        Check(HealthCheck.AnalyzePcie(new List<PcieLinkRow> { Row("RTX 5060 Ti", 4, 8) }).Level == HealthLevel.Ok,
            "链路上限 x8 正常");
        Check(HealthCheck.AnalyzePcie(new List<PcieLinkRow> { Row("RTX 5060 Ti", 4, 4) }).Level == HealthLevel.Warn,
            "链路上限 x4 报警");
        Check(HealthCheck.AnalyzePcie(new List<PcieLinkRow> { Row("A", 4, 16), Row("B", 4, 4) }).Level == HealthLevel.Warn,
            "多卡时任一张偏低就报警");
        Check(HealthCheck.AnalyzePcie(new List<PcieLinkRow>()).Level == HealthLevel.Unknown, "无显卡行时无法判断");
        Check(HealthCheck.AnalyzePcie(null).Level == HealthLevel.Unknown, "列表为 null 时无法判断");

        // ---------- 格式化 ----------
        var okItem = new HealthItem();
        okItem.Title = "内存频率";
        okItem.Level = HealthLevel.Ok;
        okItem.Text = "正常";
        Check(HealthCheck.FormatLine(okItem).StartsWith("✅") && HealthCheck.FormatLine(okItem).Contains("内存频率"),
            "正常项带对勾与项目名");
        okItem.Level = HealthLevel.Warn;
        Check(HealthCheck.FormatLine(okItem).StartsWith("⚠"), "异常项带警告符号");
        okItem.Level = HealthLevel.Unknown;
        Check(HealthCheck.FormatLine(okItem).StartsWith("❔"), "无法判断项带问号符号");

        bool threw = false;
        try { HealthCheck.FormatLine(null); }
        catch (ArgumentNullException) { threw = true; }
        Check(threw, "结论为 null 时抛出参数异常");

        Console.WriteLine(failures == 0 ? "ALL PASS" : failures + " FAILED");
        Environment.Exit(failures);
    }
}

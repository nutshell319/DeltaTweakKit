using System;
using System.Collections.Generic;
using DeltaTweakKit;

static class MemoryTests
{
    static int failures = 0;

    static void Check(bool cond, string name)
    {
        Console.WriteLine((cond ? "PASS  " : "FAIL  ") + name);
        if (!cond) failures++;
    }

    static void Main()
    {
        var areas = MemoryOps.AllAreas();
        Check(areas.Count == 7, "共 7 个清理项");
        Check(new HashSet<MemoryArea>(areas).Count == 7, "清理项不重复");

        bool namesOk = true;
        foreach (var a in areas)
            if (string.IsNullOrEmpty(MemoryOps.GetAreaName(a))) namesOk = false;
        Check(namesOk, "每个清理项都有中文名");

        int defaults = 0;
        foreach (var a in areas)
            if (MemoryOps.IsDefaultChecked(a)) defaults++;
        Check(defaults == 6, "默认勾选 6 项");
        Check(MemoryOps.IsDefaultChecked(MemoryArea.WorkingSet), "默认勾选工作集");
        Check(MemoryOps.IsDefaultChecked(MemoryArea.StandbyList), "默认勾选备用列表");
        Check(MemoryOps.IsDefaultChecked(MemoryArea.RegistryCache), "默认勾选注册表缓存");
        Check(!MemoryOps.IsDefaultChecked(MemoryArea.StandbyListLowPriority),
            "默认不勾选低优先级备用列表");

        var snap = MemoryOps.ReadMemory();
        Check(snap.TotalBytes > 0, "读到物理内存总量");
        Check(snap.AvailBytes >= 0 && snap.AvailBytes <= snap.TotalBytes, "可用内存不超过总量");

        Check(MemoryOps.FormatBytes(1073741824L) == "1.00 GB", "1 GB 文案");
        Check(MemoryOps.FormatBytes(16106127360L) == "15.00 GB", "15 GB 文案");

        Check(MemoryOps.FormatPercent(1L, 4L) == "25.0%", "四分之一百分比");
        Check(MemoryOps.FormatPercent(3L, 4L) == "75.0%", "四分之三百分比");
        Check(MemoryOps.FormatPercent(0L, 4L) == "0.0%", "零占用百分比");
        Check(MemoryOps.FormatPercent(4L, 4L) == "100.0%", "满占用百分比");
        Check(MemoryOps.FormatPercent(1L, 0L) == "--%", "总量为 0 时无法计算");

        Check(MemoryOps.DescribeNtStatus(0) == "成功", "成功状态文案");
        Check(MemoryOps.DescribeNtStatus(unchecked((int)0xC0000022)) == "权限不足", "权限不足文案");
        Check(MemoryOps.DescribeNtStatus(0x12345678).Contains("0x12345678"), "未知状态码带原始码");

        var okResult = new MemoryAreaResult();
        okResult.Area = MemoryArea.StandbyList;
        okResult.Ok = true;
        okResult.Status = 0;
        string okLine = MemoryOps.FormatResultLine(okResult);
        Check(okLine.Contains("备用列表") && okLine.Contains("成功"), "成功结果行");

        var badResult = new MemoryAreaResult();
        badResult.Area = MemoryArea.RegistryCache;
        badResult.Ok = false;
        badResult.Status = unchecked((int)0xC0000022);
        string badLine = MemoryOps.FormatResultLine(badResult);
        Check(badLine.Contains("注册表缓存") && badLine.Contains("权限不足")
            && badLine.Contains("0xC0000022"), "失败结果行");

        var before = new MemorySnapshot();
        before.TotalBytes = 16L * 1024 * 1024 * 1024;
        before.AvailBytes = 4L * 1024 * 1024 * 1024;
        var after = new MemorySnapshot();
        after.TotalBytes = before.TotalBytes;
        after.AvailBytes = 6L * 1024 * 1024 * 1024;
        string delta = MemoryOps.FormatDelta(before, after);
        Check(delta.Contains("4.00 GB") && delta.Contains("6.00 GB") && delta.Contains("+2.00 GB"),
            "内存变化文案");

        Console.WriteLine(failures == 0 ? "ALL PASS" : failures + " FAILED");
        Environment.Exit(failures);
    }
}

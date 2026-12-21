using System;
using System.IO;
using DeltaTweakKit;

static class CoreTests
{
    static int failures = 0;

    static void Check(bool cond, string name)
    {
        Console.WriteLine((cond ? "PASS  " : "FAIL  ") + name);
        if (!cond) failures++;
    }

    static void Main()
    {
        string dir = Path.Combine(Path.GetTempPath(), "gpu_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string bp = Path.Combine(dir, "backup.json");

        Check(Guards.CheckCanRestore(bp) != null, "无备份时恢复被拒绝");
        Check(Guards.CheckCanSpoof(bp) == null, "无备份时允许伪装");

        var info = new BackupInfo();
        info.KeyPath = @"SYSTEM\CurrentControlSet\Enum\PCI\VEN_10DE&DEV_0000\4&abc&0&0008";
        info.OriginalValue = "@oem1.inf,%nv_desc%;NVIDIA GeForce RTX 5060 Ti";
        info.ValueKind = 1;
        info.Timestamp = "2026-12-21 12:00:00";
        BackupStore.Save(bp, info);
        var loaded = BackupStore.Load(bp);
        Check(loaded.KeyPath == info.KeyPath
            && loaded.OriginalValue == info.OriginalValue
            && loaded.ValueKind == info.ValueKind
            && loaded.Timestamp == info.Timestamp, "备份读写往返一致");

        Check(Guards.CheckCanSpoof(bp) != null, "有备份时伪装被拒绝");
        Check(Guards.CheckCanRestore(bp) == null, "有备份时允许恢复");

        Directory.Delete(dir, true);
        Console.WriteLine(failures == 0 ? "ALL PASS" : failures + " FAILED");
        Environment.Exit(failures);
    }
}
using System;
using System.IO;
using DeltaTweakKit;

static class IccTests
{
    static int failures = 0;

    static void Check(bool cond, string name)
    {
        Console.WriteLine((cond ? "PASS  " : "FAIL  ") + name);
        if (!cond) failures++;
    }

    static bool ThrowsInvalidOperation(Action action)
    {
        try { action(); return false; }
        catch (InvalidOperationException) { return true; }
    }

    static void Main()
    {
        string dir = Path.Combine(Path.GetTempPath(), "icc_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string bp = Path.Combine(dir, "icc_backup.json");

        Check(IccGuards.CheckCanRestore(bp) != null, "无备份时恢复被拒绝");
        Check(IccGuards.CheckCanApply(bp) == null, "无备份时允许应用");

        var info = new IccBackup();
        info.DeviceName = @"\.\DISPLAY1";
        info.PreviousDefault = "sRGB Color Space Profile.icm";
        info.PreviousEffective = @"C:\WINDOWS\system32\spool\drivers\color\sRGB Color Space Profile.icm";
        info.AppliedProfile = "DeltaBoost.icc";
        info.Method = "wcs";
        info.Scope = 1;
        info.CopiedByUs = true;
        info.Timestamp = "2026-12-21 12:00:00";
        IccBackupStore.Save(bp, info);
        var loaded = IccBackupStore.Load(bp);
        Check(loaded.DeviceName == info.DeviceName
            && loaded.PreviousDefault == info.PreviousDefault
            && loaded.PreviousEffective == info.PreviousEffective
            && loaded.AppliedProfile == info.AppliedProfile
            && loaded.Method == info.Method
            && loaded.Scope == info.Scope
            && loaded.CopiedByUs == info.CopiedByUs
            && loaded.Timestamp == info.Timestamp, "ICC 备份读写往返一致");

        Check(IccGuards.CheckCanApply(bp) != null, "有备份时重复应用被拒绝");
        Check(IccGuards.CheckCanRestore(bp) == null, "有备份时允许恢复");

        string missing = Path.Combine(dir, "missing.icc");
        Check(ThrowsInvalidOperation(delegate { IccOps.CreateBackup(@"\.\DISPLAY1", missing); }),
            "源文件不存在时创建备份被拒绝");

        string clash = Path.Combine(dir, "sRGB Color Space Profile.icm");
        File.WriteAllText(clash, "not a real profile");
        Check(ThrowsInvalidOperation(delegate { IccOps.CreateBackup(@"\.\DISPLAY1", clash); }),
            "与系统颜色目录同名时创建备份被拒绝");

        Directory.Delete(dir, true);
        Console.WriteLine(failures == 0 ? "ALL PASS" : failures + " FAILED");
        Environment.Exit(failures);
    }
}

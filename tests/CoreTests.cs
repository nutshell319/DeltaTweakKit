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

    static BackupInfo MakeBackup()
    {
        var info = new BackupInfo();
        info.KeyPath = @"SYSTEM\CurrentControlSet\Enum\PCI\VEN_10DE&DEV_0000\4&abc&0&0008";
        info.OriginalValue = "@oem1.inf,%nv_desc%;NVIDIA GeForce RTX 5060 Ti";
        info.ValueKind = 1;
        info.Existed = true;
        info.AppliedValue = "NVIDIA GeForce GTX 1050 Ti";
        info.AppliedKind = 1;
        info.SecuritySddl = "O:BAG:BAD:(A;CI;FA;;;BA)";
        info.AclChanged = true;
        info.Timestamp = "2026-12-21 12:00:00";
        return info;
    }

    static void Main()
    {
        string dir = Path.Combine(Path.GetTempPath(), "gpu_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string bp = Path.Combine(dir, "backup.json");

        Check(Guards.CheckCanRestore(bp) != null, "无备份时恢复被拒绝");
        Check(Guards.CheckCanSpoof(bp) == null, "无备份时允许伪装");

        var info = MakeBackup();
        BackupStore.Save(bp, info);
        var loaded = BackupStore.Load(bp);
        Check(loaded.KeyPath == info.KeyPath
            && loaded.OriginalValue == info.OriginalValue
            && loaded.ValueKind == info.ValueKind
            && loaded.Existed == info.Existed
            && loaded.AppliedValue == info.AppliedValue
            && loaded.AppliedKind == info.AppliedKind
            && loaded.SecuritySddl == info.SecuritySddl
            && loaded.AclChanged == info.AclChanged
            && loaded.Timestamp == info.Timestamp, "备份读写往返一致（含写入值与权限快照）");

        Check(Guards.CheckCanSpoof(bp) != null, "有备份时伪装被拒绝");
        Check(Guards.CheckCanRestore(bp) == null, "有备份时允许恢复");

        // 还原判定：当前值仍是本工具写入的值
        Check(RestorePlanner.OriginalExisted(info), "原始值存在时判定为存在");
        Check(RestorePlanner.Decide(info, true, info.AppliedValue, info.AppliedKind) == RestoreAction.Restore,
            "当前值等于写入值时允许还原");
        Check(RestorePlanner.Decide(info, true, info.OriginalValue, info.ValueKind) == RestoreAction.AlreadyOriginal,
            "当前值等于原始值时判定为已还原");
        Check(RestorePlanner.Decide(info, true, "NVIDIA GeForce RTX 5070", 1) == RestoreAction.Conflict,
            "当前值被驱动改写后判定为冲突");
        Check(RestorePlanner.Decide(info, true, info.AppliedValue, 2) == RestoreAction.Conflict,
            "值类型被改写后判定为冲突");
        Check(RestorePlanner.Decide(info, false, null, -1) == RestoreAction.Conflict,
            "值被删除后判定为冲突");

        // 原本不存在的值：还原应当是删除
        var absent = MakeBackup();
        absent.Existed = false;
        absent.OriginalValue = null;
        absent.ValueKind = -1;
        Check(!RestorePlanner.OriginalExisted(absent), "原始值不存在时判定为不存在");
        Check(RestorePlanner.Decide(absent, false, null, -1) == RestoreAction.AlreadyOriginal,
            "原本不存在的值当前也不存在时判定为已还原");
        Check(RestorePlanner.Decide(absent, true, absent.AppliedValue, absent.AppliedKind) == RestoreAction.Restore,
            "原本不存在的值当前等于写入值时允许还原");
        Check(RestorePlanner.Decide(absent, true, "别的值", 1) == RestoreAction.Conflict,
            "原本不存在的值当前被改成别的值时判定为冲突");

        // 旧版备份：没有写入值字段，必须退化为不做冲突检测，且不能误判成「原本不存在」
        File.WriteAllText(bp, "{\"KeyPath\":\"K\",\"OriginalValue\":\"@oem1.inf,%nv_desc%;NVIDIA GeForce RTX 5060 Ti\","
            + "\"ValueKind\":1,\"Timestamp\":\"2026-12-21 12:00:00\"}");
        var legacy = BackupStore.Load(bp);
        Check(legacy.AppliedValue == null && !legacy.Existed, "旧版备份缺少新字段");
        Check(RestorePlanner.OriginalExisted(legacy), "旧版备份按原本存在处理");
        Check(RestorePlanner.Decide(legacy, true, "任意值", 1) == RestoreAction.Restore,
            "旧版备份不做冲突检测");
        Check(RestorePlanner.Decide(legacy, true, legacy.OriginalValue, 1) == RestoreAction.AlreadyOriginal,
            "旧版备份当前已是原始值时判定为已还原");

        bool threw = false;
        try { RestorePlanner.Decide(null, true, "x", 1); }
        catch (ArgumentNullException) { threw = true; }
        Check(threw, "备份为 null 时抛出参数异常");

        Directory.Delete(dir, true);
        Console.WriteLine(failures == 0 ? "ALL PASS" : failures + " FAILED");
        Environment.Exit(failures);
    }
}

using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace DeltaTweakKit
{
    [DataContract]
    public class IccBackup
    {
        [DataMember] public string DeviceName;
        [DataMember] public string PreviousDefault;
        [DataMember] public string PreviousEffective;
        [DataMember] public string AppliedProfile;
        [DataMember] public string Method;
        [DataMember] public int Scope;
        [DataMember] public bool CopiedByUs;
        [DataMember] public string Timestamp;
    }

    public static class IccBackupStore
    {
        public static void Save(string path, IccBackup info)
        {
            var ser = new DataContractJsonSerializer(typeof(IccBackup));
            using (var fs = File.Create(path)) ser.WriteObject(fs, info);
        }

        public static IccBackup Load(string path)
        {
            var ser = new DataContractJsonSerializer(typeof(IccBackup));
            using (var fs = File.OpenRead(path)) return (IccBackup)ser.ReadObject(fs);
        }
    }

    public static class IccGuards
    {
        public static string CheckCanApply(string backupPath)
        {
            if (File.Exists(backupPath))
                return "已存在 ICC 备份文件 icc_backup.json，当前可能已应用滤镜。请先「一键恢复ICC」再应用，避免覆盖原始配置备份。";
            return null;
        }

        public static string CheckCanRestore(string backupPath)
        {
            if (!File.Exists(backupPath))
                return "没有找到 ICC 备份文件 icc_backup.json，无法恢复。若曾手动改过颜色管理，请在「颜色管理」里手动改回。";
            return null;
        }
    }
}

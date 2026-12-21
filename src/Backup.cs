using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace GPUNameSwitch
{
    [DataContract]
    public class BackupInfo
    {
        [DataMember] public string KeyPath;
        [DataMember] public string OriginalValue;
        [DataMember] public int ValueKind;
        [DataMember] public string Timestamp;
    }

    public static class BackupStore
    {
        public static void Save(string path, BackupInfo info)
        {
            var ser = new DataContractJsonSerializer(typeof(BackupInfo));
            using (var fs = File.Create(path)) ser.WriteObject(fs, info);
        }

        public static BackupInfo Load(string path)
        {
            var ser = new DataContractJsonSerializer(typeof(BackupInfo));
            using (var fs = File.OpenRead(path)) return (BackupInfo)ser.ReadObject(fs);
        }
    }

    public static class Guards
    {
        public static string CheckCanSpoof(string backupPath)
        {
            if (File.Exists(backupPath))
                return "已存在备份文件 backup.json，当前可能处于伪装状态。请先「一键恢复」再伪装，避免覆盖原始型号备份。";
            return null;
        }

        public static string CheckCanRestore(string backupPath)
        {
            if (!File.Exists(backupPath))
                return "没有找到备份文件 backup.json，无法恢复。若曾手动改过注册表，重装显卡驱动可恢复原始名称。";
            return null;
        }
    }
}
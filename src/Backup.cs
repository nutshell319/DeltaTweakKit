/// <summary>
/// 显卡型号伪装功能的备份存储与还原决策：记录伪装前的值、伪装写入的值与键权限快照，
/// 并在还原前判断当前状态是否仍由本工具写入
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-21
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  备份新增「原本是否存在」「写入值」「权限快照」字段，新增还原前冲突判定
/// 2026-12-21  DeltaTweakKit项目组  初始版本，仅记录原始型号与值类型
/// </remarks>
using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace DeltaTweakKit
{
    /// <summary>
    /// 一次伪装操作的写前备份记录，序列化为 exe 同目录的 backup.json
    /// </summary>
    /// <remarks>
    /// 旧版备份缺少 AppliedValue 等字段，反序列化后为 null 或 false；
    /// 判定逻辑必须据此退化为「不做冲突检测」，保证老备份仍能还原
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  新增 Existed、AppliedValue、AppliedKind、SecuritySddl、AclChanged 字段
    /// </remarks>
    [DataContract]
    public class BackupInfo
    {
        /// <summary>
        /// 被修改的注册表键路径，不含根键，固定为 HKLM 下的相对路径
        /// </summary>
        [DataMember] public string KeyPath;

        /// <summary>
        /// 伪装前 DeviceDesc 的原始值；伪装前该值不存在时为 null
        /// </summary>
        [DataMember] public string OriginalValue;

        /// <summary>
        /// 伪装前 DeviceDesc 的值类型，取 <c>RegistryValueKind</c> 的整数形式；该值原本不存在时无意义
        /// </summary>
        [DataMember] public int ValueKind;

        /// <summary>
        /// 伪装前 DeviceDesc 是否存在；false 表示还原时应当删除该值而不是写回原值
        /// </summary>
        [DataMember] public bool Existed;

        /// <summary>
        /// 本工具写入的型号名称；旧版备份为 null，表示无法判断当前值是否仍由本工具写入
        /// </summary>
        [DataMember] public string AppliedValue;

        /// <summary>
        /// 本工具写入的值类型，取 <c>RegistryValueKind</c> 的整数形式
        /// </summary>
        [DataMember] public int AppliedKind;

        /// <summary>
        /// 写入前该键的所有者与访问控制列表快照，SDDL 文本；AclChanged 为 false 时不需要使用
        /// </summary>
        [DataMember] public string SecuritySddl;

        /// <summary>
        /// 本次写入是否提权修改过该键的所有者或权限；true 表示还原时要把 SecuritySddl 写回
        /// </summary>
        [DataMember] public bool AclChanged;

        /// <summary>
        /// 备份创建时间，本地时间，格式 yyyy-MM-dd HH:mm:ss
        /// </summary>
        [DataMember] public string Timestamp;
    }

    /// <summary>
    /// 还原前的判定结论，决定「一键恢复」应当怎么做
    /// </summary>
    public enum RestoreAction
    {
        /// <summary>
        /// 当前状态已经等于备份记录的原始状态，不需要写回任何值
        /// </summary>
        AlreadyOriginal,

        /// <summary>
        /// 当前值仍是本工具写入的值，可以安全写回原始值
        /// </summary>
        Restore,

        /// <summary>
        /// 当前值已被其他程序改动（例如显卡驱动重装后写回真实型号），默认保留现状
        /// </summary>
        Conflict
    }

    /// <summary>
    /// 还原决策的纯逻辑集合，不接触注册表，便于单元测试
    /// </summary>
    /// <remarks>
    /// 纯静态方法集合，不可实例化
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本，承载 OriginalExisted 与 Decide
    /// </remarks>
    public static class RestorePlanner
    {
        /// <summary>
        /// 判断备份记录的原始状态里该值是否存在
        /// </summary>
        /// <param name="backup">备份记录，不能为 null</param>
        /// <returns>true 表示原始状态存在该值，还原时应写回原值；false 表示还原时应删除该值</returns>
        /// <exception cref="ArgumentNullException">backup 为 null 时抛出</exception>
        /// <remarks>
        /// 旧版备份没有 Existed 字段，反序列化后恒为 false，但只要记了原始值就说明当时存在；
        /// 只有「明确不存在」才会同时满足 Existed 为 false 且 OriginalValue 为 null，
        /// 因此不能直接读 Existed 字段，否则老备份会被误判成「还原时删除该值」
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static bool OriginalExisted(BackupInfo backup)
        {
            if (backup == null) throw new ArgumentNullException("backup");
            return backup.Existed || backup.OriginalValue != null;
        }

        /// <summary>
        /// 根据当前注册表状态决定还原动作
        /// </summary>
        /// <param name="backup">备份记录，不能为 null</param>
        /// <param name="currentExists">当前 DeviceDesc 是否存在</param>
        /// <param name="currentValue">当前 DeviceDesc 的值，currentExists 为 false 时忽略</param>
        /// <param name="currentKind">当前 DeviceDesc 的值类型，currentExists 为 false 时忽略</param>
        /// <returns>
        /// AlreadyOriginal 表示已经是原始状态；Restore 表示可以安全写回；
        /// Conflict 表示检测到后续修改。旧版备份（AppliedValue 为 null）不会返回 Conflict
        /// </returns>
        /// <exception cref="ArgumentNullException">backup 为 null 时抛出</exception>
        /// <remarks>
        /// 先判原始状态再判冲突：用户可能已经手动改回原值，这种情况不该被当成「被别人改了」
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static RestoreAction Decide(BackupInfo backup, bool currentExists, string currentValue, int currentKind)
        {
            if (backup == null) throw new ArgumentNullException("backup");

            bool originalExisted = OriginalExisted(backup);
            bool matchesOriginal = originalExisted
                ? (currentExists && currentKind == backup.ValueKind
                    && string.Equals(currentValue, backup.OriginalValue, StringComparison.Ordinal))
                : !currentExists;
            if (matchesOriginal) return RestoreAction.AlreadyOriginal;

            // 旧版备份没有记录写入值，无从判断当前值是谁写的，只能按用户意愿直接还原
            if (backup.AppliedValue == null) return RestoreAction.Restore;

            bool matchesApplied = currentExists && currentKind == backup.AppliedKind
                && string.Equals(currentValue, backup.AppliedValue, StringComparison.Ordinal);
            return matchesApplied ? RestoreAction.Restore : RestoreAction.Conflict;
        }
    }

    /// <summary>
    /// backup.json 的读写工具
    /// </summary>
    /// <remarks>
    /// 纯静态方法集合，不可实例化
    /// </remarks>
    public static class BackupStore
    {
        /// <summary>
        /// 把备份记录写入指定路径，文件已存在时整体覆盖
        /// </summary>
        /// <param name="path">备份文件完整路径，不能为空</param>
        /// <param name="info">备份记录，不能为 null</param>
        /// <exception cref="IOException">文件无法创建或写入时抛出</exception>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，随备份字段扩展同步注释
        /// </remarks>
        public static void Save(string path, BackupInfo info)
        {
            var ser = new DataContractJsonSerializer(typeof(BackupInfo));
            using (var fs = File.Create(path)) ser.WriteObject(fs, info);
        }

        /// <summary>
        /// 读取指定路径的备份记录
        /// </summary>
        /// <param name="path">备份文件完整路径，必须已存在</param>
        /// <returns>备份记录；文件内容不是合法备份 JSON 时抛出异常而不是返回 null</returns>
        /// <exception cref="FileNotFoundException">文件不存在时抛出</exception>
        /// <exception cref="SerializationException">文件内容无法反序列化为备份记录时抛出</exception>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，随备份字段扩展同步注释
        /// </remarks>
        public static BackupInfo Load(string path)
        {
            var ser = new DataContractJsonSerializer(typeof(BackupInfo));
            using (var fs = File.OpenRead(path)) return (BackupInfo)ser.ReadObject(fs);
        }
    }

    /// <summary>
    /// 伪装与还原的前置条件检查
    /// </summary>
    /// <remarks>
    /// 纯静态方法集合，不可实例化
    /// </remarks>
    public static class Guards
    {
        /// <summary>
        /// 检查当前是否可以执行伪装
        /// </summary>
        /// <param name="backupPath">备份文件完整路径</param>
        /// <returns>可以伪装时返回 null；否则返回给用户看的拒绝原因</returns>
        /// <remarks>
        /// 已有备份就拒绝伪装：重复伪装会把上一轮写入的型号当成「原始值」记进备份，还原就回不到真正的原始状态
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，补充拒绝理由说明
        /// </remarks>
        public static string CheckCanSpoof(string backupPath)
        {
            if (File.Exists(backupPath))
                return "已存在备份文件 backup.json，当前可能处于伪装状态。请先「一键恢复」再伪装，避免覆盖原始型号备份。";
            return null;
        }

        /// <summary>
        /// 检查当前是否可以执行还原
        /// </summary>
        /// <param name="backupPath">备份文件完整路径</param>
        /// <returns>可以还原时返回 null；否则返回给用户看的拒绝原因</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，补充返回值说明
        /// </remarks>
        public static string CheckCanRestore(string backupPath)
        {
            if (!File.Exists(backupPath))
                return "没有找到备份文件 backup.json，无法恢复。若曾手动改过注册表，重装显卡驱动可恢复原始名称。";
            return null;
        }
    }
}

/// <summary>
/// ICC 滤镜功能的备份存储与前置检查：记录应用前的默认配置与实际生效配置，
/// 并在应用前判断是否已有未还原的备份
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-21
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  备份新增 PerUserEnabled 字段，设备名改为记录显示器 PnP ID
/// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复并按注释规范补齐文档
/// 2026-12-21  DeltaTweakKit项目组  初始版本，ICC 备份存储与前置检查
/// </remarks>
using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace DeltaTweakKit
{
    /// <summary>
    /// 一次 ICC 应用操作的写前备份记录，序列化为 exe 同目录的 icc_backup.json
    /// </summary>
    /// <remarks>
    /// 必须同时记「默认配置」和「实际生效配置」两个值：WCS 里的默认配置可能与屏幕 DC 上
    /// 实际加载的不是同一个（系统里存在多个关联时尤其如此），还原时两者都要用上
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  新增 PerUserEnabled 字段，记录应用前「使用我对此设备的设置」开关状态
    /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无字段改动
    /// </remarks>
    [DataContract]
    public class IccBackup
    {
        /// <summary>
        /// 应用成功的设备名，即显示器 PnP ID，形如 MONITOR\NCP004D\{4d36e96e-...}\0007
        /// </summary>
        [DataMember] public string DeviceName;

        /// <summary>
        /// 应用前该设备的 WCS 默认配置文件名；应用前没有默认配置时为空串
        /// </summary>
        [DataMember] public string PreviousDefault;

        /// <summary>
        /// 应用前屏幕 DC 上实际生效的配置文件完整路径；读取失败时为空串
        /// </summary>
        [DataMember] public string PreviousEffective;

        /// <summary>
        /// 应用前该设备的「使用我对此设备的设置」开关状态；false 表示还原时要把它关回去
        /// </summary>
        [DataMember] public bool PerUserEnabled;

        /// <summary>
        /// 本工具安装并设为默认的配置文件名（不含目录）
        /// </summary>
        [DataMember] public string AppliedProfile;

        /// <summary>
        /// 应用成功所走的路径标识，目前只有 "wcs"；为空串表示尚未应用成功
        /// </summary>
        [DataMember] public string Method;

        /// <summary>
        /// 应用成功时使用的 WCS 范围，取 WCS_PROFILE_MANAGEMENT_SCOPE 的整数形式
        /// </summary>
        [DataMember] public int Scope;

        /// <summary>
        /// 系统颜色目录里的同名文件是否由本工具复制进去；true 表示还原后要连文件一起删掉
        /// </summary>
        [DataMember] public bool CopiedByUs;

        /// <summary>
        /// 备份创建时间，本地时间，格式 yyyy-MM-dd HH:mm:ss
        /// </summary>
        [DataMember] public string Timestamp;
    }

    /// <summary>
    /// icc_backup.json 的读写工具
    /// </summary>
    /// <remarks>
    /// 纯静态方法集合，不可实例化
    /// </remarks>
    public static class IccBackupStore
    {
        /// <summary>
        /// 把备份记录写入指定路径，文件已存在时整体覆盖
        /// </summary>
        /// <param name="path">备份文件完整路径，不能为空</param>
        /// <param name="info">备份记录，不能为 null</param>
        /// <exception cref="IOException">文件无法创建或写入时抛出</exception>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static void Save(string path, IccBackup info)
        {
            var ser = new DataContractJsonSerializer(typeof(IccBackup));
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
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static IccBackup Load(string path)
        {
            var ser = new DataContractJsonSerializer(typeof(IccBackup));
            using (var fs = File.OpenRead(path)) return (IccBackup)ser.ReadObject(fs);
        }
    }

    /// <summary>
    /// ICC 应用与还原的前置条件检查
    /// </summary>
    /// <remarks>
    /// 纯静态方法集合，不可实例化
    /// </remarks>
    public static class IccGuards
    {
        /// <summary>
        /// 检查当前是否可以应用 ICC
        /// </summary>
        /// <param name="backupPath">备份文件完整路径</param>
        /// <returns>可以应用时返回 null；否则返回给用户看的拒绝原因</returns>
        /// <remarks>
        /// 已有备份就拒绝应用：重复应用会把上一轮写入的配置当成「原始配置」记进备份，
        /// 还原就回不到真正的原始状态
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static string CheckCanApply(string backupPath)
        {
            if (File.Exists(backupPath))
                return "已存在 ICC 备份文件 icc_backup.json，当前可能已应用滤镜。请先「一键恢复」再应用，避免覆盖原始配置备份。";
            return null;
        }

        /// <summary>
        /// 检查当前是否可以还原 ICC
        /// </summary>
        /// <param name="backupPath">备份文件完整路径</param>
        /// <returns>可以还原时返回 null；否则返回给用户看的拒绝原因</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static string CheckCanRestore(string backupPath)
        {
            if (!File.Exists(backupPath))
                return "没有找到 ICC 备份文件 icc_backup.json，无法恢复。若曾手动改过颜色管理，请在「颜色管理」里手动改回。";
            return null;
        }
    }
}

/// <summary>
/// 显卡型号伪装所需的注册表读写：读取与写入 DeviceDesc、写入前后回读校验，
/// 以及在权限不足时提权并保留可还原的权限快照
/// </summary>
/// <remarks>
/// 创建人：GPUNameSwitch项目组
/// 创建日期：2026-12-21
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  GPUNameSwitch项目组  改为优先直接写入、失败才提权；新增回读校验、删除值、权限快照读写
/// 2026-12-21  GPUNameSwitch项目组  初始版本，读取并写入 DeviceDesc，权限不足时提权
/// </remarks>
using System;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace DeltaTweakKit
{
    /// <summary>
    /// 进程特权开关，用于注册表键的取得所有权与还原所有者
    /// </summary>
    /// <remarks>
    /// 纯静态方法集合，不可实例化
    /// </remarks>
    public static class Privileges
    {
        /// <summary>
        /// 本机唯一标识符，与 Win32 LUID 结构逐字段对应
        /// </summary>
        /// <remarks>
        /// 拆成两个 32 位字段而不是一个 long：LUID 的对齐要求是 4 字节，
        /// 用 long 会让整个结构在 x64 上多出 4 字节填充，AdjustTokenPrivileges 会拒绝
        /// </remarks>
        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            /// <summary>
            /// 标识符低 32 位
            /// </summary>
            public uint LowPart;

            /// <summary>
            /// 标识符高 32 位，有符号表示
            /// </summary>
            public int HighPart;
        }

        /// <summary>
        /// AdjustTokenPrivileges 传入的特权数组，此处固定只带一个特权
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            /// <summary>
            /// 数组元素个数，固定为 1
            /// </summary>
            public int PrivilegeCount;

            /// <summary>
            /// 要启用的特权标识
            /// </summary>
            public LUID Luid;

            /// <summary>
            /// 特权属性位，2 表示启用
            /// </summary>
            public int Attributes;
        }

        /// <summary>
        /// 打开当前进程令牌
        /// </summary>
        /// <param name="ProcessHandle">进程句柄</param>
        /// <param name="DesiredAccess">请求的访问权限位</param>
        /// <param name="TokenHandle">返回的令牌句柄，失败时为 Zero</param>
        /// <returns>true 表示成功，false 表示失败</returns>
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, int DesiredAccess, out IntPtr TokenHandle);

        /// <summary>
        /// 把特权名称解析为本地唯一标识符
        /// </summary>
        /// <param name="lpSystemName">系统名称，null 表示本机</param>
        /// <param name="lpName">特权名称</param>
        /// <param name="lpLuid">返回的标识符</param>
        /// <returns>true 表示成功，false 表示失败</returns>
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out LUID lpLuid);

        /// <summary>
        /// 调整令牌中的特权状态
        /// </summary>
        /// <param name="TokenHandle">令牌句柄</param>
        /// <param name="DisableAllPrivileges">true 表示禁用全部特权</param>
        /// <param name="NewState">要设置的新特权数组</param>
        /// <param name="BufferLength">PreviousState 缓冲区长度，未使用时传 0</param>
        /// <param name="PreviousState">返回的旧特权数组，未使用时传 Zero</param>
        /// <param name="ReturnLength">返回的旧特权数组长度，未使用时传 Zero</param>
        /// <returns>true 表示调用成功；特权未真正被授予时仍返回 true，需要另行检查错误码</returns>
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges,
            ref TOKEN_PRIVILEGES NewState, int BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        /// <summary>
        /// 取当前进程的伪句柄
        /// </summary>
        /// <returns>当前进程句柄，无需关闭</returns>
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        /// <summary>
        /// 关闭内核对象句柄
        /// </summary>
        /// <param name="h">要关闭的句柄</param>
        /// <returns>true 表示成功，false 表示失败</returns>
        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr h);

        /// <summary>
        /// 启用注册表键取得所有权与还原所有者所需的两个特权
        /// </summary>
        /// <exception cref="InvalidOperationException">进程不是管理员或特权启用失败时抛出</exception>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  无逻辑改动，补充异常说明
        /// </remarks>
        public static void EnableTakeOwnership()
        {
            Enable("SeTakeOwnershipPrivilege");
            Enable("SeRestorePrivilege");
        }

        /// <summary>
        /// 启用当前进程令牌上的指定特权
        /// </summary>
        /// <param name="name">特权名称，例如 SeTakeOwnershipPrivilege</param>
        /// <exception cref="InvalidOperationException">令牌打开失败、特权名无效或进程未持有该特权时抛出</exception>
        /// <remarks>
        /// AdjustTokenPrivileges 返回 true 只代表调用成功；进程实际没有该特权时它照样返回 true，
        /// 只能靠随后的错误码 1300 判断，所以这里必须显式检查
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  无逻辑改动，补充错误码检查的必要性说明
        /// </remarks>
        private static void Enable(string name)
        {
            IntPtr token;
            // TOKEN_ADJUST_PRIVILEGES(0x20) | TOKEN_QUERY(0x08)
            if (!OpenProcessToken(GetCurrentProcess(), 0x20 | 0x08, out token))
                throw new InvalidOperationException("OpenProcessToken 失败，错误码 " + Marshal.GetLastWin32Error());
            try
            {
                LUID luid;
                if (!LookupPrivilegeValue(null, name, out luid))
                    throw new InvalidOperationException("LookupPrivilegeValue 失败: " + name);
                var tp = new TOKEN_PRIVILEGES();
                tp.PrivilegeCount = 1;
                tp.Luid = luid;
                tp.Attributes = 2; // SE_PRIVILEGE_ENABLED
                if (!AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero))
                    throw new InvalidOperationException("AdjustTokenPrivileges 失败，错误码 " + Marshal.GetLastWin32Error());
                if (Marshal.GetLastWin32Error() == 1300) // ERROR_NOT_ALL_ASSIGNED
                    throw new InvalidOperationException("进程未持有特权 " + name + "，请以管理员身份运行。");
            }
            finally
            {
                CloseHandle(token);
            }
        }
    }

    /// <summary>
    /// 一次写入操作的上下文：带入写入前的权限快照，带出是否真的提权改过权限
    /// </summary>
    /// <remarks>
    /// 用对象而不是 out 参数：写入中途抛异常时调用方仍要能读到 AclChanged，
    /// 才能在回滚时决定要不要恢复权限
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  GPUNameSwitch项目组  初始版本
    /// </remarks>
    public class WriteContext
    {
        /// <summary>
        /// 写入前该键的所有者与访问控制列表快照，SDDL 文本；读取失败时为 null
        /// </summary>
        public string SecuritySnapshot;

        /// <summary>
        /// 本次写入是否提权修改过该键的所有者或权限；true 表示还原或回滚时要把 SecuritySnapshot 写回
        /// </summary>
        public bool AclChanged;
    }

    /// <summary>
    /// 显卡枚举键上 DeviceDesc 的读写工具
    /// </summary>
    /// <remarks>
    /// 所有方法都针对 HKLM 的 64 位视图；写入与删除后一律回读校验，校验不过就抛异常，
    /// 由调用方决定回滚还是保留备份
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  GPUNameSwitch项目组  新增 TryReadDeviceDesc、ReadSecuritySddl、DeleteDeviceDesc、RestoreSecuritySddl；WriteDeviceDesc 改为直接写优先并回读校验
    /// </remarks>
    public static class RegistryWriter
    {
        /// <summary>
        /// 被修改的注册表值名，固定为 DeviceDesc
        /// </summary>
        private const string ValueName = "DeviceDesc";

        /// <summary>
        /// 读取 DeviceDesc 的当前值与类型
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <param name="value">返回的当前值，键或值不存在时为 null</param>
        /// <param name="kind">返回的值类型，键或值不存在时为 RegistryValueKind.Unknown</param>
        /// <returns>true 表示值存在并已读出，false 表示键或值不存在</returns>
        /// <remarks>
        /// 区分「不存在」与「读失败」：还原逻辑需要知道原始值原本是否存在，才能决定写回还是删除
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本，取代只在值存在时才可用的 ReadDeviceDescRaw
        /// </remarks>
        public static bool TryReadDeviceDesc(string subPath, out string value, out RegistryValueKind kind)
        {
            value = null;
            kind = RegistryValueKind.Unknown;
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = baseKey.OpenSubKey(subPath))
            {
                if (key == null) return false;
                object raw = key.GetValue(ValueName, null);
                if (raw == null) return false;
                value = Convert.ToString(raw);
                kind = key.GetValueKind(ValueName);
                return true;
            }
        }

        /// <summary>
        /// 读取该键的所有者与访问控制列表快照
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <returns>SDDL 文本；键不存在或权限不足读不到时返回 null</returns>
        /// <remarks>
        /// 只取所有者与访问控制两部分：读取审核列表需要 SeSecurityPrivilege，没有必要为此再提权
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本
        /// </remarks>
        public static string ReadSecuritySddl(string subPath)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var key = baseKey.OpenSubKey(subPath, RegistryKeyPermissionCheck.ReadSubTree,
                    RegistryRights.ReadPermissions))
                {
                    if (key == null) return null;
                    var sections = AccessControlSections.Owner | AccessControlSections.Access;
                    var security = key.GetAccessControl(sections);
                    return security.GetSecurityDescriptorSddlForm(sections);
                }
            }
            catch (UnauthorizedAccessException)
            {
                // 读不到快照不影响直接写入；只有真的需要提权时才会因为缺快照而放弃
                return null;
            }
            catch (SecurityException)
            {
                // 同上：注册表提供程序在个别系统上抛 SecurityException 而不是 UnauthorizedAccessException
                return null;
            }
        }

        /// <summary>
        /// 写入 DeviceDesc 并回读校验
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <param name="value">要写入的型号名称</param>
        /// <param name="kind">要写入的值类型</param>
        /// <param name="context">写入上下文，带入权限快照并带回是否提权过，不能为 null</param>
        /// <exception cref="ArgumentNullException">context 为 null 时抛出</exception>
        /// <exception cref="InvalidOperationException">键不存在、需要提权但没有权限快照、或写入后回读校验不一致时抛出</exception>
        /// <exception cref="UnauthorizedAccessException">提权后仍然无法写入时抛出</exception>
        /// <remarks>
        /// 多数机器上管理员组本来就有该键的完全控制，直接写就能成功；
        /// 提权会改掉键的所有者与权限，属于工具无法自动还原的副作用，
        /// 因此只在直接写入被拒绝时才提权，并且必须先有权限快照
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本，改为直接写优先并新增回读校验
        /// </remarks>
        public static void WriteDeviceDesc(string subPath, string value, RegistryValueKind kind, WriteContext context)
        {
            if (context == null) throw new ArgumentNullException("context");

            try
            {
                WriteOnce(subPath, value, kind);
            }
            catch (UnauthorizedAccessException)
            {
                EscalateAndRetry(subPath, value, kind, context);
            }
            catch (SecurityException)
            {
                EscalateAndRetry(subPath, value, kind, context);
            }

            VerifyDeviceDesc(subPath, value, kind);
        }

        /// <summary>
        /// 删除 DeviceDesc 并回读校验
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <exception cref="InvalidOperationException">键不存在或删除后值仍然存在时抛出</exception>
        /// <exception cref="UnauthorizedAccessException">当前权限无法删除该值时抛出</exception>
        /// <remarks>
        /// 用于还原「伪装前该值原本不存在」的备份；提权由调用方在还原流程里按备份记录处理
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本
        /// </remarks>
        public static void DeleteDeviceDesc(string subPath)
        {
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = baseKey.OpenSubKey(subPath, true))
            {
                if (key == null) throw new InvalidOperationException("注册表键不存在: " + subPath);
                key.DeleteValue(ValueName, false);
            }

            string actual;
            RegistryValueKind actualKind;
            if (TryReadDeviceDesc(subPath, out actual, out actualKind))
                throw new InvalidOperationException("删除后回读校验失败：值仍然存在");
        }

        /// <summary>
        /// 把权限快照写回该键的所有者与访问控制列表
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <param name="sddl">写入前的权限快照，SDDL 文本；为空时不做任何事</param>
        /// <exception cref="InvalidOperationException">键不存在或快照无法应用时抛出</exception>
        /// <remarks>
        /// 不做「写回后逐字比对」：SDDL 写回后会被系统规范化，字符串不保证与快照逐字一致，
        /// 逐字比对会误报失败；这里以是否抛异常作为成功判据
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本
        /// </remarks>
        public static void RestoreSecuritySddl(string subPath, string sddl)
        {
            if (string.IsNullOrEmpty(sddl)) return;

            Privileges.EnableTakeOwnership();
            var sections = AccessControlSections.Owner | AccessControlSections.Access;
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = baseKey.OpenSubKey(subPath, RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.ChangePermissions | RegistryRights.ReadPermissions | RegistryRights.TakeOwnership))
            {
                if (key == null) throw new InvalidOperationException("注册表键不存在: " + subPath);
                var security = new RegistrySecurity();
                security.SetSecurityDescriptorSddlForm(sddl, sections);
                key.SetAccessControl(security);
            }
        }

        /// <summary>
        /// 以当前权限直接写入一次，不做任何提权
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <param name="value">要写入的型号名称</param>
        /// <param name="kind">要写入的值类型</param>
        /// <exception cref="InvalidOperationException">键不存在时抛出</exception>
        /// <exception cref="UnauthorizedAccessException">当前权限无法写入时抛出</exception>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本，从原 WriteDeviceDesc 拆出
        /// </remarks>
        private static void WriteOnce(string subPath, string value, RegistryValueKind kind)
        {
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = baseKey.OpenSubKey(subPath, true))
            {
                if (key == null) throw new InvalidOperationException("注册表键不存在: " + subPath);
                key.SetValue(ValueName, value, kind);
            }
        }

        /// <summary>
        /// 提权后重试写入，并把「已提权」记进上下文
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <param name="value">要写入的型号名称</param>
        /// <param name="kind">要写入的值类型</param>
        /// <param name="context">写入上下文，不能为 null</param>
        /// <exception cref="InvalidOperationException">没有权限快照时放弃提权并抛出</exception>
        /// <remarks>
        /// 没有权限快照就提权，等于留下工具自己都还原不掉的权限改动，所以宁可报错也不做
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本
        /// </remarks>
        private static void EscalateAndRetry(string subPath, string value, RegistryValueKind kind, WriteContext context)
        {
            if (string.IsNullOrEmpty(context.SecuritySnapshot))
                throw new InvalidOperationException(
                    "该键权限不足，且无法读取权限快照；为避免留下无法还原的权限改动，已放弃写入。");

            Privileges.EnableTakeOwnership();
            TakeOwnershipAndGrant(subPath);
            context.AclChanged = true;
            WriteOnce(subPath, value, kind);
        }

        /// <summary>
        /// 回读并核对 DeviceDesc 是否与期望一致
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <param name="expectedValue">期望的值</param>
        /// <param name="expectedKind">期望的值类型</param>
        /// <exception cref="InvalidOperationException">值不存在、类型或内容与期望不一致时抛出</exception>
        /// <remarks>
        /// 注册表写入返回成功不代表值真的落盘：驱动或安全软件可能随后覆盖，
        /// 所以每次写入与删除后都必须回读
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本
        /// </remarks>
        private static void VerifyDeviceDesc(string subPath, string expectedValue, RegistryValueKind expectedKind)
        {
            string actualValue;
            RegistryValueKind actualKind;
            if (!TryReadDeviceDesc(subPath, out actualValue, out actualKind))
                throw new InvalidOperationException("写入后回读失败：注册表值不存在");
            if (actualKind != expectedKind || !string.Equals(actualValue, expectedValue, StringComparison.Ordinal))
                throw new InvalidOperationException("写入后回读校验不一致");
        }

        /// <summary>
        /// 把该键的所有者改成管理员组并授予管理员组完全控制
        /// </summary>
        /// <param name="subPath">注册表键路径，不含根键</param>
        /// <exception cref="InvalidOperationException">键不存在时抛出</exception>
        /// <remarks>
        /// 用 SID 而不是本地化组名，兼容中文与英文系统；
        /// 只在直接写入被拒绝时调用，调用前必须已有权限快照
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  无逻辑改动，补充调用前提说明
        /// </remarks>
        private static void TakeOwnershipAndGrant(string subPath)
        {
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            {
                using (var key = baseKey.OpenSubKey(subPath, RegistryKeyPermissionCheck.ReadWriteSubTree,
                    RegistryRights.TakeOwnership | RegistryRights.ReadPermissions))
                {
                    if (key == null) throw new InvalidOperationException("注册表键不存在: " + subPath);
                    var sec = key.GetAccessControl(AccessControlSections.Owner);
                    sec.SetOwner(admins);
                    key.SetAccessControl(sec);
                }
                using (var key = baseKey.OpenSubKey(subPath, RegistryKeyPermissionCheck.ReadWriteSubTree,
                    RegistryRights.ChangePermissions | RegistryRights.ReadPermissions))
                {
                    if (key == null) throw new InvalidOperationException("注册表键不存在: " + subPath);
                    var sec = key.GetAccessControl(AccessControlSections.Access);
                    sec.AddAccessRule(new RegistryAccessRule(admins, RegistryRights.FullControl,
                        InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
                    key.SetAccessControl(sec);
                }
            }
        }
    }
}

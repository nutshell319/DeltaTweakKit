/// <summary>
/// ICC 滤镜的应用与还原：安装配置文件、关联显示器设备、设为默认，
/// 并用新建屏幕 DC 读回实际生效的配置做校验，失败时完整回滚
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-21
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  设备名改用显示器 PnP ID 并先启用 per-user 配置，生效判据由屏幕 DC 读回改为 WCS 默认读回
/// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复；新增 vcgt 解析与显卡 LUT 直写，应用后屏幕立即变色
/// 2026-12-21  DeltaTweakKit项目组  改为「安装 → 关联 → 设为默认 → 读回校验」，未生效即撤销关联、清理注册表残留并删除安装的文件
/// 2026-12-21  DeltaTweakKit项目组  初始版本，仅 WCS 关联后读回一致就算成功
/// </remarks>
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace DeltaTweakKit
{
    /// <summary>
    /// ICC 配置文件的安装、关联、设为默认与还原，以及 vcgt 伽马表的解析与写入
    /// </summary>
    /// <remarks>
    /// 成功标准是「WCS 默认配置读回等于目标配置」，而不是接口返回成功：
    /// WcsSetDefaultColorProfile 对不认识的设备名照样返回 TRUE，只有读回才能发现没写进去
    ///
    /// 实测结论（2026-12-22，本机）：WCS 只认显示器 PnP ID（如 MONITOR\NCP004D\{...}\0007），
    /// 用 \\.\DISPLAY1 或 \\.\DISPLAY1\Monitor0 时写入返回成功但读回永远是「未设置」；
    /// 同时 GetICMProfile 读屏幕 DC 在整个过程中始终返回 sRGB，不会随默认配置变化，
    /// 因此不能拿它当生效判据，只能用来记录应用前的状态。屏幕立即变色靠的是把 vcgt 写进显卡 LUT
    ///
    /// 线程模型：所有调用都在 UI 线程同步执行，Apply 内部会轮询等待生效，最长约 1 秒
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  新增 PrimaryMonitorId、TryGetCurrentDefault、IsCurrentDefault、ParseVcgtFile、WriteRamp、IdentityRamp 与 per-user 开关读写；Apply/Restore 改用 WCS 默认读回校验
    /// 2026-12-22  DeltaTweakKit项目组  新增 ParseVcgt、PrimaryDisplayName、ApplyVcgtRamp、ReloadCalibration 及相关 P/Invoke
    /// 2026-12-21  DeltaTweakKit项目组  Apply 改为读回校验加完整回滚；Restore 补还原后二次校验
    /// </remarks>
    public static class IccOps
    {
        /// <summary>
        /// WCS 范围：仅当前用户
        /// </summary>
        private const uint SCOPE_CURRENT_USER = 1;

        /// <summary>
        /// WCS 范围：全系统，需要管理员权限
        /// </summary>
        private const uint SCOPE_SYSTEM_WIDE = 0;

        /// <summary>
        /// 配置文件类型：ICC。COLORPROFILETYPE 枚举里 CPT_ICC 为 0
        /// </summary>
        private const uint CPT_ICC = 0;

        /// <summary>
        /// 配置文件子类型：COLORPROFILESUBTYPE 枚举里 CPST_NONE 排第 5 位，取值为 4。
        /// 文档规定 CPT_ICC + CPST_NONE 才是「读写设备关联的默认 ICC」，
        /// 用成别的子类型会写到别的槽位，读回校验也就跟着错
        /// </summary>
        private const uint CPST_NONE = 4;

        /// <summary>
        /// 设备类别：显示器。WCS 接口按 fourcc 'mntr' 传 DWORD，不是字符串
        /// </summary>
        private const uint CLASS_MONITOR = 0x6D6E7472;

        /// <summary>
        /// 等待配置生效的轮询次数。WCS 写入到屏幕 DC 刷新之间有延迟，
        /// 一次读回失败不代表没生效，所以要重试几次再判定失败
        /// </summary>
        private const int PollCount = 3;

        /// <summary>
        /// 两次轮询之间的等待毫秒数
        /// </summary>
        private const int PollDelayMs = 300;

        /// <summary>
        /// ICC 关联在注册表里的根路径，HKCU 与 HKLM 下各有一份
        /// </summary>
        private const string AssociationRoot =
            @"Software\Microsoft\Windows NT\CurrentVersion\ICM\ProfileAssociations";

        /// <summary>
        /// 显示器状态位：设备已启用
        /// </summary>
        private const uint DISPLAY_DEVICE_ACTIVE = 0x00000001;

        /// <summary>
        /// 显示器状态位：设备是主显示器
        /// </summary>
        private const uint DISPLAY_DEVICE_PRIMARY_DEVICE = 0x00000004;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public uint cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public uint StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool InstallColorProfileW(string machineName, string profilePath);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool UninstallColorProfileW(string machineName, string profileName, bool delete);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsAssociateColorProfileWithDevice(uint scope, string profileName, string deviceName);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsDisassociateColorProfileFromDevice(uint scope, string profileName, string deviceName);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsSetDefaultColorProfile(uint scope, string deviceName, uint profileType,
            uint profileSubType, uint profileId, string profileName);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsGetDefaultColorProfileSize(uint scope, string deviceName, uint profileType,
            uint profileSubType, uint profileId, out uint cbProfileName);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsGetDefaultColorProfile(uint scope, string deviceName, uint profileType,
            uint profileSubType, uint profileId, uint cbProfileName, StringBuilder profileName);

        [DllImport("mscms.dll", SetLastError = true)]
        private static extern bool WcsSetCalibrationManagementState(bool enabled);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsSetUsePerUserProfiles(string deviceName, uint deviceClass, bool usePerUserProfiles);

        [DllImport("mscms.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WcsGetUsePerUserProfiles(string deviceName, uint deviceClass, out bool usePerUserProfiles);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetICMProfile(IntPtr hdc, ref uint cbProfileName, StringBuilder profileName);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateDC(string driverName, string deviceName, string output, IntPtr initData);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool SetDeviceGammaRamp(IntPtr hdc, ushort[] ramp);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumDisplayDevices(string deviceName, uint deviceIndex,
            ref DISPLAY_DEVICE displayDevice, uint flags);

        /// <summary>
        /// 系统颜色目录，ICC 配置文件必须装在这里 WCS 才认
        /// </summary>
        public static string ColorDirectory
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                    @"spool\drivers\color");
            }
        }

        /// <summary>
        /// 读取指定设备在当前用户范围下的 WCS 默认配置文件名
        /// </summary>
        /// <param name="deviceName">设备名，必须是显示器 PnP ID，形如 MONITOR\NCP004D\{4d36e96e-...}\0007</param>
        /// <param name="profileName">读到的默认配置文件名；读取失败时为空串</param>
        /// <returns>true 表示读取成功</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static bool TryGetDefaultProfile(string deviceName, out string profileName)
        {
            int win32Error;
            return TryGetDefaultProfile(deviceName, out profileName, out win32Error);
        }

        /// <summary>
        /// 读取指定设备在当前用户范围下的 WCS 默认配置文件名，并带回错误码
        /// </summary>
        /// <param name="deviceName">设备名，必须是显示器 PnP ID，形如 MONITOR\NCP004D\{4d36e96e-...}\0007</param>
        /// <param name="profileName">读到的默认配置文件名；读取失败时为空串</param>
        /// <param name="win32Error">失败时的 Win32 错误码，成功时为 0</param>
        /// <returns>true 表示读取成功</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static bool TryGetDefaultProfile(string deviceName, out string profileName, out int win32Error)
        {
            return TryGetDefaultProfile(SCOPE_CURRENT_USER, deviceName, out profileName, out win32Error);
        }

        /// <summary>
        /// 读取屏幕 DC 上实际生效的配置文件完整路径，读取失败时返回空串
        /// </summary>
        /// <returns>实际生效的配置文件完整路径；读取失败时为空串</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static string GetEffectiveProfilePath()
        {
            string path;
            int win32Error;
            TryGetEffectiveProfile(out path, out win32Error);
            return path;
        }

        /// <summary>
        /// 读取屏幕 DC 上实际生效的配置文件完整路径
        /// </summary>
        /// <param name="profilePath">实际生效的配置文件完整路径；读取失败时为空串</param>
        /// <param name="win32Error">失败时的 Win32 错误码，成功时为 0</param>
        /// <returns>true 表示读取成功</returns>
        /// <remarks>
        /// 实测该值在改默认配置、重载校准后仍恒为 sRGB，不能用来判断配置是否生效，
        /// 目前只用于记录应用前的状态，供还原时参考
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  改用 GetDC 新建屏幕 DC；不再作为生效判据
        /// </remarks>
        public static bool TryGetEffectiveProfile(out string profilePath, out int win32Error)
        {
            profilePath = "";
            IntPtr hdc = GetDC(IntPtr.Zero);
            if (hdc == IntPtr.Zero)
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }
            try
            {
                uint cb = 2048;
                var sb = new StringBuilder(1024);
                if (!GetICMProfile(hdc, ref cb, sb))
                {
                    win32Error = Marshal.GetLastWin32Error();
                    return false;
                }
                win32Error = 0;
                profilePath = sb.ToString();
                return true;
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hdc);
            }
        }

        /// <summary>
        /// 读取主显示器在当前用户范围下的 WCS 默认配置文件名
        /// </summary>
        /// <param name="profileName">读到的默认配置文件名；读取失败或未设置时为空串</param>
        /// <param name="win32Error">失败时的 Win32 错误码，成功时为 0</param>
        /// <returns>true 表示读到了默认配置</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，供界面展示当前默认配置
        /// </remarks>
        public static bool TryGetCurrentDefault(out string profileName, out int win32Error)
        {
            string device = PrimaryMonitorId();
            if (device.Length == 0)
            {
                profileName = "";
                win32Error = 2;
                return false;
            }
            return TryGetDefaultProfile(SCOPE_CURRENT_USER, device, out profileName, out win32Error);
        }

        /// <summary>
        /// 判断指定配置文件当前是否是主显示器的默认配置
        /// </summary>
        /// <param name="fileName">配置文件名，不含目录</param>
        /// <returns>true 表示主显示器的 WCS 默认配置正是该文件</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，替代原先基于屏幕 DC 的生效判断
        /// </remarks>
        public static bool IsCurrentDefault(string fileName)
        {
            string current;
            int win32Error;
            return TryGetCurrentDefault(out current, out win32Error)
                && string.Equals(current, fileName, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 判断注册表里是否还有该配置文件的关联残留
        /// </summary>
        /// <param name="fileName">配置文件名，不含目录</param>
        /// <returns>true 表示 HKCU 或 HKLM 下仍有关联指向该文件</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static bool HasAssociation(string fileName)
        {
            return HiveReferences(RegistryHive.CurrentUser, fileName)
                || HiveReferences(RegistryHive.LocalMachine, fileName);
        }

        /// <summary>
        /// 读取指定 ICC 文件里的 vcgt 标签，插值成 768 项（R/G/B 各 256）伽马表
        /// </summary>
        /// <param name="fileName">系统颜色目录里的配置文件名，不含目录</param>
        /// <returns>768 项伽马表；文件不存在、格式不对或没有 vcgt 标签时返回 null</returns>
        /// <remarks>
        /// 纯矩阵 profile 没有 vcgt 标签，返回 null 是正常情况，调用方应退化为不写 LUT，
        /// 让 WCS 自己按整份配置做色彩转换
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  解析逻辑抽到 ParseVcgtFile，本方法只负责拼系统颜色目录
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，借鉴 DeltaColorManager 的 vcgt 解析
        /// </remarks>
        public static ushort[] ParseVcgt(string fileName)
        {
            return ParseVcgtFile(Path.Combine(ColorDirectory, fileName));
        }

        /// <summary>
        /// 读取指定路径 ICC 文件里的 vcgt 标签，插值成 768 项（R/G/B 各 256）伽马表
        /// </summary>
        /// <param name="fullPath">ICC 文件完整路径</param>
        /// <returns>768 项伽马表；文件不存在、格式不对或没有 vcgt 标签时返回 null</returns>
        /// <remarks>
        /// 还原时要用备份里记录的原始配置路径，它不一定在系统颜色目录里，所以不能只提供按文件名解析的入口
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，从 ParseVcgt 拆出
        /// </remarks>
        public static ushort[] ParseVcgtFile(string fullPath)
        {
            try
            {
                if (!File.Exists(fullPath)) return null;

                byte[] d = File.ReadAllBytes(fullPath);
                if (d.Length < 132) return null;

                int tagCount = (int)Be32(d, 128);
                if (tagCount < 0 || tagCount > 1024) return null;

                for (int t = 0; t < tagCount; t++)
                {
                    int off = 132 + t * 12;
                    if (off + 12 > d.Length) break;
                    if (d[off] == (byte)'v' && d[off + 1] == (byte)'c'
                        && d[off + 2] == (byte)'g' && d[off + 3] == (byte)'t')
                    {
                        int dataOff = (int)Be32(d, off + 4);
                        int dataSize = (int)Be32(d, off + 8);
                        return ParseVcgtData(d, dataOff, dataSize);
                    }
                }
                return null;
            }
            catch (IOException)
            {
                // 第三方 ICC 文件可能正被别的程序占用或已损坏，解析失败一律按「没有 vcgt」处理
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>
        /// 取主显示器的适配器名，形如 \\.\DISPLAY1
        /// </summary>
        /// <returns>主显示器适配器名；枚举不到时返回空串</returns>
        /// <remarks>
        /// 只用于建 DC 写显卡 LUT。WCS 关联与默认配置不认这个设备名，
        /// 那几步要用 <see cref="PrimaryMonitorId"/> 返回的 PnP ID
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  澄清用途：仅用于 CreateDC 写 LUT
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static string PrimaryDisplayName()
        {
            for (uint i = 0; i < 16; i++)
            {
                var dd = new DISPLAY_DEVICE();
                dd.cb = (uint)Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (!EnumDisplayDevices(null, i, ref dd, 0)) break;
                if ((dd.StateFlags & DISPLAY_DEVICE_ACTIVE) == 0) continue;
                if ((dd.StateFlags & DISPLAY_DEVICE_PRIMARY_DEVICE) != 0) return dd.DeviceName;
            }
            return "";
        }

        /// <summary>
        /// 取主显示器的 PnP ID，形如 MONITOR\NCP004D\{4d36e96e-e325-11ce-bfc1-08002be10318}\0007
        /// </summary>
        /// <returns>主显示器的 PnP ID；枚举不到主显示器或拿不到显示器子设备时返回空串</returns>
        /// <remarks>
        /// WCS 的关联、默认配置、per-user 开关都只认这个 ID。
        /// 实测换成 \\.\DISPLAY1 或 \\.\DISPLAY1\Monitor0 时，WcsSetDefaultColorProfile 照样返回 TRUE，
        /// 但读回永远是「未设置」，也就是写进去了个寂寞
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static string PrimaryMonitorId()
        {
            string adapter = PrimaryDisplayName();
            if (adapter.Length == 0) return "";

            var monitor = new DISPLAY_DEVICE();
            monitor.cb = (uint)Marshal.SizeOf(typeof(DISPLAY_DEVICE));
            if (!EnumDisplayDevices(adapter, 0, ref monitor, 0)) return "";
            return monitor.DeviceID ?? "";
        }

        /// <summary>
        /// 记录应用前的状态，供还原时回退
        /// </summary>
        /// <param name="deviceName">目标显示器适配器名，形如 \\.\DISPLAY1</param>
        /// <param name="sourcePath">用户选定的 ICC 文件完整路径，必须已存在</param>
        /// <returns>填好应用前状态的备份记录，尚未执行任何写入</returns>
        /// <exception cref="InvalidOperationException">ICC 文件不存在，或系统颜色目录里已有同名文件时抛出</exception>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  从 git 历史恢复，无逻辑改动
        /// </remarks>
        public static IccBackup CreateBackup(string deviceName, string sourcePath)
        {
            bool copiedByUs;
            string installed = ResolveInstalledPath(sourcePath, out copiedByUs);

            string previous;
            if (!TryGetDefaultProfile(deviceName, out previous)) previous = "";

            var backup = new IccBackup();
            backup.DeviceName = deviceName;
            backup.PreviousDefault = previous;
            backup.PreviousEffective = GetEffectiveProfilePath();
            backup.AppliedProfile = Path.GetFileName(installed);
            backup.CopiedByUs = copiedByUs;
            backup.Method = "";
            backup.Scope = (int)SCOPE_CURRENT_USER;
            backup.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            return backup;
        }

        /// <summary>
        /// 安装配置文件并设为显示器默认配置，读回校验未生效则完整回滚
        /// </summary>
        /// <param name="backup">CreateBackup 生成的备份记录，方法会回填实际生效的设备名与范围</param>
        /// <param name="sourcePath">用户选定的 ICC 文件完整路径，必须已存在</param>
        /// <exception cref="InvalidOperationException">
        /// 安装失败，或所有候选设备与范围组合都没能让配置真正生效时抛出；抛出时所有更改已撤销
        /// </exception>
        /// <remarks>
        /// 依次尝试「当前用户 / 全系统」两个范围与若干候选设备名，第一个读回校验通过的组合即为生效路径。
        /// 候选里排在最前的是显示器 PnP ID，实测只有它能被 WCS 真正接受。
        /// 全部失败时撤销关联、清理注册表残留并删除本次装进系统目录的文件，
        /// 不留下「看似成功实则无效」的状态
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  写入前先打开 per-user 配置开关，生效判据改为读回 WCS 默认配置，成功后重载校准再写 vcgt
        /// 2026-12-22  DeltaTweakKit项目组  生效后额外把 vcgt 写进显卡 LUT，屏幕立即变色
        /// 2026-12-21  DeltaTweakKit项目组  从只判接口返回值改为读回校验加完整回滚
        /// </remarks>
        public static void Apply(IccBackup backup, string sourcePath)
        {
            bool copiedByUs;
            string installed = ResolveInstalledPath(sourcePath, out copiedByUs);
            string fileName = Path.GetFileName(installed);
            backup.AppliedProfile = fileName;
            backup.CopiedByUs = copiedByUs;

            if (copiedByUs) File.Copy(sourcePath, installed, true);

            if (!InstallColorProfileW(null, installed))
                throw new InvalidOperationException("安装 ICC 失败（文件可能不是有效的 ICC 配置文件），错误码 "
                    + Marshal.GetLastWin32Error());

            try
            {
                uint[] scopes = new uint[] { SCOPE_CURRENT_USER, SCOPE_SYSTEM_WIDE };
                foreach (string dev in DeviceCandidates(backup.DeviceName))
                {
                    foreach (uint scope in scopes)
                    {
                        string previous;
                        int win32Error;
                        if (!TryGetDefaultProfile(scope, dev, out previous, out win32Error)) previous = "";

                        // 「使用我对此设备的设置」默认是关着的，不打开的话写进去的默认配置不会被系统采用
                        bool perUser = false;
                        if (scope == SCOPE_CURRENT_USER)
                        {
                            if (!WcsGetUsePerUserProfiles(dev, CLASS_MONITOR, out perUser)) perUser = false;
                            WcsSetUsePerUserProfiles(dev, CLASS_MONITOR, true);
                        }

                        WcsAssociateColorProfileWithDevice(scope, fileName, dev);
                        if (WcsSetDefaultColorProfile(scope, dev, CPT_ICC, CPST_NONE, 0, fileName))
                        {
                            if (WaitUntilDefault(scope, dev, fileName))
                            {
                                backup.DeviceName = dev;
                                backup.Scope = (int)scope;
                                backup.PreviousDefault = previous;
                                backup.PerUserEnabled = perUser;
                                backup.Method = "wcs";

                                // WCS 链路只保证配置成了默认配置，屏幕要到下次校准加载才变色；
                                // 先让系统重载一次校准，再把 vcgt 直接写进显卡 LUT 让屏幕立刻变。
                                // 写不进去不影响配置已生效的事实，重启后同样会生效，所以不把它算作失败
                                ReloadCalibration();
                                ApplyVcgtRamp(fileName);
                                return;
                            }

                            WcsSetDefaultColorProfile(scope, dev, CPT_ICC, CPST_NONE, 0,
                                string.IsNullOrEmpty(previous) ? null : previous);
                            WcsDisassociateColorProfileFromDevice(scope, fileName, dev);
                        }

                        if (scope == SCOPE_CURRENT_USER) WcsSetUsePerUserProfiles(dev, CLASS_MONITOR, perUser);
                    }
                }

                throw new InvalidOperationException("未能让该配置文件在显示器上生效"
                    + "（未找到可用的显示器设备，常见于虚拟显示器或无物理显示器的电脑）。所有更改已撤销。");
            }
            catch
            {
                CleanupAssociations(fileName);
                if (copiedByUs) UninstallAndDelete(fileName, installed);
                throw;
            }
        }

        /// <summary>
        /// 把默认配置改回备份记录的原始值，撤销关联并校验目标配置不再是默认
        /// </summary>
        /// <param name="backup">Apply 时保存下来的备份记录，AppliedProfile 不能为空</param>
        /// <exception cref="InvalidOperationException">
        /// 还原后校验发现目标配置仍是默认配置时抛出；
        /// 此时不删除备份文件，用户可重试或手动在「颜色管理」里改回
        /// </exception>
        /// <remarks>
        /// 还原后保留备份文件不删：只有校验通过才由调用方删除，否则用户会失去重试的依据
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  校验改为读回 WCS 默认配置；还原 per-user 开关；末尾按原始配置重刷显卡 LUT，没有原始配置就写回恒等表
        /// 2026-12-22  DeltaTweakKit项目组  末尾重启校准加载器，撤销应用时直接写入的显卡 LUT
        /// 2026-12-21  DeltaTweakKit项目组  补还原后的二次校验
        /// </remarks>
        public static void Restore(IccBackup backup)
        {
            string fileName = backup.AppliedProfile;
            string installed = Path.Combine(ColorDirectory, fileName);
            uint scope = (uint)backup.Scope;

            if (backup.Method == "wcs")
            {
                string target = !string.IsNullOrEmpty(backup.PreviousDefault)
                    ? backup.PreviousDefault
                    : (string.IsNullOrEmpty(backup.PreviousEffective)
                        ? null : Path.GetFileName(backup.PreviousEffective));

                WcsSetDefaultColorProfile(scope, backup.DeviceName, CPT_ICC, CPST_NONE, 0, target);
                WcsDisassociateColorProfileFromDevice(scope, fileName, backup.DeviceName);

                string current;
                int win32Error;
                if (TryGetDefaultProfile(scope, backup.DeviceName, out current, out win32Error)
                    && string.Equals(current, fileName, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("恢复后校验不一致（默认配置仍是 " + current
                        + "）。请在「颜色管理」里手动改回。");

                // 应用前这个开关是关着的话要关回去，否则系统会一直按我们写的 per-user 配置走
                if (scope == SCOPE_CURRENT_USER && !backup.PerUserEnabled)
                    WcsSetUsePerUserProfiles(backup.DeviceName, CLASS_MONITOR, false);
            }

            CleanupAssociations(fileName);

            if (backup.CopiedByUs) UninstallAndDelete(fileName, installed);

            // 应用时我们把 vcgt 直接写进了显卡 LUT，改回默认配置并不会撤销那次写入；
            // 重载校准后按原始配置重刷一遍，原始配置没有 vcgt 就写回恒等表
            ReloadCalibration();
            WriteRamp(PreviousRamp(backup.PreviousEffective));
        }

        private static bool TryGetDefaultProfile(uint scope, string deviceName, out string profileName,
            out int win32Error)
        {
            profileName = "";
            uint cb;
            if (!WcsGetDefaultColorProfileSize(scope, deviceName, CPT_ICC, CPST_NONE, 0, out cb))
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }
            if (cb == 0) { win32Error = 2; return false; }
            var sb = new StringBuilder((int)(cb / 2) + 1);
            if (!WcsGetDefaultColorProfile(scope, deviceName, CPT_ICC, CPST_NONE, 0, cb, sb))
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }
            win32Error = 0;
            profileName = sb.ToString();
            return true;
        }

        private static string ResolveInstalledPath(string sourcePath, out bool copiedByUs)
        {
            if (!File.Exists(sourcePath))
                throw new InvalidOperationException("ICC 文件不存在: " + sourcePath);

            string fileName = Path.GetFileName(sourcePath);
            string installed = Path.Combine(ColorDirectory, fileName);
            bool sameFile = string.Equals(Path.GetFullPath(sourcePath), installed, StringComparison.OrdinalIgnoreCase);
            if (!sameFile && File.Exists(installed))
                throw new InvalidOperationException("系统颜色目录中已存在同名文件 " + fileName
                    + "，为避免覆盖系统配置文件，请先给 ICC 文件改名再应用。");

            copiedByUs = !sameFile;
            return installed;
        }

        // WCS 只认显示器 PnP ID，其余几种写法实测写入返回成功但读回永远是「未设置」，留着只是兜底。
        private static List<string> DeviceCandidates(string displayName)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(displayName)) return list;

            for (uint i = 0; i < 8; i++)
            {
                var dd = new DISPLAY_DEVICE();
                dd.cb = (uint)Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (!EnumDisplayDevices(displayName, i, ref dd, 0)) break;
                AddCandidate(list, dd.DeviceID);
                AddCandidate(list, dd.DeviceName);
            }

            AddCandidate(list, displayName);
            return list;
        }

        private static void AddCandidate(List<string> list, string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            foreach (string existing in list)
                if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(name);
        }

        private static bool WaitUntilDefault(uint scope, string deviceName, string fileName)
        {
            for (int i = 0; i < PollCount; i++)
            {
                string current;
                int win32Error;
                if (TryGetDefaultProfile(scope, deviceName, out current, out win32Error)
                    && string.Equals(current, fileName, StringComparison.OrdinalIgnoreCase)) return true;
                if (i < PollCount - 1) System.Threading.Thread.Sleep(PollDelayMs);
            }
            return false;
        }

        private static void UninstallAndDelete(string fileName, string installed)
        {
            UninstallColorProfileW(null, fileName, true);
            try { if (File.Exists(installed)) File.Delete(installed); }
            catch (IOException)
            {
                // 文件被其他进程占用时删不掉，留着不影响色彩输出，下次应用同名文件会走「已存在」分支
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private static void CleanupAssociations(string fileName)
        {
            PruneHive(RegistryHive.CurrentUser, fileName);
            PruneHive(RegistryHive.LocalMachine, fileName);
        }

        private static void PruneHive(RegistryHive hive, string fileName)
        {
            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (RegistryKey root = baseKey.OpenSubKey(AssociationRoot, true))
            {
                if (root == null) return;
                foreach (string cls in root.GetSubKeyNames())
                {
                    using (RegistryKey clsKey = root.OpenSubKey(cls, true))
                    {
                        if (clsKey != null) PruneKey(clsKey, fileName);
                    }
                }
            }
        }

        // 返回 true 表示该键被改动过且已空，可由调用方删除。
        private static bool PruneKey(RegistryKey key, string fileName)
        {
            bool touched = false;

            foreach (string sub in key.GetSubKeyNames())
            {
                bool childTouched;
                bool childEmpty;
                using (RegistryKey child = key.OpenSubKey(sub, true))
                {
                    if (child == null) continue;
                    childTouched = PruneKey(child, fileName);
                    childEmpty = child.GetValueNames().Length == 0 && child.GetSubKeyNames().Length == 0;
                }
                if (childTouched)
                {
                    touched = true;
                    if (childEmpty) key.DeleteSubKey(sub, false);
                }
            }

            foreach (string valueName in key.GetValueNames())
            {
                object value = key.GetValue(valueName);
                if (!ValueReferences(value, fileName)) continue;

                // 关联值里可能还挂着别的配置文件，只剔除本次加入的条目。
                var items = value as string[];
                if (items != null)
                {
                    var kept = new List<string>();
                    foreach (string item in items)
                        if (!References(item, fileName)) kept.Add(item);
                    if (kept.Count > 0)
                    {
                        key.SetValue(valueName, kept.ToArray(), RegistryValueKind.MultiString);
                        touched = true;
                        continue;
                    }
                }

                key.DeleteValue(valueName, false);
                touched = true;
            }

            return touched;
        }

        private static bool HiveReferences(RegistryHive hive, string fileName)
        {
            using (RegistryKey baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (RegistryKey root = baseKey.OpenSubKey(AssociationRoot))
            {
                return root != null && KeyReferences(root, fileName);
            }
        }

        private static bool KeyReferences(RegistryKey key, string fileName)
        {
            foreach (string valueName in key.GetValueNames())
                if (ValueReferences(key.GetValue(valueName), fileName)) return true;

            foreach (string sub in key.GetSubKeyNames())
            {
                using (RegistryKey child = key.OpenSubKey(sub))
                {
                    if (child != null && KeyReferences(child, fileName)) return true;
                }
            }
            return false;
        }

        private static bool ValueReferences(object value, string fileName)
        {
            var items = value as string[];
            if (items != null)
            {
                foreach (string item in items)
                    if (References(item, fileName)) return true;
                return false;
            }
            return References(value as string, fileName);
        }

        private static bool References(string text, string fileName)
        {
            return text != null && text.IndexOf(fileName, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>
        /// 把指定配置文件里的 vcgt 写进主显示器的显卡 LUT
        /// </summary>
        /// <param name="profileFileName">系统颜色目录里的配置文件名，不含目录</param>
        /// <returns>true 表示已写入；没有 vcgt 标签、找不到主显示器或驱动拒绝写入时返回 false</returns>
        private static bool ApplyVcgtRamp(string profileFileName)
        {
            ushort[] ramp = ParseVcgt(profileFileName);
            return ramp != null && WriteRamp(ramp);
        }

        /// <summary>
        /// 还原时要写回显卡 LUT 的伽马表：优先取原始配置的 vcgt，没有就退回恒等表
        /// </summary>
        /// <param name="previousEffectivePath">应用前屏幕生效的配置完整路径，可为空串</param>
        /// <returns>768 项伽马表</returns>
        private static ushort[] PreviousRamp(string previousEffectivePath)
        {
            if (!string.IsNullOrEmpty(previousEffectivePath))
            {
                ushort[] ramp = ParseVcgtFile(previousEffectivePath);
                if (ramp != null) return ramp;
            }
            return IdentityRamp();
        }

        /// <summary>
        /// 恒等伽马表：输入输出 1:1，等价于「没有校色」
        /// </summary>
        /// <returns>768 项伽马表</returns>
        private static ushort[] IdentityRamp()
        {
            var ramp = new ushort[768];
            for (int i = 0; i < 256; i++)
            {
                // 16 位满量程是 65535，255 级线性铺开就是每级乘 257
                ushort value = (ushort)(i * 257);
                ramp[i] = value;
                ramp[256 + i] = value;
                ramp[512 + i] = value;
            }
            return ramp;
        }

        /// <summary>
        /// 把伽马表写进主显示器的显卡 LUT
        /// </summary>
        /// <param name="ramp">768 项伽马表</param>
        /// <returns>true 表示已写入；找不到主显示器或驱动拒绝写入时返回 false</returns>
        private static bool WriteRamp(ushort[] ramp)
        {
            string display = PrimaryDisplayName();
            if (display.Length == 0) return false;

            IntPtr hdc = CreateDC(null, display, null, IntPtr.Zero);
            if (hdc == IntPtr.Zero) return false;
            try
            {
                return SetDeviceGammaRamp(hdc, ramp);
            }
            finally
            {
                DeleteDC(hdc);
            }
        }

        /// <summary>
        /// 重启系统校准加载器，让系统按当前默认配置重新刷显卡 LUT
        /// </summary>
        private static void ReloadCalibration()
        {
            WcsSetCalibrationManagementState(false);
            WcsSetCalibrationManagementState(true);
        }

        /// <summary>
        /// 解析 vcgt 标签数据段，插值成 768 项伽马表
        /// </summary>
        private static ushort[] ParseVcgtData(byte[] d, int off, int size)
        {
            // Apple vcgt 标签布局：
            //   off+0..3 : 'vcgt' 签名
            //   off+4..7 : 保留
            //   off+8..11: 类型（0=表格式，1=公式型）
            if (off < 0 || off + 18 > d.Length || size < 18) return null;

            uint type = Be32(d, off + 8);
            var lut = new ushort[768];

            if (type == 0)
            {
                int channels = (d[off + 12] << 8) | d[off + 13];
                int entries = (d[off + 14] << 8) | d[off + 15];
                int entrySize = (d[off + 16] << 8) | d[off + 17];
                if (channels != 3 || entrySize != 2 || entries < 2) return null;

                int tableOff = off + 18;
                if (tableOff + channels * entries * 2 > d.Length) return null;

                for (int i = 0; i < 256; i++)
                {
                    double pos = i * (entries - 1) / 255.0;
                    for (int c = 0; c < 3; c++)
                    {
                        int baseIdx = tableOff + c * entries * 2;
                        lut[c * 256 + i] = SampleChannel(d, baseIdx, entries, pos);
                    }
                }
                return lut;
            }

            if (type == 1)
            {
                // 公式型 vcgt：每通道 gamma（s15.16，4 字节）/ min（u16，2 字节）/ max（u16，2 字节）
                if (off + 12 + 24 > d.Length) return null;
                for (int c = 0; c < 3; c++)
                {
                    int b = off + 12 + c * 8;
                    double gamma = Be32(d, b) / 65536.0;
                    double min = ((d[b + 4] << 8) | d[b + 5]) / 65535.0;
                    double max = ((d[b + 6] << 8) | d[b + 7]) / 65535.0;
                    for (int i = 0; i < 256; i++)
                    {
                        double x = i / 255.0;
                        double y = min + (max - min) * Math.Pow(x, gamma);
                        lut[c * 256 + i] = (ushort)Math.Round(Clamp01(y) * 65535.0);
                    }
                }
                return lut;
            }

            return null;
        }

        /// <summary>
        /// 在表格式 vcgt 的单个通道上按位置线性插值取值
        /// </summary>
        private static ushort SampleChannel(byte[] d, int baseIdx, int entries, double pos)
        {
            int i0 = (int)Math.Floor(pos);
            int i1 = Math.Min(i0 + 1, entries - 1);
            double frac = pos - i0;
            ushort v0 = (ushort)((d[baseIdx + i0 * 2] << 8) | d[baseIdx + i0 * 2 + 1]);
            ushort v1 = (ushort)((d[baseIdx + i1 * 2] << 8) | d[baseIdx + i1 * 2 + 1]);
            return (ushort)Math.Round(v0 + (v1 - v0) * frac);
        }

        /// <summary>
        /// 按大端序读取 4 字节无符号整数
        /// </summary>
        private static uint Be32(byte[] d, int o)
        {
            return ((uint)d[o] << 24) | ((uint)d[o + 1] << 16) | ((uint)d[o + 2] << 8) | d[o + 3];
        }

        /// <summary>
        /// 把数值限制在 0~1 之间，.NET Framework 4.8 没有 Math.Clamp
        /// </summary>
        private static double Clamp01(double value)
        {
            if (value < 0.0) return 0.0;
            if (value > 1.0) return 1.0;
            return value;
        }
    }
}

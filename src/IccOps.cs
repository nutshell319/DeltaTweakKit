using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DeltaTweakKit
{
    public static class IccOps
    {
        private const uint SCOPE_CURRENT_USER = 1;
        private const uint CPT_ICC = 0;
        private const uint CPST_NONE = 4;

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

        public static string ColorDirectory
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),
                    @"spool\drivers\color");
            }
        }

        public static bool TryGetDefaultProfile(string deviceName, out string profileName)
        {
            int win32Error;
            return TryGetDefaultProfile(deviceName, out profileName, out win32Error);
        }

        public static bool TryGetDefaultProfile(string deviceName, out string profileName, out int win32Error)
        {
            profileName = "";
            uint cb;
            if (!WcsGetDefaultColorProfileSize(SCOPE_CURRENT_USER, deviceName, CPT_ICC, CPST_NONE, 0, out cb))
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }
            if (cb == 0) { win32Error = 2; return false; }
            var sb = new StringBuilder((int)(cb / 2) + 1);
            if (!WcsGetDefaultColorProfile(SCOPE_CURRENT_USER, deviceName, CPT_ICC, CPST_NONE, 0, cb, sb))
            {
                win32Error = Marshal.GetLastWin32Error();
                return false;
            }
            win32Error = 0;
            profileName = sb.ToString();
            return true;
        }

        public static IccBackup CreateBackup(string deviceName, string sourcePath)
        {
            if (!File.Exists(sourcePath))
                throw new InvalidOperationException("ICC 文件不存在: " + sourcePath);

            string previous;
            if (!TryGetDefaultProfile(deviceName, out previous)) previous = "";

            string fileName = Path.GetFileName(sourcePath);
            var backup = new IccBackup();
            backup.DeviceName = deviceName;
            backup.PreviousDefault = previous;
            backup.AppliedProfile = fileName;
            backup.CopiedByUs = !File.Exists(Path.Combine(ColorDirectory, fileName));
            backup.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            return backup;
        }

        public static void Apply(IccBackup backup, string sourcePath)
        {
            if (!InstallColorProfileW(null, sourcePath))
                throw new InvalidOperationException("安装 ICC 失败（文件可能不是有效的 ICC 配置文件），错误码 "
                    + Marshal.GetLastWin32Error());

            if (!WcsAssociateColorProfileWithDevice(SCOPE_CURRENT_USER, backup.AppliedProfile, backup.DeviceName))
                throw new InvalidOperationException("关联显示器失败，错误码 " + Marshal.GetLastWin32Error());

            if (!WcsSetDefaultColorProfile(SCOPE_CURRENT_USER, backup.DeviceName, CPT_ICC, CPST_NONE, 0,
                backup.AppliedProfile))
                throw new InvalidOperationException("设置默认 ICC 失败，错误码 " + Marshal.GetLastWin32Error());

            string now;
            if (!TryGetDefaultProfile(backup.DeviceName, out now)
                || !string.Equals(now, backup.AppliedProfile, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("设置后读回校验不一致（当前默认: " + now + "）");
        }

        public static void Restore(IccBackup backup)
        {
            WcsDisassociateColorProfileFromDevice(SCOPE_CURRENT_USER, backup.AppliedProfile, backup.DeviceName);

            string previous = string.IsNullOrEmpty(backup.PreviousDefault) ? null : backup.PreviousDefault;
            if (!WcsSetDefaultColorProfile(SCOPE_CURRENT_USER, backup.DeviceName, CPT_ICC, CPST_NONE, 0, previous))
                throw new InvalidOperationException("恢复默认 ICC 失败，错误码 " + Marshal.GetLastWin32Error());

            if (backup.CopiedByUs)
                UninstallColorProfileW(null, backup.AppliedProfile, true);

            if (!string.IsNullOrEmpty(previous))
            {
                string now;
                if (!TryGetDefaultProfile(backup.DeviceName, out now)
                    || !string.Equals(now, previous, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("恢复后读回校验不一致（当前默认: " + now + "）");
            }
        }
    }
}
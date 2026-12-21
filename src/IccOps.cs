using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace DeltaTweakKit
{
    public static class IccOps
    {
        private const uint SCOPE_CURRENT_USER = 1;
        private const uint SCOPE_SYSTEM_WIDE = 0;
        private const uint CPT_ICC = 0;
        private const uint CPST_NONE = 4;
        private const int PollCount = 3;
        private const int PollDelayMs = 300;
        private const string AssociationRoot =
            @"Software\Microsoft\Windows NT\CurrentVersion\ICM\ProfileAssociations";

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

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetICMProfile(IntPtr hdc, ref uint cbProfileName, StringBuilder profileName);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool EnumDisplayDevices(string deviceName, uint deviceIndex,
            ref DISPLAY_DEVICE displayDevice, uint flags);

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
            return TryGetDefaultProfile(SCOPE_CURRENT_USER, deviceName, out profileName, out win32Error);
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

        public static string GetEffectiveProfilePath()
        {
            string path;
            int win32Error;
            TryGetEffectiveProfile(out path, out win32Error);
            return path;
        }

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

        public static bool IsEffectiveProfile(string fileName)
        {
            string path;
            int win32Error;
            return TryGetEffectiveProfile(out path, out win32Error) && IsSameProfile(path, fileName);
        }

        public static bool HasAssociation(string fileName)
        {
            return HiveReferences(RegistryHive.CurrentUser, fileName)
                || HiveReferences(RegistryHive.LocalMachine, fileName);
        }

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

                        WcsAssociateColorProfileWithDevice(scope, fileName, dev);
                        if (!WcsSetDefaultColorProfile(scope, dev, CPT_ICC, CPST_NONE, 0, fileName)) continue;
                        if (WaitUntilEffective(fileName))
                        {
                            backup.DeviceName = dev;
                            backup.Scope = (int)scope;
                            backup.PreviousDefault = previous;
                            backup.Method = "wcs";
                            return;
                        }

                        WcsSetDefaultColorProfile(scope, dev, CPT_ICC, CPST_NONE, 0,
                            string.IsNullOrEmpty(previous) ? null : previous);
                        WcsDisassociateColorProfileFromDevice(scope, fileName, dev);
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

        public static void Restore(IccBackup backup)
        {
            string fileName = backup.AppliedProfile;
            string installed = Path.Combine(ColorDirectory, fileName);
            uint scope = (uint)backup.Scope;

            if (backup.Method == "wcs")
            {
                string current;
                int win32Error;
                if (TryGetDefaultProfile(scope, backup.DeviceName, out current, out win32Error)
                    && string.Equals(current, fileName, StringComparison.OrdinalIgnoreCase))
                {
                    WcsSetDefaultColorProfile(scope, backup.DeviceName, CPT_ICC, CPST_NONE, 0,
                        string.IsNullOrEmpty(backup.PreviousDefault) ? null : backup.PreviousDefault);
                }
                WcsDisassociateColorProfileFromDevice(scope, fileName, backup.DeviceName);
            }

            CleanupAssociations(fileName);

            if (IsEffectiveProfile(fileName))
            {
                if (string.IsNullOrEmpty(backup.PreviousEffective))
                    throw new InvalidOperationException("当前仍生效，但备份中没有原始配置文件路径。请在「颜色管理」里手动改回。");

                string previousName = Path.GetFileName(backup.PreviousEffective);
                WcsSetDefaultColorProfile(scope, backup.DeviceName, CPT_ICC, CPST_NONE, 0, previousName);
                if (!WaitUntilEffective(previousName) && IsEffectiveProfile(fileName))
                    throw new InvalidOperationException("恢复后校验不一致（当前仍生效: "
                        + GetEffectiveProfilePath() + "）。请在「颜色管理」里手动改回。");
            }

            if (backup.CopiedByUs) UninstallAndDelete(fileName, installed);

            if (IsEffectiveProfile(fileName))
                throw new InvalidOperationException("恢复后校验不一致（当前仍生效: "
                    + GetEffectiveProfilePath() + "）。请在「颜色管理」里手动改回。");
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

        // 颜色管理面板关联的是显示器子设备（如 \.\DISPLAY1\Monitor0），显示器名本身只是兜底。
        private static List<string> DeviceCandidates(string displayName)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(displayName)) return list;

            for (uint i = 0; i < 8; i++)
            {
                var dd = new DISPLAY_DEVICE();
                dd.cb = (uint)Marshal.SizeOf(typeof(DISPLAY_DEVICE));
                if (!EnumDisplayDevices(displayName, i, ref dd, 0)) break;
                AddCandidate(list, dd.DeviceName);
            }

            AddCandidate(list, displayName);
            if (displayName.StartsWith(@"\.\", StringComparison.OrdinalIgnoreCase))
                AddCandidate(list, displayName.Substring(4));
            return list;
        }

        private static void AddCandidate(List<string> list, string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            foreach (string existing in list)
                if (string.Equals(existing, name, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(name);
        }

        private static bool WaitUntilEffective(string fileName)
        {
            for (int i = 0; i < PollCount; i++)
            {
                if (IsEffectiveProfile(fileName)) return true;
                if (i < PollCount - 1) System.Threading.Thread.Sleep(PollDelayMs);
            }
            return false;
        }

        private static bool IsSameProfile(string profilePath, string fileName)
        {
            if (string.IsNullOrEmpty(profilePath) || string.IsNullOrEmpty(fileName)) return false;
            return string.Equals(Path.GetFileName(profilePath), fileName, StringComparison.OrdinalIgnoreCase);
        }

        private static void UninstallAndDelete(string fileName, string installed)
        {
            UninstallColorProfileW(null, fileName, true);
            try { if (File.Exists(installed)) File.Delete(installed); }
            catch { }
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
    }
}

using System;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace GPUNameSwitch
{
    public static class Privileges
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LUID { public uint LowPart; public int HighPart; }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            public int PrivilegeCount;
            public LUID Luid;
            public int Attributes;
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr ProcessHandle, int DesiredAccess, out IntPtr TokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool LookupPrivilegeValue(string lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool AdjustTokenPrivileges(IntPtr TokenHandle, bool DisableAllPrivileges,
            ref TOKEN_PRIVILEGES NewState, int BufferLength, IntPtr PreviousState, IntPtr ReturnLength);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr h);

        public static void EnableTakeOwnership()
        {
            Enable("SeTakeOwnershipPrivilege");
            Enable("SeRestorePrivilege");
        }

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
            finally { CloseHandle(token); }
        }
    }

    public static class RegistryWriter
    {
        public static string ReadDeviceDescRaw(string subPath, out RegistryValueKind kind)
        {
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = baseKey.OpenSubKey(subPath))
            {
                if (key == null) throw new InvalidOperationException("注册表键不存在: " + subPath);
                kind = key.GetValueKind("DeviceDesc");
                return Convert.ToString(key.GetValue("DeviceDesc"));
            }
        }

        public static void WriteDeviceDesc(string subPath, string value, RegistryValueKind kind)
        {
            Privileges.EnableTakeOwnership();
            TakeOwnershipAndGrant(subPath);
            using (var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var key = baseKey.OpenSubKey(subPath, true))
            {
                if (key == null) throw new InvalidOperationException("注册表键不存在: " + subPath);
                key.SetValue("DeviceDesc", value, kind);
            }
        }

        private static void TakeOwnershipAndGrant(string subPath)
        {
            // 用 SID 而非本地化名称，兼容中文/英文系统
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
                    var sec = key.GetAccessControl(AccessControlSections.Access);
                    sec.AddAccessRule(new RegistryAccessRule(admins, RegistryRights.FullControl,
                        InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
                    key.SetAccessControl(sec);
                }
            }
        }
    }
}
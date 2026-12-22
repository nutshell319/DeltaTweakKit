# GPUNameSwitch 实施计划

> **更名说明（2026-12-22）：** 项目已由 GPUNameSwitch 更名为 **DeltaTweakKit**，本地文件夹与 GitHub 仓库同步改名。
> 本文保留撰写当时的旧名（命名空间、exe 名、仓库名、命令）作为历史记录，不再与当前工程一致；
> 当前命名以 `README.md` 与 `src/` 为准。

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 零依赖中文 GUI 工具：一键伪装 NVIDIA 显卡注册表显示型号（触发三角洲隐藏降载）、一键恢复，自动提权/权限接管/备份。

**Architecture:** C# WinForms（.NET Framework 4.8，系统自带 csc 编译，单 exe 约 30KB）。按职责拆 5 个源文件：备份与守卫（纯逻辑，可单测）、WMI 检测、特权+注册表写入、窗口 UI、入口。注册表写操作以"备份成功"为前置条件，恢复以"读回校验一致"为删备份前置条件。

**Tech Stack:** .NET Framework 4.8 / WinForms / System.Management (WMI) / DataContractJsonSerializer / advapi32 P/Invoke。语言限制 C# 5：禁止字符串插值、`?.`、表达式体成员、`nameof`。

**规格:** `docs/superpowers/specs/2026-12-21-gpunameswitch-design.md`
（规格中"单文件 Program.cs"在计划中细化为按职责拆分的 5 个小文件，便于测试，行为不变。）

**工作目录:** 所有命令在 `C:\programs\个人项目\DeltaTweakKit` 下执行（Git Bash；文件夹已于 2026-12-22 由 `GPUNameSwitch` 更名）。
**编译器:** `/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe`
**GitHub CLI:** 必须用完整路径 `"/c/Program Files/GitHub CLI/gh.exe"`（PATH 被旧 npm 同名包遮蔽）。

---

### Task 1: 备份存储与守卫逻辑（TDD）

**Files:**
- Create: `tests/CoreTests.cs`
- Create: `src/Backup.cs`

- [ ] **Step 1: 写失败的测试**

创建 `tests/CoreTests.cs`（控制台测试运行器，无框架依赖）：

```csharp
using System;
using System.IO;
using GPUNameSwitch;

static class CoreTests
{
    static int failures = 0;

    static void Check(bool cond, string name)
    {
        Console.WriteLine((cond ? "PASS  " : "FAIL  ") + name);
        if (!cond) failures++;
    }

    static void Main()
    {
        string dir = Path.Combine(Path.GetTempPath(), "gpu_test_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string bp = Path.Combine(dir, "backup.json");

        Check(Guards.CheckCanRestore(bp) != null, "无备份时恢复被拒绝");
        Check(Guards.CheckCanSpoof(bp) == null, "无备份时允许伪装");

        var info = new BackupInfo();
        info.KeyPath = @"SYSTEM\CurrentControlSet\Enum\PCI\VEN_10DE&DEV_0000\4&abc&0&0008";
        info.OriginalValue = "@oem1.inf,%nv_desc%;NVIDIA GeForce RTX 5060 Ti";
        info.ValueKind = 1;
        info.Timestamp = "2026-12-21 12:00:00";
        BackupStore.Save(bp, info);
        var loaded = BackupStore.Load(bp);
        Check(loaded.KeyPath == info.KeyPath
            && loaded.OriginalValue == info.OriginalValue
            && loaded.ValueKind == info.ValueKind
            && loaded.Timestamp == info.Timestamp, "备份读写往返一致");

        Check(Guards.CheckCanSpoof(bp) != null, "有备份时伪装被拒绝");
        Check(Guards.CheckCanRestore(bp) == null, "有备份时允许恢复");

        Directory.Delete(dir, true);
        Console.WriteLine(failures == 0 ? "ALL PASS" : failures + " FAILED");
        Environment.Exit(failures);
    }
}
```

- [ ] **Step 2: 编译确认失败**

Run:
```bash
/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:exe /out:CoreTests.exe tests/CoreTests.cs
```
Expected: 编译错误 CS0246（找不到类型 `Guards`/`BackupInfo`/`BackupStore`）——实现尚不存在。

- [ ] **Step 3: 最小实现**

创建 `src/Backup.cs`：

```csharp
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
```

- [ ] **Step 4: 编译并运行测试确认通过**

Run:
```bash
/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:exe /out:CoreTests.exe /r:System.Runtime.Serialization.dll src/Backup.cs tests/CoreTests.cs && ./CoreTests.exe
```
Expected: 5 行 PASS + `ALL PASS`，退出码 0。

- [ ] **Step 5: Commit**

```bash
git add src/Backup.cs tests/CoreTests.cs
git commit -m "feat: 备份存储与伪装/恢复守卫逻辑（TDD）"
```

---

### Task 2: WMI 显卡检测

**Files:**
- Create: `src/Detection.cs`
- Create: `tests/DetectSmoke.cs`

- [ ] **Step 1: 写检测冒烟测试**

创建 `tests/DetectSmoke.cs`：

```csharp
using System;
using GPUNameSwitch;

static class DetectSmoke
{
    static void Main()
    {
        var gpus = GpuDetector.DetectNvidia();
        Console.WriteLine("检测到 NVIDIA 显卡数量: " + gpus.Count);
        foreach (var g in gpus)
        {
            Console.WriteLine("名称: " + g.Name);
            Console.WriteLine("注册表: HKLM\\" + g.RegistrySubPath);
        }
        Environment.Exit(gpus.Count > 0 ? 0 : 1);
    }
}
```

- [ ] **Step 2: 编译确认失败**

Run:
```bash
/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:exe /out:DetectSmoke.exe /r:System.Management.dll tests/DetectSmoke.cs
```
Expected: CS0246（`GpuDetector` 不存在）。

- [ ] **Step 3: 实现检测**

创建 `src/Detection.cs`：

```csharp
using System;
using System.Collections.Generic;
using System.Management;

namespace GPUNameSwitch
{
    public class GpuInfo
    {
        public string Name;
        public string PnpDeviceId;
        public string RegistrySubPath;
    }

    public static class GpuDetector
    {
        public static List<GpuInfo> DetectNvidia()
        {
            var list = new List<GpuInfo>();
            using (var searcher = new ManagementObjectSearcher(
                "SELECT Name, PNPDeviceID FROM Win32_VideoController"))
            {
                foreach (ManagementObject mo in searcher.Get())
                {
                    string name = mo["Name"] as string;
                    string pnp = mo["PNPDeviceID"] as string;
                    if (name == null || pnp == null) continue;
                    if (name.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (!pnp.StartsWith("PCI\\", StringComparison.OrdinalIgnoreCase)) continue;
                    var g = new GpuInfo();
                    g.Name = name;
                    g.PnpDeviceId = pnp;
                    g.RegistrySubPath = @"SYSTEM\CurrentControlSet\Enum\" + pnp;
                    list.Add(g);
                }
            }
            return list;
        }
    }
}
```

- [ ] **Step 4: 编译运行，验证真机检测**

Run:
```bash
/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:exe /out:DetectSmoke.exe /r:System.Management.dll src/Detection.cs tests/DetectSmoke.cs && ./DetectSmoke.exe
```
Expected: 数量 ≥1，名称含 `NVIDIA GeForce RTX 5060 Ti`，注册表路径含 `VEN_10DE`，退出码 0。

- [ ] **Step 5: Commit**

```bash
git add src/Detection.cs tests/DetectSmoke.cs
git commit -m "feat: WMI 检测 NVIDIA 显卡并定位注册表键"
```

---

### Task 3: 特权启用与注册表写入

**Files:**
- Create: `src/RegistryOps.cs`

本任务无法安全单测（写真实注册表需管理员且影响系统），验证方式为编译通过 + Task 7 的真机门控验证。

- [ ] **Step 1: 实现**

创建 `src/RegistryOps.cs`：

```csharp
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
```

- [ ] **Step 2: 编译验证（连同已有文件）**

Run:
```bash
/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:library /out:CompileCheck.dll /r:System.Management.dll /r:System.Runtime.Serialization.dll src/Backup.cs src/Detection.cs src/RegistryOps.cs && rm CompileCheck.dll
```
Expected: 编译成功零错误零警告。

- [ ] **Step 3: Commit**

```bash
git add src/RegistryOps.cs
git commit -m "feat: 特权启用与注册表所有权接管/DeviceDesc 写入"
```

---

### Task 4: GUI、清单与构建脚本

**Files:**
- Create: `src/MainForm.cs`
- Create: `src/Program.cs`
- Create: `src/app.manifest`
- Create: `build.bat`

- [ ] **Step 1: 入口与提权清单**

创建 `src/Program.cs`：

```csharp
using System;
using System.Windows.Forms;

namespace GPUNameSwitch
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
```

创建 `src/app.manifest`：

```xml
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v2">
    <security>
      <requestedPrivileges xmlns="urn:schemas-microsoft-com:asm.v3">
        <requestedExecutionLevel level="requireAdministrator" uiAccess="false" />
      </requestedPrivileges>
    </security>
  </trustInfo>
</assembly>
```

- [ ] **Step 2: 主窗口**

创建 `src/MainForm.cs`：

```csharp
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GPUNameSwitch
{
    public class MainForm : Form
    {
        private static readonly string BackupPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backup.json");

        private static readonly string[] Targets = new string[] {
            "NVIDIA GeForce GTX 750 Ti",
            "NVIDIA GeForce GTX 1050 Ti",
            "NVIDIA GeForce GTX 1650",
            "NVIDIA GeForce GT 1030"
        };

        private const string WarningText =
            "伪装显卡型号可能带来以下影响：\n\n" +
            "1. 直播/录屏软件可能按低端显卡限制码率与编码选项；\n" +
            "2. 其他游戏的自动画质配置会误判为低配；\n" +
            "3. 网游反作弊存在判定异常的理论风险，请自行评估。\n\n" +
            "修改后需重启电脑生效，可随时用「一键恢复」还原。\n确定继续吗？";

        private ComboBox gpuCombo;
        private ComboBox targetCombo;
        private Button spoofButton;
        private Button restoreButton;
        private Label statusLabel;
        private TextBox logBox;
        private List<GpuInfo> gpus = new List<GpuInfo>();

        public MainForm()
        {
            Text = "GPUNameSwitch - 显卡型号伪装/恢复工具";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 430);
            Font = new Font("Microsoft YaHei UI", 9F);

            var gpuLabel = new Label();
            gpuLabel.Text = "检测到显卡：";
            gpuLabel.Location = new Point(16, 18);
            gpuLabel.AutoSize = true;

            gpuCombo = new ComboBox();
            gpuCombo.Location = new Point(110, 14);
            gpuCombo.Width = 430;
            gpuCombo.DropDownStyle = ComboBoxStyle.DropDownList;

            statusLabel = new Label();
            statusLabel.Location = new Point(16, 48);
            statusLabel.Size = new Size(528, 24);

            var targetLabel = new Label();
            targetLabel.Text = "伪装目标：";
            targetLabel.Location = new Point(16, 86);
            targetLabel.AutoSize = true;

            targetCombo = new ComboBox();
            targetCombo.Location = new Point(110, 82);
            targetCombo.Width = 250;
            targetCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            targetCombo.Items.AddRange(Targets);
            targetCombo.SelectedIndex = 1;

            spoofButton = new Button();
            spoofButton.Text = "一键伪装";
            spoofButton.Location = new Point(380, 80);
            spoofButton.Size = new Size(160, 30);

            restoreButton = new Button();
            restoreButton.Text = "一键恢复";
            restoreButton.Location = new Point(380, 118);
            restoreButton.Size = new Size(160, 30);

            var hint = new Label();
            hint.Location = new Point(16, 122);
            hint.Size = new Size(350, 40);
            hint.ForeColor = Color.Gray;
            hint.Text = "修改后需重启电脑生效。\n伪装前自动备份原始型号到 backup.json。";

            logBox = new TextBox();
            logBox.Location = new Point(16, 170);
            logBox.Size = new Size(528, 244);
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = Color.White;

            spoofButton.Click += OnSpoof;
            restoreButton.Click += OnRestore;

            Controls.AddRange(new Control[] { gpuLabel, gpuCombo, statusLabel,
                targetLabel, targetCombo, spoofButton, restoreButton, hint, logBox });

            RefreshState();
        }

        private void Log(string msg)
        {
            logBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine);
        }

        private static string PrettyName(string raw)
        {
            if (raw != null && raw.StartsWith("@") && raw.Contains(";"))
                return raw.Substring(raw.LastIndexOf(';') + 1);
            return raw;
        }

        private void RefreshState()
        {
            try
            {
                gpus = GpuDetector.DetectNvidia();
            }
            catch (Exception ex)
            {
                Log("显卡检测失败: " + ex.Message);
                gpus = new List<GpuInfo>();
            }
            gpuCombo.Items.Clear();
            foreach (var g in gpus) gpuCombo.Items.Add(g.Name);

            bool hasBackup = File.Exists(BackupPath);
            if (gpus.Count == 0)
            {
                statusLabel.Text = "未检测到 NVIDIA 独立显卡，功能不可用";
                statusLabel.ForeColor = Color.DarkRed;
                spoofButton.Enabled = false;
                restoreButton.Enabled = false;
                return;
            }
            gpuCombo.SelectedIndex = 0;
            spoofButton.Enabled = true;
            restoreButton.Enabled = true;
            if (hasBackup)
            {
                try
                {
                    var b = BackupStore.Load(BackupPath);
                    statusLabel.Text = "⚠ 已伪装（原始型号：" + PrettyName(b.OriginalValue) + "）";
                }
                catch
                {
                    statusLabel.Text = "⚠ 存在备份但读取失败，请勿重复伪装";
                }
                statusLabel.ForeColor = Color.DarkOrange;
            }
            else
            {
                statusLabel.Text = "✅ 原始状态";
                statusLabel.ForeColor = Color.DarkGreen;
            }
        }

        private void OnSpoof(object sender, EventArgs e)
        {
            var gpu = gpus[gpuCombo.SelectedIndex];
            string guard = Guards.CheckCanSpoof(BackupPath);
            if (guard != null) { Log(guard); MessageBox.Show(guard, "无法伪装", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            if (MessageBox.Show(WarningText, "确认伪装", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                return;

            string target = (string)targetCombo.SelectedItem;
            try
            {
                RegistryValueKind kind;
                string raw = RegistryWriter.ReadDeviceDescRaw(gpu.RegistrySubPath, out kind);

                var info = new BackupInfo();
                info.KeyPath = gpu.RegistrySubPath;
                info.OriginalValue = raw;
                info.ValueKind = (int)kind;
                info.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                BackupStore.Save(BackupPath, info);
                Log("原始型号已备份到 " + BackupPath);

                RegistryWriter.WriteDeviceDesc(gpu.RegistrySubPath, target, RegistryValueKind.String);
                Log("已写入新型号: " + target);
                MessageBox.Show("伪装完成，重启电脑后生效。\n记得之后用「一键恢复」还原。", "完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshState();
            }
            catch (Exception ex)
            {
                Log("伪装失败: " + ex.Message);
                MessageBox.Show("伪装失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnRestore(object sender, EventArgs e)
        {
            string guard = Guards.CheckCanRestore(BackupPath);
            if (guard != null) { Log(guard); MessageBox.Show(guard, "无法恢复", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            try
            {
                var info = BackupStore.Load(BackupPath);
                RegistryWriter.WriteDeviceDesc(info.KeyPath, info.OriginalValue,
                    (RegistryValueKind)info.ValueKind);

                RegistryValueKind kind;
                string readBack = RegistryWriter.ReadDeviceDescRaw(info.KeyPath, out kind);
                if (readBack != info.OriginalValue)
                {
                    Log("写回校验不一致，保留备份文件，请重试恢复。");
                    MessageBox.Show("写回校验不一致，备份已保留，请重试。", "错误",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
                File.Delete(BackupPath);
                Log("已恢复原始型号: " + PrettyName(info.OriginalValue));
                MessageBox.Show("恢复完成，重启电脑后生效。", "完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshState();
            }
            catch (Exception ex)
            {
                Log("恢复失败: " + ex.Message);
                MessageBox.Show("恢复失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
```

- [ ] **Step 3: 构建脚本**

创建 `build.bat`：

```bat
@echo off
setlocal
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
%CSC% /nologo /target:winexe /platform:anycpu /optimize+ ^
  /win32manifest:src\app.manifest ^
  /out:GPUNameSwitch.exe ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /r:System.Management.dll /r:System.Runtime.Serialization.dll ^
  src\Program.cs src\MainForm.cs src\Backup.cs src\Detection.cs src\RegistryOps.cs
if errorlevel 1 (
  echo 构建失败
  exit /b 1
)
echo 构建成功: GPUNameSwitch.exe
```

- [ ] **Step 4: 构建并回归测试**

Run:
```bash
cmd //c build.bat && /c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe /nologo /target:exe /out:CoreTests.exe /r:System.Runtime.Serialization.dll src/Backup.cs tests/CoreTests.cs && ./CoreTests.exe
```
Expected: `构建成功: GPUNameSwitch.exe`，exe 体积 <100KB；测试 `ALL PASS`。

- [ ] **Step 5: 启动 GUI 冒烟（需用户点 UAC）**

Run: `./GPUNameSwitch.exe`（后台启动）。
Expected: UAC 弹窗（用户确认）后窗口显示 RTX 5060 Ti、状态"✅ 原始状态"。
验证「一键恢复」在无备份时弹拒绝提示。截图或请用户确认界面。

- [ ] **Step 6: Commit**

```bash
git add src/MainForm.cs src/Program.cs src/app.manifest build.bat
git commit -m "feat: 中文 GUI 主窗口、管理员清单与一键构建脚本"
```

---

### Task 5: README、LICENSE 与 .gitignore

**Files:**
- Create: `README.md`
- Create: `LICENSE`
- Create: `.gitignore`

- [ ] **Step 1: README**

创建 `README.md`：

```markdown
# GPUNameSwitch

一键伪装 / 恢复 NVIDIA 显卡显示型号的 Windows 小工具（中文界面，单 exe 零依赖）。

## ⚠ 使用前必读

- 伪装后**直播/录屏软件可能按低端显卡限制码率**与编码选项；
- **其他游戏**的自动画质配置会误判为低配；
- 系统级识别信息篡改存在被**网游反作弊判定异常的理论风险**，使用者自行承担；
- 修改后**需重启电脑生效**；请只在了解上述影响后使用。

## 原理

《三角洲行动》等游戏按注册表 `DeviceDesc`（显卡显示名称）判断硬件档次。
伪装成 GTX 750 Ti / 1050 Ti 等低端卡后，游戏触发隐藏降载模式
（静态草木、减少杂物/阴影/渲染范围），帧率可提升 10%~20%。
本工具只改注册表显示名称，**不注入 DLL、不改驱动、不动游戏文件**。

## 使用

1. 从 Releases 下载 `GPUNameSwitch.exe`，双击运行（自动请求管理员权限）。
2. 选择伪装目标 →「一键伪装」→ 重启电脑。
3. 玩完想还原 →「一键恢复」→ 重启电脑。

安全机制：
- 伪装前自动把原始型号备份到 exe 同目录 `backup.json`；
- 已有备份时拒绝再次伪装（防止覆盖真实原始值）；
- 恢复时写回后读回校验一致才删除备份；
- 备份丢失时可**重装显卡驱动**恢复原始名称。

## 构建

Windows 10/11 自带 .NET Framework 4.8 与编译器，无需安装任何环境：

    build.bat

## 适用环境

Windows 10/11 x64，NVIDIA 独立显卡。不支持 AMD。

## 免责声明

仅供学习与研究。使用本工具造成的任何后果（包括账号处罚、软件异常）由使用者承担。

## License

MIT
```

- [ ] **Step 2: LICENSE（MIT 全文）**

创建 `LICENSE`：

```
MIT License

Copyright (c) 2026 nutshell319

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

- [ ] **Step 3: .gitignore**

创建 `.gitignore`：

```
*.exe
*.dll
backup.json
```

- [ ] **Step 4: Commit**

```bash
git add README.md LICENSE .gitignore
git commit -m "docs: README（含风险警告）、MIT LICENSE 与 .gitignore"
```

---

### Task 6: 发布到 GitHub（公开仓库 + Release）

**前置:** 用户已在设计阶段批准"公开仓库 + exe"发布方式。

- [ ] **Step 1: 创建公开仓库并推送**

Run（在项目目录下）:
```bash
"/c/Program Files/GitHub CLI/gh.exe" repo create GPUNameSwitch --public --source . --push
```
Expected: 输出仓库 URL `https://github.com/nutshell319/GPUNameSwitch`，推送成功。

- [ ] **Step 2: 创建 v1.0.0 Release 附 exe**

Run:
```bash
"/c/Program Files/GitHub CLI/gh.exe" release create v1.0.0 GPUNameSwitch.exe --title "v1.0.0 首个版本" --notes "一键伪装/恢复 NVIDIA 显卡显示型号。零依赖单 exe（Win10/11 x64）。使用前请阅读 README 风险警告。"
```
Expected: 输出 Release URL。

- [ ] **Step 3: 验证远端状态**

Run:
```bash
"/c/Program Files/GitHub CLI/gh.exe" repo view nutshell319/GPUNameSwitch --json visibility,url && "/c/Program Files/GitHub CLI/gh.exe" release view v1.0.0 --json assets
```
Expected: visibility PUBLIC；assets 含 `GPUNameSwitch.exe`。

---

### Task 7: 真机完整链路验证（门控：须用户单独同意）

**此任务会修改用户注册表并要求重启两次，执行前必须单独征求用户同意，不得自动执行。**

- [ ] Step 1: 征得用户同意后：运行 exe → 一键伪装（选 1050 Ti）→ 确认 backup.json 生成、状态变"已伪装"。
- [ ] Step 2: 用户重启 → 任务管理器确认显卡名已变为 GTX 1050 Ti → 进游戏验证帧率/画面变化。
- [ ] Step 3: 一键恢复 → 确认读回校验通过、备份删除 → 用户重启 → 任务管理器确认恢复 RTX 5060 Ti。
- [ ] Step 4: 把实测结果（帧率前后对比）补进 README 或告知用户。
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DeltaTweakKit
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

        private Dictionary<MemoryArea, CheckBox> memChecks = new Dictionary<MemoryArea, CheckBox>();
        private Label memInfoLabel;
        private ProgressBar memBar;
        private Button cleanButton;
        private TextBox memResultBox;

        private List<GpuInfo> gpus = new List<GpuInfo>();

        public MainForm()
        {
            Text = "DeltaTweakKit - 显卡型号伪装 / 内存清理工具";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(560, 672);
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
            logBox.Size = new Size(528, 130);
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = Color.White;

            var memTitle = new Label();
            memTitle.Text = "内存清理";
            memTitle.Location = new Point(16, 310);
            memTitle.AutoSize = true;

            var memHint = new Label();
            memHint.Text = "清理后几秒内程序可能变慢，属正常现象；不会丢失数据。";
            memHint.Location = new Point(16, 330);
            memHint.AutoSize = true;
            memHint.ForeColor = Color.Gray;

            var memControls = new List<Control>();
            memControls.Add(memTitle);
            memControls.Add(memHint);

            int row = 0;
            foreach (var area in MemoryOps.AllAreas())
            {
                var box = new CheckBox();
                box.Text = MemoryOps.GetAreaName(area);
                box.AutoSize = true;
                box.Checked = MemoryOps.IsDefaultChecked(area);
                box.Location = new Point(row < 4 ? 16 : 296, 356 + (row % 4) * 24);
                memChecks[area] = box;
                memControls.Add(box);
                row++;
            }

            memInfoLabel = new Label();
            memInfoLabel.Location = new Point(16, 460);
            memInfoLabel.Size = new Size(528, 24);

            memBar = new ProgressBar();
            memBar.Location = new Point(16, 486);
            memBar.Size = new Size(528, 18);
            memBar.Minimum = 0;
            memBar.Maximum = 100;

            cleanButton = new Button();
            cleanButton.Text = "一键清理内存";
            cleanButton.Location = new Point(16, 516);
            cleanButton.Size = new Size(160, 30);

            memResultBox = new TextBox();
            memResultBox.Location = new Point(16, 556);
            memResultBox.Size = new Size(528, 100);
            memResultBox.Multiline = true;
            memResultBox.ReadOnly = true;
            memResultBox.ScrollBars = ScrollBars.Vertical;
            memResultBox.BackColor = Color.White;

            memControls.Add(memInfoLabel);
            memControls.Add(memBar);
            memControls.Add(cleanButton);
            memControls.Add(memResultBox);

            spoofButton.Click += OnSpoof;
            restoreButton.Click += OnRestore;
            cleanButton.Click += OnCleanMemory;

            var all = new List<Control> { gpuLabel, gpuCombo, statusLabel,
                targetLabel, targetCombo, spoofButton, restoreButton, hint, logBox };
            all.AddRange(memControls);
            Controls.AddRange(all.ToArray());

            RefreshState();
            RefreshMemoryInfo();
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
                statusLabel.Text = "未检测到 NVIDIA 独立显卡，伪装功能不可用";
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

        private void RefreshMemoryInfo()
        {
            var snap = MemoryOps.ReadMemory();
            memInfoLabel.Text = "物理内存 " + MemoryOps.FormatBytes(snap.TotalBytes)
                + "　已用 " + MemoryOps.FormatBytes(snap.UsedBytes)
                + "　可用 " + MemoryOps.FormatBytes(snap.AvailBytes);
            if (snap.TotalBytes > 0)
                memBar.Value = (int)(snap.UsedBytes * 100 / snap.TotalBytes);
        }

        private void OnCleanMemory(object sender, EventArgs e)
        {
            var selected = new List<MemoryArea>();
            foreach (var area in MemoryOps.AllAreas())
                if (memChecks[area].Checked) selected.Add(area);

            if (selected.Count == 0)
            {
                MessageBox.Show("请至少勾选一项要清理的内容。", "无法清理",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            cleanButton.Enabled = false;
            try
            {
                var before = MemoryOps.ReadMemory();
                memResultBox.Clear();
                foreach (var area in selected)
                {
                    var result = MemoryOps.Clean(area);
                    memResultBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  "
                        + MemoryOps.FormatResultLine(result) + Environment.NewLine);
                }
                memResultBox.AppendText(MemoryOps.FormatDelta(before, MemoryOps.ReadMemory())
                    + Environment.NewLine);
            }
            finally
            {
                cleanButton.Enabled = true;
                RefreshMemoryInfo();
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

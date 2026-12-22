/// <summary>
/// 主界面：显卡型号伪装与还原、内存清理、只读系统体检三个功能区的布局与交互
/// </summary>
/// <remarks>
/// 创建人：GPUNameSwitch项目组
/// 创建日期：2026-12-21
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  GPUNameSwitch项目组  新增系统体检区；伪装失败自动回滚；还原前冲突确认；恢复权限快照
/// 2026-12-22  GPUNameSwitch项目组  移除 ICC 滤镜功能
/// 2026-12-21  GPUNameSwitch项目组  初始版本，仅显卡型号伪装
/// </remarks>
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DeltaTweakKit
{
    /// <summary>
    /// 工具主窗口
    /// </summary>
    /// <remarks>
    /// 界面按功能自上而下排成三段：显卡型号伪装、内存清理、系统体检；
    /// 窗口高度按内容固定，内容超出屏幕可用高度时改为出现滚动条
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  GPUNameSwitch项目组  新增 _healthButton、_healthBox 字段与 OnHealthCheck、TryRollbackSpoof 方法；OnSpoof、OnRestore 改为带回滚与冲突确认
    /// </remarks>
    public class MainForm : Form
    {
        /// <summary>
        /// 备份文件路径，固定为 exe 同目录下的 backup.json
        /// </summary>
        private static readonly string BackupPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backup.json");

        /// <summary>
        /// 可选的伪装目标型号
        /// </summary>
        private static readonly string[] Targets = new string[] {
            "NVIDIA GeForce GTX 750 Ti",
            "NVIDIA GeForce GTX 1050 Ti",
            "NVIDIA GeForce GTX 1650",
            "NVIDIA GeForce GT 1030"
        };

        /// <summary>
        /// 伪装前的二次确认文案
        /// </summary>
        private const string WarningText =
            "伪装显卡型号可能带来以下影响：\n\n" +
            "1. 直播/录屏软件可能按低端显卡限制码率与编码选项；\n" +
            "2. 其他游戏的自动画质配置会误判为低配；\n" +
            "3. 网游反作弊存在判定异常的理论风险，请自行评估；\n" +
            "4. 有用户反馈伪装后帧数不升反降，请自行实测对比。\n\n" +
            "修改后需重启电脑生效，可随时用「一键恢复」还原。\n确定继续吗？";

        /// <summary>
        /// 界面内容的固定高度，单位像素
        /// </summary>
        /// <remarks>
        /// 三个功能区按绝对坐标排版，内容高度是固定的；
        /// 屏幕放不下时窗口按可用高度缩小并出现滚动条，而不是把内容裁掉
        /// </remarks>
        private const int ContentHeight = 868;

        /// <summary>
        /// 显卡下拉框，列出检测到的 NVIDIA 显卡
        /// </summary>
        private ComboBox _gpuCombo;

        /// <summary>
        /// 伪装目标下拉框
        /// </summary>
        private ComboBox _targetCombo;

        /// <summary>
        /// 一键伪装按钮
        /// </summary>
        private Button _spoofButton;

        /// <summary>
        /// 一键恢复按钮
        /// </summary>
        private Button _restoreButton;

        /// <summary>
        /// 显卡当前状态提示
        /// </summary>
        private Label _statusLabel;

        /// <summary>
        /// 伪装与还原的操作日志
        /// </summary>
        private TextBox _logBox;

        /// <summary>
        /// 内存清理项勾选框，Key 为清理项，Value 为对应勾选框
        /// </summary>
        private Dictionary<MemoryArea, CheckBox> _memChecks = new Dictionary<MemoryArea, CheckBox>();

        /// <summary>
        /// 内存占用文字提示
        /// </summary>
        private Label _memInfoLabel;

        /// <summary>
        /// 内存占用进度条
        /// </summary>
        private ProgressBar _memBar;

        /// <summary>
        /// 一键清理内存按钮
        /// </summary>
        private Button _cleanButton;

        /// <summary>
        /// 内存清理结果
        /// </summary>
        private TextBox _memResultBox;

        /// <summary>
        /// 一键体检按钮
        /// </summary>
        private Button _healthButton;

        /// <summary>
        /// 体检结果
        /// </summary>
        private TextBox _healthBox;

        /// <summary>
        /// 检测到的 NVIDIA 显卡列表
        /// </summary>
        private List<GpuInfo> _gpus = new List<GpuInfo>();

        /// <summary>
        /// 构造主窗口并完成三个功能区的布局
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  新增系统体检区，窗口高度改为按屏幕可用高度自适应
        /// </remarks>
        public MainForm()
        {
            Text = "DeltaTweakKit - 显卡型号伪装 / 内存清理 / 系统体检";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft YaHei UI", 9F);

            int maxHeight = Screen.PrimaryScreen.WorkingArea.Height - 60;
            ClientSize = new Size(560, Math.Min(ContentHeight, maxHeight));
            AutoScroll = true;
            AutoScrollMinSize = new Size(560, ContentHeight);

            var gpuLabel = new Label();
            gpuLabel.Text = "检测到显卡：";
            gpuLabel.Location = new Point(16, 18);
            gpuLabel.AutoSize = true;

            _gpuCombo = new ComboBox();
            _gpuCombo.Location = new Point(110, 14);
            _gpuCombo.Width = 430;
            _gpuCombo.DropDownStyle = ComboBoxStyle.DropDownList;

            _statusLabel = new Label();
            _statusLabel.Location = new Point(16, 48);
            _statusLabel.Size = new Size(528, 24);

            var targetLabel = new Label();
            targetLabel.Text = "伪装目标：";
            targetLabel.Location = new Point(16, 86);
            targetLabel.AutoSize = true;

            _targetCombo = new ComboBox();
            _targetCombo.Location = new Point(110, 82);
            _targetCombo.Width = 250;
            _targetCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _targetCombo.Items.AddRange(Targets);
            _targetCombo.SelectedIndex = 1;

            _spoofButton = new Button();
            _spoofButton.Text = "一键伪装";
            _spoofButton.Location = new Point(380, 80);
            _spoofButton.Size = new Size(160, 30);

            _restoreButton = new Button();
            _restoreButton.Text = "一键恢复";
            _restoreButton.Location = new Point(380, 118);
            _restoreButton.Size = new Size(160, 30);

            var hint = new Label();
            hint.Location = new Point(16, 122);
            hint.Size = new Size(350, 40);
            hint.ForeColor = Color.Gray;
            hint.Text = "修改后需重启电脑生效。\n伪装前自动备份原始型号到 backup.json。";

            _logBox = new TextBox();
            _logBox.Location = new Point(16, 170);
            _logBox.Size = new Size(528, 130);
            _logBox.Multiline = true;
            _logBox.ReadOnly = true;
            _logBox.ScrollBars = ScrollBars.Vertical;
            _logBox.BackColor = Color.White;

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
                _memChecks[area] = box;
                memControls.Add(box);
                row++;
            }

            _memInfoLabel = new Label();
            _memInfoLabel.Location = new Point(16, 460);
            _memInfoLabel.Size = new Size(528, 24);

            _memBar = new ProgressBar();
            _memBar.Location = new Point(16, 486);
            _memBar.Size = new Size(528, 18);
            _memBar.Minimum = 0;
            _memBar.Maximum = 100;

            _cleanButton = new Button();
            _cleanButton.Text = "一键清理内存";
            _cleanButton.Location = new Point(16, 516);
            _cleanButton.Size = new Size(160, 30);

            _memResultBox = new TextBox();
            _memResultBox.Location = new Point(16, 556);
            _memResultBox.Size = new Size(528, 100);
            _memResultBox.Multiline = true;
            _memResultBox.ReadOnly = true;
            _memResultBox.ScrollBars = ScrollBars.Vertical;
            _memResultBox.BackColor = Color.White;

            memControls.Add(_memInfoLabel);
            memControls.Add(_memBar);
            memControls.Add(_cleanButton);
            memControls.Add(_memResultBox);

            var healthTitle = new Label();
            healthTitle.Text = "系统体检（只读）";
            healthTitle.Location = new Point(16, 668);
            healthTitle.AutoSize = true;

            var healthHint = new Label();
            healthHint.Text = "只读取信息，不修改任何设置。";
            healthHint.Location = new Point(16, 688);
            healthHint.AutoSize = true;
            healthHint.ForeColor = Color.Gray;

            _healthButton = new Button();
            _healthButton.Text = "一键体检";
            _healthButton.Location = new Point(16, 712);
            _healthButton.Size = new Size(160, 30);

            _healthBox = new TextBox();
            _healthBox.Location = new Point(16, 752);
            _healthBox.Size = new Size(528, 100);
            _healthBox.Multiline = true;
            _healthBox.ReadOnly = true;
            _healthBox.ScrollBars = ScrollBars.Vertical;
            _healthBox.BackColor = Color.White;

            _spoofButton.Click += OnSpoof;
            _restoreButton.Click += OnRestore;
            _cleanButton.Click += OnCleanMemory;
            _healthButton.Click += OnHealthCheck;

            var all = new List<Control> { gpuLabel, _gpuCombo, _statusLabel,
                targetLabel, _targetCombo, _spoofButton, _restoreButton, hint, _logBox };
            all.AddRange(memControls);
            all.Add(healthTitle);
            all.Add(healthHint);
            all.Add(_healthButton);
            all.Add(_healthBox);
            Controls.AddRange(all.ToArray());

            RefreshState();
            RefreshMemoryInfo();
        }

        /// <summary>
        /// 往操作日志里追加一行带时间的记录
        /// </summary>
        /// <param name="msg">要记录的文本</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  无逻辑改动，随字段改名同步
        /// </remarks>
        private void Log(string msg)
        {
            _logBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine);
        }

        /// <summary>
        /// 把注册表里的原始型号字符串转成给人看的名称
        /// </summary>
        /// <param name="raw">注册表原始值，形如 @oem1.inf,%nv_desc%;NVIDIA GeForce RTX 5060 Ti</param>
        /// <returns>分号后面的显示名称；输入不含分号时原样返回</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  无逻辑改动，补充参数与返回值说明
        /// </remarks>
        private static string PrettyName(string raw)
        {
            if (raw != null && raw.StartsWith("@") && raw.Contains(";"))
                return raw.Substring(raw.LastIndexOf(';') + 1);
            return raw;
        }

        /// <summary>
        /// 重新检测显卡并刷新伪装状态提示与按钮可用性
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  无逻辑改动，随字段改名同步
        /// </remarks>
        private void RefreshState()
        {
            try
            {
                _gpus = GpuDetector.DetectNvidia();
            }
            catch (Exception ex)
            {
                Log("显卡检测失败: " + ex.Message);
                _gpus = new List<GpuInfo>();
            }
            _gpuCombo.Items.Clear();
            foreach (var g in _gpus) _gpuCombo.Items.Add(g.Name);

            bool hasBackup = File.Exists(BackupPath);
            if (_gpus.Count == 0)
            {
                _statusLabel.Text = "未检测到 NVIDIA 独立显卡，伪装功能不可用";
                _statusLabel.ForeColor = Color.DarkRed;
                _spoofButton.Enabled = false;
                _restoreButton.Enabled = false;
                return;
            }
            _gpuCombo.SelectedIndex = 0;
            _spoofButton.Enabled = true;
            _restoreButton.Enabled = true;
            if (hasBackup)
            {
                try
                {
                    var b = BackupStore.Load(BackupPath);
                    _statusLabel.Text = "⚠ 已伪装（原始型号：" + PrettyName(b.OriginalValue) + "）";
                }
                catch
                {
                    // 备份读不出来时不能让用户以为可以继续伪装，只提示风险即可
                    _statusLabel.Text = "⚠ 存在备份但读取失败，请勿重复伪装";
                }
                _statusLabel.ForeColor = Color.DarkOrange;
            }
            else
            {
                _statusLabel.Text = "✅ 原始状态";
                _statusLabel.ForeColor = Color.DarkGreen;
            }
        }

        /// <summary>
        /// 刷新内存占用文字与进度条
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  无逻辑改动，随字段改名同步
        /// </remarks>
        private void RefreshMemoryInfo()
        {
            var snap = MemoryOps.ReadMemory();
            _memInfoLabel.Text = "物理内存 " + MemoryOps.FormatBytes(snap.TotalBytes)
                + "　已用 " + MemoryOps.FormatBytes(snap.UsedBytes)
                + "　可用 " + MemoryOps.FormatBytes(snap.AvailBytes);
            if (snap.TotalBytes > 0)
                _memBar.Value = (int)(snap.UsedBytes * 100 / snap.TotalBytes);
        }

        /// <summary>
        /// 按勾选项执行内存清理并显示逐项结果与释放量
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  无逻辑改动，随字段改名同步
        /// </remarks>
        private void OnCleanMemory(object sender, EventArgs e)
        {
            var selected = new List<MemoryArea>();
            foreach (var area in MemoryOps.AllAreas())
                if (_memChecks[area].Checked) selected.Add(area);

            if (selected.Count == 0)
            {
                MessageBox.Show("请至少勾选一项要清理的内容。", "无法清理",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _cleanButton.Enabled = false;
            try
            {
                var before = MemoryOps.ReadMemory();
                _memResultBox.Clear();
                foreach (var area in selected)
                {
                    var result = MemoryOps.Clean(area);
                    _memResultBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  "
                        + MemoryOps.FormatResultLine(result) + Environment.NewLine);
                }
                _memResultBox.AppendText(MemoryOps.FormatDelta(before, MemoryOps.ReadMemory())
                    + Environment.NewLine);
            }
            finally
            {
                _cleanButton.Enabled = true;
                RefreshMemoryInfo();
            }
        }

        /// <summary>
        /// 执行只读系统体检并把三项结论显示在体检结果框
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本
        /// </remarks>
        private void OnHealthCheck(object sender, EventArgs e)
        {
            _healthButton.Enabled = false;
            _healthBox.Clear();
            try
            {
                foreach (var item in HealthCheck.RunAll())
                    _healthBox.AppendText(HealthCheck.FormatLine(item) + Environment.NewLine);
                Log("系统体检完成（只读，未修改任何设置）。");
            }
            finally
            {
                _healthButton.Enabled = true;
            }
        }

        /// <summary>
        /// 备份原始状态后把显卡型号写成伪装目标
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 先写备份再动注册表：写入中途失败时备份里已经有完整的原始状态，回滚才有依据
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  备份补充写入值与权限快照；写入后回读校验；失败自动回滚
        /// </remarks>
        private void OnSpoof(object sender, EventArgs e)
        {
            var gpu = _gpus[_gpuCombo.SelectedIndex];
            string guard = Guards.CheckCanSpoof(BackupPath);
            if (guard != null) { Log(guard); MessageBox.Show(guard, "无法伪装", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            if (MessageBox.Show(WarningText, "确认伪装", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                return;

            string target = (string)_targetCombo.SelectedItem;
            var context = new WriteContext();
            var info = new BackupInfo();
            info.KeyPath = gpu.RegistrySubPath;
            info.AppliedValue = target;
            info.AppliedKind = (int)RegistryValueKind.String;
            info.Timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            try
            {
                string currentValue;
                RegistryValueKind currentKind;
                info.Existed = RegistryWriter.TryReadDeviceDesc(gpu.RegistrySubPath, out currentValue, out currentKind);
                info.OriginalValue = currentValue;
                info.ValueKind = (int)currentKind;

                context.SecuritySnapshot = RegistryWriter.ReadSecuritySddl(gpu.RegistrySubPath);
                info.SecuritySddl = context.SecuritySnapshot;

                BackupStore.Save(BackupPath, info);
                Log("原始状态已备份到 " + BackupPath);

                RegistryWriter.WriteDeviceDesc(gpu.RegistrySubPath, target, RegistryValueKind.String, context);
                if (context.AclChanged)
                {
                    // 提权发生在写入过程中，必须补记进备份，否则还原时不会恢复权限
                    info.AclChanged = true;
                    BackupStore.Save(BackupPath, info);
                    Log("该键权限不足，已临时提权；原始权限已记录，还原时会一并恢复。");
                }

                Log("已写入新型号并回读校验通过: " + target);
                MessageBox.Show("伪装完成，重启电脑后生效。\n记得之后用「一键恢复」还原。", "完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                string rollback = TryRollbackSpoof(info, context);
                Log("伪装失败: " + ex.Message + rollback);
                MessageBox.Show("伪装失败: " + ex.Message + rollback, "错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            RefreshState();
        }

        /// <summary>
        /// 伪装失败后把注册表与权限恢复到伪装前的状态
        /// </summary>
        /// <param name="info">伪装前记录下来的备份信息</param>
        /// <param name="context">写入上下文，用于判断是否提权过</param>
        /// <returns>追加到错误提示后面的回滚结果说明</returns>
        /// <remarks>
        /// 回滚成功才删备份：回滚失败时备份是唯一还能还原的依据，必须保留
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  初始版本
        /// </remarks>
        private string TryRollbackSpoof(BackupInfo info, WriteContext context)
        {
            if (!File.Exists(BackupPath)) return "；未做任何改动。";
            try
            {
                if (RestorePlanner.OriginalExisted(info))
                    RegistryWriter.WriteDeviceDesc(info.KeyPath, info.OriginalValue,
                        (RegistryValueKind)info.ValueKind, context);
                else
                    RegistryWriter.DeleteDeviceDesc(info.KeyPath);

                if (context.AclChanged)
                    RegistryWriter.RestoreSecuritySddl(info.KeyPath, context.SecuritySnapshot);

                File.Delete(BackupPath);
                return "；已自动回滚到原始状态。";
            }
            catch (Exception ex)
            {
                return "；自动回滚失败（" + ex.Message + "），备份已保留，请用「一键恢复」手动处理。";
            }
        }

        /// <summary>
        /// 按备份把显卡型号与键权限恢复到伪装前的状态
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 还原前先判断当前值是否仍由本工具写入：显卡驱动重装会把型号写回真实值，
        /// 这种情况下默认保留现状，避免把驱动写入的新值覆盖成旧备份值
        ///
        /// 本方法变更记录：
        /// 2026-12-22  GPUNameSwitch项目组  新增冲突确认与权限恢复；支持还原为删除原本不存在的值
        /// </remarks>
        private void OnRestore(object sender, EventArgs e)
        {
            string guard = Guards.CheckCanRestore(BackupPath);
            if (guard != null) { Log(guard); MessageBox.Show(guard, "无法恢复", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            BackupInfo info;
            try
            {
                info = BackupStore.Load(BackupPath);
            }
            catch (Exception ex)
            {
                Log("备份读取失败: " + ex.Message);
                MessageBox.Show("备份文件读取失败: " + ex.Message, "错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            string currentValue;
            RegistryValueKind currentKind;
            bool currentExists = RegistryWriter.TryReadDeviceDesc(info.KeyPath, out currentValue, out currentKind);
            RestoreAction action = RestorePlanner.Decide(info, currentExists, currentValue, (int)currentKind);

            if (action == RestoreAction.Conflict)
            {
                string message = "检测到显卡名称已被其他程序修改（当前：" + PrettyName(currentValue) + "）。\n\n"
                    + "为避免覆盖别人的修改，默认保留现状。\n仍要写回备份里的原始型号吗？";
                if (MessageBox.Show(message, "发生后续修改", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    Log("检测到后续修改，已保留现状，备份未删除。");
                    return;
                }
                Log("用户选择强制写回备份里的原始型号。");
            }

            try
            {
                var context = new WriteContext();
                context.SecuritySnapshot = info.SecuritySddl;

                if (action != RestoreAction.AlreadyOriginal)
                {
                    if (RestorePlanner.OriginalExisted(info))
                        RegistryWriter.WriteDeviceDesc(info.KeyPath, info.OriginalValue,
                            (RegistryValueKind)info.ValueKind, context);
                    else
                        RegistryWriter.DeleteDeviceDesc(info.KeyPath);
                }

                if (context.AclChanged || info.AclChanged)
                {
                    RegistryWriter.RestoreSecuritySddl(info.KeyPath, info.SecuritySddl);
                    Log("已恢复该键的原始权限。");
                }

                File.Delete(BackupPath);
                string done = action == RestoreAction.AlreadyOriginal ? "当前已是原始型号，无需写回。" : "已恢复原始型号。";
                Log(done + " 原始型号: " + PrettyName(info.OriginalValue));
                MessageBox.Show(done + "重启电脑后生效。", "完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                Log("恢复失败: " + ex.Message);
                MessageBox.Show("恢复失败: " + ex.Message + "\n备份已保留，可重试。", "错误",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            RefreshState();
        }
    }
}

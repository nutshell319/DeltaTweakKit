/// <summary>
/// 主界面：显卡型号伪装与还原、内存清理、只读系统体检三个功能区的布局与交互
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-21
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-23  DeltaTweakKit项目组  内存清理页挪到首位，打开程序先看到内存占用
/// 2026-12-23  DeltaTweakKit项目组  内存占用文字补上已用百分比，容量与占用改为两位小数
/// 2026-12-23  DeltaTweakKit项目组  内存占用改为每秒刷新，不用等清理完才看到当前占用
/// 2026-12-22  DeltaTweakKit项目组  体检扩到十四项，体检页由纯文本框改成卡片列表，新增汇总条与导出、复制
/// 2026-12-22  DeltaTweakKit项目组  恢复 ICC 滤镜功能，新增第四个页面与三个事件处理方法
/// 2026-12-22  DeltaTweakKit项目组  标题栏文字只留应用名，图标改由内嵌资源显式设置
/// 2026-12-22  DeltaTweakKit项目组  按钮换成自绘圆角按钮，圆角边缘不再有裁剪锯齿；exe 挂上 app.ico 图标
/// 2026-12-22  DeltaTweakKit项目组  界面美化：标签页换成分段导航，三个功能区各自用圆角卡片分区，控件套用 Theme 配色
/// 2026-12-22  DeltaTweakKit项目组  虚拟内存新增独立进度条，与物理内存各占一条
/// 2026-12-22  DeltaTweakKit项目组  修复内存说明文字被长名称遮挡；默认勾选改为除低优先级外全选；新增虚拟内存显示与排除进程
/// 2026-12-22  DeltaTweakKit项目组  伪装目标只保留 750 Ti 与 1050 Ti；内存清理项增加通俗说明并改为单列显示
/// 2026-12-22  DeltaTweakKit项目组  清单声明 DPI 感知并固定缩放基准，消除系统缩放下的文字发虚
/// 2026-12-22  DeltaTweakKit项目组  三个功能区由单页纵向排布改为标签页，窗口不再需要滚动条
/// 2026-12-22  DeltaTweakKit项目组  新增系统体检区；伪装失败自动回滚；还原前冲突确认；恢复权限快照
/// 2026-12-22  DeltaTweakKit项目组  移除 ICC 滤镜功能
/// 2026-12-21  DeltaTweakKit项目组  初始版本，仅显卡型号伪装
/// </remarks>
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DeltaTweakKit
{
    /// <summary>
    /// 工具主窗口
    /// </summary>
    /// <remarks>
    /// 界面按功能拆成四个页面：内存清理、显卡型号伪装、系统体检、ICC 滤镜，顶部用分段导航切换；
    /// 四页内容底边对齐到同一高度，窗口固定为刚好容纳最高一页的尺寸
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-23  DeltaTweakKit项目组  内存清理页与显卡型号伪装页互换下标，MemoryPageIndex 改为 0，页签标题顺序同步
    /// 2026-12-23  DeltaTweakKit项目组  RefreshMemoryInfo 的两行占用文字各补一个已用百分比
    /// 2026-12-23  DeltaTweakKit项目组  新增 MemoryRefreshMs、MemoryPageIndex 常量与 _memTimer、_currentPage 字段；新增 OnMemoryTick 方法，ShowPage 记录当前页并补刷一次
    /// 2026-12-22  DeltaTweakKit项目组  移除 _healthBox，新增 _healthExportButton、_healthCopyButton、_healthSummaryChip、_healthSummaryLabel、_healthList、_healthItems、_healthTime、_healthTitleFont、_healthRunning 字段；新增 ClearHealthRows、ShowHealthHint、AppendHealthRow、SetHealthSummary、OnExportHealth、OnCopyHealth 方法
    /// 2026-12-22  DeltaTweakKit项目组  新增 ICC 备份路径、确认文案与五个控件字段；新增 BuildIccPage、RefreshIccState、OnBrowseIcc、OnApplyIcc、OnRestoreIcc
    /// 2026-12-22  DeltaTweakKit项目组  五个按钮字段与 _navButtons 的类型由 Button 改为 RoundButton
    /// 2026-12-22  DeltaTweakKit项目组  新增 _navButtons、_pages、_statusChip 字段与 BuildNavigation、BuildSpoofPage、BuildMemoryPage、BuildHealthPage、CreatePage、CreateCardTitle、CreateField、ShowPage、SetStatus 方法；_memBar、_memVirtualBar 改为 UsageBar
    /// 2026-12-22  DeltaTweakKit项目组  新增 _memVirtualBar 字段，虚拟内存占用单独一条进度条
    /// 2026-12-22  DeltaTweakKit项目组  新增 _memVirtualLabel、_excludeButton、_excludedProcesses 字段与排除名单读写、OnExcludeClick 方法
    /// 2026-12-22  DeltaTweakKit项目组  Targets 只保留两款伪装目标；内存清理项改为单列并附带说明文字，窗口高度随之加大
    /// 2026-12-22  DeltaTweakKit项目组  窗口缩放改为 AutoScaleMode.Dpi（基准 96 DPI），配合清单的 DPI 感知声明
    /// 2026-12-22  DeltaTweakKit项目组  三个功能区改为标签页；移除 ContentHeight 常量与滚动条
    /// 2026-12-22  DeltaTweakKit项目组  新增 _healthButton、_healthBox 字段与 OnHealthCheck、TryRollbackSpoof 方法；OnSpoof、OnRestore 改为带回滚与冲突确认
    /// </remarks>
    public class MainForm : Form
    {
        /// <summary>
        /// 备份文件路径，固定为 exe 同目录下的 backup.json
        /// </summary>
        private static readonly string BackupPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "backup.json");

        /// <summary>
        /// 排除进程名单文件路径，固定为 exe 同目录下的 memory_exclude.txt，每行一个进程名
        /// </summary>
        private static readonly string ExcludePath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "memory_exclude.txt");

        /// <summary>
        /// ICC 备份文件路径，固定为 exe 同目录下的 icc_backup.json
        /// </summary>
        private static readonly string IccBackupPath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "icc_backup.json");

        /// <summary>
        /// 可选的伪装目标型号
        /// </summary>
        /// <remarks>
        /// 按用户要求只保留 750 Ti 与 1050 Ti 两款伪装目标
        /// </remarks>
        private static readonly string[] Targets = new string[] {
            "NVIDIA GeForce GTX 750 Ti",
            "NVIDIA GeForce GTX 1050 Ti"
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
        /// 应用 ICC 前的二次确认文案
        /// </summary>
        private const string IccWarningText =
            "应用 ICC 滤镜会改变主显示器的色彩输出：\n\n" +
            "1. 全局生效，桌面与其他软件的颜色显示也会改变；\n" +
            "2. 不影响帧数，也不修改游戏文件；\n" +
            "3. 可随时用「一键恢复」还原。\n\n" +
            "确定继续吗？";

        /// <summary>
        /// 内存占用的刷新间隔（毫秒）
        /// </summary>
        /// <remarks>
        /// 1000 毫秒：读一次内存只调 GlobalMemoryStatusEx，开销可以忽略，
        /// 再快用户也读不出变化；再慢就失去「实时」的意义
        /// </remarks>
        private const int MemoryRefreshMs = 1000;

        /// <summary>
        /// 内存清理页的页面下标，与 BuildNavigation 里的页签顺序一致
        /// </summary>
        private const int MemoryPageIndex = 0;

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
        private RoundButton _spoofButton;

        /// <summary>
        /// 一键恢复按钮
        /// </summary>
        private RoundButton _restoreButton;

        /// <summary>
        /// 显卡当前状态提示
        /// </summary>
        private Label _statusLabel;

        /// <summary>
        /// 显卡状态提示的色块衬底，状态变化时连同文字一起换色
        /// </summary>
        private CardPanel _statusChip;

        /// <summary>
        /// 顶部分段导航的三个按钮，下标与页面一一对应
        /// </summary>
        private RoundButton[] _navButtons;

        /// <summary>
        /// 三个功能页面，同一时刻只显示其中一个
        /// </summary>
        private Panel[] _pages;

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
        /// 物理内存占用进度条
        /// </summary>
        private UsageBar _memBar;

        /// <summary>
        /// 虚拟内存占用进度条
        /// </summary>
        private UsageBar _memVirtualBar;

        /// <summary>
        /// 一键清理内存按钮
        /// </summary>
        private RoundButton _cleanButton;

        /// <summary>
        /// 打开排除进程设置窗口的按钮
        /// </summary>
        private RoundButton _excludeButton;

        /// <summary>
        /// 虚拟内存（页面文件）占用文字提示
        /// </summary>
        private Label _memVirtualLabel;

        /// <summary>
        /// 清理「工作集」时不处理的进程名列表
        /// </summary>
        private IList<string> _excludedProcesses = new List<string>();

        /// <summary>
        /// 内存清理结果
        /// </summary>
        private TextBox _memResultBox;

        /// <summary>
        /// 内存占用定时刷新器
        /// </summary>
        private Timer _memTimer;

        /// <summary>
        /// 当前显示的页面下标，内存定时器只在内存页可见时刷新
        /// </summary>
        private int _currentPage;

        /// <summary>
        /// 一键体检按钮
        /// </summary>
        private RoundButton _healthButton;

        /// <summary>
        /// 导出体检报告按钮
        /// </summary>
        private RoundButton _healthExportButton;

        /// <summary>
        /// 复制体检结果按钮
        /// </summary>
        private RoundButton _healthCopyButton;

        /// <summary>
        /// 体检汇总条底板
        /// </summary>
        private CardPanel _healthSummaryChip;

        /// <summary>
        /// 体检汇总条文字
        /// </summary>
        private Label _healthSummaryLabel;

        /// <summary>
        /// 体检结果列表，滚动容器，每项结论占一张卡片
        /// </summary>
        private Panel _healthList;

        /// <summary>
        /// 最近一次体检的结论，导出与复制都从这里取
        /// </summary>
        private IList<HealthItem> _healthItems = new List<HealthItem>();

        /// <summary>
        /// 最近一次体检的时间，导出报告时写进报告头
        /// </summary>
        private DateTime _healthTime = DateTime.MinValue;

        /// <summary>
        /// 体检结果卡片的标题字体
        /// </summary>
        private Font _healthTitleFont;

        /// <summary>
        /// 体检是否正在执行，用来防止重复点击
        /// </summary>
        private bool _healthRunning;

        /// <summary>
        /// 检测到的 NVIDIA 显卡列表
        /// </summary>
        private List<GpuInfo> _gpus = new List<GpuInfo>();

        /// <summary>
        /// 用户选定的 ICC 文件路径
        /// </summary>
        private TextBox _iccPathBox;

        /// <summary>
        /// 一键应用 ICC 按钮
        /// </summary>
        private RoundButton _iccApplyButton;

        /// <summary>
        /// 一键恢复 ICC 按钮
        /// </summary>
        private RoundButton _iccRestoreButton;

        /// <summary>
        /// ICC 状态提示色块
        /// </summary>
        private CardPanel _iccStatusChip;

        /// <summary>
        /// ICC 状态提示文字
        /// </summary>
        private Label _iccStatusLabel;

        /// <summary>
        /// ICC 应用与还原的操作日志
        /// </summary>
        private TextBox _iccLogBox;

        /// <summary>
        /// 构造主窗口并完成三个功能区的布局
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  BuildHealthPage 去掉标题字体参数，体检页新增导出与复制两个按钮的点击挂接
        /// 2026-12-22  DeltaTweakKit项目组  页面数由三页增至四页，新增 BuildIccPage 与三个 ICC 事件挂接
        /// 2026-12-22  DeltaTweakKit项目组  标题只保留应用名；显式设置 Icon，标题栏左上角改用应用图标
        /// 2026-12-22  DeltaTweakKit项目组  布局改为「分段导航 + 卡片分区」，界面搭建拆到四个 Build 方法里，窗口尺寸改为 580x660
        /// 2026-12-22  DeltaTweakKit项目组  虚拟内存新增进度条，窗口高度加大到 528
        /// 2026-12-22  DeltaTweakKit项目组  说明列改为按实测文字宽度定位；新增虚拟内存行与排除进程按钮，窗口高度加大到 500
        /// 2026-12-22  DeltaTweakKit项目组  内存清理项改为单列并显示说明文字，窗口高度加大到 478
        /// 2026-12-22  DeltaTweakKit项目组  新增 DPI 感知后的缩放设置（AutoScaleMode.Dpi，基准 96）
        /// 2026-12-22  DeltaTweakKit项目组  三个功能区改为标签页布局，窗口高度固定为容纳最高一页
        /// 2026-12-22  DeltaTweakKit项目组  新增系统体检区，窗口高度改为按屏幕可用高度自适应
        /// </remarks>
        public MainForm()
        {
            Text = "DeltaTweakKit";
            Icon = Theme.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.CreateFont(9F, FontStyle.Regular);
            BackColor = Theme.Background;

            // 声明 DPI 感知后由程序自己按缩放比例放大控件；基准固定 96 DPI，
            // 避免按字体度量推算缩放比例导致绝对坐标布局跑偏
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);

            // 宽度 580 = 552 的卡片加左右各 14 的留白；高度 660 = 60 的导航栏加 600 的页面区
            ClientSize = new Size(580, 660);

            var titleFont = Theme.CreateFont(10F, FontStyle.Bold);
            _navButtons = new RoundButton[4];
            _pages = new Panel[4];

            BuildNavigation();
            BuildSpoofPage(titleFont);
            BuildMemoryPage(titleFont);
            BuildHealthPage();
            BuildIccPage(titleFont);

            _spoofButton.Click += OnSpoof;
            _restoreButton.Click += OnRestore;
            _cleanButton.Click += OnCleanMemory;
            _excludeButton.Click += OnExcludeClick;
            _healthButton.Click += OnHealthCheck;
            _healthExportButton.Click += OnExportHealth;
            _healthCopyButton.Click += OnCopyHealth;
            _iccApplyButton.Click += OnApplyIcc;
            _iccRestoreButton.Click += OnRestoreIcc;

            ShowPage(0);

            _excludedProcesses = LoadExclusions();

            RefreshState();
            RefreshMemoryInfo();
            RefreshIccState();

            _memTimer = new Timer();
            _memTimer.Interval = MemoryRefreshMs;
            _memTimer.Tick += OnMemoryTick;
            _memTimer.Start();
        }

        /// <summary>
        /// 搭建顶部分段导航：四个按钮平分整行宽度，选中项用主色填充
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  页签由三个增至四个，按钮宽度与间距随之重算
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，替代 TabControl
        /// </remarks>
        private void BuildNavigation()
        {
            var nav = new Panel();
            nav.Location = new Point(14, 12);
            nav.Size = new Size(552, 36);
            nav.BackColor = Theme.Background;

            // 四个按钮各宽 132、间隔 8，合计 4*132 + 3*8 = 552，正好填满导航条
            string[] titles = new string[] { "内存清理", "显卡型号伪装", "系统体检", "ICC 滤镜" };
            for (int i = 0; i < titles.Length; i++)
            {
                var button = new RoundButton();
                button.Name = "nav" + i;
                button.Text = titles[i];
                button.Location = new Point(i * 140, 0);
                button.Size = new Size(132, 36);
                Theme.StyleNavButton(button);

                // C# 5 的循环变量在闭包里是共享的，必须先拷一份，否则四个按钮都会切到最后一页
                int index = i;
                button.Click += delegate(object sender, EventArgs e) { ShowPage(index); };

                _navButtons[i] = button;
                nav.Controls.Add(button);
            }

            Controls.Add(nav);
        }

        /// <summary>
        /// 切换到指定页面，并同步页签按钮的选中态
        /// </summary>
        /// <param name="index">页面下标，0 内存清理、1 显卡型号伪装、2 系统体检、3 ICC 滤镜</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-23  DeltaTweakKit项目组  记录当前页面下标供定时刷新器判断；切到内存页时立即刷一次
        /// 2026-12-23  DeltaTweakKit项目组  内存清理页挪到首位，下标说明随之调整
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，页面下标说明补上第四页
        /// </remarks>
        private void ShowPage(int index)
        {
            _currentPage = index;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visible = i == index;
                Theme.SetNavActive(_navButtons[i], i == index);
            }

            // 定时器最多要等一个间隔才刷新，切页时先补一次，免得刚切过来看到的是旧数字
            if (index == MemoryPageIndex) RefreshMemoryInfo();
        }

        /// <summary>
        /// 新建一个功能页面并挂到窗口上
        /// </summary>
        /// <param name="index">页面下标，同时作为控件 Name 的一部分</param>
        /// <returns>页面面板，调用方继续往里放卡片</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private Panel CreatePage(int index)
        {
            var page = new Panel();
            page.Name = "page" + index;
            page.Location = new Point(0, 60);
            page.Size = new Size(580, 600);
            page.BackColor = Theme.Background;
            _pages[index] = page;
            Controls.Add(page);
            return page;
        }

        /// <summary>
        /// 生成卡片左上角的标题文字
        /// </summary>
        /// <param name="text">标题文本</param>
        /// <param name="font">标题字体</param>
        /// <returns>标题标签</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static Label CreateCardTitle(string text, Font font)
        {
            var label = new Label();
            label.Text = text;
            label.Font = font;
            label.ForeColor = Theme.Text;
            label.Location = new Point(14, 12);
            label.AutoSize = true;
            return label;
        }

        /// <summary>
        /// 把输入控件包进一张浅色圆角底板里
        /// </summary>
        /// <param name="inner">要包裹的控件，会被设为填满整块底板</param>
        /// <param name="location">底板在卡片里的位置</param>
        /// <param name="size">底板尺寸</param>
        /// <returns>底板，调用方负责加到卡片上</returns>
        /// <remarks>
        /// 文本框自带的边框改不了颜色，所以边框交给外层底板画，文本框本身去掉边框
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static CardPanel CreateField(Control inner, Point location, Size size)
        {
            var field = new CardPanel();
            field.Location = location;
            field.Size = size;
            field.FillColor = Theme.FieldFill;
            field.BorderColor = Theme.FieldBorder;
            field.CornerRadius = 6;
            field.Padding = new Padding(8);
            inner.Dock = DockStyle.Fill;
            field.Controls.Add(inner);
            return field;
        }

        /// <summary>
        /// 搭建「显卡型号伪装」页面：当前显卡、伪装设置、操作日志三张卡片
        /// </summary>
        /// <param name="titleFont">卡片标题字体</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，由构造函数里的标签页布局拆出
        /// </remarks>
        private void BuildSpoofPage(Font titleFont)
        {
            Panel page = CreatePage(1);

            var gpuCard = new CardPanel();
            gpuCard.Location = new Point(14, 0);
            gpuCard.Size = new Size(552, 120);
            gpuCard.Controls.Add(CreateCardTitle("当前显卡", titleFont));

            var gpuLabel = new Label();
            gpuLabel.Text = "检测到显卡：";
            gpuLabel.Location = new Point(14, 46);
            gpuLabel.AutoSize = true;
            gpuLabel.ForeColor = Theme.Text;
            gpuCard.Controls.Add(gpuLabel);

            _gpuCombo = new ComboBox();
            _gpuCombo.Location = new Point(104, 42);
            _gpuCombo.Width = 434;
            _gpuCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            Theme.StyleCombo(_gpuCombo);
            gpuCard.Controls.Add(_gpuCombo);

            _statusChip = new CardPanel();
            _statusChip.Location = new Point(14, 78);
            _statusChip.Size = new Size(524, 28);
            _statusChip.BorderWidth = 0;
            _statusChip.CornerRadius = 6;
            _statusChip.FillColor = Theme.SuccessSoft;

            _statusLabel = new Label();
            _statusLabel.Location = new Point(12, 5);
            _statusLabel.AutoSize = true;
            _statusLabel.ForeColor = Theme.Success;
            _statusChip.Controls.Add(_statusLabel);
            gpuCard.Controls.Add(_statusChip);

            page.Controls.Add(gpuCard);

            var spoofCard = new CardPanel();
            spoofCard.Location = new Point(14, 132);
            spoofCard.Size = new Size(552, 178);
            spoofCard.Controls.Add(CreateCardTitle("伪装设置", titleFont));

            var targetLabel = new Label();
            targetLabel.Text = "伪装目标：";
            targetLabel.Location = new Point(14, 46);
            targetLabel.AutoSize = true;
            targetLabel.ForeColor = Theme.Text;
            spoofCard.Controls.Add(targetLabel);

            _targetCombo = new ComboBox();
            _targetCombo.Location = new Point(104, 42);
            _targetCombo.Width = 434;
            _targetCombo.DropDownStyle = ComboBoxStyle.DropDownList;
            _targetCombo.Items.AddRange(Targets);
            _targetCombo.SelectedIndex = 1;
            Theme.StyleCombo(_targetCombo);
            spoofCard.Controls.Add(_targetCombo);

            _spoofButton = new RoundButton();
            _spoofButton.Text = "一键伪装";
            _spoofButton.Location = new Point(14, 84);
            _spoofButton.Size = new Size(160, 36);
            Theme.StylePrimaryButton(_spoofButton);
            spoofCard.Controls.Add(_spoofButton);

            _restoreButton = new RoundButton();
            _restoreButton.Text = "一键恢复";
            _restoreButton.Location = new Point(186, 84);
            _restoreButton.Size = new Size(160, 36);
            Theme.StyleGhostButton(_restoreButton);
            spoofCard.Controls.Add(_restoreButton);

            var hint = new Label();
            hint.Location = new Point(14, 132);
            hint.Size = new Size(524, 24);
            hint.ForeColor = Theme.TextSub;
            hint.Text = "修改后需重启电脑生效。伪装前自动备份原始型号到 backup.json。";
            spoofCard.Controls.Add(hint);

            page.Controls.Add(spoofCard);

            var logCard = new CardPanel();
            logCard.Location = new Point(14, 322);
            logCard.Size = new Size(552, 264);
            logCard.Controls.Add(CreateCardTitle("操作日志", titleFont));

            _logBox = new TextBox();
            _logBox.Multiline = true;
            _logBox.ReadOnly = true;
            _logBox.ScrollBars = ScrollBars.Vertical;
            Theme.StyleTextBox(_logBox);
            logCard.Controls.Add(CreateField(_logBox, new Point(14, 40), new Size(524, 210)));

            page.Controls.Add(logCard);
        }

        /// <summary>
        /// 搭建「内存清理」页面：清理项、内存占用、清理结果三张卡片外加两个按钮
        /// </summary>
        /// <param name="titleFont">卡片标题字体</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，由构造函数里的标签页布局拆出
        /// </remarks>
        private void BuildMemoryPage(Font titleFont)
        {
            Panel page = CreatePage(0);

            var cleanCard = new CardPanel();
            cleanCard.Location = new Point(14, 0);
            cleanCard.Size = new Size(552, 244);
            cleanCard.Controls.Add(CreateCardTitle("清理项", titleFont));

            var memHint = new Label();
            memHint.Text = "清理后几秒内程序可能变慢，属正常现象；不会丢失数据。";
            memHint.Location = new Point(14, 38);
            memHint.AutoSize = true;
            memHint.ForeColor = Theme.TextSub;
            cleanCard.Controls.Add(memHint);

            IList<MemoryArea> areas = MemoryOps.AllAreas();

            // 说明列跟着最宽的名称走：固定列位置会让「备用列表（低优先级）」这类长名称盖住说明首字。
            // 控件加入父容器前尺寸还没定，所以按文字实测宽度推算勾选框右边界（方块与文字间距约 20 像素）
            int descLeft = 14;
            foreach (var area in areas)
            {
                int right = 14 + 20 + TextRenderer.MeasureText(MemoryOps.GetAreaName(area), Font).Width;
                if (right > descLeft) descLeft = right;
            }
            descLeft += 12;

            for (int i = 0; i < areas.Count; i++)
            {
                var box = new CheckBox();
                box.Text = MemoryOps.GetAreaName(areas[i]);
                box.AutoSize = true;
                box.Checked = MemoryOps.IsDefaultChecked(areas[i]);
                box.Location = new Point(14, 64 + i * 24);
                box.ForeColor = Theme.Text;
                _memChecks[areas[i]] = box;
                cleanCard.Controls.Add(box);

                var desc = new Label();
                desc.Text = MemoryOps.GetAreaDescription(areas[i]);
                desc.Location = new Point(descLeft, box.Top + 2);
                desc.AutoSize = true;
                desc.ForeColor = Theme.TextSub;
                cleanCard.Controls.Add(desc);
            }

            page.Controls.Add(cleanCard);

            var usageCard = new CardPanel();
            usageCard.Location = new Point(14, 256);
            usageCard.Size = new Size(552, 126);
            usageCard.Controls.Add(CreateCardTitle("内存占用", titleFont));

            _memInfoLabel = new Label();
            _memInfoLabel.Location = new Point(14, 40);
            _memInfoLabel.Size = new Size(524, 20);
            _memInfoLabel.ForeColor = Theme.Text;
            usageCard.Controls.Add(_memInfoLabel);

            _memBar = new UsageBar();
            _memBar.Location = new Point(14, 62);
            _memBar.Size = new Size(524, 10);
            usageCard.Controls.Add(_memBar);

            _memVirtualLabel = new Label();
            _memVirtualLabel.Location = new Point(14, 82);
            _memVirtualLabel.Size = new Size(524, 20);
            _memVirtualLabel.ForeColor = Theme.Text;
            usageCard.Controls.Add(_memVirtualLabel);

            _memVirtualBar = new UsageBar();
            _memVirtualBar.Location = new Point(14, 104);
            _memVirtualBar.Size = new Size(524, 10);
            usageCard.Controls.Add(_memVirtualBar);

            page.Controls.Add(usageCard);

            _cleanButton = new RoundButton();
            _cleanButton.Text = "一键清理内存";
            _cleanButton.Location = new Point(14, 394);
            _cleanButton.Size = new Size(160, 36);
            Theme.StylePrimaryButton(_cleanButton);
            page.Controls.Add(_cleanButton);

            _excludeButton = new RoundButton();
            _excludeButton.Text = "排除进程…";
            _excludeButton.Location = new Point(186, 394);
            _excludeButton.Size = new Size(140, 36);
            Theme.StyleGhostButton(_excludeButton);
            page.Controls.Add(_excludeButton);

            var resultCard = new CardPanel();
            resultCard.Location = new Point(14, 442);
            resultCard.Size = new Size(552, 144);
            resultCard.Controls.Add(CreateCardTitle("清理结果", titleFont));

            _memResultBox = new TextBox();
            _memResultBox.Multiline = true;
            _memResultBox.ReadOnly = true;
            _memResultBox.ScrollBars = ScrollBars.Vertical;
            Theme.StyleTextBox(_memResultBox);
            resultCard.Controls.Add(CreateField(_memResultBox, new Point(14, 40), new Size(524, 90)));

            page.Controls.Add(resultCard);
        }

        /// <summary>
        /// 搭建「系统体检」页面：顶部三个按钮、汇总条与可滚动的结果卡片列表
        /// </summary>
        /// <remarks>
        /// 结果用卡片列表而不是一个多行文本框：十四项结论长短差别很大，
        /// 文本框里全靠换行读不出轻重，卡片能按等级分色并把异常项一眼挑出来
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  纯文本框改为卡片列表，新增汇总条与导出、复制按钮
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，由构造函数里的标签页布局拆出
        /// </remarks>
        private void BuildHealthPage()
        {
            Panel page = CreatePage(2);
            _healthTitleFont = Theme.CreateFont(9F, FontStyle.Bold);

            _healthButton = new RoundButton();
            _healthButton.Text = "一键体检";
            _healthButton.Location = new Point(14, 0);
            _healthButton.Size = new Size(160, 36);
            Theme.StylePrimaryButton(_healthButton);
            page.Controls.Add(_healthButton);

            _healthExportButton = new RoundButton();
            _healthExportButton.Text = "导出报告";
            _healthExportButton.Location = new Point(186, 0);
            _healthExportButton.Size = new Size(120, 36);
            _healthExportButton.Enabled = false;
            Theme.StyleGhostButton(_healthExportButton);
            page.Controls.Add(_healthExportButton);

            _healthCopyButton = new RoundButton();
            _healthCopyButton.Text = "复制结果";
            _healthCopyButton.Location = new Point(318, 0);
            _healthCopyButton.Size = new Size(120, 36);
            _healthCopyButton.Enabled = false;
            Theme.StyleGhostButton(_healthCopyButton);
            page.Controls.Add(_healthCopyButton);

            _healthSummaryChip = new CardPanel();
            _healthSummaryChip.Location = new Point(14, 44);
            _healthSummaryChip.Size = new Size(552, 30);
            _healthSummaryChip.FillColor = Theme.FieldFill;
            _healthSummaryChip.BorderColor = Theme.FieldBorder;
            _healthSummaryChip.CornerRadius = 6;

            _healthSummaryLabel = new Label();
            _healthSummaryLabel.Location = new Point(12, 7);
            _healthSummaryLabel.AutoSize = true;
            _healthSummaryLabel.ForeColor = Theme.TextSub;
            _healthSummaryLabel.Text = "还没有体检结果。体检只读取信息，不修改任何设置。";
            _healthSummaryChip.Controls.Add(_healthSummaryLabel);

            page.Controls.Add(_healthSummaryChip);

            _healthList = new Panel();
            _healthList.Location = new Point(14, 82);
            _healthList.Size = new Size(552, 504);
            _healthList.BackColor = Theme.Background;
            _healthList.AutoScroll = true;
            page.Controls.Add(_healthList);

            ShowHealthHint();
        }

        /// <summary>
        /// 清空结果列表
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void ClearHealthRows()
        {
            _healthList.Controls.Clear();
        }

        /// <summary>
        /// 在空列表上显示一句引导文字
        /// </summary>
        /// <remarks>
        /// 只在页面搭好时放一次：体检开始前清空列表后不再补，
        /// 否则引导文字会顶在第一张卡片上面
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void ShowHealthHint()
        {
            var hint = new Label();
            hint.Text = "点「一键体检」开始检测。";
            hint.Location = new Point(4, 8);
            hint.AutoSize = true;
            hint.ForeColor = Theme.TextSub;
            _healthList.Controls.Add(hint);
        }

        /// <summary>
        /// 在结果列表末尾追加一张结论卡片
        /// </summary>
        /// <param name="item">一项体检结论</param>
        /// <remarks>
        /// 正文高度按实测文字宽度折行算出来再定卡片高度：
        /// 结论长短从一行到三四行都有，写死高度要么截断要么留大片空白
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  正常档底色由 FieldFill 改为 Card 并补描边，正常与无法检测两档的卡片边界才分得出来
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void AppendHealthRow(HealthItem item)
        {
            const int rowWidth = 528;
            const int textLeft = 34;
            const int textWidth = rowWidth - textLeft - 14;

            Color dot = item.Level == HealthLevel.Ok ? Theme.Success
                : (item.Level == HealthLevel.Warn ? Theme.Warning : Theme.TextSub);
            Color fill = item.Level == HealthLevel.Ok ? Theme.Card
                : (item.Level == HealthLevel.Warn ? Theme.WarningSoft : Theme.GhostFill);
            // 正常与无法检测两档的底色都很浅，只靠底色和页面分不开，补一圈描边；
            // 异常档的橙底本身够显眼，描边取同色免得再压一道边
            Color border = item.Level == HealthLevel.Warn ? Theme.WarningSoft : Theme.FieldBorder;

            var textLabel = new Label();
            textLabel.Text = item.Text;
            textLabel.ForeColor = Theme.Text;
            textLabel.Location = new Point(textLeft, 30);
            textLabel.Size = new Size(textWidth,
                TextRenderer.MeasureText(item.Text, Font, new Size(textWidth, int.MaxValue),
                    TextFormatFlags.WordBreak).Height);

            var titleLabel = new Label();
            titleLabel.Text = item.Title;
            titleLabel.Font = _healthTitleFont;
            titleLabel.ForeColor = Theme.Text;
            titleLabel.Location = new Point(textLeft, 8);
            titleLabel.AutoSize = true;

            var dotLabel = new Label();
            dotLabel.Text = "●";
            dotLabel.ForeColor = dot;
            dotLabel.Location = new Point(14, 8);
            dotLabel.AutoSize = true;

            int top = 0;
            if (_healthList.Controls.Count > 0)
                top = _healthList.Controls[_healthList.Controls.Count - 1].Bottom + 8;

            var row = new CardPanel();
            row.Location = new Point(0, top);
            row.Size = new Size(rowWidth, textLabel.Bottom + 12);
            row.FillColor = fill;
            row.BorderColor = border;
            row.BorderWidth = 1;
            row.CornerRadius = 6;
            row.Controls.Add(dotLabel);
            row.Controls.Add(titleLabel);
            row.Controls.Add(textLabel);

            _healthList.Controls.Add(row);
        }

        /// <summary>
        /// 按汇总计数刷新汇总条文字与配色
        /// </summary>
        /// <param name="summary">汇总计数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void SetHealthSummary(HealthSummary summary)
        {
            _healthSummaryLabel.Text = "共 " + summary.Total + " 项：正常 " + summary.Ok
                + "，异常 " + summary.Warn + "，无法检测 " + summary.Unknown + "。只读取信息，未修改任何设置。";
            _healthSummaryLabel.ForeColor = summary.Warn > 0 ? Theme.Warning : Theme.Success;
            _healthSummaryChip.FillColor = summary.Warn > 0 ? Theme.WarningSoft : Theme.SuccessSoft;
            _healthSummaryChip.Invalidate();
        }

        /// <summary>
        /// 搭建「ICC 滤镜」页面：当前色彩配置、ICC 滤镜、操作日志三张卡片
        /// </summary>
        /// <param name="titleFont">卡片标题字体</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，界面结构对齐伪装页的卡片式布局
        /// </remarks>
        private void BuildIccPage(Font titleFont)
        {
            Panel page = CreatePage(3);

            var stateCard = new CardPanel();
            stateCard.Location = new Point(14, 0);
            stateCard.Size = new Size(552, 92);
            stateCard.Controls.Add(CreateCardTitle("当前色彩配置", titleFont));

            _iccStatusChip = new CardPanel();
            _iccStatusChip.Location = new Point(14, 40);
            _iccStatusChip.Size = new Size(524, 28);
            _iccStatusChip.BorderWidth = 0;
            _iccStatusChip.CornerRadius = 6;
            _iccStatusChip.FillColor = Theme.SuccessSoft;

            _iccStatusLabel = new Label();
            _iccStatusLabel.Location = new Point(12, 5);
            _iccStatusLabel.AutoSize = true;
            _iccStatusLabel.ForeColor = Theme.Success;
            _iccStatusChip.Controls.Add(_iccStatusLabel);
            stateCard.Controls.Add(_iccStatusChip);

            page.Controls.Add(stateCard);

            var iccCard = new CardPanel();
            iccCard.Location = new Point(14, 104);
            iccCard.Size = new Size(552, 186);
            iccCard.Controls.Add(CreateCardTitle("ICC 滤镜", titleFont));

            var fileLabel = new Label();
            fileLabel.Text = "配置文件：";
            fileLabel.Location = new Point(14, 46);
            fileLabel.AutoSize = true;
            fileLabel.ForeColor = Theme.Text;
            iccCard.Controls.Add(fileLabel);

            _iccPathBox = new TextBox();
            _iccPathBox.Location = new Point(104, 42);
            _iccPathBox.Width = 434;
            Theme.StyleTextBox(_iccPathBox);
            iccCard.Controls.Add(_iccPathBox);

            var browseButton = new RoundButton();
            browseButton.Text = "浏览…";
            browseButton.Location = new Point(14, 84);
            browseButton.Size = new Size(110, 36);
            Theme.StyleGhostButton(browseButton);
            browseButton.Click += OnBrowseIcc;
            iccCard.Controls.Add(browseButton);

            _iccApplyButton = new RoundButton();
            _iccApplyButton.Text = "一键应用";
            _iccApplyButton.Location = new Point(136, 84);
            _iccApplyButton.Size = new Size(160, 36);
            Theme.StylePrimaryButton(_iccApplyButton);
            iccCard.Controls.Add(_iccApplyButton);

            _iccRestoreButton = new RoundButton();
            _iccRestoreButton.Text = "一键恢复";
            _iccRestoreButton.Location = new Point(308, 84);
            _iccRestoreButton.Size = new Size(160, 36);
            Theme.StyleGhostButton(_iccRestoreButton);
            iccCard.Controls.Add(_iccRestoreButton);

            var hint = new Label();
            hint.Location = new Point(14, 132);
            hint.Size = new Size(524, 40);
            hint.ForeColor = Theme.TextSub;
            hint.Text = "应用后屏幕立即变色；全局生效，不影响帧数。\n"
                + "恢复会改回应用前的配置；ICC 文件不会随程序分发，需要自行准备。";
            iccCard.Controls.Add(hint);

            page.Controls.Add(iccCard);

            var logCard = new CardPanel();
            logCard.Location = new Point(14, 302);
            logCard.Size = new Size(552, 284);
            logCard.Controls.Add(CreateCardTitle("操作日志", titleFont));

            _iccLogBox = new TextBox();
            _iccLogBox.Multiline = true;
            _iccLogBox.ReadOnly = true;
            _iccLogBox.ScrollBars = ScrollBars.Vertical;
            Theme.StyleTextBox(_iccLogBox);
            logCard.Controls.Add(CreateField(_iccLogBox, new Point(14, 40), new Size(524, 230)));

            page.Controls.Add(logCard);
        }

        /// <summary>
        /// 更新 ICC 状态提示的文字与配色
        /// </summary>
        /// <param name="text">状态文本</param>
        /// <param name="textColor">文字颜色</param>
        /// <param name="chipColor">色块衬底颜色</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，与 SetStatus 同构
        /// </remarks>
        private void SetIccStatus(string text, Color textColor, Color chipColor)
        {
            _iccStatusLabel.Text = text;
            _iccStatusLabel.ForeColor = textColor;
            _iccStatusChip.FillColor = chipColor;
        }

        /// <summary>
        /// 往 ICC 操作日志里追加一行带时间戳的记录
        /// </summary>
        /// <param name="msg">日志内容</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，与 Log 同构
        /// </remarks>
        private void IccLog(string msg)
        {
            _iccLogBox.AppendText(DateTime.Now.ToString("HH:mm:ss") + "  " + msg + Environment.NewLine);
        }

        /// <summary>
        /// 读回主显示器当前的默认 ICC 配置与备份状态，刷新状态提示
        /// </summary>
        /// <remarks>
        /// 有备份文件就以备份为准显示「已应用」：备份存在说明本工具写过配置，
        /// 此时即使读回的默认配置不是我们写的，也不能当成未修改
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  改为读 WCS 默认配置：屏幕 DC 上的值实测恒为 sRGB，拿它展示会误导
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，从 git 历史恢复并改用主题配色
        /// </remarks>
        private void RefreshIccState()
        {
            if (File.Exists(IccBackupPath))
            {
                try
                {
                    var b = IccBackupStore.Load(IccBackupPath);
                    string prev = string.IsNullOrEmpty(b.PreviousEffective)
                        ? "无" : Path.GetFileName(b.PreviousEffective);
                    SetIccStatus("已由本工具应用: " + b.AppliedProfile + "（原始: " + prev + "）",
                        Theme.Warning, Theme.WarningSoft);
                }
                catch (Exception)
                {
                    // 备份读不出来时不能按「未修改」处理，否则用户会重复应用把原始配置覆盖掉
                    SetIccStatus("存在 ICC 备份但读取失败，请勿重复应用", Theme.Danger, Theme.DangerSoft);
                }
                return;
            }

            string current;
            int err;
            if (IccOps.TryGetCurrentDefault(out current, out err) && current.Length > 0)
                SetIccStatus("当前默认 ICC: " + current + "（未修改）",
                    Theme.Success, Theme.SuccessSoft);
            else if (err == 2)
                SetIccStatus("当前未设置默认 ICC（系统按 sRGB 输出）", Theme.Success, Theme.SuccessSoft);
            else
                SetIccStatus("读取当前 ICC 失败（错误码 " + err + "）", Theme.Danger, Theme.DangerSoft);
        }

        /// <summary>
        /// 弹出文件选择框，把选中的 ICC 文件路径填进路径框
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void OnBrowseIcc(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Filter = "ICC 配置文件 (*.icc;*.icm)|*.icc;*.icm";
                dlg.Title = "选择 ICC 配置文件";
                if (dlg.ShowDialog() == DialogResult.OK) _iccPathBox.Text = dlg.FileName;
            }
        }

        /// <summary>
        /// 安装选定的 ICC 文件并设为显示器默认配置，失败时提示并清理备份
        /// </summary>
        /// <remarks>
        /// 应用成功后会重新落盘备份：Apply 会回填实际生效的设备名与范围，
        /// 不重存的话恢复时拿不到正确信息
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  设备检查改用显示器 PnP ID，失败后的残留判断改查 WCS 默认配置
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，从 git 历史恢复并改用主题配色与独立日志
        /// </remarks>
        private void OnApplyIcc(object sender, EventArgs e)
        {
            string guard = IccGuards.CheckCanApply(IccBackupPath);
            if (guard != null) { IccLog(guard); MessageBox.Show(guard, "无法应用", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            string path = _iccPathBox.Text.Trim();
            if (path.Length == 0 || !File.Exists(path))
            {
                string msg = "请先选择有效的 .icc / .icm 文件。";
                IccLog(msg);
                MessageBox.Show(msg, "无法应用", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string device = IccOps.PrimaryMonitorId();
            if (device.Length == 0 || IccOps.PrimaryDisplayName().Length == 0)
            {
                string msg = "未找到主显示器，无法应用 ICC 滤镜（常见于虚拟显示器或无物理显示器的电脑）。";
                IccLog(msg);
                MessageBox.Show(msg, "无法应用", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show(IccWarningText, "确认应用 ICC", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK)
                return;

            try
            {
                var backup = IccOps.CreateBackup(device, path);
                IccBackupStore.Save(IccBackupPath, backup);
                IccLog("原始生效 ICC 已备份: " + (string.IsNullOrEmpty(backup.PreviousEffective)
                    ? "无" : Path.GetFileName(backup.PreviousEffective)));

                IccOps.Apply(backup, path);
                IccBackupStore.Save(IccBackupPath, backup);
                IccLog("已应用 ICC: " + backup.AppliedProfile + "（设备: " + backup.DeviceName + "）");

                MessageBox.Show("ICC 已应用并已生效。\n游戏已开请重开游戏。", "完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                IccLog("应用 ICC 失败: " + ex.Message);
                bool stillApplied = IccOps.IsCurrentDefault(Path.GetFileName(path));
                if (!stillApplied && File.Exists(IccBackupPath)) File.Delete(IccBackupPath);
                string msg = "应用 ICC 失败: " + ex.Message;
                if (stillApplied) msg += "\n\n该配置文件仍是默认配置，请点「一键恢复」还原。";
                MessageBox.Show(msg, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            RefreshIccState();
        }

        /// <summary>
        /// 把显示器配置改回应用前的样子，校验通过后删除备份文件
        /// </summary>
        /// <remarks>
        /// 只有校验确认已不在生效才删备份：Restore 抛异常时保留备份，
        /// 用户才能重试或照着提示手动改回
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本，从 git 历史恢复并改用主题配色与独立日志
        /// </remarks>
        private void OnRestoreIcc(object sender, EventArgs e)
        {
            string guard = IccGuards.CheckCanRestore(IccBackupPath);
            if (guard != null) { IccLog(guard); MessageBox.Show(guard, "无法恢复", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }

            try
            {
                var backup = IccBackupStore.Load(IccBackupPath);
                IccOps.Restore(backup);
                File.Delete(IccBackupPath);
                IccLog("已恢复原始 ICC: " + (string.IsNullOrEmpty(backup.PreviousEffective)
                    ? "系统默认" : Path.GetFileName(backup.PreviousEffective)));
                MessageBox.Show("已恢复，立即生效。", "完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                IccLog("恢复 ICC 失败: " + ex.Message);
                MessageBox.Show("恢复 ICC 失败: " + ex.Message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            RefreshIccState();
        }

        /// <summary>
        /// 更新显卡状态提示的文字与配色
        /// </summary>
        /// <param name="text">状态文本</param>
        /// <param name="textColor">文字颜色</param>
        /// <param name="chipColor">色块衬底颜色</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void SetStatus(string text, Color textColor, Color chipColor)
        {
            _statusLabel.Text = text;
            _statusLabel.ForeColor = textColor;
            _statusChip.FillColor = chipColor;
        }

        /// <summary>
        /// 读取排除进程名单
        /// </summary>
        /// <returns>进程名列表；文件不存在或读取失败时返回空列表（非 null）</returns>
        /// <remarks>
        /// 名单读不出来不能拦住内存清理：排除只是少清几个进程，清理本身照常可用
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private IList<string> LoadExclusions()
        {
            var result = new List<string>();
            try
            {
                if (!File.Exists(ExcludePath)) return result;
                foreach (var line in File.ReadAllLines(ExcludePath))
                {
                    string name = line.Trim();
                    if (name.Length > 0) result.Add(name);
                }
            }
            catch (Exception ex)
            {
                Log("排除进程名单读取失败: " + ex.Message);
            }
            return result;
        }

        /// <summary>
        /// 把排除进程名单写回文件
        /// </summary>
        /// <param name="names">要保存的进程名列表</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void SaveExclusions(IList<string> names)
        {
            try
            {
                var lines = new string[names.Count];
                for (int i = 0; i < names.Count; i++) lines[i] = names[i];
                File.WriteAllLines(ExcludePath, lines);
            }
            catch (Exception ex)
            {
                Log("排除进程名单保存失败: " + ex.Message);
            }
        }

        /// <summary>
        /// 打开排除进程设置窗口，确认后保存名单
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void OnExcludeClick(object sender, EventArgs e)
        {
            using (var dialog = new ExcludeForm(_excludedProcesses))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                _excludedProcesses = dialog.GetExcluded();
            }
            SaveExclusions(_excludedProcesses);
            Log("排除进程名单已更新，共 " + _excludedProcesses.Count + " 个。");
        }

        /// <summary>
        /// 往操作日志里追加一行带时间的记录
        /// </summary>
        /// <param name="msg">要记录的文本</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，随字段改名同步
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
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，补充参数与返回值说明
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
        /// 2026-12-22  DeltaTweakKit项目组  状态文字与配色改由 SetStatus 统一设置
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，随字段改名同步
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
                SetStatus("未检测到 NVIDIA 独立显卡，伪装功能不可用", Theme.Danger, Theme.DangerSoft);
                _spoofButton.Enabled = false;
                _restoreButton.Enabled = false;
                return;
            }
            _gpuCombo.SelectedIndex = 0;
            _spoofButton.Enabled = true;
            _restoreButton.Enabled = true;
            if (hasBackup)
            {
                string text;
                try
                {
                    var b = BackupStore.Load(BackupPath);
                    text = "⚠ 已伪装（原始型号：" + PrettyName(b.OriginalValue) + "）";
                }
                catch
                {
                    // 备份读不出来时不能让用户以为可以继续伪装，只提示风险即可
                    text = "⚠ 存在备份但读取失败，请勿重复伪装";
                }
                SetStatus(text, Theme.Warning, Theme.WarningSoft);
            }
            else
            {
                SetStatus("✅ 原始状态", Theme.Success, Theme.SuccessSoft);
            }
        }

        /// <summary>
        /// 刷新内存占用文字与进度条
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-23  DeltaTweakKit项目组  占用文字补上已用百分比，容量与占用改为两位小数
        /// 2026-12-22  DeltaTweakKit项目组  进度条换成 UsageBar，赋值方式不变
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，随字段改名同步
        /// </remarks>
        private void RefreshMemoryInfo()
        {
            var snap = MemoryOps.ReadMemory();
            _memInfoLabel.Text = "物理内存 " + MemoryOps.FormatBytes(snap.TotalBytes)
                + "　已用 " + MemoryOps.FormatBytes(snap.UsedBytes)
                + "（" + MemoryOps.FormatPercent(snap.UsedBytes, snap.TotalBytes) + "）"
                + "　可用 " + MemoryOps.FormatBytes(snap.AvailBytes);
            _memVirtualLabel.Text = "虚拟内存 " + MemoryOps.FormatBytes(snap.TotalPageFileBytes)
                + "　已用 " + MemoryOps.FormatBytes(snap.UsedPageFileBytes)
                + "（" + MemoryOps.FormatPercent(snap.UsedPageFileBytes, snap.TotalPageFileBytes) + "）"
                + "　可用 " + MemoryOps.FormatBytes(snap.AvailPageFileBytes);
            if (snap.TotalBytes > 0)
                _memBar.Value = (int)(snap.UsedBytes * 100 / snap.TotalBytes);
            if (snap.TotalPageFileBytes > 0)
                _memVirtualBar.Value = (int)(snap.UsedPageFileBytes * 100 / snap.TotalPageFileBytes);
        }

        /// <summary>
        /// 定时器到点时刷新内存占用
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 只在内存页可见时刷新：其余三页看不到这两条进度条，
        /// 白读一遍内存还会让别的页面跟着重绘
        ///
        /// 本方法变更记录：
        /// 2026-12-23  DeltaTweakKit项目组  初始版本，内存占用改为实时刷新
        /// </remarks>
        private void OnMemoryTick(object sender, EventArgs e)
        {
            if (_currentPage != MemoryPageIndex) return;
            RefreshMemoryInfo();
        }

        /// <summary>
        /// 按勾选项执行内存清理并显示逐项结果与释放量
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  无逻辑改动，随字段改名同步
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
                    var result = MemoryOps.Clean(area, _excludedProcesses);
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
        /// 执行只读系统体检，逐项把结论渲染成卡片
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 边检测边渲染：体检里有几项要跑 WMI 查询与外部进程，全部跑完可能要几秒，
        /// 逐项出卡片才能让用户看到进度，而不是盯着一个空白的列表等
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  改为流式渲染卡片列表，结果存进 _healthItems 供导出与复制使用
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void OnHealthCheck(object sender, EventArgs e)
        {
            if (_healthRunning) return;
            _healthRunning = true;
            _healthButton.Enabled = false;
            _healthExportButton.Enabled = false;
            _healthCopyButton.Enabled = false;

            _healthItems.Clear();
            ClearHealthRows();

            try
            {
                HealthCheck.RunAll(delegate(HealthItem item)
                {
                    _healthItems.Add(item);
                    AppendHealthRow(item);
                    _healthList.ScrollControlIntoView(_healthList.Controls[_healthList.Controls.Count - 1]);
                    Application.DoEvents();
                });

                _healthTime = DateTime.Now;
                SetHealthSummary(HealthCheck.Summarize(_healthItems));
                // 逐项渲染时列表跟着滚到了最后一项，体检结束后要回到开头，用户才从头读结果
                _healthList.AutoScrollPosition = new Point(0, 0);
                _healthExportButton.Enabled = true;
                _healthCopyButton.Enabled = true;
                Log("系统体检完成（只读，未修改任何设置）。");
            }
            finally
            {
                _healthRunning = false;
                _healthButton.Enabled = true;
            }
        }

        /// <summary>
        /// 把最近一次体检结果写成 exe 同目录下的 txt 报告
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 写 UTF-8 带 BOM：没有 BOM 的话记事本会按系统代码页解码，中文全变乱码
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void OnExportHealth(object sender, EventArgs e)
        {
            if (_healthItems.Count == 0) return;

            string name = "体检报告_" + _healthTime.ToString("yyyyMMdd_HHmmss") + ".txt";
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);

            try
            {
                File.WriteAllText(path, HealthCheck.FormatReport(_healthItems, _healthTime), new UTF8Encoding(true));
                Log("体检报告已导出：" + path);
                MessageBox.Show(this, "报告已保存到：\n" + path, "导出完成",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                // 程序目录不可写时（例如装在 Program Files 下）导出必然失败，只能如实告诉用户
                Log("导出体检报告失败：" + ex.Message);
                MessageBox.Show(this, "导出失败：" + ex.Message, "导出失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        /// <summary>
        /// 把最近一次体检结果复制到剪贴板
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void OnCopyHealth(object sender, EventArgs e)
        {
            if (_healthItems.Count == 0) return;

            try
            {
                Clipboard.SetText(HealthCheck.FormatReport(_healthItems, _healthTime));
                Log("体检结果已复制到剪贴板。");
            }
            catch (Exception ex)
            {
                // 剪贴板被别的程序独占时 SetText 会抛异常，此时没有替代手段，只能提示
                Log("复制体检结果失败：" + ex.Message);
                MessageBox.Show(this, "复制失败：" + ex.Message, "复制失败",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
        /// 2026-12-22  DeltaTweakKit项目组  备份补充写入值与权限快照；写入后回读校验；失败自动回滚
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
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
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
        /// 2026-12-22  DeltaTweakKit项目组  新增冲突确认与权限恢复；支持还原为删除原本不存在的值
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

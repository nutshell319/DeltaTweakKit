/// <summary>
/// 界面调色板与控件样式工具，统一窗口、卡片、按钮、输入框与文字的观感
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-22
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  新增 AppIcon，窗口标题栏改用内嵌的应用图标
/// 2026-12-22  DeltaTweakKit项目组  按钮样式改接 RoundButton，圆角改由控件自绘抗锯齿
/// 2026-12-22  DeltaTweakKit项目组  初始版本，界面美化时新增，替代各窗体里零散的默认灰色样式
/// </remarks>
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace DeltaTweakKit
{
    /// <summary>
    /// 界面配色与控件样式，纯静态方法集合，不可实例化
    /// </summary>
    /// <remarks>
    /// 颜色集中在这里而不是散落在各个窗体：CardPanel、UsageBar 这些自绘控件必须与窗体用同一套颜色，
    /// 换主题时也只需要改这一处
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  新增 AppIcon 字段与 LoadAppIcon 方法
    /// 2026-12-22  DeltaTweakKit项目组  按钮样式方法改接 RoundButton；移除 ApplyRoundedRegion，新增 ResolveBackdrop
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public static class Theme
    {
        /// <summary>
        /// 界面统一字体名。微软雅黑 UI 在中文系统上字形最稳，9 号是中文界面里最舒适的正文字号
        /// </summary>
        public const string FontName = "Microsoft YaHei UI";

        /// <summary>
        /// 应用图标，供窗口标题栏与任务栏使用；内嵌资源缺失时为 null，窗体沿用系统默认图标
        /// </summary>
        /// <remarks>
        /// 只靠 /win32icon 把图标挂到 exe 上是不够的：WinForms 窗体没显式设置 Icon 时用的是它自带的
        /// 默认窗口图标，标题栏左上角因此仍显示 WinForms 的默认图标。从内嵌资源读取才能拿到
        /// 16~256 全部尺寸的帧，标题栏与任务栏各自取最合适的一档
        /// </remarks>
        public static readonly Icon AppIcon = LoadAppIcon();

        /// <summary>
        /// 窗口与页面底色
        /// </summary>
        public static readonly Color Background = ColorTranslator.FromHtml("#f4f6fa");

        /// <summary>
        /// 卡片底色
        /// </summary>
        public static readonly Color Card = ColorTranslator.FromHtml("#ffffff");

        /// <summary>
        /// 卡片描边色
        /// </summary>
        public static readonly Color CardBorder = ColorTranslator.FromHtml("#dfe3ea");

        /// <summary>
        /// 输入框、结果框等可写字区域的底色，比卡片略深以示区分
        /// </summary>
        public static readonly Color FieldFill = ColorTranslator.FromHtml("#f7f9fc");

        /// <summary>
        /// 输入框描边色
        /// </summary>
        public static readonly Color FieldBorder = ColorTranslator.FromHtml("#e3e8f0");

        /// <summary>
        /// 主色，用于主按钮、选中的页签与进度条填充
        /// </summary>
        public static readonly Color Primary = ColorTranslator.FromHtml("#2f6fed");

        /// <summary>
        /// 主按钮悬停色
        /// </summary>
        public static readonly Color PrimaryHover = ColorTranslator.FromHtml("#4580f7");

        /// <summary>
        /// 主按钮按下色
        /// </summary>
        public static readonly Color PrimaryDown = ColorTranslator.FromHtml("#2458c9");

        /// <summary>
        /// 主按钮禁用色。扁平按钮禁用时系统只把文字变灰、底色照旧，
        /// 不换底色的话看起来仍像可点
        /// </summary>
        public static readonly Color PrimaryDisabled = ColorTranslator.FromHtml("#b9c6dc");

        /// <summary>
        /// 次按钮底色
        /// </summary>
        public static readonly Color GhostFill = ColorTranslator.FromHtml("#f1f4f9");

        /// <summary>
        /// 次按钮悬停色
        /// </summary>
        public static readonly Color GhostHover = ColorTranslator.FromHtml("#e6ebf3");

        /// <summary>
        /// 页签按钮悬停色
        /// </summary>
        public static readonly Color NavHover = ColorTranslator.FromHtml("#e9edf5");

        /// <summary>
        /// 警示色，用于已伪装、占用偏高等需要提醒但不危险的状态
        /// </summary>
        public static readonly Color Warning = ColorTranslator.FromHtml("#d9822b");

        /// <summary>
        /// 警示状态的浅色衬底
        /// </summary>
        public static readonly Color WarningSoft = ColorTranslator.FromHtml("#fdf1e3");

        /// <summary>
        /// 成功色，用于原始状态、占用正常
        /// </summary>
        public static readonly Color Success = ColorTranslator.FromHtml("#1f9d63");

        /// <summary>
        /// 成功状态的浅色衬底
        /// </summary>
        public static readonly Color SuccessSoft = ColorTranslator.FromHtml("#e8f6ef");

        /// <summary>
        /// 危险色，用于检测失败、占用过高
        /// </summary>
        public static readonly Color Danger = ColorTranslator.FromHtml("#d64550");

        /// <summary>
        /// 危险状态的浅色衬底
        /// </summary>
        public static readonly Color DangerSoft = ColorTranslator.FromHtml("#fdecec");

        /// <summary>
        /// 正文文字色
        /// </summary>
        public static readonly Color Text = ColorTranslator.FromHtml("#1c2330");

        /// <summary>
        /// 次要文字色，用于说明与注释
        /// </summary>
        public static readonly Color TextSub = ColorTranslator.FromHtml("#6b7385");

        /// <summary>
        /// 主色按钮上的文字色
        /// </summary>
        public static readonly Color TextOnPrimary = ColorTranslator.FromHtml("#ffffff");

        /// <summary>
        /// 进度条未填充部分的底色
        /// </summary>
        public static readonly Color TrackFill = ColorTranslator.FromHtml("#e8ecf3");

        /// <summary>
        /// 按指定字号与样式创建界面字体
        /// </summary>
        /// <param name="size">字号（磅），正文字号传 9</param>
        /// <param name="style">字体样式，标题传 FontStyle.Bold</param>
        /// <returns>新建的字体对象，调用方负责随窗体一起释放</returns>
        /// <remarks>
        /// 每次调用都新建字体而不是共用一个静态实例：Control 释放时可能连带释放它引用的字体，
        /// 共用静态字体会在某个窗体关闭后让其余窗体拿到已释放的字体
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static Font CreateFont(float size, FontStyle style)
        {
            return new Font(FontName, size, style);
        }

        /// <summary>
        /// 生成圆角矩形路径，供卡片、按钮与进度条共用
        /// </summary>
        /// <param name="bounds">矩形范围，圆角会画在这个范围之内</param>
        /// <param name="radius">圆角半径（像素），小于等于 0 时退化成直角矩形</param>
        /// <returns>圆角矩形路径，调用方负责释放</returns>
        /// <remarks>
        /// 半径大于边长一半时按边长一半处理，否则四段圆弧会互相重叠画出毛刺
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            int d = radius * 2;
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }

            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// 取控件背后露出的颜色，自绘控件把圆角之外的部分铺成这个颜色
        /// </summary>
        /// <param name="control">要取背景的控件，父容器需已挂上</param>
        /// <returns>父容器的底色；父容器不存在或底色带透明度时返回窗口底色</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static Color ResolveBackdrop(Control control)
        {
            Control parent = control.Parent;
            if (parent != null && parent.BackColor.A == 255) return parent.BackColor;
            return Background;
        }

        /// <summary>
        /// 把按钮做成主按钮：主色填充、白字、无描边
        /// </summary>
        /// <param name="button">要设置样式的按钮，尺寸需已确定</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  改接 RoundButton，状态配色交给控件自己处理
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static void StylePrimaryButton(RoundButton button)
        {
            button.NormalColor = Primary;
            button.HoverColor = PrimaryHover;
            button.DownColor = PrimaryDown;
            button.DisabledColor = PrimaryDisabled;
            button.TextColor = TextOnPrimary;
            button.DisabledTextColor = TextOnPrimary;
            button.BorderWidth = 0;
            button.CornerRadius = 6;
        }

        /// <summary>
        /// 把按钮做成次按钮：浅灰填充、深色字、浅色描边
        /// </summary>
        /// <param name="button">要设置样式的按钮，尺寸需已确定</param>
        /// <remarks>
        /// 次按钮可能放在卡片里也可能直接放在页面底色上，两种底色都很浅，
        /// 只靠填充色区分不开，所以补一圈描边
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  改接 RoundButton
        /// 2026-12-22  DeltaTweakKit项目组  补一圈浅色描边，直接放在页面底色上时也能看出是按钮
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static void StyleGhostButton(RoundButton button)
        {
            button.NormalColor = GhostFill;
            button.HoverColor = GhostHover;
            button.DownColor = GhostHover;
            button.DisabledColor = GhostFill;
            button.TextColor = Text;
            button.DisabledTextColor = TextSub;
            button.BorderColor = CardBorder;
            button.BorderWidth = 1;
            button.CornerRadius = 6;
        }

        /// <summary>
        /// 把按钮做成页签按钮（未选中态）
        /// </summary>
        /// <param name="button">要设置样式的按钮，尺寸需已确定</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  改接 RoundButton
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static void StyleNavButton(RoundButton button)
        {
            button.BorderWidth = 0;
            button.CornerRadius = 6;
            SetNavActive(button, false);
        }

        /// <summary>
        /// 切换页签按钮的选中态
        /// </summary>
        /// <param name="button">页签按钮</param>
        /// <param name="active">true 表示当前页，false 表示非当前页</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  改接 RoundButton 并主动触发重绘
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static void SetNavActive(RoundButton button, bool active)
        {
            button.NormalColor = active ? Primary : Background;
            button.HoverColor = active ? PrimaryHover : NavHover;
            button.DownColor = active ? PrimaryDown : NavHover;
            button.DisabledColor = Background;
            button.TextColor = active ? TextOnPrimary : TextSub;
            button.DisabledTextColor = TextSub;
            button.Invalidate();
        }

        /// <summary>
        /// 把文本框做成无边框输入区，由外层卡片负责描边
        /// </summary>
        /// <param name="box">要设置样式的文本框</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static void StyleTextBox(TextBox box)
        {
            box.BorderStyle = BorderStyle.None;
            box.BackColor = FieldFill;
            box.ForeColor = Text;
        }

        /// <summary>
        /// 统一下拉框的底色与文字色
        /// </summary>
        /// <param name="combo">要设置样式的下拉框</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static void StyleCombo(ComboBox combo)
        {
            combo.FlatStyle = FlatStyle.Flat;
            combo.BackColor = FieldFill;
            combo.ForeColor = Text;
        }

        /// <summary>
        /// 按占用比例取进度条填充色
        /// </summary>
        /// <param name="percent">占用百分比，0~100</param>
        /// <returns>低于 75% 返回主色，75%~89% 返回警示色，90% 及以上返回危险色</returns>
        /// <remarks>
        /// 阈值取 75% 与 90%：内存占到这个比例时用户才会真正感到卡顿，更早变色只会让提醒失去意义
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public static Color UsageColor(int percent)
        {
            if (percent >= 90) return Danger;
            if (percent >= 75) return Warning;
            return Primary;
        }

        /// <summary>
        /// 从内嵌资源读取应用图标
        /// </summary>
        /// <returns>图标对象；资源缺失时返回 null</returns>
        /// <remarks>
        /// Icon 会一直持有传入的流直到自身被释放，所以这里不能关闭流；
        /// 图标是应用级对象，随进程结束一起释放，不需要显式 Dispose
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private static Icon LoadAppIcon()
        {
            Stream stream = typeof(Theme).Assembly.GetManifestResourceStream("DeltaTweakKit.app.ico");
            if (stream == null) return null;
            return new Icon(stream);
        }
    }
}

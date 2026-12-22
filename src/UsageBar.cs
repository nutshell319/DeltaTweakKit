/// <summary>
/// 占用率进度条：自绘的圆角进度条，按占用比例自动换色
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-22
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  初始版本，界面美化时新增，替换系统默认的分段进度条
/// </remarks>
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DeltaTweakKit
{
    /// <summary>
    /// 圆角进度条控件，用法与 ProgressBar 相同但外观跟随主题配色
    /// </summary>
    /// <remarks>
    /// 系统 ProgressBar 的填充色与形状由视觉样式决定，改不了颜色也画不出圆角，
    /// 所以整条自己画；占用偏高时换成警示色，不依赖额外提示文字
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class UsageBar : Control
    {
        /// <summary>
        /// 当前占用百分比
        /// </summary>
        private int _value;

        /// <summary>
        /// 构造进度条并开启双缓冲
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public UsageBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
            Height = 10;
            TabStop = false;
        }

        /// <summary>
        /// 占用百分比，0~100，超出范围按边界截断
        /// </summary>
        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = value < 0 ? 0 : (value > 100 ? 100 : value);
                if (clamped == _value) return;
                _value = clamped;
                Invalidate();
            }
        }

        /// <summary>
        /// 不单独铺底色，底色与进度条一起在 OnPaint 里画
        /// </summary>
        /// <param name="e">绘制参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        /// <summary>
        /// 画出轨道与填充部分
        /// </summary>
        /// <param name="e">绘制参数</param>
        /// <remarks>
        /// 填充宽度不足一个条高时按一个条高画：再窄的圆角矩形会被压成竖线，看不出是进度
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  底色改取父容器颜色，卡片换成非白色填充时也不会露底
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.ResolveBackdrop(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int trackWidth = Width - 1;
            int trackHeight = Height - 1;
            if (trackWidth <= 0 || trackHeight <= 0) return;

            int radius = trackHeight / 2;
            using (var path = Theme.CreateRoundedPath(new Rectangle(0, 0, trackWidth, trackHeight), radius))
            using (var brush = new SolidBrush(Theme.TrackFill))
            {
                g.FillPath(brush, path);
            }

            if (_value <= 0) return;

            int fillWidth = trackWidth * _value / 100;
            if (fillWidth < trackHeight) fillWidth = trackHeight;
            if (fillWidth > trackWidth) fillWidth = trackWidth;

            using (var path = Theme.CreateRoundedPath(new Rectangle(0, 0, fillWidth, trackHeight), radius))
            using (var brush = new SolidBrush(Theme.UsageColor(_value)))
            {
                g.FillPath(brush, path);
            }
        }
    }
}

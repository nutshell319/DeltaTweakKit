/// <summary>
/// 圆角按钮：自绘圆角底色与描边，替代 Region 裁剪
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-22
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  初始版本，替换用 Region 裁圆角的扁平按钮
/// </remarks>
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DeltaTweakKit
{
    /// <summary>
    /// 圆角按钮，继承 Button 所以点击、键盘激活与 DialogResult 行为都和普通按钮一致
    /// </summary>
    /// <remarks>
    /// 不用 Region 裁圆角：Region 是按像素硬裁的，斜边会出锯齿，
    /// 这里改为整块自绘，圆角边缘由 GDI+ 抗锯齿；圆角之外的部分铺成父容器的底色
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class RoundButton : Button
    {
        /// <summary>
        /// 鼠标是否悬停在按钮上
        /// </summary>
        private bool _hovering;

        /// <summary>
        /// 鼠标左键是否按在按钮上
        /// </summary>
        private bool _pressing;

        /// <summary>
        /// 构造按钮并开启双缓冲
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public RoundButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.Opaque
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
            CornerRadius = 6;
            BorderWidth = 0;
            NormalColor = Theme.Primary;
            HoverColor = Theme.PrimaryHover;
            DownColor = Theme.PrimaryDown;
            DisabledColor = Theme.PrimaryDisabled;
            TextColor = Theme.TextOnPrimary;
            DisabledTextColor = Theme.TextOnPrimary;
            BorderColor = Theme.CardBorder;
        }

        /// <summary>
        /// 常态底色
        /// </summary>
        public Color NormalColor { get; set; }

        /// <summary>
        /// 鼠标悬停时的底色
        /// </summary>
        public Color HoverColor { get; set; }

        /// <summary>
        /// 按下时的底色
        /// </summary>
        public Color DownColor { get; set; }

        /// <summary>
        /// 禁用时的底色
        /// </summary>
        public Color DisabledColor { get; set; }

        /// <summary>
        /// 常态文字色
        /// </summary>
        public Color TextColor { get; set; }

        /// <summary>
        /// 禁用时的文字色
        /// </summary>
        public Color DisabledTextColor { get; set; }

        /// <summary>
        /// 描边色，BorderWidth 为 0 时不起作用
        /// </summary>
        public Color BorderColor { get; set; }

        /// <summary>
        /// 描边粗细（像素），0 表示不描边
        /// </summary>
        public int BorderWidth { get; set; }

        /// <summary>
        /// 圆角半径（像素）
        /// </summary>
        public int CornerRadius { get; set; }

        /// <summary>
        /// 标记鼠标进入按钮并重绘
        /// </summary>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnMouseEnter(EventArgs e)
        {
            _hovering = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        /// <summary>
        /// 标记鼠标离开按钮并重绘
        /// </summary>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnMouseLeave(EventArgs e)
        {
            _hovering = false;
            _pressing = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        /// <summary>
        /// 标记鼠标左键按下并重绘
        /// </summary>
        /// <param name="e">鼠标参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                _pressing = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        /// <summary>
        /// 标记鼠标左键松开并重绘
        /// </summary>
        /// <param name="e">鼠标参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressing = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        /// <summary>
        /// 启用状态变化后重绘，让禁用配色立刻生效
        /// </summary>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Invalidate();
        }

        /// <summary>
        /// 不单独铺底色，整块都在 OnPaint 里画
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
        /// 画出圆角底色、描边与文字
        /// </summary>
        /// <param name="e">绘制参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.ResolveBackdrop(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill = !Enabled ? DisabledColor
                : (_pressing ? DownColor : (_hovering ? HoverColor : NormalColor));

            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.CreateRoundedPath(bounds, CornerRadius))
            using (var brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (BorderWidth > 0)
                {
                    using (var pen = new Pen(BorderColor, BorderWidth))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height),
                Enabled ? TextColor : DisabledTextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}

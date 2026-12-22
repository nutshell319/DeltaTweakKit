/// <summary>
/// 圆角卡片容器：带底色与描边的圆角面板，用来把界面按功能分区
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-22
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  圆角改由 OnPaint 抗锯齿绘制，去掉 Region 裁剪
/// 2026-12-22  DeltaTweakKit项目组  初始版本，界面美化时新增
/// </remarks>
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace DeltaTweakKit
{
    /// <summary>
    /// 圆角卡片面板，填充色、描边色、圆角半径与描边粗细都可改
    /// </summary>
    /// <remarks>
    /// 底色交给系统按 BackColor 铺：卡片里的标签、勾选框默认透明底，
    /// 透明控件会照着父容器的 BackColor 属性铺底，自己画底色反而会让文字带一块色斑。
    /// 圆角之外的部分在 OnPaint 里补成父容器的底色，四角因此不会露出方形的卡片底色
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  去掉 Region 裁剪，圆角改为抗锯齿绘制
    /// 2026-12-22  DeltaTweakKit项目组  改用 Region 裁剪圆角，BackColor 始终等于填充色
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class CardPanel : Panel
    {
        /// <summary>
        /// 卡片描边色
        /// </summary>
        private Color _borderColor = Theme.CardBorder;

        /// <summary>
        /// 圆角半径（像素）
        /// </summary>
        private int _cornerRadius = 8;

        /// <summary>
        /// 描边粗细（像素），0 表示不描边
        /// </summary>
        private int _borderWidth = 1;

        /// <summary>
        /// 构造卡片并开启双缓冲，避免圆角重绘时闪烁
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public CardPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        /// <summary>
        /// 卡片填充色，默认白色
        /// </summary>
        public Color FillColor
        {
            get { return BackColor; }
            set { BackColor = value; }
        }

        /// <summary>
        /// 卡片描边色，默认浅灰
        /// </summary>
        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        /// <summary>
        /// 圆角半径（像素），默认 8
        /// </summary>
        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        /// <summary>
        /// 描边粗细（像素），0 表示不描边
        /// </summary>
        public int BorderWidth
        {
            get { return _borderWidth; }
            set { _borderWidth = value; Invalidate(); }
        }

        /// <summary>
        /// 把圆角之外的部分补成父容器底色，再沿圆角边缘画出描边
        /// </summary>
        /// <param name="e">绘制参数</param>
        /// <remarks>
        /// 圆角之外的部分用「外框矩形 + 圆角矩形」的奇偶填充得到，这样四角边缘能被抗锯齿；
        /// Region 裁剪是按像素硬裁的，斜边会出锯齿，所以不用
        ///
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  圆角之外的部分改用奇偶填充抗锯齿绘制
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width <= 0 || Height <= 0) return;

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var bounds = new Rectangle(0, 0, Width, Height);
            using (var outside = new GraphicsPath())
            {
                outside.AddRectangle(bounds);
                outside.AddPath(Theme.CreateRoundedPath(bounds, _cornerRadius), false);
                using (var brush = new SolidBrush(Theme.ResolveBackdrop(this)))
                {
                    g.FillPath(brush, outside);
                }
            }

            if (_borderWidth <= 0) return;

            var borderBounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Theme.CreateRoundedPath(borderBounds, _cornerRadius))
            using (var border = new Pen(_borderColor, _borderWidth))
            {
                g.DrawPath(border, path);
            }
        }
    }
}

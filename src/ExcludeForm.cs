/// <summary>
/// 排除进程设置窗口：列出当前运行的进程，勾选后在清理「工作集」时跳过这些进程
/// </summary>
/// <remarks>
/// 创建人：DeltaTweakKit项目组
/// 创建日期：2026-12-22
/// 所属模块：DeltaTweakKit
/// </remarks>
/// <remarks>
/// 版本变更记录：
/// 2026-12-22  DeltaTweakKit项目组  标题栏图标改由内嵌资源显式设置
/// 2026-12-22  DeltaTweakKit项目组  三个按钮换成自绘圆角按钮，圆角边缘不再有裁剪锯齿
/// 2026-12-22  DeltaTweakKit项目组  界面美化：进程列表放进圆角卡片，按钮套用 Theme 配色
/// 2026-12-22  DeltaTweakKit项目组  初始版本，进程列表勾选与刷新
/// </remarks>
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace DeltaTweakKit
{
    /// <summary>
    /// 排除进程设置窗口
    /// </summary>
    /// <remarks>
    /// 列表内容是「当前运行的进程」与「已保存的排除名单」的并集：
    /// 之前排除过但此刻没运行的进程仍然要显示并保持勾选，否则重启后名单会被悄悄丢掉
    /// </remarks>
    /// <remarks>
    /// 本类变更记录：
    /// 2026-12-22  DeltaTweakKit项目组  构造函数新增 Icon 赋值
    /// 2026-12-22  DeltaTweakKit项目组  构造函数里的三个按钮改用 RoundButton
    /// 2026-12-22  DeltaTweakKit项目组  构造函数改为卡片式布局，按钮改用 Theme 样式
    /// 2026-12-22  DeltaTweakKit项目组  初始版本
    /// </remarks>
    public class ExcludeForm : Form
    {
        /// <summary>
        /// 进程勾选列表
        /// </summary>
        private CheckedListBox _list;

        /// <summary>
        /// 打开窗口时传入的已排除进程名，刷新列表后要重新勾选上
        /// </summary>
        private IList<string> _excluded = new List<string>();

        /// <summary>
        /// 构造窗口并加载进程列表
        /// </summary>
        /// <param name="excluded">已排除的进程名列表，可为 null</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  显式设置 Icon，标题栏左上角改用应用图标
        /// 2026-12-22  DeltaTweakKit项目组  改为卡片式布局并套用 Theme 样式，窗口尺寸改为 440x500
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public ExcludeForm(IList<string> excluded)
        {
            if (excluded != null) _excluded = excluded;

            Text = "排除进程";
            Icon = Theme.AppIcon;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Font = Theme.CreateFont(9F, FontStyle.Regular);
            BackColor = Theme.Background;
            ClientSize = new Size(440, 500);

            var hint = new Label();
            hint.Text = "勾选的进程在清理「工作集」时不会被处理。\n其他清理项是系统级缓存，不针对单个进程，不受这里影响。";
            hint.Location = new Point(14, 12);
            hint.Size = new Size(412, 40);
            hint.ForeColor = Theme.TextSub;

            var listCard = new CardPanel();
            listCard.Location = new Point(14, 58);
            listCard.Size = new Size(412, 380);

            var title = new Label();
            title.Text = "进程列表";
            title.Font = Theme.CreateFont(10F, FontStyle.Bold);
            title.ForeColor = Theme.Text;
            title.Location = new Point(14, 12);
            title.AutoSize = true;
            listCard.Controls.Add(title);

            _list = new CheckedListBox();
            _list.Location = new Point(14, 40);
            _list.Size = new Size(384, 326);
            _list.CheckOnClick = true;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Theme.Card;
            _list.ForeColor = Theme.Text;
            listCard.Controls.Add(_list);

            var refreshButton = new RoundButton();
            refreshButton.Text = "刷新列表";
            refreshButton.Location = new Point(14, 450);
            refreshButton.Size = new Size(110, 36);
            Theme.StyleGhostButton(refreshButton);

            var okButton = new RoundButton();
            okButton.Text = "确定";
            okButton.Location = new Point(222, 450);
            okButton.Size = new Size(100, 36);
            Theme.StylePrimaryButton(okButton);

            var cancelButton = new RoundButton();
            cancelButton.Text = "取消";
            cancelButton.Location = new Point(330, 450);
            cancelButton.Size = new Size(96, 36);
            Theme.StyleGhostButton(cancelButton);

            refreshButton.Click += OnRefresh;
            okButton.Click += OnOk;
            cancelButton.Click += OnCancel;

            Controls.AddRange(new Control[] { hint, listCard, refreshButton, okButton, cancelButton });

            LoadList();
        }

        /// <summary>
        /// 重新读取进程列表，并把已排除的进程重新勾选上
        /// </summary>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void LoadList()
        {
            var names = new List<string>(MemoryOps.GetRunningProcessNames());
            foreach (var name in _excluded)
                if (!Contains(names, name))
                    names.Add(name);

            names.Sort(StringComparer.OrdinalIgnoreCase);

            _list.Items.Clear();
            foreach (var name in names)
            {
                int index = _list.Items.Add(name);
                if (Contains(_excluded, name)) _list.SetItemChecked(index, true);
            }
        }

        /// <summary>
        /// 判断进程名是否在排除名单里，忽略大小写
        /// </summary>
        /// <param name="names">排除名单</param>
        /// <param name="name">进程名</param>
        /// <returns>在名单里返回 true，否则返回 false</returns>
        private static bool Contains(IList<string> names, string name)
        {
            foreach (var item in names)
                if (string.Equals(item, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>
        /// 取回当前勾选的进程名
        /// </summary>
        /// <returns>勾选的进程名列表；一个都没勾时返回空列表（非 null）</returns>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        public IList<string> GetExcluded()
        {
            var result = new List<string>();
            foreach (var item in _list.CheckedItems)
                result.Add((string)item);
            return result;
        }

        /// <summary>
        /// 刷新进程列表
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void OnRefresh(object sender, EventArgs e)
        {
            _excluded = GetExcluded();
            LoadList();
        }

        /// <summary>
        /// 确认选择并关闭窗口
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void OnOk(object sender, EventArgs e)
        {
            DialogResult = DialogResult.OK;
            Close();
        }

        /// <summary>
        /// 放弃修改并关闭窗口
        /// </summary>
        /// <param name="sender">事件源</param>
        /// <param name="e">事件参数</param>
        /// <remarks>
        /// 本方法变更记录：
        /// 2026-12-22  DeltaTweakKit项目组  初始版本
        /// </remarks>
        private void OnCancel(object sender, EventArgs e)
        {
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }
}

# DeltaTweakKit v2.0 设计文档：ICC 滤镜一键应用/恢复

日期：2026-12-21
状态：用户已确认（"确认，icc文件你暂时不需要吧，直接实现功能就行"）

## 1. 背景与目标

《三角洲行动》存在曝光问题（亮处过曝、暗处发灰）。社区通行做法是加载自定义
ICC 显示器色彩配置文件，在**显示输出层**改色彩查找表：零帧数开销、不改游戏文件、
不注入进程。本功能把"手动在颜色管理里添加并设为默认"封装为一键应用/一键恢复。

## 2. 范围

- 仅作用于主显示器（`Screen.PrimaryScreen.DeviceName`，通常 `\\.\DISPLAY1`）。
- 作用域为当前用户（WCS_PROFILE_MANAGEMENT_SCOPE_CURRENT_USER）。
- ICC 文件由用户运行时浏览选择，**不进仓库、不进 Release**（规避第三方文件版权问题）。
- 不做：仅游戏内自动加载、HDR/advanced color、AMD。

## 3. 技术选型

WCS 经典 API（mscms.dll），已对照微软文档核实签名与枚举值：

| 函数 | 用途 |
|---|---|
| `InstallColorProfileW(null, fullPath)` | 安装并复制到系统 COLOR 目录 |
| `WcsAssociateColorProfileWithDevice(scope, fileName, device)` | 关联到显示器 |
| `WcsSetDefaultColorProfile(scope, device, cpt, cpst, id, name)` | 设为默认 |
| `WcsGetDefaultColorProfileSize` + `WcsGetDefaultColorProfile` | 读回当前默认（备份与校验） |
| `WcsDisassociateColorProfileFromDevice` | 恢复时解除关联 |
| `UninstallColorProfileW(null, fileName, TRUE)` | 恢复时删除本次复制进系统的文件 |

常量（易错点，已核实）：`CPT_ICC = 0`；`CPST_NONE = 4`（枚举第 5 个成员，非 0）；
`WCS_PROFILE_MANAGEMENT_SCOPE_CURRENT_USER = 1`。

放弃的备选：新版 `ColorProfile*DisplayAssociation` API（需 QueryDisplayConfig 取
适配器 LUID + SourceID，复杂度翻倍，SDR 场景无收益）；直接改注册表 ICM 项（无文档）。

## 4. 界面

同一窗口新增"ICC 滤镜"分区：文件路径框 +「浏览」+「一键应用ICC」+「一键恢复ICC」，
状态行显示当前默认 ICC 与是否由本工具应用。窗口高度增加。

## 5. 流程

### 5.1 应用
1. 守卫：已存在 `icc_backup.json` → 拒绝（防止覆盖真实原始值）。
2. 校验：路径非空、文件存在。
3. 确认框：全局生效会影响桌面与 SolidWorks 颜色显示；不影响帧数。
4. **先备份**：读当前默认 ICC，连同设备名、目标文件名、是否由本次复制进系统
   （目标文件此前不在 COLOR 目录）写入 `icc_backup.json`。备份成功后才允许写操作。
5. 安装 → 关联 → 设为默认 → 读回校验一致。
6. 提示"立即生效，无需重启；游戏已开请重开游戏"。

### 5.2 恢复
1. 守卫：无备份 → 拒绝。
2. 解除本工具添加的关联。
3. 把原默认配置设回；原默认为空时传 NULL（文档行为：回到系统级默认）。
4. 若目标文件是本次复制进系统的，则卸载删除。
5. 读回校验一致（原默认为空时跳过比对）→ 删除备份 → 提示。

## 6. 安全机制与错误处理

- 关键不变量：备份写入成功是任何系统写操作的前置条件；恢复读回校验一致才删备份。
- 每步失败抛中文可读异常（含 Win32 错误码），UI 记入日志区并弹框。
- 应用失败时备份保留，用户可点恢复或重试。

## 7. 改名

仓库 / exe / 命名空间统一改为 **DeltaTweakKit**；发布 v2.0.0。
GitHub 仓库改名后旧链接自动重定向。

## 8. 测试与验证

1. 单元测试：ICC 备份读写往返、无备份拒绝恢复、有备份拒绝重复应用。
2. 只读冒烟：打印主显示器设备名与当前默认 ICC（不做任何修改）。
3. 窗口验证：仅截取工具自身窗口（PrintWindow），避免截到桌面其它内容。
4. 真机应用/恢复往返：用系统自带 `sRGB Color Space Profile.icm` 做等价流程
   （会短暂改变屏幕颜色）——执行前告知用户。

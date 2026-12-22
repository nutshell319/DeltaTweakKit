# DeltaTweakKit v2.1 设计文档：内存清理

状态：用户已确认（手动一键、7 项全给、默认勾 2 项、单页上下排）

## 目标

在显卡型号伪装之外新增「一键清理内存」：调用 Windows 系统接口释放可回收内存
（工作集、备用列表、文件缓存等），用于游戏启动前腾出可用内存。

## 授权说明

参考项目 WinMemoryCleaner 为 GPL-3.0。本功能**不复制其任何代码**，只使用
Windows 通用的系统接口自行实现，DeltaTweakKit 保持 MIT 授权与单 exe 零依赖。

## 界面（单页上下排，窗口 560×664）

上半部分保持现有显卡型号伪装布局不变，仅把日志框高度从 190 压到 130。
下半部分为「内存清理」分区：

- 分区标题 + 一行灰色提示：清理后几秒内程序可能变慢，属正常现象
- 7 个复选框，两列排布；默认勾选「工作集」「备用列表」
- 一行内存信息：物理内存总量 / 已用 / 可用
- 一条内存占用进度条
- 「一键清理内存」按钮
- 结果区（多行只读文本框）：每项成功/失败与原因，末尾给出清理前后可用内存变化

## 清理项（7 项）

| 中文名 | 系统接口 | 需要的特权 | 默认勾选 |
| --- | --- | --- | --- |
| 工作集 | `NtSetSystemInformation(SystemMemoryListInformation=80, 命令 2)` | SeProfileSingleProcess | 是 |
| 备用列表 | 同上，命令 4 | SeProfileSingleProcess | 是 |
| 备用列表（低优先级） | 同上，命令 5 | SeProfileSingleProcess | 否 |
| 已修改页列表 | 同上，命令 3 | SeProfileSingleProcess | 否 |
| 已修改文件缓存 | `NtSetSystemInformation(SystemFileCacheInformation=21)` + `SetSystemFileCacheSize(-1,-1,0)` | SeIncreaseQuota | 否 |
| 注册表缓存 | `NtSetSystemInformation(SystemRegistryReconciliationInformation=155, NULL, 0)` | 无 | 否 |
| 合并页列表 | `NtSetSystemInformation(SystemCombinePhysicalMemoryInformation=130, 结构体)` | SeProfileSingleProcess | 否 |

内存占用读取用 `GlobalMemoryStatusEx`。特权通过 `OpenProcessToken` +
`LookupPrivilegeValue` + `AdjustTokenPrivileges` 启用；程序清单已是
`requireAdministrator`。

## 代码结构

- 新增 `src/MemoryOps.cs`：`MemoryArea` 枚举、`MemoryAreaResult` 结果类、
  `MemorySnapshot` 内存快照、`MemoryOps` 静态类（清理项定义、特权启用、
  7 个清理方法、内存读取、文案格式化）。纯逻辑部分可单元测试。
- 修改 `src/MainForm.cs`：新增内存清理分区与 `OnCleanMemory` 处理方法。
- 修改 `build.bat`：加入 `src\MemoryOps.cs`。
- 新增 `tests/MemoryTests.cs`：纯逻辑单元测试（不调用任何清理接口）。
- 新增 `tests/MemorySmoke.cs`：真机冒烟，需管理员，逐项执行并打印返回码与
  清理前后可用内存。

## 执行与错误处理

- 逐项执行，互不影响；某项失败不影响其他项。
- 失败项在结果区显示中文原因与原始返回码（NTSTATUS 或 Win32 错误码）。
- 常见返回码映射中文：权限不足、长度不匹配、参数无效、系统不支持、未实现。
- 清理前后各读一次内存快照，结果区给出可用内存变化量。

## 不做的事

不写注册表、不改系统配置、不安装服务、不开机自启、不驻留后台、
不做进程排除列表、不做定时或阈值自动清理。

## 安全性

清理的只是缓存与可回收内存，不会丢失数据。清理工作集后几秒内程序会重新从
磁盘读页，可能短暂变卡；清空备用列表后文件缓存需要重新建立。

## 验证

1. 单元测试：清理项数量与名称、默认勾选项、内存快照读取、结果文案格式化。
2. 真机冒烟（需用户在 UAC 弹窗确认）：逐项执行 7 项，打印返回码与清理前后
   可用内存。本机 Windows 10 19045，7 项理论上均受支持。

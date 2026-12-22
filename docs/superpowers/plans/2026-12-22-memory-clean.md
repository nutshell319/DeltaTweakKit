# DeltaTweakKit v2.1 实施计划：内存清理

**Goal:** 在现有工具中加入「一键清理内存」（7 项可选、手动触发），保持 MIT 授权与单 exe 零依赖。

**Architecture:** 新增 `src/MemoryOps.cs`（系统接口封装 + 纯逻辑文案，可单测）。
`MainForm` 单页上下排新增内存清理分区。参考项目 WinMemoryCleaner 为 GPL-3.0，
本实现只使用 Windows 通用系统接口，不复制其代码。

**规格:** `docs/superpowers/specs/2026-12-22-memory-clean-design.md`

**技术要点（已核实）:** `SystemMemoryListInformation=80`（命令：工作集 2、已修改页列表 3、
备用列表 4、备用列表低优先级 5）、`SystemFileCacheInformation=21`、
`SystemCombinePhysicalMemoryInformation=130`、`SystemRegistryReconciliationInformation=155`；
`TOKEN_PRIVILEGES` 在 x64 上为 16 字节（`PrivilegeCount` 4 + `Luid` 8 + `Attributes` 4，
LUID 对齐为 4，用两个 32 位字段表示可避免 C# 默认 8 字节对齐踩坑）。

### Task 1: 清理项定义与文案（TDD）

**Files:** Create `tests/MemoryTests.cs`, `src/MemoryOps.cs`

- [ ] Step 1: 写失败测试：7 个清理项齐全且名称非空；默认勾选仅「工作集」「备用列表」；
      `ReadMemory()` 返回的总量大于 0 且可用量不超过总量；`FormatBytes` 与结果文案格式正确。
- [ ] Step 2: 运行测试确认失败（`MemoryOps` 未定义）。
- [ ] Step 3: 实现 `MemoryArea`、`MemoryAreaResult`、`MemorySnapshot`、`MemoryOps`
      的纯逻辑部分（`AllAreas`、`GetAreaName`、`IsDefaultChecked`、`ReadMemory`、
      `FormatBytes`、`DescribeStatus`）。
- [ ] Step 4: 运行测试确认通过。
- [ ] Step 5: Commit `feat: 内存清理项定义与文案（TDD）`。

### Task 2: 系统接口封装与 7 个清理方法

**Files:** Modify `src/MemoryOps.cs`

- [ ] Step 1: 加 P/Invoke：`NtSetSystemInformation`、`SetSystemFileCacheSize`、
      `GlobalMemoryStatusEx`、`OpenProcessToken`、`LookupPrivilegeValue`、
      `AdjustTokenPrivileges`、`GetCurrentProcess`、`CloseHandle`。
- [ ] Step 2: 实现特权启用 `EnablePrivilege(string name)`（失败返回原因，不抛异常）。
- [ ] Step 3: 实现 7 个清理方法，返回 `MemoryAreaResult`（成功/失败 + 原始返回码 + 中文原因），
      失败不抛异常。
- [ ] Step 4: 编译通过，重跑单元测试仍全绿。
- [ ] Step 5: Commit `feat: 内存清理系统接口封装`。

### Task 3: 界面分区与构建脚本

**Files:** Modify `src/MainForm.cs`, `build.bat`

- [ ] Step 1: `build.bat` 源文件列表加入 `src\MemoryOps.cs`。
- [ ] Step 2: `MainForm` 日志框高度 190→130，新增内存清理分区（标题+提示、7 个复选框、
      内存信息行、进度条、「一键清理内存」按钮、结果框），窗口高度 380→664。
- [ ] Step 3: 实现 `RefreshMemoryInfo()` 与 `OnCleanMemory`：读快照 → 逐项清理 →
      再读快照 → 结果区输出每项结果与可用内存变化。
- [ ] Step 4: `build.bat` 编译通过。
- [ ] Step 5: Commit `feat: 内存清理界面分区`。

### Task 4: 真机冒烟与文档

**Files:** Create `tests/MemorySmoke.cs`, Modify `README.md`

- [ ] Step 1: 写 `tests/MemorySmoke.cs`（带管理员清单编译）：打印清理前内存，逐项执行 7 项
      并打印返回码，打印清理后内存与变化量。
- [ ] Step 2: 管理员运行（需用户在 UAC 弹窗确认），确认 7 项返回码与内存变化符合预期。
- [ ] Step 3: README 增加「内存清理」章节与安全说明。
- [ ] Step 4: Commit `docs: 内存清理说明与真机冒烟测试`。

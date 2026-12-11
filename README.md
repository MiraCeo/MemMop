# MemMop

[![build](https://github.com/MiraCeo/MemMop/actions/workflows/build.yml/badge.svg)](https://github.com/MiraCeo/MemMop/actions/workflows/build.yml)

一个面向 **Windows** 的内存管理工具。

> **本仓库从零开始，不包含 WinMemoryCleaner 的代码。**
> 前身是 [MemMop-Archived](https://github.com/MiraCeo/MemMop-Archived)（1.x，基于
> [WinMemoryCleaner](https://github.com/IgorMundstein/WinMemoryCleaner) 修改，GPL v3）。

---

## 要做什么

同样底层能力下，**更可信的交互**。

现有工具（WinMemoryCleaner、Mem Reduct）用的是同一批 Windows Native API，能力上差别不大；
而它们都没有解决一个更实际的问题：**用户看不懂自己在做什么、代价是什么、到底有没有效果。**

所以这个项目不做这些：

- 不做"让电脑变快"的承诺 —— 清理待机内存不会增加可用内存
- 不为了功能数量增加选项 —— 说不清代价的操作不做
- 不隐藏风险 —— 每个操作旁必须写明它会让什么变差

要做的是三件可验证的事：

| 标准 | 含义 |
|---|---|
| **效果真实** | 区分状态变化与性能收益，不用好看的数字代替实际效果 |
| **行为透明** | 告诉用户做了什么、为什么做、代价是什么 |
| **控制可靠** | 用户授权范围内的操作不被绕过 |

完整定义见 [docs/SPEC.md](docs/SPEC.md)。

---

## 界面

五个页签，固定 540×640 窗口，另有 320×212 紧凑视图。

| 页签 | 内容 |
|---|---|
| **主页** | 环形图（活动 / 已修改 / 待机 / 空闲）、可用内存、进程占用排行（前 12，含实例数与占整机内存的占比，每行可单独优化）、迷你趋势线、清理按钮 |
| **统计** | 内存曲线（1 分钟 / 5 分钟 / 15 分钟 / 1 小时四档）、上次清理的逐区域明细、清理记录、CSV 导出 |
| **设置** | 语言、字号、七个开关、清理区域（七项，每项写明代价）、自动清理（间隔 + 阈值滑块） |
| **白名单** | 按名称搜索添加、上下移动、删除；名单内的进程不参与「收缩程序驻留内存」 |
| **关于** | 版本与构建号、它是什么、怎么验证、技术信息、前身 |

托盘图标左键显示窗口，右键菜单：主页 / 设置 / 清理 / 退出。

---

## 状态

**.NET Framework 4.7.2 + WPF，单个 exe，约 265 KB，无外部依赖。**

| 已实现 | 说明 |
|---|---|
| 内存监测 | 四段构成与已提交，每秒刷新；趋势线每 2 秒取一次样、进程表每 5 秒重建一次；数值由探针交叉验证 |
| 七个清理区域 | 待机缓存（全部 / 仅低优先级）、写回已修改内存、合并重复内存页、收缩系统缓存、注册表缓存整理、收缩程序驻留内存 |
| 清理结果 | 每个区域的实际释放量，测不出来就写「无变化」；明细在统计页 |
| 进程表 | 按专用工作集排序、按进程名聚合、前 12 名，可单独优化某个进程 |
| 自动清理 | 间隔（关闭 / 15 / 30 / 60 / 120 分钟）与占用阈值（关闭 / 75 / 80 / 85 / 90%），只执行保守子集 |
| 统计 | 内存曲线、清理记录、CSV 导出（区域名带稳定 ID，切语言不影响表格） |
| 白名单 | 按进程名、搜索过滤、排序、持久化 |
| 托盘 | 主题化菜单、tooltip 显示内存与上次清理 |
| 日志 | `%LOCALAPPDATA%\MemMop\memmop.log`，超过 1 MB 轮转 |
| 双语 | 简体中文 / English，运行时切换，无硬编码文案 |
| 图标 | 七尺寸（16–256），exe / 任务栏 / 托盘 / 关于页统一 |

**尚未完成**：

- 安装程序与代码签名（当前只发 exe，首次运行会触发 SmartScreen）

**明确不做**（理由见 [docs/SPEC.md](docs/SPEC.md) 第 8 节）：自动更新、捐赠入口、托盘图标配色、Windows 服务模式。
自动更新曾经在这里被写成"尚未完成"——它不是没做，是**决定不做**：上游那套实现是僵尸功能，而更新器会把用户拉回未修改的版本。

---

## 构建

```powershell
pwsh -File build.ps1
```

产物：`dist\MemMop.exe`（单文件）。`-SkipTools` 跳过截图工具，`-Configuration Debug` 换配置。

---

## 验证

测试在前：跑得最快，也不需要任何环境。

```powershell
dotnet run --project tools/tests -c Release
```

65 项纯逻辑：自动清理的安全子集与阈值方向、两个环形缓冲的回绕、清理记录的容量与倒序、CSV 导出的形状、尺寸格式化、滑块档位映射、图表分桶（摆动超过 1.5% 取极值而不是平均值）、白名单是否真的接到修剪器、清理汇报的四种文案。

探针其次，它编译与主程序相同的 `Core` 和 `ViewModel` 源码，在**不提权、不开窗口**的情况下检查：
内存四段是否加得起来、双语目录有没有空条目、七个区域是否齐全、日志能否写出、热键默认值。

```powershell
dotnet run --project tools/probe -c Release
```

**它不覆盖清理本身** —— 那些调用需要管理员权限，探针做不到，也不假装做到。

另外两个工具：

| 工具 | 用途 |
|---|---|
| `tools/shot` | 离屏渲染全部界面到 PNG（中英双语、21 张），并自检没有写注册表 |
| `tools/measure` | 扫像素量包围盒，用于核对布局尺寸 |

**CI 在每次 push 时**跑构建 + 测试 + 探针，并把 exe 作为 artifact 上传。构建只要出现**一个警告**它就失败——这个项目一直是 0 警告，那是被机器守着的，不是口头约定。

细节见 [docs/HANDOFF.md](docs/HANDOFF.md)。

---

## 文档

| 文件 | 内容 |
|---|---|
| [docs/SPEC.md](docs/SPEC.md) | 产品规格：界面结构、设置与默认值、行为规则、指标口径、模块划分 |
| [docs/MEMORY-API.md](docs/MEMORY-API.md) | 底层调用知识：每个内存区域用什么系统调用、代价、已知坑 |
| [docs/PROVENANCE.md](docs/PROVENANCE.md) | 来源记录：哪些是原创、哪些来自公开资料 |
| [docs/EDITING.md](docs/EDITING.md) | 修改纪律与验证流程 |
| [docs/HANDOFF.md](docs/HANDOFF.md) | 交接：当前状态、历史、暂缓的事、环境坑 |
| [docs/WORKFLOW.md](docs/WORKFLOW.md) | 工作流程：一轮工作怎么走、约定、验证手段 |

---

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [MiraCeo](https://github.com/MiraCeo)
- Approvers: [MiraCeo](https://github.com/MiraCeo)

This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

**当前状态：尚未签名。** 申请通过后，每个发布版本由 SignPath 在 CI 中签名，且每次签名需要人工批准。
在那之前，首次运行会触发 SmartScreen 的「Windows 已保护你的电脑」——点「更多信息」→「仍要运行」即可。

---

## 许可证

[GNU General Public License v3.0](LICENSE)。

本仓库的代码为原创，不继承上游项目的许可证；选择 GPL v3 是为了让重新分发同样保持开源 ——
内存清理工具最容易被重新打包成带捆绑安装器的版本，这个许可证让那样做不划算。

前身 MemMop-Archived 同样以 GPL v3 发布，但那是**来源说明**，不是本仓库的许可依据。

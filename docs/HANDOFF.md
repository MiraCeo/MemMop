# 交接文档

写给下一个接手的人（或下一个会话的我自己）。目标：**半小时内**知道项目在哪、怎么构建、怎么验证、以及哪些说法已经不成立。

本文件核对时间：**2026-11-07**；**2026-11-28 复核**——构建、探针、截图、git 远程全部重跑，结论见 §九末尾；
**2026-12-11 复核**——构建、测试、探针重跑，并把 README / SPEC / 本文件 / CLEANUP 里的数字逐条拿去对代码，
改动与一个新发现的真缺陷见 §六.19。
下面每一条"实测"都是某一轮真跑出来的，不是从旧文档抄的。

---

## 一、一分钟版

| 项 | 值 |
|---|---|
| 仓库 | `D:\MemMop\MemMop`（分支 `main`，工作区**干净**，核对时 HEAD `bfee1fa`） |
| 远程 | `https://github.com/MiraCeo/MemMop.git`（public） |
| 同步状态 | **已推送，本地领先 0 个提交**；核对时 148 个提交（本次文档更新是第 149 个）；`v0.9.0` tag 在远程（本地克隆从未 `fetch --tags`，所以本地 `git tag` 是空的） |
| 发布 | `v0.9.0`，GitHub Release 带 `MemMop.exe` |
| CI | `.github/workflows/build.yml`：`windows-latest` 跑 `build.ps1`（**出现一个警告就失败**）+ `tools/tests` + `tools/probe`，把 exe 作为 artifact 上传 |
| 形态 | .NET Framework 4.7.2 + WPF，单 exe，产物 **265.0 KB**，无外部依赖 |
| 版本 | `0.9.0`（`src/MemMop/MemMop.csproj`），构建时自动附加 git sha |
| 规模 | `src` 下 51 个 `.cs` / `.xaml`，共 **7680 行**（不含 bin/obj） |
| 测试 | `tools/tests`：65 项纯逻辑，零依赖 runner，`build.ps1` 之后在 CI 里跑 |
| 许可证 | **GPL v3**（`LICENSE`，原文未改） |
| 一句话 | 五个页签全部完成，双语 100%，图标、托盘、日志、统计都在；缺安装包和签名；**开机自启的存量状态不与计划任务对账**（§六.19） |

**接手第一件事：跑一遍 `build.ps1` 和 `tools/probe`，确认环境能复现。**

---

## 二、代码结构

```
src/MemMop/
  Core/                    与界面无关的一切
    NativeMethods.cs       NtSetSystemInformation / EmptyWorkingSet 等 P/Invoke
    MemorySnapshot.cs      四段构成（活动/已修改/待机/空闲）+ 已提交
    IMemoryReclaimer.cs    清理项的统一接口（Try / 名称 / 代价）
    Reclaimers/*.cs        6 个实现 / 7 个实例（StandbyListReclaimer 建两次：全量与低优先级）
    AutoCleanPolicy.cs     自动清理的"什么时候跑、跑哪些"（纯规则，可单测）
    Settings.cs            HKCU 存储（18 个值）
    AutoStart.cs           登录触发的计划任务（schtasks）
    Privileges.cs          SeProfileSingleProcess / SeDebug 提权
    Log.cs                 写文件（%LOCALAPPDATA%\MemMop\memmop.log），1 MB 轮转
    Strings.cs             中英两份文案（**没有 JSON**，全部内联在这里，123 个属性）
    MemorySample.cs        一次读数
    MemoryHistory.cs       环形缓冲，每 2 秒一个点，1800 个 = 1 小时
    CleanRecord.cs         一次清理的记录（存稳定名，不存标题）
    CleanHistory.cs        最近 100 条，只在内存里
    ProcessOptimizer.cs    单进程收缩（EmptyWorkingSet）
    AppPage.cs             页签枚举，索引和 XAML 顺序绑在一起
  Services/
    TrayService.cs         唯一知道 WinForms 的文件（NotifyIcon + 主题化的 ContextMenuStrip）
    HotkeyService.cs       RegisterHotKey 全局热键
  ViewModel/
    MainViewModel.cs       1353 行，逻辑都在这里
    AreaItem.cs            一个清理区域的行
    StatisticsRows.cs      统计页的两个行类型
  Controls/
    ProportionBar.cs       四段条
    RingChart.cs           环形图（主页 + 紧凑视图）
    LineChart.cs           折线图（统计页完整版 + 主页迷你版，`Bare` 开关切换）
  Converters/
    TextExtension.cs       `{c:Text Key}` 标记扩展，绑定 Strings
  Theme/                   6 套色板 + Styles.xaml，默认 `Tokens.Ceobe.xaml`
```

分层与 `docs/SPEC.md` 第 10 节一致：UI 不直接调系统 API，引擎不知道"手动还是自动"，策略层决定这次跑哪些区域。

**运行时事实**（改之前先知道）：

| 项 | 事实 |
|---|---|
| 设置存放 | `HKCU\SOFTWARE\MemMop`，2.x 写 18 个值（绿色免安装的前提）；键里还留着 1.x 的 11 个旧值名（`MemoryAreas`、`CloseToTheNotificationArea`、`AutoOptimizationInterval`…），2.x 既不读也不清理它们 |
| 日志 | `%LOCALAPPDATA%\MemMop\memmop.log`，超过 1 MB 轮转成 `.1`；**任何路径都不抛异常** |
| 单实例 | `Mutex("MemMop.SingleInstance")` |
| 开机自启 | `schtasks /TN MemMop`，最高权限、登录触发，不弹 UAC |
| 清理热键 | 默认**关闭**，`Ctrl+Alt+M`（`Settings.HotkeyModifiers/Key`） |
| 自动清理 | `DispatcherTimer` 30 秒一跳 → `TryAutoCleanAsync`；间隔和阈值在设置页有滑块 |
| 采样 | 每 2 秒一次（`_ticks % 2`），进程表每 5 秒一次（`_ticks % 5`） |

---

## 三、构建与验证

```powershell
cd D:\MemMop\MemMop
pwsh -NoProfile -File build.ps1
```

实测输出（2026-12-11）：

```
  output  : D:\MemMop\MemMop\dist\MemMop.exe
  version : 0.9.0+bfee1fa74933e35b5e557612709e847bf41383f2
  size    : 265 KB
  sha256  : 4590C13EEA7DFBB21B4D1BB6012507B8CD2093342DAD05334E50FE355BFC6DAD
  needs   : .NET Framework 4.7.2+ (installed on Windows 10 1803+ and Windows 11)
  beside  : MemMop.exe.config, MemMop.pdb (not required to run)
  shots   : D:\MemMop\MemMop\tools\shot\bin\Release\net472\Shot.exe
```

- **构建前必须关掉正在运行的 MemMop**，否则替换 `dist` 里的 exe 会失败（脚本会报错，不会静默复制旧文件）。
- `MemMop.exe.config` 只声明 `supportedRuntime`，`MemMop.pdb` 只用于调试，**两个都不是运行必需**，交付时只发 exe。
- 本机 SDK 是 **dotnet 10**，能编译 `net472`（.NET Framework 参考程序集已装），不需要 VS。
- `build.ps1` 用 `$MyInvocation.MyCommand.Path` 定位根目录，**没有硬编码路径**，整个仓库可以搬到任何位置。

### 四个验证工具

| 工具 | 命令 | 状态 |
|---|---|---|
| `tools/tests` | `dotnet run --project tools/tests -c Release` | **可用**。65 项纯逻辑：自动清理规则、两个环形缓冲、CSV 导出、尺寸格式化、滑块档位、图表分桶、白名单接线与清理汇报。零依赖 runner（见 §六.15） |
| `tools/probe` | `dotnet run --project tools/probe -c Release` | **可用**。检查内存四段是否加得起来、双语目录有没有空条目、七个区域是否齐全、日志能否写出、热键默认值。**不覆盖清理本身**（需要管理员权限） |
| `tools/shot` | `dotnet build tools/shot/Shot.csproj -c Release` 然后 `tools\shot\bin\Release\net472\Shot.exe <目录>` | **可用**。离屏渲染全部界面到 PNG（21 张，中英双语），并自检没有写注册表 |
| `tools/measure` | `dotnet run --project tools/measure` | 渲染单个自绘元素并扫像素，报包围盒与偏移 |

截图不依赖提权、不依赖桌面会话，可以在这台机器的无头环境里跑。

---

## 四、git 与发布

```
HEAD        52881e6  docs: a handoff that describes this project, and the process that produced it
origin/main 52881e6  （一致）
提交总数    127
```

**已发布 `v0.9.0`**：https://github.com/MiraCeo/MemMop/releases/tag/v0.9.0

Release 说明里写了功能、安装方式、**首次运行会看到 SmartScreen**、SHA256、已知限制。

---

## 五、暂缓的事：交付形态

**决定：暂缓。** 理由记在这里，免得下次打开时又从头纠结。

### 安装包

没做。现在只发裸 exe，用户自己放到某个目录。

**要做的话**：Inno Setup（免费），脚本大概 60 行——开始菜单快捷方式、卸载入口、`requireAdministrator` 清单、安装时创建开机自启任务。

**为什么暂缓**：自己用不需要。给别人用才需要。

### 代码签名

没做。首次运行会弹「Windows 已保护你的电脑」，点「更多信息」→「仍要运行」。

**走过的路**：查了 [SignPath Foundation](https://signpath.org)（开源项目免费签名），读了条款，做了准备：

- ✅ GPL v3 许可证
- ✅ 已发布 v0.9.0
- ✅ README 里有 `## Code signing policy` 一节
- ✅ GitHub 两步验证已开
- ✅ **有公开的 CI workflow**（`.github/workflows/build.yml`，2026-11-28 补上；条款要求「二进制必须以可验证的方式从源码构建」）
- ❌ **没有可验证的声誉**（0 star、0 下载）

**为什么暂缓**：准备要两三小时，审核要等几周，通过后每次发布还要人工批准一次。换来的只是弹窗里从「未知发布者」变成「SignPath Foundation」。**投入产出比不划算。**

**如果以后要做**，顺序是：

1. ~~加 `.github/workflows/build.yml`~~ **已完成**（2026-11-28，见 §六.14）
2. 把 README 的签名政策写详细（会签什么、构建流程、团队角色、分发位置、隐私政策）
3. 攒一点下载量
4. 填 https://signpath.org/apply.html

**注意**：证书签给 SignPath Foundation，不是签给作者。用户看到的发布者是「SignPath Foundation」。

---

## 六、未完成清单（按"能立刻动手"排序）

### 0. 统计页（2026-11-03 基础版已完成，留作记录）

第四个主界面，三张卡片：内存曲线、上次清理明细、清理记录 + 导出。

**数据层**（`Core/`）：

- `MemorySample` / `MemoryHistory`：环形缓冲，**每 2 秒**一个点，1800 个 = 1 小时
- `CleanRecord` / `CleanHistory`：每次清理一条，**只在内存里**，最近 100 条

**图表**（`Controls/LineChart.cs`）：自绘折线，纵轴固定为整机内存（所以线的高度就是占用率），
清理事件画成空心圈。**四档窗口：1 分钟 / 5 分钟 / 15 分钟 / 1 小时，默认 5 分钟。**
每档的**分桶宽度**不同（2 / 5 / 15 / 60 秒），所以每张图都是 30 或 60 个点；
每个桶的值**不是简单的均值**：桶内摆动小于 1.5% 时用时间加权均值；摆动超过 1.5% 时按方向取极值
（收在开之下取最低、之上取最高、持平取离均值更远的那个）。不这么做的话，一次 6% 的清理在 5 秒桶里只剩 3%，
在 60 秒桶里直接消失。
**数据不足时线从右边缘往左长**，不拉伸——`SpanSeconds` 告诉控件实际覆盖多久。两个轴各分五段（20% 一格），
网格线和标签都由控件自己画：纵轴 0%–100%，横轴「15 分钟前 … 现在」。标签用 `FormattedText` 画，
首尾两个会被夹回控件内。图上还有四样东西：**自动清理阈值虚线**（设置里开了才有）、
**清理处的空心圈**（不是竖线——竖线看着像网格线）、**圈旁的「-6%」**（这次清理实际降了多少）、
**末端实心点**（最新读数）。卡片标题右侧是当前占用率。
**指针停在图上**会出一条虚线 + 圆点 + 「7 分钟前 · 79%」的读数框。

**导出**：CSV，**一行一个（清理 × 区域）**——导出后想知道的是"哪个区域真的有用"，
按清理汇总答不了。区域名带引号转义。

**还没做的**：

- 记录**不落盘**，关掉就没了。落盘要定文件位置、轮转、损坏处理，是立场变化，单独决定
- 时间窗口最长 1 小时；要 24 小时得落盘 + 降采样
- 主页那块空白（约 113px）是留给统计图的，等主页优化时再填

### 1. 白名单页（2026-11-03 已完成，留作记录）

原来的「排除的进程」卡片从设置页搬出来，成了第四个主界面。做完的事：

- 卡片标题、`添加排除` 小标题、单个 `−` 按钮全部消失，换成「搜索并添加进程」+ 搜索框 + `+`
- 每行右侧三个快捷按钮：`↑` `↓` `✕`，用 `RelayCommand<string>` 把行自己的名字传进去；
  首行 `↑`、末行 `↓` 自动置灰（`CanMove` + `RaiseCanExecuteChanged`）
- 候选列表是**浮层**：聚焦搜索框出现，盖在白名单上而不是把它挤下去，
  点一行把名字填进搜索框，点 `+` 加入并关闭，点外面关闭
- 浮层用 `Surface` 背景 + `InputBorder` 边框和白名单区分（试过 `TextMuted` 边框，太刺眼）
- 列表高度按行高算准：浮层 `5 × 32 + 8 + 2 = 170`，白名单 `5 × 36 + 8 + 2 = 190`。
  **少 1px 就会冒出滚动条**，行宽被压窄，选中行的高亮看起来就是"错位"

### 2. 自动清理的设置入口（2026-11-03 已完成，留作记录）

设置页新增「自动清理」卡片，两个**卡槽式滑块**（`SteppedSlider` 样式 + `IsSnapToTickEnabled`）：

- 间隔：关闭 / 15 分 / 30 分 / 1 小时 / 2 小时
- 占用超过：关闭 / 75% / 80% / 85% / 90%

滑块的值是**档位索引**（0–4），VM 再映射成分钟/百分比。档位标签在轨道下方，
选中的那档用 `ActiveIndexBrush` 染成 accent、`ActiveIndexWeight` 加半粗。

**阈值是正向的**（占用超过 X%），不是反向的（可用低于 X%）。理由：主页最大的数字是
`已用 / 总量`，任务管理器的主指标是「使用中」，设置项跟着主指标走，用户不用做减法。
`IsMemoryDue` 里 `占用 = 总量 − 可用 = 活动 + 已修改`，待机内存依然不算在占用里。

主页 footer 加了一行只读状态，**只在开启时出现**：
`自动清理：每 30 分钟 · 占用超过 80% 时`。

「只做保守操作」从通用设置搬到了这张卡片里。

### 3. 双语（2026-11-03 已完成，留作记录）

**所有用户可见的字符串都在 `Core/Strings.cs` 里**，中英各一份。XAML 用 `{c:Text Key}` 这个
标记扩展绑定（`Converters/TextExtension.cs`），C# 直接读 `Strings.Current.X`。

**三个坑**：

- 标记扩展必须 `return binding.ProvideValue(serviceProvider)`，不能直接 `return binding`——
  否则解析器把 Binding 对象本身赋给 `Text`，属性拒绝
- 不能加 `[MarkupExtensionReturnType(typeof(string))]`，那会让解析器试图把 Binding 转成字符串
- **清理记录存的是稳定名**（`StandbyList` 之类），不是标题。标题是翻译，存标题的话
  切语言之后历史记录还是旧语言

**切语言时要重建的东西**：`RefreshStatistics()`（行是构造出来的字符串）、`RefreshChart()`
（轴标签画在 `OnRender` 里）、`Refresh()`（图例行）。VM 订阅了 `Strings.PropertyChanged`
重新 raise 自己的 `Summary` / `LastCleanSummary` / `AutoCleanStatus`。

**顺带修的**：`Strings.Size()` 在 1 GB 以下用 MB。之前 12 MB 显示成「0 GB」，违反「不伪造数字」。

### 4. 双语（2026-11-07 已完成，留作记录）

**导出 CSV 现在带两列区域名**：`区域`（当前语言的标题）和 `区域ID`（稳定名，如 `StandbyList`）。

之前只有标题，而标题是翻译——**用户切一次语言，表格里同一个区域就变成两个不同的值**，
按区域分组统计会散架。稳定名在两种语言下都一样。

```
时间,触发,区域,区域ID,释放字节,释放GB
2026-11-07 16:16:01,手动,"清理待机缓存",StandbyList,1288490189,1.2
```

**英文比中文宽**：设置页「语言 / 字号」两列的固定宽度 56px 装不下，已改成 `Auto` + `MinWidth`。
以后加英文文案要留意这类固定宽度。

**`Strings.SearchProcess` 和 `Strings.AboutText` 已删**：前者是白名单搜索框占位符的遗留（加放大镜时去掉了），
后者被关于页的卡片文案取代。


### 5. 主页趋势线（2026-11-03 已完成，留作记录）

主页卡片里加了一条 80px 的迷你趋势线，在进程表和清理按钮之间。

**`LineChart.Bare="True"`**：隐藏轴、网格、标签、清理标记、悬停，绘图区占满整个宽度。
填充透明度从 12% 降到 8%——没有网格衬底，同样的浓度看起来更重。

**数据复用统计页的四个属性**（`ChartValues` / `ChartMaximum` / `ChartSpanSeconds` / `ChartWindowSeconds`），
没有新的数据管道。窗口跟着统计页的选择走，主页不单独设选择器。

**纵轴自动缩放**：`Bare` 模式下按数据范围缩放，最小跨度 10 个百分点（防止把 2% 的抖动
画成山）。统计页仍然是固定 0–100%——它有网格线可以对着读，主页没有。

**阈值虚线在主页去掉了**，改成 footer 常驻一行自动清理状态：开着写条件（「每 30 分钟 · 占用超过 80%」），
关着写「自动清理：关闭」。之前关着的时候这行是隐藏的，用户不知道有没有开。

**卡片撑满**：去掉 `VerticalAlignment="Top"`，趋势线那一行改成 `*`，吃掉所有余量。


### 6. 关于页（2026-11-04 已完成，留作记录）

五张卡片：身份（图标 + 名字 + 版本 + 构建号 + 一句话）、**它是什么**、**怎么验证**、
技术信息（运行时 / 形态 / 设置位置 + 「打开设置位置」按钮）、前身。

**文案改过一次**：第一版是「关于清理」，两条声明读起来像免责声明（「清理不会让电脑变快」）。
改成产品介绍的口吻，参考 WinMemoryCleaner 的 README——它把「这个品类名声不好」当成**立场**说出来，
而不是道歉：

- **它是什么**：先承认「一键加速」这个品类的名声问题，再说 MemMop 走另一条路（摊开构成、列出占用、让你决定）
- **怎么验证**：给出可复现的验证步骤（资源监视器 → 看蓝色待机 → 清理 → 看它掉多少、可用涨多少）

诚实没有丢，但不再是免责声明。

构建号从 `FileVersionInfo.ProductVersion` 里取 `+` 后面那段——构建脚本会把 commit 写进去，
所以关于页的截图能说明是哪份源码编出来的。


### 7. 图标（2026-11-03 已完成，留作记录）

`src/MemMop/Assets/MemMop.ico`，七个尺寸（16/20/24/32/48/64/256），从 `MemMop-256.png` 生成。

**两个坑**：

- **16 和 20 用简化版**：扫帚的刷毛分隔线在那个尺寸下比一个像素还细，缩下去变成噪点。
  生成脚本把黄色区域做一次形态学闭运算填掉细线，只留粗外框。
- **128 及以下必须存成未压缩位图**：`System.Drawing.Icon`（托盘要用）在 .NET Framework 上
  **读不了 PNG 压缩的 ico 条目**，会返回彩色噪点。256 用 PNG，其余用 32bpp DIB。

**接了三处**：csproj 的 `ApplicationIcon`（exe 和任务栏）、`MainWindow.Icon`（pack URI）、
`TrayService.LoadIcon()`（托盘，按 `SystemInformation.SmallIconSize` 取对应尺寸）。

**代价**：exe 从 127.5 KB 涨到 239.5 KB——图标嵌了两份（Win32 资源 + WPF 资源）。

### 8. 交付形态

没有安装包、没有签名、`app.manifest` 已要求 `requireAdministrator`。（图标早已不是系统默认，见 §六.7。）

### 9. 托盘菜单主题化（2026-11-04 已完成，留作记录）

托盘右键菜单原本是 WinForms 的 `ContextMenuStrip`，**用系统样式渲染**——浅灰底、黑字，
和窗口的暖暗色主题完全不是一套。

改成自定义 `ToolStripRenderer`：背景 `Nav`、悬停 `Hover`、分隔线 `Border`、正文 `TextPrimary`、
主操作 `Accent`。颜色从 `Application.Current.TryFindResource` 读，所以**换主题时菜单跟着变**。

**形态定成「索引类」**：菜单只列动作，不放状态。原来顶部有两行禁用的状态行，和动作行一样大、
只是颜色淡一点——用户要先分辨哪些能点。状态挪进 tooltip（悬停就能看到）。

**只留两个目的地**：主页 + 设置。试过列全部五个页签，结果是 5/7 的条目都是导航，
而统计 / 白名单 / 关于的使用频率远低于清理——菜单给了它们同样的权重。窗口顶部就是页签，
点一下就到，托盘里再放一遍是重复。

**行高和圆角**：`Padding = (0,3,0,3)` 让行不那么挤；`Control.Region` 裁成 8px 圆角，
和窗口的卡片一致。圆角之后边框也得画成圆角路径，否则四个角会被裁掉。

**顺带修了一个静默 bug**：托盘菜单原来写死 `ViewRequested(1)` 表示「设置」。加了统计页之后，
页签顺序变成 主页(0) / 统计(1) / 设置(2)，于是**「设置」打开的是统计页**——没有编译错误、没有崩溃，
只是点错了地方。现在用 `Core/AppPage` 枚举，索引和页签顺序绑在一起。

**两个坑**：

- `record struct` 在 net472 上编译不过——缺 `System.Runtime.CompilerServices.IsExternalInit`。
  改成普通 `readonly struct` + 构造函数
- 截图工具用 `menu.DrawToBitmap` 把菜单画出来验证，因为托盘菜单不是窗口的一部分，截不到

**没做的**：气泡通知（`ShowBalloonTip`）是系统绘制的，主题化不了。

### 10. 日志与白名单撑满（2026-11-06 已完成，留作记录）

**日志从事件日志改成文件**：`%LOCALAPPDATA%\MemMop\memmop.log`，超过 1 MB 轮转成 `.1`。
事件日志要注册事件源（需要权限），查起来要开 `eventvwr`；文件是用户能找到、能读、能发过来的东西。

**每次清理写一条摘要**（手动/自动、区域数、释放字节、失败数、耗时），失败的区域单独写一条。
之前清理结果只在内存里，关掉就没了——用户报「清理没效果」时没有任何东西可查。

**关于页加了日志位置和「打开日志位置」按钮**，和「打开设置位置」并排。

**白名单页撑满**：卡片改成 `Height="*"`，列表去掉固定 190px，吃掉余量。之前页面下方有约 350px 空白。

### 11. 许可证与 README（2026-11-07 已完成，留作记录）

**许可证定为 GPL v3**，`LICENSE` 是原文（674 行，未改）。理由：这个品类里是常态（WMC、Mem Reduct 都是），
和 1.x 一致，而且**内存清理工具最容易被重新打包成带捆绑安装器的版本**——GPL 让那样做必须同样开源。

**README 重写**：之前那份停在几天前，说「约 100 KB」「双语只做了三成」「图标仍用系统默认」，
全是过时的。现在按五个页签、260 KB、21 张截图、日志位置、许可证重写。

**`tools/probe` 从 10 行补到 90 行**：检查内存四段是否加得起来、双语目录有没有空条目、
七个区域是否齐全、日志能否写出、热键默认值。csproj 从「逐个列文件」改成 glob——
之前列表漂移，加了新文件之后探针直接编译不过。

**探针不覆盖清理本身**：那些调用需要管理员权限，做不到，README 里明说了。

### 12. 仓库卫生（已完成）

3 个被 git 跟踪的 WPF 临时工程已 `git rm`，`.gitignore` 加了 `*_wpftmp.csproj`。

### 13. 已修：设置页那个没有文字的复选框（2026-11-28）

设置页「通用设置」第一行左侧那个复选框是**空的**——它本该显示「关闭时最小化到托盘」。
控件还在、值也对，唯独标签没渲染出来。

原因：`MainWindow.xaml` 里这一行用的是反射路径绑定

```xaml
Content="{Binding Source={x:Static core:Strings.Current}, Path=CloseToTray}"
```

而 `Core/Strings.cs`（`sealed`，当时 95 个属性）**没有 `CloseToTray` 这个属性**。绑定取不到值，
`Content` 就留空——不报错、不崩溃、编译也过。全仓其余文本都用 `{c:Text}`（67 个键一个不缺），
当时只有这一处写作 `Path=`，所以只有这一处漏了。

**2026-12-11 复核：`Path=` 现在有 6 处** —— 四个页签头（主页 / 设置 / 白名单 / 关于）、主页页脚的清理按钮、
这一处关闭到托盘。属性都存在，所以显示正常，但都违反 §九 那条"一律用 `{c:Text}`"的约定：
它们是下一处静默空白的入口（`Strings` 是 `sealed`，反射路径拼错只有看图才发现）。

修法（已落地）：`Strings.cs` 补一个属性，中英各一份，例如

```csharp
public string CloseToTray => _english ? "minimize to tray on close" : "关闭时最小化到托盘";
```

XAML 不用改（它绑的就是这个名字）。补完跑 `tools/probe`——它会检查两个语言目录有没有空条目。

`Settings.CloseToTray` 本身是好的（默认 `true`、读写正常），坏的只有界面上的**标签**。

修完复核（2026-11-28）：`Strings` 现为 96 个属性；`build.ps1` 0 警告 0 错误、**262.5 KB**（多这一个字符串约 1 KB）；
中英两张 `settings*.png` 都正常显示「关闭时最小化到托盘 / minimize to tray on close」，英文没被截断；
`tools/probe` 的 `string catalog` 两项仍是 ok（中英都无空条目）。

### 14. CI（2026-11-28 新增，`.github/workflows/build.yml`）

`windows-latest` 上六步：checkout → 打印工具链 → `./build.ps1` → `dotnet run --project tools/probe -c Release` → 把版本/大小/SHA256 写进 job summary → 上传 `dist/MemMop.exe` 作为 artifact。

**两步都不能省**：`build.ps1` 保证「artifact 里的二进制确实来自这个提交」（这正是代码签名服务要的「可验证构建」）；`probe` 保证「能编译、但把七区域或双语目录改坏了」这类事在 CI 就红，而不是到用户机器上才发现。

**三个坑**：

- `build.ps1` 里的 banner 走 `Write-Host`（information 流），`Tee-Object` 默认抓不到。**要加 `*>&1`**：`./build.ps1 *>&1 | Tee-Object -FilePath build.log` 才能连 banner 一起落盘（2026-11-28 补的 0 警告 gate 就依赖这个，扫的是 `': warning '`）
- probe 在本机会固定 16/17（见 §九：沙箱按可执行文件所在位置拦截），**CI 里不是这样**，所以 `Verify` 是真 gate。看到本机失败就去注释它，等于把门拆了
- 版本号里的 git sha 由 SDK 的 SourceLink 逻辑自己取 `HEAD`，浅克隆就够，不需要 `fetch-depth: 0`

**跑过了（2026-11-28）**：build #1（`307d46d`）**43 秒绿**，build #2（`91ed00b`，多了 `Test` 一步）**1 分 3 秒绿**。由此确认两件原本只是推测的事：

- `windows-latest` **自带 .NET Framework 4.7.2 targeting pack** —— 那个 `Microsoft.NETFramework.ReferenceAssemblies` 兜底用不上，别急着加
- `probe` 在 runner 上是**全绿**的，也就是说 §九 那条「从工作区启动的 exe 写不了工作区外」确实是本机沙箱的毛病，不是代码的

**0 警告现在是被机器守着的（2026-11-28 补）**：`Build` 步骤把输出带 banner 一起扫，出现任何 `: warning ` 就 `throw`。正例（干净构建 → 退出 0）与负例（注入 `#warning` → 被拦下）都验过。

**还没做的**：没有 tag 触发的 release 附件——`v0.9.0` 的 exe 仍是手工传的。

### 15. 单测（2026-11-28 新增，`tools/tests`）

65 项，`dotnet run --project tools/tests -c Release`，退出码非 0 即失败；CI 里紧接 `build.ps1` 跑。

**为什么没用 xunit**：这台机器上 `dotnet test` 根本起不来。报「未能从文件 …testadapter.dll 加载扩展」+「没有可用测试」，诊断日志的真因是缺 `Microsoft.Bcl.AsyncInterfaces`；把它加进项目也没用，因为 VSTest 找的是**它自己目录**下那份（见 §九）。与其为一个跑不起来的适配器折腾，不如照 `tools/probe` 的老路子：一个零依赖的 exe。测试按 xunit 的形状写（`Assert.cs` 是垫片），环境允许那天删掉垫片换真包即可。

**覆盖什么**：

| 对象 | 锁住的规则 |
|---|---|
| `AutoCleanPolicy` | 自动运行只碰保守四区；间隔边界是 `>=`、`MarkIntervalRun` 会重新计时；阈值是**严格大于**且按「占用」而非「可用」算，**待机缓存不算占用** |
| `MemoryHistory` | 回绕之后 `[0]` 永远是还在手里的最旧一条；`Tail` 顺序；空/越界 |
| `CleanHistory` | 倒序、容量、`Clear` 后可再用 |
| `CleanRecord.TotalFreed` | 负数项不计入，否则一次失败会吃掉别的区域的真实释放 |
| `Strings.Size` | 1 GB 以下必须是 MB（12 MB 不能显示成 0 GB）；小数点是 Invariant，不跟系统区域走 |
| `BuildHistoryCsv` | 表头两列（`区域` + `区域ID`）、一行一个「区域 × 清理」、最新的在前、字节是原值、GB 保留三位 |
| 滑块档位 | `AutoCleanMinutes` / `LowMemoryPercent` ↔ 档位索引 0–4 的映射 |
| 图表分桶（`RefreshChart`） | **摆动超过 1.5% 的桶取极值而不是均值**——6% 的清理不能被画成 3%；回落取谷、上升取峰、原地折返取离均值更远的一侧；空桶沿用前值、不砸零；不足两桶不画线；`ChartMaximum` 取最新读数、`ChartSpanSeconds` = 桶数 × 桶宽 |
| 白名单接线 | 修剪器读到的是**设置里的实时名单**，不是启动快照；大小写不敏感；整名匹配（不剥 `.exe`、不接受前缀） |
| 清理汇报 | `BuildSummary` 四种形态（有释放 / 有失败 / 无释放 / 负值不计入）；`Complete` **先写 `Summary` 再发事件**，通知不能报「清理中…」 |

**验证过它真的会红**：两次变异，各由**正好该红的那几条**抓住——

| 注入的错 | 谁抓住 |
|---|---|
| `SafeAreas` 里塞一个 `WorkingSet` | 2 条（保守四区的集合与筛选） |
| `SwingPercent` 改成 1000（所有桶退回均值） | 3 条（回落 / 上升 / 折返） |
| `new WorkingSetReclaimer()` 不带名单（回到原 bug） | 1 条（白名单接线） |
| `Complete` 里先发通知后写结果（回到原 bug） | 1 条（通知带的是旧摘要） |

不做这些的话，"65 项通过"和"65 项什么都没测"看起来是一样的。那个摆动阈值变异还暴露出**我第一版图表测试是假的**：两次 `Fill` 之间留了 3 秒空档，跃变被切到两个桶里，每桶只见到一种值，均值天然等于极值——注入 bug 后照样绿。改成让跃变落在**桶内部**（`FillWithStep`）才真正测到那条规则。

**图表测试的两条约束**（写之前不知道会踩）：

- `ChartValues` 里是**已用字节数**，不是百分比；控件拿 `ChartMaximum` 归一化，所以"线的高度 = 占用率"是控件算出来的
- 桶值会 `(long)` 截断，80 GB 的桶可能回来是少一个字节，所以断言留了 1 MB 容差
- `RefreshChart` 自己读时钟，所以样例一律从**半个桶**的位置开始，避免毫秒级漂移把读数推进相邻桶

**为可测性开了一个口子**：`MemorySnapshot.FromFigures`（`internal`）。阈值边界只能拿构造出来的快照验，否则测的就是这台机器此刻的内存。程序本身仍然只走 `Capture()`。

### 16. 对照实现核 SPEC（2026-11-28）：找出两个真 bug

按 §2–§10 逐条对着代码核了一遍。**两个是代码缺陷，不是文档问题**：

| 缺陷 | 现象 | 原因 |
|---|---|---|
| **白名单整页无效** | 加了排除进程，清理照样收缩它 | `MainViewModel` 构造 `WorkingSetReclaimer` 时**没传 `excluded`**，构造函数默认空列表。页面在、注册表存了、能增删排序，唯独清理不读 |
| **通知永远报「清理中…」** | 清理完的气泡显示「清理中…」而不是结果 | `CleanCompleted?.Invoke(Summary)` 写在 `Summary = …` **之前**；字符串是值传递，气泡拿到的是运行中那个值 |

修法：第一个把 `excluded` 改成**每次运行现读的 provider**（`Func<IReadOnlyCollection<string>>`）——名单能在运行时改，启动时抓一份快照等于「改完要重启」；第二个把赋值挪到 `Invoke` 之前。

**其它对不上的（文档问题，已改 SPEC）**：

- §4.3 承诺被排除的两项标注「自动清理默认跳过」—— **没实现**，已标为未实现（加这行会突破 §6 的 10–18 字上限，要先决定放在哪）
- §4.4 写 `ToMemoryUnit()` —— 这个方法不存在，实际是 `Strings.Size()`
- §4.5 写三行通知 —— 实现是**一行**，而且没有「已提交释放」这个量
- §7 写「版本号 = 构建号三位直译」和 `MemMop_0NN.exe` —— 都没实现：版本号在 csproj 手写，产物是 `MemMop.exe`

**核过且成立的**（别再怀疑）：§3 九个默认值全对；§4.1 关闭→托盘 + 气泡只弹一次 + 静默启动弹同一条；§4.2 忽略大小写、不做归一化；§4.4 `≤ 0` 写「无变化」；§5 专用工作集（`PROCESS_MEMORY_COUNTERS_EX2.PrivateWorkingSet`）与「不含共享页」标注；**§6 七条代价说明全在 16–18 字，正落在 10–18 的要求里**；§7 `requireAdministrator` 与 `schtasks /SC ONLOGON /RL HIGHEST`；§10 分层（`DllImport` 只出现在 `NativeMethods` 和 `HotkeyService`；`CleaningEngine.Run(areas)` 不知道手动/自动）。

**回归保护（同日补上）**：这两个 bug 当初都没法测，因为它们要真进程、真清理。`CleanRunReportingTests` 9 条把断点挪到了能断言的位置：

- `WorkingSetReclaimer.IsExcluded(name, list)` 抽成纯判定：大小写、整名匹配、空名单
- `MainViewModel.AllReclaimers` 与 `WorkingSetReclaimer.ExcludedNow` 改成 `internal`（测试工程把源码编进同一程序集，所以不扩大公开 API），于是「名单是不是实时读的」可以被断言 —— 这正好是原 bug
- 清理汇报拆成 `BuildSummary(selected, results)`（纯函数，四种文案形态）与 `Complete(...)`（写 `Summary` 再发事件，两步骤锁在同一个方法里，无法再拆散）

**踩到的坑**：用 `Copy-Item` 备份还原源码时会把文件时间戳一起还原成旧值，MSBuild 认为不用重编，于是继续跑**变异后的旧二进制**，报出来的失败是假的。还原后必须 `dotnet build --no-incremental`（或 touch 文件）再跑。

### 17. 两处界面修正（2026-12-02，用户报的）

**提示气泡**：之前根本没有 `ToolTip` 样式，吃的是系统默认皮 —— 深色窗口上是一块米色底 + 深色字，读起来费劲。现在在 `Theme/Styles.xaml` 里显式定义：白底、黑字、浅灰边框、圆角 4、`HasDropShadow=False`，并自带模板。

`Style.Resources` 里那份 `TextBlock` 覆盖**不能删**：别处的隐式 `TextBlock` 样式会把字涂成主题色（暖白），在白色气泡上等于隐形。继承抢不过本地样式，所以必须写这一份。

**它没有截图验证**：tooltip 不在视觉树里，`tools/shot` 渲染不到，只能靠代码保证。

**主页趋势线刻度**：`LineChart` 新增 `ShowScale`，配合 `Bare` 使用。趋势线是自动缩放的（§六.5 的决定：最小跨度 10 个百分点，防止把 2% 的抖动画成山），但自动缩放的图**不说自己缩到哪** —— 同一根线在别的机器上可能是 40%，于是"看都看不懂"。现在左侧留 30px 装三条点划刻线，标出真实百分比（例：80 / 75 / 70），用户截图里那次清理的 6% 降幅一眼能看出来。

`Bare` 仍然是"没有坐标轴"那条路，`ShowScale` 只加一个窄刻度栏；统计页走非 `Bare` 分支，未受影响（已看图确认）。

### 18. 主页进程表重排（2026-12-02，用户报的）

三件事（第一轮之后按用户反馈又改了一轮）：

1. **进程数移到名字后面**，只留数字（`chrome 13`）。原来它独占一列、排在占用内存之前，本意是对齐 —— 但每行是独立的 `Grid` 且列宽是 `Auto`，**行与行之间根本没对齐过**，只留下"这个数字是什么"的疑问。**不加乘号**：用户指出 `×13` 会被读成"乘以 13"，不是在说子进程数。
2. **加占用占比列**，在内存和按钮之间。分母是**整机物理内存**，不是前 N 行合计：换个窗口、清一次内存，前者的含义都不变。格式是**两位有效数字**：≥10% 省掉小数（`25%`），10% 以下保留一位（`1.4%`、`0.2%`），小于 0.1% 一律写 `0.1%` —— 32 GB 机器上取整会得到一列 0% 和 1%，写进百分位的数字则纯是噪音。
3. **优化按钮换成扫帚**。原来画的是下载样式（向下箭头 + 一道横线），语义正好相反：这一步是把内存**从进程里挪走**，不是取回来。程序名就是 MemMop，用扫帚。

**图标试了六轮才对**，每一轮都是把 `home.png` 里按钮那块裁出来按 16 倍最近邻放大（`System.Drawing`）看出来的 —— 16px 的东西肉眼判断不了：

| 版本 | 放大后的实际观感 |
|---|---|
| 手绘：闭合梯形 | **灯罩** |
| 手绘：长柄 + 三根细线刷毛 | 火柴人 / 鸟爪 |
| Lucide `broom` 描边 | 一团糊，细节笔画糊在一起 |
| Lucide 实心扇面 | 像**铲子/叶子**：缺"刷毛之间有缝"这个特征 |
| Font Awesome `solid/broom` | 像**刷子**：头太圆太大、柄太短 |
| Phosphor `broom`（镜像） | 更糟：内壁细到亚像素，16px 下糊成一根粗描边 |
| **自绘：长柄 + 实心刷头切两个缺口** | ✅ 头占约 40%，三股刷毛的缝留在轮廓上 |

结论：**填充式图标的细节在 16px 就是会消失**，所以刷毛必须烘进轮廓（缺口），不能画成细线。三家现成图标都是为大尺寸设计的，这就是最后自绘的原因 —— 构图参考了它们，路径一条没用（见 `PROVENANCE.md`）。

坐标按**1 单位 = 1 像素**写（`Stretch=None`），所以 1.5 的柄宽就是 1.5px，不会被缩放再糊一次。方向按要求是**左上（柄）→ 右下（刷头）**。

**对齐现在靠固定列宽**（64 / 42），不再靠 `Auto`。

数据侧：`ProcessUsage` 多了 `Share` 与 `ShowInstances`，`ProcessUsageReader` 传入总内存（单进程不显示数量）。测试 5 条：占比分母、≥10% 省小数、<10% 留一位、下限 0.1%、单进程不显示数量。

### 19. 文档对齐与一个真缺陷（2026-12-11，用户让"排查问题并更新文档"）

做法：先跑 `build.ps1` / `tools/tests` / `tools/probe`，再把 README、SPEC、本文件、CLEANUP 里的每个数字和说法拿去对代码。
**不先改文档，先让文档说清它错在哪。**

**验证实测**：`build.ps1` 0 警告 0 错误，产物 265.0 KB / `0.9.0+bfee1fa`；`tools/tests` **65 项通过**；
`tools/probe` 在工作区里 **16/17**，把 `Probe.exe` 复制到 `%TEMP%` 再跑 **17/17**（§九 那条沙箱结论仍然成立）。

#### 19.1 开机自启的"假勾选"能长期存在（真缺陷，未修）

现象：本机 `HKCU\SOFTWARE\MemMop` 里 `RunOnStartup=1`，而计划任务 `MemMop` 不存在 ——
`schtasks /Query`、`Get-ScheduledTask`、`TaskCache\Tree`、`System32\Tasks` 四处都查过。

**这个值不是 2.x 写的**：2.x 的 setter 在 `AutoStart.Set` 失败时回滚，不存值。
也不是 1.x 在 2026-11-01 之后写的：`0f72f09` 起 1.x 同样向计划任务核实。
**它最可能是继承来的**，证据在事件日志里（Application 日志，源 `忆干二净 MemMop`，共 16 条）：

| 时间 | 事件 |
|---|---|
| 2026-10-31 20:13:53 | `Settings migrated from the machine key to the current user key: SOFTWARE\MemMop` |
| 2026-10-30 19:02 ~ 2026-11-01 14:50 | 其余 15 条全是 `Optimize` 与两条启动异常，**没有一条提到任务或自启** |

链条：上游 WMC 3.0.8 把设置存在 HKLM，自启靠 `HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run` 里的一个 Run 项；
1.x 的 `Migrator.Run()` 在版本 ≥ 2.9 时**删掉那个 Run 项**（注释写着"改用计划任务以免 UAC"），但**不创建任务**；
而 1.x 在 2026-11-01 之前既不在启动时按存储值补建任务（`ApplyRunOnStartup(Settings.RunOnStartup)` 是 `0f72f09` 才加的），
setter 也不核实就存值。所以"值为 1、什么机制都没有"是 1.x 能留下的合法状态，2.x 把它原样读了进来。
（不能完全排除是 1.x 在 2026-11-01 之前勾选过 —— 那时的 setter 不核实就存值；两种情况留下的现场一样。）

**2.x 的缺口**：`AutoStart.IsEnabled()` 只在 `Set` 里被调用。启动时 `Settings.Load()` 直接信任存储值，
复选框绑到它，没有任何地方拿它跟计划任务对账。防线只覆盖**切换的那一刻**，覆盖不了**存量的状态** ——
而 `MainViewModel.RunOnStartup` 的注释写的正是"a check that lies is worse than no check"。

**修法（待决定，没动代码）**：启动时对一次账 —— `Settings.RunOnStartup != AutoStart.IsEnabled()` 时以计划任务为准改写存储值并记一条日志。
让 getter 每次问计划任务也能解决，但每次重绘都起一个 `schtasks` 进程，不划算。
本机当前状态二选一：建任务（让设置成真）或把注册表值改成 0（让界面诚实）。**两者都改用户机器状态，没有替用户做。**

**查不到的部分**：计划任务的 Operational 日志在这台机器上是关闭的（`Get-WinEvent -ListLog` 的 `Enabled` 为空），
所以"任务是何时、被谁删的"没有记录可查，只能靠上面这条链推理。

#### 19.2 文档漂移七处（已改）

| 文件 | 原来写的 | 实际 |
|---|---|---|
| SPEC §2.1 | 进程表"前 10 名"、"↓ 按钮" | `ProcessUsageReader.Read(12)`；按钮是自绘扫帚；多了占比列，实例数跟在名字后面；列宽固定 64 / 42 |
| SPEC §2.1 | 趋势线"80px"、"上方标注窗口长度" | 高度是 `*`（吃满余量）；标签在**下方**；`ShowScale` 加了左侧刻度栏 |
| README | "尚未完成：自动更新" | SPEC §8 把自动更新列为**非目标**。README 改成"明确不做" |
| 本文件 §一 | HEAD `52881e6`、127 个提交、CI 只有 build + probe | `bfee1fa`、148 个提交、CI 是 build（零警告门）+ test + probe |
| 本文件 §二 | `MainViewModel` 1300 行、`Strings` 约 90 个属性 | 1353 行、123 个属性 |
| 本文件 §六.13 | "全仓其余文本都用 `{c:Text}`，只有这一处写作 `Path=`" | **6 处** `Path=`（四个页签头 + 主页清理按钮 + 关闭到托盘），属性都在所以显示正常，但都违反"一律用 `{c:Text}`" |
| CLEANUP.md | "仍未 push，本地领先 82 个提交" | 早已推平；该文件加了 §七 现状复核 |

#### 19.3 顺手清掉的两处

- `dist\MemMop.exe` 原本是 `0.9.0+d22137e` 编的，比 HEAD 落后一个提交（最后一次扫帚方向修正没进 exe）。
  重跑 `build.ps1` 后是 `0.9.0+bfee1fa`。
- `MemMop\debug.log` 是**搜狗输入法**的运行日志（`SGRenderLog`），不是 MemMop 的，
  被 `.gitignore` 的 `*.log` 吞掉所以一直没被发现。真正的日志在 `%LOCALAPPDATA%\MemMop\memmop.log`。

---


---

## 七、文档地图：哪份可信

| 文件 | 内容 | 可信度 |
|---|---|---|
| `README.md` | 项目介绍、功能、构建、验证、许可证 | **可信**（2026-12-11 更新：自动更新改成"明确不做"、进程表补占比列；265 KB、65 项测试、七个开关） |
| `docs/SPEC.md` | 产品规格：界面结构、设置与默认值、行为规则、指标口径 | **可信**（2026-11-28 对照实现核过 §2–§7：重写界面结构、通知改单行、版本与交付物命名更正，未实现的条目已标注；2026-12-11 改 §2.1：进程表 12 行 / 扫帚 / 占比列、趋势线吃满余量 + 刻度栏） |
| `docs/MEMORY-API.md` | 每个内存区域用什么系统调用、代价、已知坑 | 可信 |
| `docs/PROVENANCE.md` | 来源记录 | 可信 |
| `docs/EDITING.md` | 修改纪律与验证流程 | 可信 |
| `docs/WORKFLOW.md` | **一轮工作怎么走、约定、踩过的坑** | 可信（2026-11-07 新写） |
| 本文件 | 状态、历史、暂缓的事 | 可信 |

**`D:\MemMop\docs\`（仓库外那份）是旧副本**，SPEC 和 EDITING 内容与仓库里的不同，不要用。

---

## 八、工作区布局（`D:\MemMop`）

```
MemMop/          仓库（git）
  src/           源码
  tools/         probe / shot / measure
  docs/          文档
  dist/          构建产物（gitignore）
refs/wnmc/       MemMop-Archived 的 checkout（旧项目，只读参考）
MemClean/        旧 MemClean 工具的反编译材料（只读参考）
tools/mmshots/   21 张截图（当前状态的一套）
tools/probe_memory_lists.ps1   探测内核内存列表偏移的独立脚本
review/         2026-12-02 那轮的过程图（扫帚图标六轮 16 倍放大对比、主页与设置截图）——**不是**当前状态
docs/            旧副本，不要用
CLEANUP.md       早期清理计划，已执行完；2026-12-11 加了现状复核（§七）
```

---

## 九、环境坑（这一轮实际踩到的）

| 坑 | 现象 | 处理 |
|---|---|---|
| **PowerShell 多行 `.Replace()` 静默失败** | 脚本里的 `\n` 匹配不上文件的 `\r\n`，替换不生效且不报错 | 多行改动一律用 `edit` 工具，不用脚本 |
| **DSH 沙箱禁止子进程写工作区外** | 截图工具写注册表、写 `%LOCALAPPDATA%` 都失败；PowerShell 直接写却成功 | 涉及这两处的验证只能靠代码审查，或让用户在真实环境跑 |
| **`pack://` URI 必须带程序集名** | `pack://application:,,,/Assets/x.ico` 在截图工具里解析失败（它把 XAML 编进自己的 exe） | 写成 `pack://application:,,,/MemMop;component/Assets/x.ico` |
| **`record` 在 net472 上编译不过** | `CS0518: IsExternalInit 未定义` | 用普通 `readonly struct` + 构造函数 |
| **`System.Drawing.Icon` 读不了 PNG 压缩的 ico 条目** | 返回彩色噪点，尺寸却是对的 | 128 及以下存成 32bpp DIB，256 用 PNG |
| **`MarkupExtension` 返回 Binding 要自己 ProvideValue** | `"Binding" 不是属性 "Text" 的有效值` | `return binding.ProvideValue(serviceProvider)` |
| **`[MarkupExtensionReturnType(typeof(string))]` 会破坏绑定** | 同上 | 不要加这个特性 |
| **`TimeSpan * int` 在 net472 上不存在** | 编译错误 | `now.AddSeconds(-5 * n)` |
| **`Math.Clamp` 在 net472 上不存在** | 编译错误 | `Math.Max(0, Math.Min(...))` |
| **WinForms + WPF 同时引用导致类型歧义** | `Brush` / `Pen` / `Size` / `Binding` / `MessageBox` 都不明确 | 加 `using Brush = System.Windows.Media.Brush;` 之类的别名 |
| **截图工具编译了应用的 XAML** | 改了 XAML 不重建截图工具，渲染的是旧界面 | `build.ps1` 已经会一起构建 |
| **`VerticalAlignment="Stretch"` 在 StackPanel 里无效** | 子元素拿不到剩余高度 | 换成 `Grid` + `Height="*"` 的行 |
| **`ContextMenuStrip` 的 `Region` 会裁掉边框** | 圆角之后四个角缺一块 | 边框也画成圆角路径 |
| **git over HTTPS 默认不可用**（2026-11-28） | `git push` / `ls-remote` 报 `schannel: AcquireCredentialsHandle failed: SEC_E_NO_CREDENTIALS (0x8009030E)`。看着像缺凭据，其实是 schannel 后端坏了 | 加 `-c http.sslBackend=openssl`，或 `git config --global http.sslBackend openssl`。否则 §一 的『每次提交都推』一步都走不通 |
| **本地克隆没有 tag**（2026-11-28） | `git tag` 是空的，但远程 `v0.9.0` 存在（指向 `688ac5f`） | 这个克隆从没 `fetch --tags`，不是发布丢了。补一次 `git fetch --tags` |
| **从工作区里启动的 exe 写不了工作区外**（2026-11-28） | `tools/probe` 的 `log / writes a file` 必然失败（`UnauthorizedAccessException`）。但把**同一个 `Probe.exe` 复制到 `%TEMP%` 再跑就是 ok** | **不是代码缺陷**：DSH 沙箱按可执行文件所在位置设限。所以本机 probe 固定 **16/17**，别当回归；**GitHub runner 没有这个限制**（2026-11-28 已在 CI 上确认：probe 全绿）。`tools/shot` 那句 `can't open file for write !` 也是同一回事——渲染器写临时目录被拒，21 张图照样出。**2026-12-11 复验：16/17 与 17/17 都仍然成立** |
| **从 `%TEMP%` 跑探针会写用户的真实日志**（2026-12-11） | `Probe.exe` 复制到 `%TEMP%` 后不再被沙箱拦，于是它的 `log / writes a file` 往 `%LOCALAPPDATA%\MemMop\memmop.log` **追加一行 `probe`** | 验证完把那一行删掉，否则用户的日志里留一条无意义记录。删的时候按字节删（`probe\r\n` 七个字节），别用 `Set-Content` 重写——编码和换行会变 |
| **计划任务的 Operational 日志默认是关的**（2026-12-11） | 想查"某个任务什么时候被删的"，`Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-TaskScheduler/Operational'}` 报"找不到任何与指定的选择条件匹配的事件" | **别把这当成"没有事件"的证据**。先用 `Get-WinEvent -ListLog` 看 `Enabled`；这台机器上它是空的，日志根本没开。查历史行为改用 Application 日志（见下一条） |
| **Application 日志里有 1.x 与早期 2.x 的记录**（2026-12-11） | 源 `忆干二净 MemMop` 16 条（2026-10-30 ~ 11-01，含一条 `Settings migrated from the machine key to the current user key`）；源 `MemMop` 6 条（2.x 早期把日志写进事件日志时的 `started, version …`） | 排查"这个设置值是什么时候来的"先查这里，比翻代码快。2.x 从 2026-11-06 起改成写文件，事件日志里就只剩那 6 条 |
| **`dotnet test` 起不来**（2026-11-28） | `dotnet test` 报「未能从文件 …xunit.runner.visualstudio.testadapter.dll 加载扩展」，随后「没有可用测试」。`--diag` 里的真因是缺 `Microsoft.Bcl.AsyncInterfaces`（SDK 10 的 test platform 要它） | 加进项目也没用——VSTest 找的是**它自己目录**下那份。所以单测用了自带 runner（§六.15）。CI 上不需要 VSTest，`dotnet run` 直接跑 |
| **`Path=` 绑定字符串会静默失败** | `{Binding Source={x:Static core:Strings.Current}, Path=X}` 里 `X` 不存在时**不报错、不崩**，直接渲染成空白 | 一律用 `{c:Text}` 标记扩展；`Strings` 是 `sealed`，反射路径拼错只有看图才发现（见 §六.13） |

---

## 十、一句话

**功能做完了，文档对齐了，许可证定了，发布过了。剩下的都是"给别人用"才需要的东西** ——
以及一件不是"给别人用"的事：**开机自启的存量状态不与计划任务对账**（§六.19.1，未修）。

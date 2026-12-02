# 工作流程

这个项目是怎么推进的。写给下一个接手的人，也写给下一个会话的我自己。

---

## 一、一轮工作的形状

```
读 → 改 → 构建 → 渲染 → 看 → 提交 → 推送 → 记文档
```

### 1. 读

**改之前先读。** 不是读一遍文件，是读**要改的那一段**——`read` 带 `offset`/`limit`，看清楚上下文再动手。

改一个属性之前，先 `grep` 它被谁引用。这个项目里已经出现过三次「改了没人用的东西」和「删了还有人用的东西」。

### 2. 改

**多行改动一律用 `edit` 工具，不用脚本。**

PowerShell 的 `.Replace()` 在 CRLF 文件上会静默失败——脚本里的 `\n` 匹配不上文件的 `\r\n`，替换不生效，也不报错。这一轮踩了至少五次，每次都是「以为改了，构建出来还是旧的」。

单行的、确定的替换可以用脚本；多行的、带缩进的，用 `edit`。

### 3. 构建

```powershell
pwsh -NoProfile -File build.ps1
```

**每次改完都构建。** 目标是 **0 警告 0 错误**——这个项目从某个提交开始一直是干净的，别让它退化。

构建失败时先看完整错误，不要猜：

```powershell
dotnet build src\MemMop\MemMop.csproj -c Release --nologo -v q 2>&1 | Select-String -Pattern 'error'
```

### 4. 渲染

```powershell
& 'tools\shot\bin\Release\net472\Shot.exe' 'D:\MemMop\tools\mmshots'
```

**改了任何 XAML 都要重新渲染。** 截图工具把应用的 XAML 编进自己的 exe，不重建的话渲染的是旧界面。

`build.ps1` 已经会一起构建截图工具，所以正常流程下不用单独处理。

### 5. 看

**渲染完必须真的看那张图。** 不是「应该没问题」，是 `read_image` 打开它。

这一轮靠看图发现的 bug：

| 图 | 发现 |
|---|---|
| `home.png` | 进程表是空的（`RefreshProcessUsage` 只在展开时调用） |
| `statistics-chart.png` | 曲线整个空白（`overlap` 的减数写反了） |
| `settings-autoclean.png` | 和 `settings.png` 字节级相同（卡片在折叠线以下，没滚动） |
| `statistics-chart.png` | 清理降幅显示 `-3%` 而不是 `-6%`（分桶把尖峰平均掉了） |
| `about-en.png` | 设置页的「Language」被截成「Languag」（固定宽度装不下英文） |

**这些没有一个会报错。** 只有看图才能发现。

### 6. 提交

```
type(scope): lowercase prose sentence
```

例：

```
feat(statistics): both axes are divided into fifths and labelled, with grid lines
fix(clean): a run that throws reports it instead of taking the process down
docs: the handoff stops describing work that is already done
build: 0.9.0
```

- `type` 用 `feat` / `fix` / `docs` / `build` / `chore` / `refactor`
- `scope` 是模块名，可省略
- **正文小写开头，一句话说清做了什么**，不用句号
- 不写「update」「improve」这种没有信息量的词

### 7. 推送

```powershell
$env:GIT_TERMINAL_PROMPT = "0"
git push origin main
```

**每次提交都推。** 这个项目曾经有 113 个提交只存在于一块磁盘上，那是四天的工作。

`GIT_TERMINAL_PROMPT=0` 让它在没有凭据时立刻失败，而不是挂在那里等输入。

### 8. 记文档

**做完一件事就更新 `docs/HANDOFF.md`。** 不是最后统一写——那时候细节已经忘了。

记录的重点不是「做了什么」，是**「为什么这么做」和「踩了什么坑」**。前者下次还会遇到，后者下次还会踩。

---

## 二、约定

### 代码

| 约定 | 说明 |
|---|---|
| 注释写「为什么」 | 不写「这行在做什么」，写「为什么不是另一种做法」 |
| 不吞异常 | 要么处理，要么记录，要么让它抛。空 `catch` 一律不允许 |
| 用户可见的字符串进 `Strings` | 不硬编码，中英各一份 |
| 布局用 `Grid` 不用 `StackPanel` | 需要「吃掉剩余空间」时 `StackPanel` 做不到 |
| 颜色从主题读 | `DynamicResource`，不写死十六进制 |

### 文档

| 文件 | 什么时候改 |
|---|---|
| `README.md` | 功能、构建方式、许可证变化时 |
| `docs/SPEC.md` | 产品决策变化时（**不是**实现细节） |
| `docs/HANDOFF.md` | 每完成一件事 |
| `docs/WORKFLOW.md` | 流程或约定变化时 |

### 截图

`D:\MemMop\tools\mmshots` 里是**当前状态的一套**，每次重渲染直接覆盖，不留历史——历史在 git 提交里。

新增界面状态时，在 `tools/shot/Program.cs` 里加一行 `Render(...)`，并更新 `mmshots/README.md` 的清单。

---

## 三、验证手段

| 手段 | 能验什么 | 不能验什么 |
|---|---|---|
| `build.ps1` | 编译通过、0 警告 | 运行时行为 |
| `tools/tests` | 自动清理规则、两个环形缓冲、CSV 导出、尺寸格式化、滑块档位、图表分桶、白名单接线、清理汇报（65 项） | 任何碰真实系统调用的东西 |
| `tools/probe` | 内存四段加得起来、双语无空条目、七区域齐全、日志能写、热键默认值 | **清理本身**（需要管理员权限） |
| `tools/shot` | 界面长什么样、双语是否完整、布局是否撑满 | 交互（悬停、点击） |
| `tools/measure` | 自绘元素的包围盒与偏移 | 同上 |
| 手动跑一次 | 真实清理效果、托盘、热键、开机自启 | 需要管理员权限和真实桌面 |

**测试覆盖的是纯逻辑**：自动清理的规则、两个环形缓冲、CSV 导出、尺寸格式化、滑块档位。清理的系统调用本身仍需管理员权限，那只能靠手动跑。

---

## 四、踩过的坑

完整清单在 `docs/HANDOFF.md` 第九节。这里只列最容易再踩的三个：

**1. PowerShell 多行替换静默失败**

脚本里的 `\n` 匹配不上 CRLF 文件的 `\r\n`。替换不生效，不报错，构建出来还是旧的。

**多行改动一律用 `edit` 工具。**

**2. 截图工具编译了应用的 XAML**

改了 XAML 不重建截图工具，渲染的是旧界面。`build.ps1` 已经会一起构建，但单独跑 `dotnet build tools/shot` 时要记得。

**3. 沙箱禁止子进程写工作区外**

截图工具写注册表、写 `%LOCALAPPDATA%` 都失败，但 PowerShell 直接写却成功。涉及这两处的验证只能靠代码审查，或者让用户在真实环境跑。

---

## 五、这个项目的性格

写在这里，因为它决定了上面所有约定：

- **不伪造数字。** 释放量是实测的差值，测不出来就写「无变化」。12 MB 不能显示成「0 GB」。
- **不隐藏代价。** 每个清理区域旁边必须写它会让什么变差。
- **不承诺做不到的事。** 清理内存不会让电脑变快，这句话在 README、关于页、Release 说明里都写着。
- **布局不撒谎。** 数据不足时线从右边长出来，不拉伸；空着就是空着。

改这个项目的时候，如果某个改动让上面任何一条变得不成立，那多半是改错了。

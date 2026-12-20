# Luxcinder 开发工具

与本体共用一个 Git 仓库，运行时仍为独立的客户端 Mod。无需安装 HERO’s Mod；存在时额外注册一个打开面板的按钮。

## 目录

```text
Luxcinder/
  Luxcinder.csproj              游戏本体
  Common/DevelopmentBridge/    默认编入的轻量桥接入口
  Dev.ps1                      统一构建和安装入口
  Tools/
    LuxcinderDevTools/          独立工具 Mod、配置模板、编译器和测试
    LuxcinderDevBridge/         桥接协议文档
```

本体不引用工具程序集，工具不引用本体或 HERO 程序集，双方通过 `Luxcinder.Dev.v1` 的字符串／JSON 协议通信。Production 发布构建排除开发桥接、监听器、工具面板和工具资源。源码在一起不改变运行时边界。

## 你自己日常使用

1. 首次安装好开发版；进入单人测试世界，按 **F10** 打开工具。
2. F10 → 实时调试查看监听状态和最近刷新记录。
3. 展开实时参数，用 − / + 调整或恢复单项默认；点击“保存当前参数”持久化。也可直接保存配置、已有贴图、音效、`.fx` 或 `.luxscript2`，等待约 600 ms；F8 可主动刷新。
4. 实时调试页可召唤幽海神像、重演围栏/锁定/侧翼攻击或随机光路。等待入场结束、四根石柱就绪，三叉戟不在攻击时使用。
5. 改 C#、注册内容、资源路径／帧布局、HJSON 后重新构建并加载。游戏内“构建并重新加载”和普通 dotnet build 默认包含桥接；已启用 LuxcinderDevTools 时加载后自动连接，无需手动开启。首次安装工具及正式发布使用下面的脚本。

独立参数配置是 tModLoader 保存目录下的 `LuxcinderDevTools/Profiles/AquariusMirus.json`；缓存为同级 `Cache/Shaders/`。这些个人配置不属于仓库，分享源码不会覆盖他人的参数。旧的 `/luxreload` 和 `Tools/Dev/LiveTuning.json` 已停用。

## 别人拿到 GitHub 源码

前提：Windows、兼容的 tModLoader、.NET 8+ SDK。克隆完整仓库，目录名保持 **Luxcinder**（下载 ZIP 后请去掉目录名的 `-main` 后缀）。不要求与作者相同盘符，也不要求额外克隆工具仓库。

在仓库根目录运行，将路径替换为自己的安装位置：

```powershell
powershell -ExecutionPolicy Bypass -File .\Dev.ps1 -TmlInstall "D:\SteamLibrary\steamapps\common\tModLoader" -StageOnly
```

两份开发包生成在仓库 `bin/Packages/Development/Mods/`。保存并退出游戏后安装：

```powershell
powershell -ExecutionPolicy Bypass -File .\Dev.ps1 -InstallStaged
```

脚本检查占用、备份已安装包，然后安装匹配的 Luxcinder 和 LuxcinderDevTools。备份为 `bin/PackageBackups/`。默认安装到当前用户文档的 `My Games/Terraria/tModLoader/Mods/`；自定义 SavePath 用户请加 `-ModsPath "自己的 Mods 目录"`。安装不修改世界、角色和启用列表。

启动游戏，在模组列表启用本体和开发工具，以及本体要求的依赖，加载后进入单人测试世界。按 F10。HERO’s Mod 可选。只有两份 `.tmod` 而没有本地源码时，可进行 BOSS 测试与临时参数调整；文件监听需要能找到源码目录。

普通玩家只需要正式 Luxcinder 及其原有依赖，不需要开发工具。未为此流程执行任何 Git 提交、推送或 GitHub 发布。

## 调试工作台（0.3.0）

F10 或工具箱物品打开同一个窗口；首次可用 `/luxdev toolbox` 获取入口物品。页面不再领取其他工具物品，也不再打开旧的调试面板。

- 标题栏拖移，右下角缩放。窗口位置、尺寸保存到 `LuxcinderDevTools/WorkbenchWindow.json`，重新进入保留，超出屏幕自动调整。
- 同一窗口提供建筑、女主对话、剧情任务、实时调试和暗色之海区域。搜索过滤当前页内容；参数与刷新记录原位展开。
- 建筑自动收录本体 Building 命名空间的多格 Tile（默认样式）及 `.shstruct` 结构模板。选择左侧/右侧，搜索连续空地和完整地基；补地基开关只在空格补石块。不覆盖已有方块或液体，绕过正常解锁/材料/生成条件。生成会修改当前世界。`.wld` 是完整世界，不作为建筑模板导入。
- 女主脚本与段落可只读预览，预览不启动对话或执行动作。播放/重播、段落跳转、停止、清断点均在工作台执行；正式播放遵循正常脚本行为，缺少女主实例时生成在玩家附近。
- 剧情任务支持节点跳转（同步关联任务）、单任务状态修改、全部剧情/任务/断点重置，不发任务奖励。节点跳转不赠送剧情检查所需物品。大范围操作原位确认，切换分组取消。
- 窗口打开期间为模态输入：拦截其他原生 UserInterface 更新，旧界面绘制时屏蔽指针和点击，屏蔽物品使用、右键和快捷栏滚轮。拖移/缩放保持捕获，关闭点击保留至松手，防止漏到世界中。游戏模拟继续运行。
- 世界调试命令仅支持单人存活角色；旧物品仍兼容已有背包。资源监听和 F8、`/luxdev reload` 保留。

### 暗色之海区域

从主世界可在此页直接进入暗色之海区域。抵达后，天气和效果按钮会定位到对应场景并收起工作台。天气使用游戏中的雨带、月相海雾、飑风、破浪、台风和水龙卷。效果页可查看 2D 与 2.5D 海面、船尾迹和飞沫。

水龙卷预览期间重新打开「天气」页，可逐次调整离船水平距离（每次 4 格）和离航线远近（每次 10 个百分点）。水龙卷会逐渐加速移向目标，再减速停下。连续点击会累加目标，当前阶段继续播放。面板显示两个方向的当前距离。

天气页顶部的小型和大型水龙卷按钮可以随时重播。白天、夜间、黄昏和飑风预设的降雨会持续到停止或切换预览，飑风的雷电仍播放一次。

选择「停止预览并恢复自然天气」还原预览前的时间和月相。「回到海面（晴海）」可从水下返回船上。

- 「漂浮体」下的「漂浮建筑」可查看漂浮遗迹和其他海上建筑，建筑蓝图条目会显示是否已生成。首次查看时会正常生成并保存，之后定位到已有建筑。
- 「漂浮建筑」中标为「重型漂浮物」的项目可预览风浪中的缓慢起伏。浪琴石廊、缺顶祈殿、盐井回廊、沉梯钟塔、浮城断垣、裂冠环殿、漫水千阶和断冠灯塔带有岛屿底座。
- 「漂浮体」下的「漂浮物体」可预览漂流树木和漂流草甸。木箱和甲板碎片可在生成它们的海上建筑周围查看。
- 「深海」提供浅海、中层、冷泉、深海与海沟底部的观测点，显示当前水深。沉水遗迹首次查看时会正常生成并保存，之后定位到已有遗迹。从主世界可潜入尼莫点，进入后可从同一页返回。
- 「山地天气」可在暗色之海区域前往奥林匹斯西港，在岛上预览轻雪或两个风向的暴风雪。暴风雪按游戏原有速度建立，强度随所在地形变化。可恢复自然天气。
- 「山地地标」可定位西港、双峰和存档已记录的遗迹与洞窟。旧存档缺少的地标会显示为不可用。

### 应用与重演

实时调试页提供 24 项受范围校验的参数。声音、亮度、悬浮及预览参数按使用方下次更新生效；围栏轮数/前摇、锁定前摇/间隔/速度在新攻击开始时快照，避免修改破坏正在运行的攻击。可先调整再点指定攻击重演。参数保存到个人配置，不会改动源码默认值；正式构建继续使用原始攻击时序。

特效预览固定在开始时玩家上方 150 像素，循环播放冲击波、光球、裂隙、光束、护盾、法阵或粒子环。大小、强度、色相、时长、间隔可调整；资源替换和调参会重启预览。预览不造成伤害，停止/退出世界会清理持有的特效句柄。没有新增编辑器窗口。

建筑页可“设为测试区并放置”，游戏中用青色边框标出本次会话的恢复范围；确认重放会先恢复原方块，再在同一位置读取最新 `.shstruct` 放置选中建筑。模板直接解压读取，不经过 StructureHelper 的旧模板缓存。支持尺寸变化，扩展后仍须满足空地/地基检查。恢复会清除测试范围内新箱子、告示牌和 TileEntity（含内容），回滚原生方块/墙/液体/涂料/线路数据；不回滚自定义世界标记、任务、NPC 或其他模组附加数据。测试记录只在当前会话有效，离开世界前应自行恢复，保存后的建筑不会自动撤销。

最近刷新记录最多 12 条，区分“已应用”“已检测，待读取”“已拒绝”“需要构建加载”。JSON/旧 Flow 脚本/建筑模板仅报告检测到变更，不伪称现有对象已更新。代码修改显示实际文件路径，仍需构建并加载；不提供任意 C# 动态替换。

## 构建选项

在 ModSources/Luxcinder 下且上级存在有效 `tModLoader.targets` 时，可省略 `-TmlInstall`。其他位置传该参数，或设置环境变量 `TML_INSTALL`。

```powershell
# 只编译，不动已安装包
.\Dev.ps1 -TmlInstall "你的 tModLoader 安装目录" -CompileOnly
# 游戏已退出：开发构建、打包并安装
.\Dev.ps1 -TmlInstall "你的 tModLoader 安装目录"
# 正式版本：只打包本体，不包含桥接
.\Dev.ps1 -Flavor Production -TmlInstall "你的 tModLoader 安装目录" -StageOnly
# 安装上一步的正式包，工具启用列表不变
.\Dev.ps1 -Flavor Production -InstallStaged
```

默认构建为 **Development**。先在独立目录完成全部打包，再安装；游戏正在占用目标包时会停止安装并保留已生成的包。正式输出为 `bin/Packages/Production/Mods/Luxcinder.tmod`。发布给普通玩家时只发布这份本体包。

## 面板与热重载范围

### 女主对话脚本

开发桥接连接后，保存已有 `.luxscript2` 文件会在约 600 ms 防抖后重新解析并替换脚本缓存。正在播放的对话继续使用原脚本；下次播放使用新版。F8 也会重新扫描 Content 下的对话脚本。

女主对话页的“刷新并重播当前段落”从本地源码重新读取活动脚本，并按段落名称定位重播；没有活动对话时使用选中的脚本起点。语法或跳转目标错误会拒绝新版，保留上一份有效缓存，错误显示在工作台反馈栏及日志中。段落已删除时需重新选择段落。重播属于正常播放，选项和剧情操作仍可能修改任务进度。

此功能限开发版单人模式；首次安装这次代码更新仍需构建并加载两份模组。之后修改脚本文本无需重新构建。新增脚本的自动目录注册不在本次支持范围内。

- F10 开关面板；F8 刷新资源。可在游戏控制设置修改快捷键。
- `/luxdev` 打开面板；`reload` 刷新；`status` 查看状态；`ritual` 开始随机光路；`reset` 停止监听并恢复资源与参数。
- 实时调试页显示 Boss 血量和攻击状态。召唤／重演等命令只接受单人世界中的存活玩家；不重播入场或重建完整 Boss。
- 实时参数支持声音、亮度、抓取半径、悬浮、攻击时序和特效预览。临时调整点击保存才写盘。错误 JSON、未知字段和越界值保留上一次有效配置。
- 支持 `Assets/`、`Content/` 中已有 `.png`、`.rawimg`、`.ogg`、`.wav`、`.fx`、`.xnb`。删除覆盖文件会尝试恢复包内资源。
- `.fx` 优先使用仓库工具内 `Tools/fxc/fxc.exe`，需要匹配的未压缩 XNB 模板。参数、技术及 Pass 接口需兼容；`.fxh`／`.hlsl` 保存会请求重编译已加载着色器。
- 保持 native `Asset<T>` 句柄；原始 `Texture2D`／`Effect` 缓存只对已接入刷新入口的系统保证更新。
- Aquarius 激光循环在资源替换前停止，下个活动帧重新播放。其他音效下次播放生效；不替换流式背景音乐。
- `.luxscript`／NPC Definition JSON 下次请求读取时使用现有解析器，不重跑进行中的脚本或重建现有 NPC。
- 停止监听恢复包内资源和默认参数；退出世界清理运行参数，再次进入读取保存配置。多人客户端仅允许声音、视觉和相机参数。
- 支持粒子环预览和建筑测试区重放，不提供任意 C# 动态替换、通用粒子脚本编辑器或地形编辑器。HERO 无敌模式会影响伤害验收。

缺少本体／桥接时，面板仍可打开并显示原因。自动连接在内容加载后的首次游戏主线程 UI 更新执行。日志中的 `[HotReload] Active tuning:` 可确认实际生效参数。协议见 `../LuxcinderDevBridge/README.md`。

## 验证

在仓库根目录执行，`$tml` 改为本机安装位置：

```powershell
$tml = 'D:\SteamLibrary\steamapps\common\tModLoader'
.\Dev.ps1 -TmlInstall $tml -CompileOnly
.\Dev.ps1 -TmlInstall $tml -Flavor Production -CompileOnly
$tests = '.\Tools\LuxcinderDevTools\Tools'
dotnet restore "$tests\HotReloadTests" --configfile "$tests\NuGet.Config" -p:TmlInstall="$tml"
dotnet run --project "$tests\HotReloadTests" --no-restore -p:TmlInstall="$tml" -- "$PWD" "$env:TEMP\LuxDevShaderChecks"
dotnet restore "$tests\HotReloadRuntimeTests" --configfile "$tests\NuGet.Config"
dotnet run --project "$tests\HotReloadRuntimeTests" --no-restore -- "$PWD" $tml "$PWD\bin\DevToolsBuild\Production\Luxcinder.dll"
```

包含实际资源仓库替换／释放／恢复、三种着色器编译、真实文件监听、参数校验、后台加载到主线程初始化、错误回退、生命周期、线程／联机限制及正式 DLL 隔离。独立测试不连接运行游戏；面板、HERO 按钮及 BOSS 行为需另做游戏内验收。

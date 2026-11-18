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
2. 面板显示“开发桥接 v1 已连接”，资源页显示 **ON**。
3. 改参数后点“保存当前参数”；或在编辑器中保存已有贴图、音效、`.fx`。等待约 600 ms；**F8** 可主动刷新。
4. BOSS 页可以召唤、开始随机光路、取消光路、恢复血量；等入场和四根石柱就绪再开始。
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

- 标题栏拖移，右下角缩放。窗口位置、尺寸、分组展开状态保存到 `LuxcinderDevTools/WorkbenchWindow.json`，重新进入保留，超出屏幕自动调整。
- 三个折叠分组：建筑调试、女主对话、剧情任务。搜索过滤建筑、脚本和任务；列表原位展开与收起。
- 建筑自动收录本体 Building 命名空间的多格 Tile（默认样式）及 `.shstruct` 结构模板。选择左侧/右侧，搜索连续空地和完整地基；补地基开关只在空格补石块。不覆盖已有方块或液体，绕过正常解锁/材料/生成条件。生成会修改当前世界。`.wld` 是完整世界，不作为建筑模板导入。
- 女主脚本与段落可只读预览，预览不启动对话或执行动作。播放/重播、段落跳转、停止、清断点均在工作台执行；正式播放遵循正常脚本行为，缺少女主实例时生成在玩家附近。
- 剧情任务支持节点跳转（同步关联任务）、单任务状态修改、全部剧情/任务/断点重置，不发任务奖励。节点跳转不赠送剧情检查所需物品。大范围操作原位确认，切换分组取消。
- 窗口打开期间为模态输入：拦截其他原生 UserInterface 更新，旧界面绘制时屏蔽指针和点击，屏蔽物品使用、右键和快捷栏滚轮。拖移/缩放保持捕获，关闭点击保留至松手，防止漏到世界中。游戏模拟继续运行。
- 世界调试命令仅支持单人存活角色；旧物品仍兼容已有背包。资源监听和 F8、`/luxdev reload` 保留，但不占用三个核心分组。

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

- F10 开关面板；F8 刷新资源。可在游戏控制设置修改快捷键。
- `/luxdev` 打开面板；`reload` 刷新；`status` 查看状态；`ritual` 开始随机光路；`reset` 停止监听并恢复资源与参数。
- BOSS 页显示血量、阶段、Tick、玩家进度。召唤／开始／取消／恢复生命等命令只接受单人世界中的存活玩家。恢复 BOSS 只恢复血量和生命触发标记，不重建完整 AI 或重播入场。
- 参数页支持激光与冲击波的音量／亮度、抓取半径、悬浮偏移；其余参数可编辑 JSON。临时调整点击保存才写盘。错误 JSON、未知字段和越界值保留上一次有效配置。
- 支持 `Assets/`、`Content/` 中已有 `.png`、`.rawimg`、`.ogg`、`.wav`、`.fx`、`.xnb`。删除覆盖文件会尝试恢复包内资源。
- `.fx` 优先使用仓库工具内 `Tools/fxc/fxc.exe`，需要匹配的未压缩 XNB 模板。参数、技术及 Pass 接口需兼容；`.fxh`／`.hlsl` 保存会请求重编译已加载着色器。
- 保持 native `Asset<T>` 句柄；原始 `Texture2D`／`Effect` 缓存只对已接入刷新入口的系统保证更新。
- Aquarius 激光循环在资源替换前停止，下个活动帧重新播放。其他音效下次播放生效；不替换流式背景音乐。
- `.luxscript`／NPC Definition JSON 下次请求读取时使用现有解析器，不重跑进行中的脚本或重建现有 NPC。
- 停止监听恢复包内资源和默认参数；退出世界清理运行参数，再次进入读取保存配置。多人客户端仅允许声音、视觉和相机参数。
- 仍不提供任意 C# 动态替换、粒子编辑器、建筑生成试验场或地形编辑器。HERO 无敌模式会影响伤害验收。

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

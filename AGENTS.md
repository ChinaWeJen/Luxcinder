# Luxcinder 源码搜索与审查

- 先定位再读取。优先用 `rg -l` 缩小文件范围、`rg -n` 定位符号和调用点。首次读取从相关成员或约 60–120 行开始，按调用链补足证据。常规搜索排除 `bin`、`obj`、生成预览和第三方源码，任务需要时再查。
- 审查先确定基线和变更清单，再看带少量上下文的 diff。按范围检查已暂存、未暂存和相关未跟踪文件。遇到 `partial` 拆分，先在本地对照搬移成员，只回传差异摘要及需人工复核的片段，复核初始化、注册和清理路径。
- 同一任务复用已读证据。对长文件简记已读成员或行段、结论和待查点。文件变动后先看新差异，再读取受影响的范围。需要重读未改动的行段或整读长文件时，先确定它能回答哪个尚未解决的问题。
- 涉及漂浮体、漂浮建筑、漂浮物体或全体式建筑时，先查[漂浮体模块入口](Documents/code-navigation.md#漂浮体floating-body与全体式建筑whole-building)。浮标任务同时追踪现有绘制入口和目标浮体更新入口。
- 不熟悉模块入口时，按需查阅 [模块入口索引](Documents/code-navigation.md)。移动已索引的入口时同步更新索引。

## 特效预览入口

- 已有覆盖目标效果的专用预览入口时优先复用。通用 VFX 渲染、材质和合成用 [VfxRenderTests](Tools/VfxRenderTests/Program.cs)。从仓库根目录运行，`$env:TmlInstall` 指向实际安装目录，预览目录选在仓库外。`--capture` 会批量导出 PNG，按目标效果查看对应产物。

  ```powershell
  $env:TmlInstall = '<tModLoader 安装目录>'
  dotnet run --project Tools/VfxRenderTests/VfxRenderTests.csproj -- "$PWD" "$env:TmlInstall" '<预览目录>' --capture
  ```

- 梦魇星云的雾场、光照和动态响应按 [NightmareNebulaTests 出图说明](Tools/NightmareNebulaTests/README.md) 运行 Windows 渲染测试。输出目录有 PNG，`frames/` 提供可检查动态的帧序列。安装路径与 `TmlInstall` 一致。
- 对比前后预览时固定场景、镜头和画质。涉及真实战斗时序、场景叠层或玩家可读性时，在 tModLoader 的目标场景验收并优先交付实机画面。离屏渲染标为渲染预览。

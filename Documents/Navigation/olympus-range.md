# OlympusRange 源码导航

| 功能 | 状态所有者和首读入口 |
|---|---|
| 世界生成 | [OlympusRangeWorldSystem.Load](../../Content/World/OlympusRange/Mountain/OlympusRangeWorldSystem.cs)注册钩子。[OlympusRangeWorldGen.Placement](../../Content/World/OlympusRange/WorldGeneration/Placement/OlympusRangeWorldGen.Placement.cs)负责主世界和岛屿的生成入口，依次查选址、布局、施工和校验。 |
| 岛屿 | [OlympusIsland](../../Content/World/OlympusRange/Island/OlympusIsland.cs)负责子世界和生成任务。[OlympusIslandExplorationWorld](../../Content/World/OlympusRange/Island/OlympusIslandExplorationWorld.cs)保存和同步探索站点。 |
| 山区 | [OlympusRangeWorldSystem](../../Content/World/OlympusRange/Mountain/OlympusRangeWorldSystem.cs)持有山脉边界并负责存档和联机同步。[刷怪](../../Content/World/OlympusRange/Mountain/OlympusRangeSpawnGlobalNPC.cs)与[云层地形采样](../../Content/World/OlympusRange/Mountain/OlympusMountainCloudSystem.TerrainProfile.cs)消费山区边界。 |
| 航程 | [OlympusVoyage](../../Content/World/OlympusRange/Voyage/OlympusVoyage.cs)负责航程状态与钩子。[OlympusVoyagePlayer](../../Content/World/OlympusRange/Voyage/OlympusVoyagePlayer.cs)持有登船和玩家移动状态。跨世界进入[切图](../../Content/World/OlympusRange/Voyage/OlympusVoyage.WorldTransfer.cs)，断线进入[服务端恢复](../../Content/World/OlympusRange/Voyage/OlympusVoyage.PassageRecovery.cs)与[角色存档](../../Content/World/OlympusRange/Voyage/OlympusVoyagePlayer.PassageSave.cs)。 |
| 暗海区域 | [OlympusDarkSea](../../Content/World/OlympusRange/DarkSea/OlympusDarkSea.cs)负责子世界、海域判定和地形。深处目的地见 [OlympusNemoPoint](../../Content/World/OlympusRange/DarkSea/OlympusNemoPoint.cs)。 |
| 暗海事件 | [OlympusDarkSeaIncidents.PostUpdatePlayers](../../Content/World/OlympusRange/DarkSea/Events/OlympusDarkSeaIncidents.cs)更新事件。按需进入[水龙卷](../../Content/World/OlympusRange/DarkSea/Events/OlympusDarkSeaIncidents.Waterspouts.cs)、[漂流树木与草甸](../../Content/World/OlympusRange/DarkSea/Events/OlympusDarkSeaIncidents.Drift.cs)或[同步](../../Content/World/OlympusRange/DarkSea/Events/OlympusDarkSeaIncidents.Network.cs)。 |
| 漂浮遗迹 | [计划](../../Content/World/OlympusRange/DarkSea/Ruins/OlympusDarkSeaBuildings.cs) → [放置和注册](../../Content/World/OlympusRange/DarkSea/Ruins/OlympusDarkSeaRuinPlacement.cs) → [运动](../../Content/World/OlympusRange/DarkSea/Ruins/OlympusDarkSeaRuinMotion.cs) → [渲染](../../Content/World/OlympusRange/DarkSea/Ruins/OlympusDarkSeaRuinDrawing.cs)和[玩家碰撞](../../Content/World/OlympusRange/DarkSea/Ruins/OlympusDarkSeaRuinPlayerCollision.cs)。 |
| 海床与水压 | [海床](../../Content/World/OlympusRange/DarkSea/Underwater/OlympusDarkSeaSeafloor.cs)供应海底高度。[水压规则](../../Content/World/OlympusRange/DarkSea/Underwater/OlympusDarkSeaHazards.cs)施加玩家状态，[深度系统](../../Content/World/OlympusRange/DarkSea/Underwater/OlympusDarkSeaWaterDepth.cs)负责水下绘制与[水压表现](../../Content/World/OlympusRange/DarkSea/Underwater/OlympusDarkSeaWaterDepth.Pressure.cs)。 |
| 海上天气 | [OlympusDarkSeaWeather](../../Content/World/OlympusRange/DarkSea/Weather/OlympusDarkSeaWeather.cs)提供观察者相关天气。[雨粒子](../../Content/World/OlympusRange/DarkSea/Weather/OlympusDarkSeaRain.Particles.cs)和[海雾](../../Content/World/OlympusRange/DarkSea/Weather/OlympusNightSeaFog.cs)消费天气数据。 |
| 海洋生态 | [OlympusMarineWildlife](../../Content/World/OlympusRange/DarkSea/Ecology/OlympusMarineWildlife.cs)按生境更新海洋生物。[OlympusDarkSeaEcology](../../Content/World/OlympusRange/DarkSea/Ecology/OlympusDarkSeaEcology.cs)负责暗海生态。 |
| 共用海面 | [OlympusStormSea](../../Content/World/OlympusRange/SeaSurface/OlympusStormSea.cs)提供波面与相位，[OlympusSeaSurfaceLighting](../../Content/World/OlympusRange/SeaSurface/OlympusSeaSurfaceLighting.cs)接收光源，[OlympusSeaReflectionSystem](../../Content/World/OlympusRange/SeaSurface/OlympusSeaReflectionSystem.cs)绘制反射。 |

## 跨模块入口

- **网络**。从 [LuxPacketRouter.Handle](../../Functions/Networking/LuxPacketRouter.cs#L46) 下钻到 [ReceiveVoyage](../../Content/World/OlympusRange/Voyage/OlympusVoyage.Network.cs#L27) 和[暗海事件同步](../../Content/World/OlympusRange/DarkSea/Events/OlympusDarkSeaIncidents.Network.cs)。航道包处理和角色存档属于不同的生命周期。
- **浮体**。[WholeBuildingSystem.PreUpdatePlayers](../../Content/World/WholeBuildings/WholeBuildingSystem.cs#L64)推进漂浮建筑。[OlympusVoyage.UpdatePassageBuoys](../../Content/World/OlympusRange/Voyage/OlympusVoyage.PassageBuoys.cs#L17)推进系泊浮标。两者复用 [FloatingBodyWaveMotion](../../Content/World/WholeBuildings/FloatingBodyWaveMotion.cs)。浮标灯和[船灯](../../Content/Vehicles/Boats/BoatMount.cs)接入[统一海面光源](../../Content/World/OlympusRange/SeaSurface/OlympusSeaSurfaceLighting.cs)。
- **资源与验证**。暗海放置、浮体运动和灯光可从[暗海工作台](../../Common/DevelopmentBridge/DarkSeaWorkbench.cs)定位。船只贴图、海床贴图和着色器走已有的包内资源路径。验证航程时依次检查登船、跨世界、客户端加入、断线恢复和旧角色进度。

## 源码迁移

[逐文件迁移表](olympus-range-files.tsv)记录 OlympusRange 源码文件名、相对于模块根的当前目录以及迁移批次。批次 1 为漂浮遗迹，批次 2 为航程与船只实现，批次 3 为世界生成、岛屿、山区、暗海其余系统和共用海面。新增文件时同步登记，同一 `partial` 类型按完整名称归并。源码路径变更后用 `check` 校验目录覆盖、主题入口和关联符号。

`WorldGeneration/` 下的 [主类型](../../Content/World/OlympusRange/WorldGeneration/OlympusRangeWorldGen.cs)汇集生成配置与共用状态。由 [Placement](../../Content/World/OlympusRange/WorldGeneration/Placement/OlympusRangeWorldGen.Placement.cs)统一调度，按需查 [Terrain](../../Content/World/OlympusRange/WorldGeneration/Terrain/OlympusRangeWorldGen.MountainTerrain.cs) 的地形与洞穴，或 [Structures](../../Content/World/OlympusRange/WorldGeneration/Structures/OlympusShoreRuins.cs) 的港口、航道和剧情结构。

## 检索与导出

从仓库根目录运行以下命令。运行 `dotnet build Tools/SourceNavigation` 后可加 `--no-build`。

```powershell
dotnet run --project Tools/SourceNavigation -- search '浮标灯光' --top 3 --related
dotnet run --project Tools/SourceNavigation -- search '浮标灯光 水面反光' --top 2 --related
dotnet run --project Tools/SourceNavigation -- check
dotnet run --project Tools/SourceNavigation -- benchmark
dotnet run --project Tools/SourceNavigation -- benchmark --technical
dotnet run --no-build --project Tools/SourceNavigation -- index
```

检索读取当前工作树，优先返回成员的行范围。普通主题使用[别名与入口表](olympus-range-topics.tsv)，多主题查询优先呈现各自的主入口，`--related` 展开所命中主题的一层关联。输入精确文件名或仓库相对路径可直接定位文件，输入完整或类型限定的符号名可跳到成员。导出每行一个 JSON 对象，包含路径、行号、符号、声明类型、签名、正文，以及入口关联的主题、别名和依赖。消费方可用 `declaringType` 归并同类型的 `partial` 文件，用签名和位置区分重载。工具使用 Roslyn 语法树提取声明，语义调用边使用主题表提供的关联。

基准复用同一工作树，比较整文件词法匹配和符号加主题匹配。中文场景与符号查询分别存放于[场景题集](olympus-range-queries.tsv)和[技术题集](olympus-range-technical-queries.tsv)。Top 5 按目标入口文件统计，阅读量取两侧均命中的题，累计到目标命中为止。上下文大小用 UTF-8 字节衡量。题集和别名由本仓维护，基准用于回归检索与上下文大小。

| 试点题集 | Top 5 命中 | 两侧均命中 | 文件数中位数 | 上下文字节中位数 |
|---|---:|---:|---:|---:|
| 中文场景 | 3/30 → 30/30 | 3 | 2 → 1 | 26,981 → 837 |
| 技术查询 | 12/12 → 12/12 | 12 | 1 → 1 | 15,992.5 → 1,589 |

试点数据反映本地关键词和主题索引。实际 AI 阅读路径、模型 token 数和外部 RAG 服务需各自复测。

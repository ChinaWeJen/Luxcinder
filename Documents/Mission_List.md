# 游戏任务列表 (Game Mission List)

本文档列出了 `Luxcinder` 模组中当前设计的所有任务。

> **相关文档**:
> - [Mission_System_Documentation.md](Mission_System_Documentation.md) - 任务系统的技术 API 文档
> - [Rania_System_Documentation.md](Rania_System_Documentation.md) - 主要任务线 NPC Rania 的详细文档

## 第一章

第一章包含四个按剧情顺序推进的任务，章节进度由已完成任务数实时计算。

### 1. 异乡异途

*   **任务 ID**: `Rania_Help`（常量 `RaniaMissions.Help`）
*   **标题**: 异乡异途
*   **发布者**: NPC Rania (Phase 1)
*   **简述**: 探索奥林匹斯山脉，找回三本从冉妮娅故乡散落而来的书。
*   **完成条件**:
    1. **空中圣殿岛屿的无言之海遗迹**：[搁浅日志](../Content/Items/Mission/One/StrandedLogbook.cs) x1
    2. **根穴左上雕像厅的命运托付者雕像**：[倒写的祷文](../Content/Items/Mission/One/ReversedPrayer.cs) x1
    3. **根穴右下石厅的古罗马门**：[无尽童话](../Content/Items/Mission/One/EndlessFairytale.cs) x1
*   **遗迹修复**: 接取任务后解锁「修复旧址」奇异构造。站在遗迹旁执行修复，遗物会解除束缚并掉落。
*   **交付方式**: 与冉妮娅交谈时逐本自动交付，交付进度为世界共享。
*   **奖励**:
    *   推进 Rania 对话至 Phase 2。

### 2. 建造供奉之台 (Build the Sanctuary Tower)

*   **任务 ID**: `Rania_Tower` (常量 `M_TOWER`)
*   **标题**: 建造供奉之台
*   **发布者**: NPC Rania (Phase 2)
*   **简述**: 按照图纸建造一个供奉之台，作为临时居住和研究的地方。
*   **描述**:
    > "按照图纸建造一个供奉之台，作为临时居住和研究的地方。"
*   **接受时获得**:
    *   [DeepLightTower (供奉之台)](../Content/Items/Placement/DeepLightTower.cs) (作为蓝图/建造项)
*   **完成条件**:
    1.  **世界标记**: `deepLightTowerPlaced` (需在世界中放置供奉之台)
*   **奖励**:
    *   推进 Rania 对话至 Phase 3。

### 3. 追逐闪光 (Chasing the Flash)

*   **任务 ID**: `Rania_ChaseFlash` (常量 `M_CHASE`)
*   **标题**: 追逐闪光
*   **发布者**: NPC Rania (Phase 3)
*   **简述**: 在周围地形中寻找产生的共鸣，可能与某种强大的生物有关。
*   **描述**:
    > "在周围地形中寻找产生的共鸣，可能与某种强大的生物有关。"
*   **接受时获得**:
    *   [Ice Dagger (冰匕首)](../Content/Items/Mission/IceDagger.cs)
*   **完成条件**:
    1.  **世界标记**: `downedNightmareCorruption` (击败梦魇核心 BOSS)
*   **奖励**:
    *   推进 Rania 对话至 Phase 4。

### 4. 前往寻找微光湖 (Search for Shimmer)

*   **任务 ID**: `Rania_Shimmer` (常量 `M_SHIMMER`)
*   **标题**: 前往寻找微光湖
*   **发布者**: NPC Rania (Phase 4)
*   **简述**: 寻找传说中的微光湖，净化古老的吊坠。
*   **描述**:
    > "寻找传说中的微光湖，净化古老的吊坠。"
*   **完成条件**:
    1.  **生物群落**: 进入微光 (Shimmer) 生物群落。
*   **奖励**:
    *   推进 Rania 对话至 Phase 5 (解锁归还吊坠对话)。

# 游戏任务列表 (Game Mission List)

本文档列出了 `Luxcinder` 模组中当前设计的所有任务。

> **相关文档**:
> - [Mission_System_Documentation.md](Mission_System_Documentation.md) - 任务系统的技术 API 文档
> - [Sylvia_System_Documentation.md](Sylvia_System_Documentation.md) - 主要任务线 NPC Sylvia 的详细文档

## 1. 书籍的收集 (Book Collection)

*   **任务 ID**: `Sylvia_Help` (常量 `M_HELP`)
*   **标题**: 书籍的收集
*   **发布者**: NPC Sylvia (Phase 1)
*   **简述**: 收集一些书籍，了解这个世界的知识。
*   **描述**:
    > "我需要更多的书籍来了解这个世界。"
*   **完成条件**:
    1.  **收集物品**: [百科全书 (Encyclopedia)](../Content/Items/Mission/One/Encyclopedia.cs) x1
    2.  **收集物品**: [科技与创新 (Science, Technology & Innovation)](../Content/Items/Mission/One/ScienceTechnologyANDInnovation.cs) x1
    3.  **收集物品**: [生存指南 (Survival Guide)](../Content/Items/Mission/One/SurvivalGuide.cs) x1
*   **奖励**:
    *   推进 Sylvia 对话至 Phase 2。

## 2. 建造供奉之台 (Build the Sanctuary Tower)

*   **任务 ID**: `Sylvia_Tower` (常量 `M_TOWER`)
*   **标题**: 建造供奉之台
*   **发布者**: NPC Sylvia (Phase 2)
*   **简述**: 按照图纸建造一个供奉之台，作为临时居住和研究的地方。
*   **描述**:
    > "按照图纸建造一个供奉之台，作为临时居住和研究的地方。"
*   **接受时获得**:
    *   [DeepLightTower (供奉之台)](../Content/Items/Placement/DeepLightTower.cs) (作为蓝图/建造项)
*   **完成条件**:
    1.  **世界标记**: `deepLightTowerPlaced` (需在世界中放置供奉之台)
*   **奖励**:
    *   推进 Sylvia 对话至 Phase 3。

## 3. 追逐闪光 (Chasing the Flash)

*   **任务 ID**: `Sylvia_ChaseFlash` (常量 `M_CHASE`)
*   **标题**: 追逐闪光
*   **发布者**: NPC Sylvia (Phase 3)
*   **简述**: 在周围地形中寻找产生的共鸣，可能与某种强大的生物有关。
*   **描述**:
    > "在周围地形中寻找产生的共鸣，可能与某种强大的生物有关。"
*   **接受时获得**:
    *   [Ice Dagger (冰匕首)](../Content/Items/Mission/IceDagger.cs)
*   **完成条件**:
    1.  **世界标记**: `downedNightmareCorruption` (击败梦魇核心 BOSS)
*   **奖励**:
    *   推进 Sylvia 对话至 Phase 4。

## 4. 前往寻找微光湖 (Search for Shimmer)

*   **任务 ID**: `Sylvia_Shimmer` (常量 `M_SHIMMER`)
*   **标题**: 前往寻找微光湖
*   **发布者**: NPC Sylvia (Phase 4)
*   **简述**: 寻找传说中的微光湖，净化古老的吊坠。
*   **描述**:
    > "寻找传说中的微光湖，净化古老的吊坠。"
*   **完成条件**:
    1.  **生物群落**: 进入微光 (Shimmer) 生物群落。
*   **奖励**:
    *   推进 Sylvia 对话至 Phase 5 (解锁归还吊坠对话)。

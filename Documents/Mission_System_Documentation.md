# 任务系统文档 (Mission System Documentation)

本文档详细介绍了 `Luxcinder` 模组中的任务系统 (Mission System)。该系统允许开发者创建、管理和跟踪玩家的任务进度。

> **相关文档**: 
> - [Mission_List.md](Mission_List.md) - 查看游戏内所有任务的内容描述
> - [Sylvia_System_Documentation.md](Sylvia_System_Documentation.md) - Sylvia NPC 的任务集成实例

## 1. 系统概览 (System Overview)

任务系统位于 `Luxcinder.Functions.MissionSystem` 命名空间下。它主要由任务定义 (`Mission`)、任务条件 (`MissionCondition`) 和玩家任务数据管理 (`MissionPlayer`) 组成。

## 2. 核心类 (Core Classes)

### 2.1 Mission (任务)

`Mission` 类定义了一个具体的任务。

*   **命名空间**: `Luxcinder.Functions.MissionSystem.Core`
*   **主要属性**:
    *   `string Id`: 任务的唯一标识符。
    *   `LocalizedText Name`: 任务的显示名称 (支持本地化)。
    *   `LocalizedText Description`: 任务的描述文本 (支持本地化)。
    *   `List<MissionCondition> Conditions`: 任务完成所需满足的条件列表。
    *   `MissionStatus Status`: 当前任务状态。
    *   `Action<Player> RewardAction`: 任务完成时给予奖励的回调函数。

*   **主要方法**:
    *   `bool CheckCanComplete(Player player)`: 检查任务是否满足完成条件。如果所有条件都满足，状态将更新为 `CanComplete`。
    *   `void GiveReward(Player player)`: 如果任务处于 `CanComplete` 状态，执行奖励逻辑并将状态更新为 `Completed`。

### 2.2 MissionStatus (任务状态)

枚举类型，定义了任务的各个阶段：
*   `NotAccepted`: 未接受
*   `InProgress`: 进行中
*   `CanComplete`: 可完成 (所有条件已满足)
*   `Completed`: 已完成
*   `Rejected`: 已拒绝 (保留状态，目前暂未使用)

### 2.3 MissionCondition (任务条件)

`MissionCondition` 是一个抽象基类，用于定义任务完成的具体要求。

*   **核心方法**:
    *   `bool IsCompleted(Player player)`: 判断条件是否达成。
    *   `LuxUIContainer GetProgressUI(Player player)`: 获取用于显示该条件进度的 UI 控件。
    *   `void Save(TagCompound tag)` / `void Load(TagCompound tag)`: 存档与读档支持。

#### 现有的条件实现:
*   **`ItemCollectCondition`**: 物品收集条件。
    *   需要指定 `ItemType` (物品ID) 和 `Amount` (数量)。
    *   会自动统计玩家背包中的物品数量。
    *   在 UI 上会显示进度条和复选框。
*   **`WorldFlagCondition`**: 世界标记条件。
    *   检查 `LuxcinderWorld` 中的静态布尔字段 (static bool field)。
    *   参数: `FlagName` (字段名), `DescriptionKey` (描述文本的本地化Key)。
    *   用途: 用于检测 BOSS 击杀 (`downed...`) 或 建筑放置 (`deepLightTowerPlaced`) 等全局事件。
*   **`BiomeCondition`**: 生物群落条件。
    *   检查玩家是否处于特定的生物群落。
    *   参数: `BiomeName` (如 "Shimmer", "Corruption", "Desert" 等)。
    *   用途: 探索类任务。
*   **`DeathCountCondition`**: 死亡次数条件 (示例)。
    *   用于检测玩家死亡次数是否达到阈值。

## 3. 玩家数据管理 (MissionPlayer)

`MissionPlayer` 类继承自 `ModPlayer`，负责管理每个玩家的任务数据。

*   **数据存储**:
    *   `Dictionary<string, Mission> Missions`: 存储玩家已接受的任务，Key 为任务 ID。
*   **功能**:
    *   **接受任务**: `AcceptMission(Mission mission)`。如果任务 ID 已存在则忽略。接受后状态变为 `InProgress`。
    *   **检查完成**: `CheckCanComplete(Player player)` 会遍历 `Missions` 并检查条件。
    *   **完成任务**: `CompleteMission(string missionName)`。设置状态为 `Completed` 并发放奖励。
    *   **查询任务状态** (辅助方法):
        *   `bool IsMissionAccepted(string id)`: 检查任务是否已被接受 (即是否存在于 `Missions` 字典中)。
        *   `bool IsMissionCompleted(string id)`: 检查任务是否已完成 (状态为 `Completed`)。
        *   `bool IsMissionCanComplete(string missionId)`: 检查任务条件是否都已满足，可以交付完成。会调用 `Mission.CheckCanComplete()` 并在满足时自动更新状态为 `CanComplete`。
    *   **存档/读档**: 自动保存任务的状态、ID 以及每个条件的具体进度（例如 `ItemCollectCondition` 中的物品计数不需要存，因为它是动态检查背包的，但如果是有状态的条件则需要保存）。

## 4. UI 系统集成

任务系统包含配套的 UI 组件，用于展示任务详情和进度。

*   `MissionContentUI`: 用于显示单个任务的详细信息（名称、描述、状态、条件列表）。
*   它会遍历任务的 `Conditions`，并调用每个条件的 `GetProgressUI` 方法将进度控件添加到界面上。

## 5. 如何添加新任务 (Usage Example)

要添加一个新任务，你需要实例化 `Mission` 类并配置其属性。通常这可以在 NPC 的对话逻辑或特定的触发事件中进行。

```csharp
// 示例：创建一个收集 5 个泥土块的任务
Mission dirtMission = new Mission();
dirtMission.Id = "CollectDirt001";
dirtMission.Name = Language.GetText("Mods.Luxcinder.Missions.CollectDirt.Name"); // 需配置本地化
dirtMission.Description = Language.GetText("Mods.Luxcinder.Missions.CollectDirt.Desc");

// 添加条件
dirtMission.Conditions.Add(new ItemCollectCondition(ItemID.DirtBlock, 5));

// 设置奖励
dirtMission.RewardAction = (player) => {
    player.QuickSpawnItem(player.GetSource_GiftOrReward(), ItemID.GoldCoin, 1);
};

// 让玩家接受任务
player.GetModPlayer<MissionPlayer>().AcceptMission(dirtMission);
```

请确保在添加新条件类型时，正确实现 `Save` 和 `Load` 方法，以便任务进度能正确保存到玩家存档中。

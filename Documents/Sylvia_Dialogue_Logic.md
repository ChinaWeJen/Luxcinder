# Sylvia (希娅) 对话与任务逻辑文档

本文档详细说明了 NPC **Sylvia** (希娅) 的对话流程及其与任务系统的集成逻辑。

## 1. 概述 (Overview)

Sylvia 的对话系统采用分阶段 (Phase) 设计，随着玩家完成特定的任务链而推进。对话逻辑主要由 `SylviaDialogue.cs` 控制，利用 `NPCChatControlFlow` 管理对话节点。

## 2. 对话阶段 (Dialogue Phases)

### Phase 1: 初遇 (First Met)
*   **触发条件**: 玩家尚未接受且未完成 `Sylvia_Help` (书籍收集) 任务。
*   **主要内容**: 希娅刚传送至此，失忆并请求玩家帮助了解这个世界。
*   **分支选项**: 玩家可以询问关于她的来历、传送门等信息。
*   **结束动作**: 接受任务 `Sylvia_Help` (收集书籍：百科全书、科创书、生存指南)。

### Phase 2: 书籍任务后 (After Books)
*   **触发条件**: 玩家已收集齐书籍 (任务 `Sylvia_Help` 可完成)。
*   **主要内容**: 希娅阅读书籍，决定定居，并给出“供奉之台”的图纸。
*   **结束动作**:
    1.  完成任务 `Sylvia_Help`。
    2.  接受任务 `Sylvia_Tower` (建造供奉之台)。
    3.  给予物品 `DeepLightTower` (作为图纸/放置物)。

### Phase 3: 供奉之台任务后 (After Tower)
*   **触发条件**: 玩家已放置供奉之台 (任务 `Sylvia_Tower` 可完成，检查 `LuxcinderWorld.deepLightTowerPlaced` 标记)。
*   **主要内容**: 希娅对圣塔（供奉之台）产生感应，察觉到远处的异动。
*   **结束动作**:
    1.  完成任务 `Sylvia_Tower`。
    2.  给予奖励 `IceDagger` (冰匕首)。
    3.  接受任务 `Sylvia_ChaseFlash` (追逐闪光)。

### Phase 4: BOSS 击败后 (After Boss)
*   **触发条件**: 玩家已击败梦魇核心 (任务 `Sylvia_ChaseFlash` 可完成，检查 `LuxcinderWorld.downedNightmareCorruption` 标记)。
*   **主要内容**: 希娅分析玩家带回的战利品，发现古老吊坠，并建议前往微光湖净化。
*   **结束动作**:
    1.  完成任务 `Sylvia_ChaseFlash`。
    2.  玩家失去身上携带的 `Lostancientpendant` (古老吊坠) —— *剧情表现为被希娅拿走研究*。
    3.  接受任务 `Sylvia_Shimmer` (前往微光湖)。

### Phase 5: 归还吊坠 (Return Pendant)
*   **触发条件**: 任务 `Sylvia_Shimmer` 已接受，且玩家身上**没有** `Lostancientpendant` (表示还在希娅手里)。
*   **主要内容**: 希娅研究吊坠感到不适，将其归还给玩家，并提示玩家去微光湖。
*   **结束动作**:
    1.  给予物品 `Lostancientpendant` (古老吊坠)。
    2.  此后对话进入闲置状态。

### Idle: 闲置状态
*   **触发条件**: 处于任务进行中，或所有剧情已结束。
*   **内容**: 随机播放闲聊文本，或者针对当前任务阶段的提示性重复对话 (Repeat Text)。

## 3. 任务与条件 (Missions & Conditions)

### 3.1 任务列表

| 任务 ID | 本地化 Key | 目标 | 触发阶段 |
| :--- | :--- | :--- | :--- |
| `Sylvia_Help` | `First_Books` | 收集 3 本书 | Phase 1 -> 2 |
| `Sylvia_Tower` | `Tower` | 放置 DeepLightTower (设置 `deepLightTowerPlaced` 标记) | Phase 2 -> 3 |
| `Sylvia_ChaseFlash` | `Chase` | 击败 NightmareCorruption (设置 `downedNightmareCorruption` 标记) | Phase 3 -> 4 |
| `Sylvia_Shimmer` | `Shimmer` | 处于微光 (Shimmer) 生物群落 | Phase 4 -> End |

### 3.2 判定逻辑

以下方法均为 `MissionPlayer` 的实例方法：

*   **`IsMissionAccepted(string id)`**: 检查玩家是否已接受指定 ID 的任务 (任务是否存在于 `Missions` 字典中)。
*   **`IsMissionCompleted(string id)`**: 检查指定任务的状态是否为 `Completed`。
*   **`IsMissionCanComplete(string missionId)`**: 调用 `Mission.CheckCanComplete()` 实时检查任务条件是否全部满足，如果满足则自动更新状态为 `CanComplete`。

使用示例：
```csharp
var missionPlayer = player.GetModPlayer<MissionPlayer>();
if (missionPlayer.IsMissionAccepted("Sylvia_Help")) {
    // 任务已接受
}
if (missionPlayer.IsMissionCanComplete("Sylvia_Help")) {
    // 任务可以完成
}
```

## 4. 相关代码文件
*   `Content/NPCs/Sylvia/SylviaDialogue.cs`: 对话树构建与逻辑核心。
*   `Content/NPCs/Sylvia/Localization/zh-Hans_Mods.Luxcinder.Sylvia.hjson`: 对话文本。
*   `Content/World/LuxcinderWorld.cs`: 存储世界标记 (`deepLightTowerPlaced`)。
*   `Content/Tiles/Building/DeepLightTower.cs`: 建筑图块，负责更新世界标记。

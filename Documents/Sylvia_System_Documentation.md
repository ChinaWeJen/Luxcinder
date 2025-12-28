# Sylvia (希娅) 系统文档

本文档详细说明了 NPC **Sylvia** (希娅) 的完整系统实现，包括对话流程、任务集成、技术实现和代码结构。

## 1. 系统概述 (System Overview)

Sylvia 是 Luxcinder 模组的主要城镇 NPC，她的系统包含：
- 基于 `NPCChat` API 的对话系统
- 与任务系统的深度集成
- 多阶段剧情推进机制
- 完整的本地化支持

## 2. 技术实现 (Technical Implementation)

### 2.1 核心文件结构

*   **`Content/NPCs/Sylvia/Sylvia.cs`**: NPC 主类，定义基本属性、AI 和城镇 NPC 行为
*   **`Content/NPCs/Sylvia/SylviaDialogue.cs`**: 对话树构建逻辑，负责创建和管理对话流程
*   **`Content/NPCs/Sylvia/Localization/zh-Hans_Mods.Luxcinder.Sylvia.hjson`**: 中文对话文本
*   **`Content/NPCs/Sylvia/Localization/en-US_Mods.Luxcinder.Sylvia.hjson`**: 英文对话文本

### 2.2 对话系统架构

Sylvia 的对话系统采用基于节点的设计，利用 `NPCChatControlFlow` 管理对话流程：

*   **节点类型**:
    *   `PlainText`: 纯文本节点，显示单行对话
    *   `PlainTextWithOptions`: 带选项的节点，支持分支对话
    *   `ExhaustiveOptionsNode`: 消耗型选项节点，用于"询问关于..."类型的循环对话
    *   `PlainTextCondition`: 条件节点，根据条件显示不同文本

*   **实现方式**: 在 `SylviaDialogue.cs` 中通过静态方法 `BuildFlow(Player player)` 构建对话树，根据玩家的任务进度动态生成对话节点。

### 2.3 重构说明

**历史变更**: 原有的手动 UI 绘制和硬编码逻辑已被移除，替换为基于 `NPCChat` API 的节点系统。

**主要改进**:
- 移除了所有手动 UI 绘制代码（`PostDraw`, `BuildNPCChatContext` 等）
- 移除了打字机效果的手动实现（现由系统自动处理）
- 对话文本命名从旧的 "Q1-Q12" 改为更清晰的 "Line" 命名规范
- 在 `SetDefaults()` 中调用 `SylviaDialogue.BuildFlow()` 初始化对话流程

## 3. 对话阶段 (Dialogue Phases)

Sylvia 的对话系统采用分阶段设计，随着玩家完成特定的任务链而推进。

### Phase 1: 初遇 (First Met)
*   **触发条件**: 玩家尚未接受且未完成 `Sylvia_Help` (书籍收集) 任务
*   **主要内容**: 希娅刚传送至此，失忆并请求玩家帮助了解这个世界
*   **对话特点**: 
    *   介绍自己的处境
    *   提供多个询问选项（关于来历、传送门等）
    *   使用 `ExhaustiveOptionsNode` 实现循环询问
*   **结束动作**: 接受任务 `Sylvia_Help` (收集书籍：百科全书、科创书、生存指南)

### Phase 2: 书籍任务后 (After Books)
*   **触发条件**: 玩家已收集齐书籍（任务 `Sylvia_Help` 可完成）
*   **主要内容**: 希娅阅读书籍，决定定居，并给出"供奉之台"的图纸
*   **结束动作**:
    1.  完成任务 `Sylvia_Help`
    2.  接受任务 `Sylvia_Tower` (建造供奉之台)
    3.  给予物品 `DeepLightTower` (作为图纸/放置物)

### Phase 3: 供奉之台任务后 (After Tower)
*   **触发条件**: 玩家已放置供奉之台（任务 `Sylvia_Tower` 可完成，检查 `LuxcinderWorld.deepLightTowerPlaced` 标记）
*   **主要内容**: 希娅对圣塔（供奉之台）产生感应，察觉到远处的异动
*   **结束动作**:
    1.  完成任务 `Sylvia_Tower`
    2.  给予奖励 `IceDagger` (冰匕首)
    3.  接受任务 `Sylvia_ChaseFlash` (追逐闪光)

### Phase 4: BOSS 击败后 (After Boss)
*   **触发条件**: 玩家已击败梦魇核心（任务 `Sylvia_ChaseFlash` 可完成，检查 `LuxcinderWorld.downedNightmareCorruption` 标记）
*   **主要内容**: 希娅分析玩家带回的战利品，发现古老吊坠，并建议前往微光湖净化
*   **结束动作**:
    1.  完成任务 `Sylvia_ChaseFlash`
    2.  玩家失去身上携带的 `Lostancientpendant` (古老吊坠) —— *剧情表现为被希娅拿走研究*
    3.  接受任务 `Sylvia_Shimmer` (前往微光湖)

### Phase 5: 归还吊坠 (Return Pendant)
*   **触发条件**: 任务 `Sylvia_Shimmer` 已接受，且玩家身上**没有** `Lostancientpendant` (表示还在希娅手里)
*   **主要内容**: 希娅研究吊坠感到不适，将其归还给玩家，并提示玩家去微光湖
*   **结束动作**:
    1.  给予物品 `Lostancientpendant` (古老吊坠)
    2.  此后对话进入闲置状态

### Idle: 闲置状态
*   **触发条件**: 处于任务进行中，或所有剧情已结束
*   **内容**: 随机播放闲聊文本，或者针对当前任务阶段的提示性重复对话 (Repeat Text)

## 4. 任务集成 (Mission Integration)

### 4.1 任务列表

| 任务 ID | 本地化 Key | 目标 | 触发阶段 |
| :--- | :--- | :--- | :--- |
| `Sylvia_Help` | `First_Books` | 收集 3 本书 | Phase 1 → 2 |
| `Sylvia_Tower` | `Tower` | 放置 DeepLightTower (设置 `deepLightTowerPlaced` 标记) | Phase 2 → 3 |
| `Sylvia_ChaseFlash` | `Chase` | 击败 NightmareCorruption (设置 `downedNightmareCorruption` 标记) | Phase 3 → 4 |
| `Sylvia_Shimmer` | `Shimmer` | 处于微光 (Shimmer) 生物群落 | Phase 4 → End |

详细的任务配置请参考 [`Mission_List.md`](Mission_List.md)。

### 4.2 任务状态判定

所有任务判定方法均来自 `MissionPlayer` 类：

*   **`IsMissionAccepted(string id)`**: 检查玩家是否已接受指定 ID 的任务（任务是否存在于 `Missions` 字典中）
*   **`IsMissionCompleted(string id)`**: 检查指定任务的状态是否为 `Completed`
*   **`IsMissionCanComplete(string missionId)`**: 调用 `Mission.CheckCanComplete()` 实时检查任务条件是否全部满足，如果满足则自动更新状态为 `CanComplete`

**使用示例**:
```csharp
var missionPlayer = player.GetModPlayer<MissionPlayer>();

// 检查任务是否已接受
if (missionPlayer.IsMissionAccepted("Sylvia_Help")) {
    // 任务已接受
}

// 检查任务是否可以完成
if (missionPlayer.IsMissionCanComplete("Sylvia_Help")) {
    // 任务条件已满足，可以交付
}

// 检查任务是否已完成
if (missionPlayer.IsMissionCompleted("Sylvia_Help")) {
    // 任务已完成
}
```

关于任务系统的技术细节，请参考 [`Mission_System_Documentation.md`](Mission_System_Documentation.md)。

## 5. 本地化 (Localization)

### 5.1 文本组织

对话文本使用 HJSON 格式存储，支持中英双语：
- 中文：`zh-Hans_Mods.Luxcinder.Sylvia.hjson`
- 英文：`en-US_Mods.Luxcinder.Sylvia.hjson`

### 5.2 命名规范

对话文本键值采用以下命名模式：
- **主线对话**: `Dialogue.Phase{N}.Line{X}` (如 `Dialogue.Phase1.Line1`)
- **选项文本**: `Dialogue.Phase{N}.Option{X}` (如 `Dialogue.Phase1.Option1`)
- **闲聊文本**: `Dialogue.Idle.Chat{X}` (如 `Dialogue.Idle.Chat1`)
- **重复提示**: `Dialogue.Phase{N}.Repeat` (如 `Dialogue.Phase2.Repeat`)

### 5.3 引用方式

在代码中使用 `Language.GetTextValue()` 引用本地化文本：

```csharp
Language.GetTextValue("Mods.Luxcinder.Sylvia.Dialogue.Phase1.Line1")
```

### 5.4 引号使用规范

- **中文文本**: 使用「」作为引号
- **英文文本**: 使用 [ ] 作为引号

## 6. 开发与维护 (Development & Maintenance)

### 6.1 修改对话内容

1. 定位到对应的本地化文件（`zh-Hans` 或 `en-US`）
2. 找到对应的键值并修改文本
3. 如果是结构性改动，需要同时修改 `SylviaDialogue.cs` 中的节点连接

### 6.2 添加新对话阶段

1. 在 `SylviaDialogue.cs` 中添加新的阶段判定逻辑
2. 创建对应的对话节点
3. 在本地化文件中添加新的文本键值
4. 更新本文档的"对话阶段"章节

### 6.3 调试技巧

- 使用 `Main.NewText()` 输出当前任务状态
- 检查 `MissionPlayer.Missions` 字典内容
- 验证世界标记（`LuxcinderWorld.deepLightTowerPlaced` 等）
- 使用 tModLoader 的 `/reload` 命令重新加载对话

## 7. 相关文档

- **NPC 对话 API**: [`NPCChat_API.md`](NPCChat_API.md) - 对话系统的技术文档
- **任务系统**: [`Mission_System_Documentation.md`](Mission_System_Documentation.md) - 任务系统 API
- **任务列表**: [`Mission_List.md`](Mission_List.md) - 所有任务的内容描述
- **世界系统**: [`World_System_Documentation.md`](World_System_Documentation.md) - 世界标记和 Boss 击杀状态

---

> 文档版本: 2.0  
> 最后更新: 2025-12-28

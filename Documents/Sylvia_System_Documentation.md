# Sylvia (希娅) 系统文档

本文档详细说明了 NPC **Sylvia** (希娅) 的完整系统实现，包括对话流程、任务集成、技术实现和代码结构。

## 1. 系统概述 (System Overview)

Sylvia 是 Luxcinder 模组的主要城镇 NPC，她的系统包含：
- 基于 `NPCChat` API 的新对话系统
- 与任务系统的深度集成
- 多阶段剧情推进机制
- 完整的本地化支持

## 2. 技术实现 (Technical Implementation)

### 2.1 核心文件结构

*   **`Content/NPCs/Sylvia/Sylvia.cs`**: NPC 主类，定义基本属性、AI 和城镇 NPC 行为
*   **`Content/NPCs/Sylvia/SylviaDialogue.cs`**: 对话逻辑构建，负责创建对话树
*   **`Content/NPCs/Sylvia/Localization/zh-Hans_Mods.Luxcinder.Sylvia.hjson`**: 中文对话文本
*   **`Content/NPCs/Sylvia/Localization/en-US_Mods.Luxcinder.Sylvia.hjson`**: 英文对话文本

### 2.2 对话系统架构 (Updated)

Sylvia 的对话系统已迁移至全新的 **Fluent API** (`DialogueLine`)：

*   **节点构建**: 使用 `DialogueLine` 类链式构建对话。
    *   `Say(text)`: 添加后续对话
    *   `WithOptions(options)`: 添加选项
    *   `OnSelect(callback)`: 处理选项回调
    *   `OnEnd(callback)`: 处理对话结束逻辑（如接受任务）
*   **API 调用**: 使用 `NPCChatAPI.Start()` 启动对话，`NPCChatAPI.JumpTo()` 处理复杂跳转。

*   **实现方式**: `SylviaDialogue.BuildDialogue(Mod)` 返回一个 `DialogueLine` 对象，作为对话的根节点。

### 2.3 重构说明

**最新变更 (Version 2.0)**: 
- 移除了旧的 `NPCChatControlFlow` 和复杂的节点类继承体系。
- 采用更简洁的链式调用构建对话。
- 支持 `Start`, `Next`, `SelectOption`, `JumpTo` 等明确的控制 API。

## 3. 对话阶段 (Dialogue Phases)

Sylvia 的对话系统采用分阶段设计，随着玩家完成特定的任务链而推进。

### Phase 1: 初遇 (First Met)
*   **触发条件**: 玩家尚未接受且未完成 `Sylvia_Help` (书籍收集) 任务
*   **主要内容**: 希娅刚传送至此，失忆并请求玩家帮助了解这个世界
*   **技术实现**: 使用 `HashSet<int>` 记录已询问的问题，结合 `NPCChatAPI.JumpTo` 实现循环问答，直到所有问题都被问过。
*   **结束动作**: 接受任务 `Sylvia_Help`

### Phase 2: 书籍任务后 (After Books)
*   **触发条件**: 玩家已收集齐书籍
*   **主要内容**: 希娅阅读书籍，决定定居，并给出"供奉之台"的图纸
*   **结束动作**: 完成 `Sylvia_Help`，接受 `Sylvia_Tower`，给予 `DeepLightTower`

### Phase 3: 供奉之台任务后 (After Tower)
*   **触发条件**: 玩家已放置供奉之台
*   **主要内容**: 希娅对圣塔产生感应
*   **结束动作**: 完成 `Sylvia_Tower`，给予 `IceDagger`，接受 `Sylvia_ChaseFlash`

### Phase 4: BOSS 击败后 (After Boss)
*   **触发条件**: 玩家已击败梦魇核心
*   **主要内容**: 希娅分析战利品 `Lostancientpendant`
*   **结束动作**: 完成 `Sylvia_ChaseFlash`，移除吊坠，接受 `Sylvia_Shimmer`

### Phase 5: 归还吊坠 (Return Pendant)
*   **触发条件**: 任务 `Sylvia_Shimmer` 已接受且吊坠不在玩家身上
*   **主要内容**: 希娅归还吊坠
*   **结束动作**: 给予 `Lostancientpendant`

### Idle: 闲置状态
*   **内容**: 随机播放闲聊文本 (`Idle.1` - `Idle.8`)

## 4. 任务集成 (Mission Integration)

### 4.1 任务列表

| 任务 ID | 本地化 Key | 目标 | 触发阶段 |
| :--- | :--- | :--- | :--- |
| `Sylvia_Help` | `First_Books` | 收集 3 本书 | Phase 1 → 2 |
| `Sylvia_Tower` | `Tower` | 放置 DeepLightTower | Phase 2 → 3 |
| `Sylvia_ChaseFlash` | `Chase` | 击败 NightmareCorruption | Phase 3 → 4 |
| `Sylvia_Shimmer` | `Shimmer` | 处于微光 (Shimmer) | Phase 4 → End |

详见 [`Mission_List.md`](Mission_List.md)。

## 5. 本地化 (Localization)

(保持不变，参考原文档)

## 6. 开发与维护

### 6.1 构建对话
使用 Fluent API：
```csharp
return new DialogueLine(() => L("Line1"))
    .Say(() => L("Line2"))
    .OnEnd(() => AcceptMission());
```

---

> 文档版本: 3.0  
> 最后更新: 2025-12-28 (Refactored to new NPCChat API)

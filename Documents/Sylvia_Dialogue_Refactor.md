# Sylvia 对话重构 (Sylvia Dialogue Refactor)

## 概述 (Overview)
为了符合新的 `NPCChat` API 规范，我们重构了 `Sylvia` NPC 的对话系统。原有的手动绘制 UI 和硬编码逻辑已被移除，转而使用基于节点的对话树结构。

## 变更内容 (Changes)

### 1. 新增 `SylviaDialogue.cs`
- 位置: `Content/NPCs/Sylvia/SylviaDialogue.cs`
- 作用: 作为一个静态辅助类，负责构建对话图 (`NPCChatControlFlow`)。
- 实现:
  - 使用 `PlainText`、`ExhaustiveOptionsNode` 和 `PlainTextCondition` 等节点构建对话流程。
  - 通过 `OnUserChooseOption` 事件钩子保留了原有的任务接受 (`AcceptFirstBookMission`) 和完成 (`CompleteFirstBookMission`) 逻辑。

### 2. 修改 `Sylvia.cs`
- 位置: `Content/NPCs/Sylvia/Sylvia.cs`
- 变更:
  - 移除了所有与手动 UI 绘制相关的代码 (`PostDraw`, `BuildNPCChatContext` 等)。
  - 移除了打字机效果的变量 (`currentTextIndex`, `isTyping` 等)，因为新系统会自动处理。
  - 在 `SetDefaults` 中调用 `SylviaDialogue.BuildFlow` 来初始化 `_flow` 属性。

## 对应关系 (Mapping)
- **对话流**: 原有的 Q1 -> Q12 (含分支) 结构已完整迁移。
- **任务逻辑**: "Sylvia_Books" 任务的触发条件保持不变。

## 后续维护 (Maintenance)
如需修改对话内容或逻辑，请在 `SylviaDialogue.cs` 中调整节点连接或文本键值。

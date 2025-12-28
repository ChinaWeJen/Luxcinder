# NPCChat API Documentation

## 概述 (Overview)

`Luxcinder.Functions.NPCChat` 模块提供了一套简化的基于节点的 NPC 对话系统。它支持逐句对话、链式构建、选项分支以及复杂的跳转逻辑。

> **实际应用示例**: 
> - [Sylvia_System_Documentation.md](Sylvia_System_Documentation.md) - 查看 Sylvia NPC 如何使用本 API 构建完整对话系统

## 核心类 (Core Classes)

### DialogueLine
对话的基本单元，表示一句对话或一个交互点。
- **Properties**:
  - `Text`: 对话文本（支持动态 `Func<string>`）。
  - `AvatarPath`: 头像纹理路径。
  - `Options`: 选项列表（为空则显示“下一步”）。
  - `NextLine`: 下一句对话。
  - `Id`: 可选标识符，用于跳转。
- **Methods (Fluent API)**:
  - `Say(Func<string> text)`: 链式添加下一句对话。
  - `WithOptions(params Func<string>[] options)`: 添加选项。
  - `OnSelect(Action<int> callback)`: 设置选项选择回调。
  - `OnEnd(Action callback)`: 设置对话结束回调（或每句结束时）。
  - `OnEnter(Action callback)`: 设置对话显示次回调。
  - `WithId(string id)`: 设置标识符。
  - `Then(DialogueLine next)`: 设置下一句（常用于分支合并）。

### NPCChatAPI
静态控制类，用于管理对话状态。
- **Properties**:
  - `Current`: 当前对话行。
  - `IsActive`: 对话是否激活。
- **Methods**:
  - `Start(NPC npc, DialogueLine firstLine)`: 开始对话。
  - `Next()`: 进入下一句（用于 UI 调用）。
  - `SelectOption(int index)`: 选择选项（用于 UI 调用）。
  - `JumpTo(DialogueLine target)`: 跳转到指定对话节点（用于逻辑控制）。
  - `Close()`: 关闭对话。

### NPCChatPage
用于 UI 渲染的数据结构（内部使用）。
- `Text`, `Options`, `AvatarTexturePath` 等。

## 使用示例 (Usage Example)

### 1. 线性对话
```csharp
var dialogue = new DialogueLine(() => "你好，旅行者！")
    .Say(() => "今天天气真不错。")
    .Say(() => "再见！")
    .OnEnd(() => NPCChatAPI.Close()); // 结束后关闭

NPCChatAPI.Start(npc, dialogue);
```

### 2. 带选项的对话
```csharp
var dialogue = new DialogueLine(() => "要领取任务吗？")
    .WithOptions(
        () => "是的，我准备好了",
        () => "不，稍等一下"
    )
    .OnSelect(index => {
        if (index == 0) {
            AcceptMission();
            NPCChatAPI.Close();
        } else {
            NPCChatAPI.Close();
        }
    });
```

### 3. 复杂跳转（多问题循环）
```csharp
DialogueLine hub = null;
var asked = new HashSet<int>();

var ansA = new DialogueLine(() => "这是答案 A").OnEnd(() => NPCChatAPI.JumpTo(hub));
var ansB = new DialogueLine(() => "这是答案 B").OnEnd(() => NPCChatAPI.JumpTo(hub));

hub = new DialogueLine(() => "你想问什么？")
    .WithOptions(
        () => asked.Contains(0) ? null : "问题 A", // null 选项会被 UI 忽略
        () => asked.Contains(1) ? null : "问题 B",
        () => "没事了"
    )
    .OnSelect(GetSelectionHandler(asked, ansA, ansB)); // 自定义处理逻辑

NPCChatAPI.Start(npc, hub);
```

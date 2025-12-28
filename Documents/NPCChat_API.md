# NPCChat API Documentation

## 概述 (Overview)

`Luxcinder.Functions.NPCChat` 模块提供了一套基于节点的 NPC 对话系统。它允许创建复杂的对话树，支持打字机效果、选项分支、条件文本以及自定义 UI 渲染。

> **实际应用示例**: 
> - [Sylvia_System_Documentation.md](Sylvia_System_Documentation.md) - 查看 Sylvia NPC 如何使用本 API 构建完整对话系统

## 核心类 (Core Classes)

### NPCChatSystem
`ModSystem`，负责管理对话 UI 的激活、更新和绘制。
- 自动接管原版 NPC 对话（通过 `On_Main.GUIChatDraw` 钩子）。
- 将 NPC 的对话流程 (`NPCChatControlFlow`) 连接到 UI。

### NPCChatControlFlow
控制对话流程的核心类。
- **Properties**:
  - `Current`: 当前活动的 `NPCChatNode`。
- **Methods**:
  - `Start(NPCChatNode start)`: 从指定节点开始对话。
  - `Update()`: 更新当前节点状态，处理自动跳转。
  - `SelectOption(int index)`: 处理玩家选择的选项。

### NPCChatUI & NPCDiaglogUI
负责对话界面的渲染和交互。
- 基于 `LuxUI` 系统。
- 支持打字机效果、动态高度背景、选项列表渲染。

## 节点系统 (Node System)

所有的对话节点都继承自 `NPCChatNode` 抽象类。

### NPCChatNode (Abstract)
- **Properties**:
  - `PageInfo`: 返回当前页面的渲染数据 (`NPCChatPage`)。
  - `Next`: 默认的下一个节点。
  - `CanMoveNext`: 指示是否可以跳转到下一节点。
- **Methods**:
  - `UserChooseOption(int index)`: 处理选项选择逻辑。
  - `Update()`: 每帧更新逻辑。

### NPCChatPage
定义单个对话页面的数据结构。
- `Text`: 显示的文本内容。
- `Options`: 选项文本列表 `List<string>`。
- `ImmediateShow`: 是否跳过打字机效果直接显示。
- `TypewriterTypeInterval`: 打字机速度（帧间隔）。
- `NeedUserClickNextStep`: 是否需要玩家点击“下一步”才能继续。

## 内置节点类型 (Built-in Node Types)

### PlainText
最简单的纯文本节点。
- 构造函数: `PlainText(Func<string> text)`
- 功能: 显示一段文本，点击下一步后跳转到 `Next` 节点（如果存在）。

### PlainTextWithOptions
带选项的文本节点。
- 构造函数: `PlainTextWithOptions(Func<string> text, List<(Func<string>, NPCChatNode)> options)`
- 功能: 显示文本和一组选项。用户选择选项后，流程跳转到该选项对应的 `NPCChatNode`。

### PlainTextCondition
条件文本节点。
- 构造函数: `PlainTextCondition(Func<string> textTrue, Func<string> textFalse, Func<bool> condition)`
- 功能: 根据 `condition` 的结果显示 `textTrue` 或 `textFalse`。

### ExhaustiveOptionsNode
消耗型选项节点。
- 构造函数: `ExhaustiveOptionsNode(Func<string> text, List<(Func<string>, NPCChatNode)> options)`
- 功能:
  - 显示文本和一组选项。
  - 用户选择一个选项后，进入该选项的分支对话。
  - 分支对话结束后，**返回** 到当前节点，但已选择的选项会被移除。
  - 当所有选项都被移除（或没有选项）时，才允许跳转到 `Next` 节点。
  - 适用于“询问关于...”类型的循环对话。

## 使用示例 (Usage Example)

```csharp
// 在 ModNPC 中定义 flow
private NPCChatControlFlow _chatFlow;

public NPCChatControlFlow GetFlow => _chatFlow;

public override void SetStaticDefaults()
{
    // ...
}

public override void SetDefaults()
{
    // ...
    _chatFlow = new NPCChatControlFlow();
    
    // 构建对话树
    var nodeGreeting = new PlainText(() => "你好，旅行者！");
    var nodeFarewell = new PlainText(() => "再见！");
    
    var nodeQuestion = new PlainTextWithOptions(() => "你想问什么？", new List<(Func<string>, NPCChatNode)> {
        (() => "关于这个地方", new PlainText(() => "这里是 Luxcinder 的世界。")),
        (() => "你是谁？", new PlainText(() => "我是引导者。"))
    });

    // 链接节点
    nodeGreeting.Next = nodeQuestion;
    // ... 更多逻辑链接

    _chatFlow.Start(nodeGreeting);
}
```

# Luxcinder Mission System Documentation

## 1. 概述
Mission System 负责管理游戏中的任务流程，包括任务接受、条件检测、状态更新、UI显示和奖励发放。
重构后的系统采用了分布式注册和链式构建模式，提高了模块化程度和开发效率。

## 2. 核心组件 (Core Components)

### 2.1 Mission (任务实体)
`Mission` 类是任务的数据载体。
- **Id**: 任务的唯一标识符 (string)。
- **Name/Description**: 本地化文本。
- **ChapterId/OrderInChapter**: 所属章节与章节内剧情顺序。
- **Status**: 当前状态 (NotAccepted, InProgress, CanComplete, Completed)。
- **Conditions**: 完成条件列表。
- **GiveReward**: 发放奖励（优先使用 Registry 中注册的逻辑）。

### 2.2 MissionRegistry (任务注册表)
`MissionRegistry` 是任务和奖励的中心管理类，支持分布式注册。
- **RegisterMission**: 注册任务工厂和可选的奖励回调。
- **RegisterChapter**: 注册章节标题与章节顺序。
- **CreateMission**: 根据 ID 创建任务实例。
- **GiveReward**: 执行注册的奖励逻辑。
- **CalculateChapterProgress**: 根据任务状态实时计算章节总数、已接取数和已完成数。
- **GetCurrentChapter**: 返回第一个尚未完成的章节。

### 2.3 MissionBuilder (任务构建器)
提供链式 API 用于快速创建 `Mission` 对象。
```csharp
MissionRegistry.RegisterMission("MyMissionId", () => new MissionBuilder()
    .Id("MyMissionId")
    .Name(Language.GetText("..."))
    .Description(Language.GetText("..."))
    .Chapter("Chapter1", 1)
    .Condition(new ItemCollectCondition(...))
    .Build(),
    player => { /* 奖励逻辑 */ }
);
```

### 2.4 MissionAPI (静态接口)
提供简化的静态方法供外部调用，无需手动获取 `MissionPlayer`。
- `MissionAPI.Accept(id)`
- `MissionAPI.Complete(id)`
- `MissionAPI.IsAccepted(id)`
- `MissionAPI.CanComplete(id)`
- `MissionAPI.IsCompleted(id)`
- `MissionAPI.GetFirstIncompleteMission()`

### 2.5 MissionPlayer (玩家数据)
`ModPlayer` 子类，负责存储玩家的任务数据和存档。
- 自动清理 `MissionRegistry` 中不存在的任务（防止僵尸数据）。
- 修复了条件检测和加载异常处理。

## 3. 如何添加新任务 (How to Add a New Mission)

推荐在相关的 NPC 或模块代码中直接注册任务（分布式），而不是集中在一个文件中。

### 步骤 1: 定义任务 ID
在你的模块中定义常量 ID：
```csharp
public static class MyMissions {
    public const string TestMission = "MyMod_TestMission";
}
```

### 步骤 2: 注册任务
在 `ModSystem.OnModLoad` 或类似的初始化阶段注册任务：
```csharp
public class MyDescSystem : ModSystem {
    public override void OnModLoad() {
        MissionRegistry.RegisterChapter(
            "Chapter1",
            Language.GetText("Mods.MyMod.Chapters.Chapter1.Title"),
            order: 1);

        MissionRegistry.RegisterMission(MyMissions.TestMission, () => new MissionBuilder()
            .Id(MyMissions.TestMission)
            .Name(Language.GetText("Mods.MyMod.MissionTitle"))
            .Description(Language.GetText("Mods.MyMod.MissionDesc"))
            .Chapter("Chapter1", 1)
            .Condition(new ItemCollectCondition(ItemID.DirtBlock, 10))
            .Build(),
            player => player.QuickSpawnItem(null, ItemID.GoldCoin, 5) // 可选奖励
        );
    }
}
```

### 步骤 3: 触发任务
在对话或逻辑中使用 API：
```csharp
if (!MissionAPI.IsAccepted(MyMissions.TestMission)) {
    MissionAPI.Accept(MyMissions.TestMission);
}
```

## 4. 条件类型 (Condition Types)
- `ItemCollectCondition`: 收集物品。
- `WorldFlagCondition`: 世界标记（如下级 Boss 击败）。
- `BiomeCondition`: 生物群落检测 (支持 Beach, Underworld, Temple 等)。
- 更多条件可继承 `MissionCondition` 扩展。

## 5. UI 系统 (UI System)

任务系统包含两个主要的 UI 界面，分别用于任务接受和任务日志查看。它们都重用了 `MissionContentUI` 组件来显示任务详情。
任务日志按章节顺序和章节内任务顺序分组，并在章节标题中显示完成进度。

### 5.1 通用组件
- **`MissionContentUI`**:
  - 核心展示组件，负责渲染任务的名称、描述、进度条和完成条件。
  - 被其他高级 UI 容器复用。

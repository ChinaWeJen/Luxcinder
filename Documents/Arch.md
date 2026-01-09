# Luxcinder Mod 架构文档

## 1. 项目概述

Luxcinder 是一个为 Terraria 游戏开发的综合性模组，通过 tModLoader 框架实现。该模组添加了全新的游戏内容和功能，包括武器系统、装备系统、NPC、Boss、任务系统等，旨在提供独特的游戏体验和平衡的游戏玩法。

### 1.1 基本信息
- **模组名称**: Luxcinder
- **作者**: Eirna创始人
- **当前版本**: 0.103
- **开发环境**: tModLoader (Terraria Mod Loader)
- **编程语言**: C#

## 2. 项目结构

### 2.1 核心文件
- **Luxcinder.cs**: 模组的主入口类，继承自 `Mod` 类，负责模组的加载和卸载
- **Luxcinder.csproj**: 项目文件，定义了项目的依赖关系和编译设置
- **build.txt**: 模组的基本信息配置文件
- **description.txt**: 模组的描述文件
- **RecipeSystem.cs**: 负责添加和管理模组中的合成配方

### 2.2 目录结构

```
Luxcinder/
├── Assets/                 # 资源文件（音乐、音效等）
├── Common/                 # 通用资源和工具
├── Content/                # 游戏内容
│   ├── Buffs/             # 状态效果
│   ├── Dynamic/           # 动态内容
│   ├── Effects/           # 视觉效果
│   ├── Items/             # 物品
│   │   ├── Accessory/     # 饰品
│   │   ├── ForgedSteelSeries/   # 黑系列物品
│   │   ├── BOSSFallingObject/ # Boss掉落物
│   │   ├── Drops/         # 掉落物
│   │   ├── GoldenGuardsItems/ # 金色守卫物品
│   │   ├── Mission/       # 任务相关物品
│   │   ├── Placement/     # 放置类物品
│   │   ├── PlotClues/     # 剧情线索物品
│   │   ├── QuenchedSeries/ # 淬火系列物品
│   │   ├── StandardWeapons/ # 标准武器
│   │   ├── Summons/       # 召唤物
│   │   └── TreasureBags/  # 宝藏袋
│   ├── Menu/              # 菜单系统
│   ├── NPCs/              # 非玩家角色
│   │   ├── Bosses/        # Boss角色
│   │   ├── Core/          # 核心NPC功能
│   │   ├── GoldenGuards/  # 金色守卫NPC
│   │   └── Siay/        # Siay NPC
│   ├── Projectiles/       # 投射物
│   ├── Sounds/            # 音效
│   ├── Tiles/             # 方块和物块
│   ├── UI/                # 用户界面
│   └── World/             # 世界生成和管理
├── Core/                   # 核心系统
│   ├── AnimationCurve.cs  # 动画曲线系统
│   ├── BehaviorTree.cs    # 行为树AI系统
│   ├── SecondOrderDynamics.cs # 二阶动力学系统
│   └── Renderer/          # 渲染系统
├── Extensions/             # 扩展方法
│   └── AssetExtensions.cs # 资源扩展工具
├── Functions/              # 功能模块
│   ├── MissionSystem/     # 任务系统
│   ├── NPCChat/           # NPC对话系统
│   ├── Skeleton2D/        # 2D骨骼动画系统
│   └── UISystem/          # UI系统
├── Localization/           # 本地化文件
│   ├── en-US.hjson        # 英文本地化
│   └── zh-Hans.hjson      # 简体中文本地化
├── Properties/             # 项目属性
└── Templates/              # 模板文件
```

## 3. 核心系统

### 3.1 模组入口 (Luxcinder.cs)
模组的主入口点，负责初始化各个系统和组件。主要功能包括：
- 注册Gore效果（如金色守卫死亡碎块）
- 加载音乐资源
- 初始化菜单系统

### 3.2 配方系统 (RecipeSystem.cs)
负责添加和管理模组中的合成配方，包括：
- 定义配方组（如铜锭/锡锭组）
- 添加新物品的合成配方
- 管理合成站和材料需求

### 3.3 核心功能 (Core/)
包含模组的核心技术实现：
- **AnimationCurve.cs**: 提供动画曲线功能，用于平滑过渡和动画效果
- **BehaviorTree.cs**: 实现行为树AI系统，用于NPC和敌人的复杂行为
- **SecondOrderDynamics.cs**: 实现二阶动力学系统，用于物理模拟和平滑运动
- **Renderer/**: 包含自定义渲染功能，用于特殊视觉效果

## 4. 游戏内容

### 4.1 物品系统 (Content/Items/)
模组添加的各类物品，包括：
- 武器（标准武器、特殊系列武器）
- 饰品和配件
- Boss召唤物和掉落物
- 任务相关物品
- 剧情线索物品

### 4.2 NPC系统 (Content/NPCs/)
模组添加的非玩家角色，包括：
- Boss角色
- 金色守卫系列NPC
- Siay NPC系列
- 其他友好和敌对NPC

### 4.3 世界系统 (Content/World/)
负责世界生成和管理，包括：
- 自定义生物群系
- 特殊结构生成
- 世界状态管理

**详细文档**:
- [World_System_Documentation.md](Documents/World_System_Documentation.md) - 世界系统和 Boss 击杀标记

### 4.4 UI系统 (Content/UI/)
自定义用户界面元素，提供更好的游戏体验。

## 5. 功能模块

### 5.1 任务系统 (Functions/MissionSystem/)
实现游戏内的任务和目标系统，为玩家提供额外的游戏内容和奖励。

**详细文档**:
- [Mission_System_Documentation.md](Documents/Mission_System_Documentation.md) - 任务系统 API 和技术实现
- [Mission_List.md](Documents/Mission_List.md) - 游戏内任务列表和内容描述

### 5.2 NPC对话系统 (Functions/NPCChat/)
实现与NPC的对话功能，支持分支对话和任务触发。

**详细文档**:
- [NPCChat_API.md](Documents/NPCChat_API.md) - NPC 对话系统 API 文档
- [Siay_System_Documentation.md](Documents/Siay_System_Documentation.md) - Siay NPC 完整系统文档（对话+任务）

### 5.3 2D骨骼动画系统 (Functions/Skeleton2D/)
提供高级的2D骨骼动画功能，用于角色和生物的流畅动画。

### 5.4 UI系统 (Functions/UISystem/)
提供UI组件和管理功能，用于创建自定义界面。

**详细文档**:
- [UI_System_Documentation.md](Documents/UI_System_Documentation.md) - UI 系统完整文档

## 6. 本地化

模组支持多语言本地化，当前包括：
- 英文 (en-US)
- 简体中文 (zh-Hans)

本地化文件使用HJSON格式，存储在Localization目录中。

## 7. 扩展功能

### 7.1 资源扩展 (Extensions/AssetExtensions.cs)
提供资源加载和管理的扩展方法，简化资源处理流程。

## 8. 开发指南

### 8.0 生命周期与 Hook（强制规范）
本项目大量依赖 Hook（`On_`/`IL_`/`RuntimeDetour`）以及静态缓存/单例。为了避免热重载叠加、旧程序集被钉住、静态状态污染，已引入统一的生命周期注册表：
- `Luxcinder.Common.Lifecycle.LuxLifecycle`
- `Luxcinder.Common.Lifecycle.LuxHooks`

**硬规则**：任何 Hook/静态状态必须登记到注册表，并可在卸载时统一回收。  
详细规范见：`Documents/Lifecycle.md`。

### 8.1 添加新内容
1. 在适当的Content子目录中创建新类
2. 实现必要的接口和方法
3. 在RecipeSystem中添加相关配方（如适用）
4. 在Localization文件中添加本地化文本

### 8.2 修改现有内容
1. 找到相关类文件
2. 修改属性或方法
3. 更新本地化文本（如需要）

### 8.3 NPC 方向控制模板

在开发 NPC 时，经常需要处理 NPC 的面向方向。以下是标准化的方向控制方案：

**核心功能**:
- 移动时方向控制
- 静止时面向玩家
- 动画同步
- 平滑转向

**代码实现**:

```csharp
// 参数配置
float turnSpeed = 0.15f; // 转向速度(0-1)

// 方向控制主逻辑
Vector2 toPlayer = playerPos - NPC.Center;

if (NPC.velocity.X != 0) 
{
    // 移动方向定义(1=右, -1=左)
    int moveDirection = NPC.velocity.X > 0 ? -1 : 1;
    
    // 远离玩家时反转方向
    if ((NPC.velocity.X > 0 && toPlayer.X < 0) || 
        (NPC.velocity.X < 0 && toPlayer.X > 0)) 
    {
        moveDirection *= -1;
    }
    
    // 平滑转向
    if (NPC.spriteDirection != moveDirection && Main.rand.NextFloat() < turnSpeed) 
    {
        NPC.spriteDirection = moveDirection;
    }
}
else 
{
    // 静止时面向玩家
    NPC.spriteDirection = toPlayer.X > 0 ? -1 : 1;
}

// 动画方向同步
if (NPC.velocity.X * NPC.spriteDirection > 0) {
    currentFrame = frameCount - 1 - currentFrame;
}
```

**使用说明**:
1. 将代码复制到NPC类的AI方法中
2. 确保已定义：
   - `playerPos` (玩家位置)
   - `currentFrame` (当前动画帧)
   - `frameCount` (动画总帧数)
3. 调整`turnSpeed`改变转向灵敏度

**注意事项**:
- 1表示右，-1表示左（已反转标准值）
- 动画系统需要配合使用
- 测试各种移动场景下的表现

### 8.4 调试技巧
- 使用Logger.Info()输出调试信息
- 在开发环境中使用断点调试
- 利用tModLoader的调试工具

## 9. 未来计划

- 添加更多武器和装备系列
- 扩展任务系统
- 添加新的Boss和事件
- 优化性能和游戏体验
- 增加更多语言支持

---

> © 2025 Luxcinder开发团队 | 文档版本 1.0

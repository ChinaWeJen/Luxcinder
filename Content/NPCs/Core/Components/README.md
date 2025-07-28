# NPC 组件系统

这个目录包含了用于NPC的组件系统实现，提供了模块化和可重用的NPC功能。

## 组件架构

### 基础接口和类
- **IComponent.cs**: 定义了所有组件必须实现的基本接口
- **ComponentBase.cs**: 提供了IComponent接口的统一抽象基类实现（位于 Core/Components/ 目录）

### 具体组件

#### MovementComponent.cs
独立的移动组件，完全封装NPC的移动逻辑，使其与BossBase解耦。

**主要功能：**
- 基于二阶动力学系统的平滑移动
- 可动态调整移动特性（频率、阻尼比、响应幅度）
- 提供速度信息供其他组件使用
- 目标到达检测
- 位置重置功能

**核心API：**
- `SetTarget(Vector2 target)`: 设置移动目标点
- `SetDynamics(float frequency, float dampingRatio, float responseScale)`: 调整移动特性
- `IsAtTarget(float tolerance = 10f)`: 检测是否到达目标
- `Velocity`: 只读属性，获取当前速度
- `ResetPosition(Vector2 position, Vector2? velocity = null)`: 重置位置

**使用示例：**
```csharp
// 在BossBase的InitializeComponents中
public override void InitializeComponents()
{
    Movement = AddComponent<MovementComponent>();
}

// 在行为树中使用
Movement.SetTarget(player.Center);
Movement.SetDynamics(1.5f, 0.95f, -0.5f); // 快速冲刺设置
if (Movement.IsAtTarget(50f))
{
    // 到达目标后的逻辑
}
```

## 设计原则

1. **单一职责**: 每个组件只负责一个特定的功能领域
2. **松耦合**: 组件之间通过明确的接口进行通信
3. **可重用性**: 组件可以在不同的NPC类型中重复使用
4. **可扩展性**: 新的组件可以轻松添加到系统中

#### AnimationComponent.cs
独立的动画组件，完全封装NPC的视觉表现逻辑，包括帧动画、旋转、抖动等。

**主要功能：**
- 帧动画管理（速度控制、帧计数器更新）
- 倾斜动画（基于移动速度的平滑旋转）
- 抖动效果（可配置强度和持续时间）
- 精灵方向控制
- 动画状态重置

**核心API：**
- `UpdateFrame(int frameHeight, Vector2 velocity)`: 更新帧动画
- `ApplyShake(float intensity, float durationInSeconds)`: 应用抖动效果
- `SetAnimationSpeed(float multiplier)`: 设置动画播放速度
- `ResetAnimation()`: 重置所有动画状态
- `AnimationSpeedMultiplier`: 只读属性，获取当前动画速度倍数
- `ShakeOffset`: 只读属性，获取当前抖动偏移

**使用示例：**
```csharp
// 在BossBase的InitializeComponents中
public override void InitializeComponents()
{
    Animation = AddComponent<AnimationComponent>();
}

// 在行为树中使用抖动效果
Animation.ApplyShake(5f, 2f); // 强度5，持续2秒
Animation.SetAnimationSpeed(2f); // 2倍速播放动画
```

#### PhaseManagerComponent.cs
阶段管理组件，完全封装Boss的阶段切换逻辑，使其与BossBase解耦。

**主要功能：**
- 阶段注册和管理（支持多个阶段的行为树）
- 阶段切换逻辑（自动验证和状态更新）
- 事件驱动的阶段通知系统
- 阶段状态查询和重置

**核心API：**
- `RegisterPhaseBehavior(int phase, Node behavior)`: 注册阶段对应的行为树
- `ChangePhase(int newPhase)`: 切换到指定阶段
- `GetBehaviorForPhase(int phase)`: 获取指定阶段的行为树
- `GetCurrentBehavior()`: 获取当前阶段的行为树
- `CurrentPhase`: 只读属性，获取当前阶段索引
- `OnPhaseChanged`: 阶段改变时触发的事件

**使用示例：**
```csharp
// 注册阶段行为
PhaseManager.RegisterPhaseBehavior(0, CreateSpawnBehavior());
PhaseManager.RegisterPhaseBehavior(1, CreatePhase1Behavior());

// 切换阶段
PhaseManager.ChangePhase(1);
```

#### BehaviorTreeComponent.cs
行为树组件，完全封装行为树的执行逻辑，使其与BossBase解耦。

**主要功能：**
- 行为树执行管理（每帧自动评估）
- 行为树切换和重置
- 行为树状态查询

**核心API：**
- `SetBehavior(Node behavior)`: 设置或切换当前要执行的行为树
- `ClearBehavior()`: 清除当前行为树
- `ResetBehavior()`: 重置当前行为树到初始状态
- `RootNode`: 只读属性，获取当前根节点
- `HasActiveBehavior`: 是否有活动的行为树

**使用示例：**
```csharp
// 设置新的行为树
BehaviorTree.SetBehavior(myBehaviorTree);

// 检查是否有活动行为
if (BehaviorTree.HasActiveBehavior)
{
    // 行为树会自动在Update中执行
}
```

#### StateMachineComponent.cs
状态机组件，完全封装状态机的管理逻辑，使其与EnemyBase解耦。

**主要功能：**
- 状态机实例管理（自动创建和初始化）
- 状态注册和管理（支持泛型和类型参数）
- 状态切换逻辑（包括初始状态设置）
- 状态查询和检测
- 状态机重置和清理

**核心API：**
- `RegisterState<T>(T state)`: 注册状态到状态机
- `ChangeState<T>()`: 切换到指定状态
- `SetInitialState<T>()`: 设置初始状态
- `IsInState<T>()`: 检查当前是否处于指定状态
- `GetState<T>()`: 获取指定类型的状态实例
- `Reset()`: 重置状态机到无状态
- `HasActiveState`: 只读属性，是否有活动状态
- `CurrentStateType`: 只读属性，获取当前状态类型
- `CurrentState`: 只读属性，获取当前状态实例

**使用示例：**
```csharp
// 在EnemyBase的InitializeComponents中
public override void InitializeComponents()
{
    var stateMachine = AddComponent<StateMachineComponent>();

    // 注册状态
    stateMachine.RegisterState(new IdleState());
    stateMachine.RegisterState(new AttackState());
    stateMachine.RegisterState(new ChaseState());

    // 设置初始状态
    stateMachine.SetInitialState<IdleState>();
}

// 在其他组件中使用状态机
var stateMachine = GetComponent<StateMachineComponent>();
if (stateMachine.IsInState<IdleState>())
{
    stateMachine.ChangeState<ChaseState>();
}
```

#### BossAIControllerComponent.cs
Boss AI控制器组件，作为Boss AI的中央神经系统，协调其他AI相关组件。

**主要功能：**
- AI组件协调（统一管理状态机、阶段管理器、行为树等）
- 组件依赖管理（自动获取和验证必需的组件引用）
- 高级AI决策逻辑（跨组件的复杂交互处理）
- AI状态监控（确保各组件正常运行）

**核心API：**
- `StateMachine`: 只读属性，获取状态机组件引用
- 自动在 `Initialize()` 中获取其他AI组件的引用
- 在 `AI()` 中协调各组件的工作（不直接驱动，而是协调）

**使用示例：**
```csharp
// 在BossBase的InitializeComponents中
public override void InitializeComponents()
{
    // 必须先添加依赖的组件
    var stateMachine = AddComponent<StateMachineComponent>();
    stateMachine.RegisterState(new IdleState());
    stateMachine.SetInitialState<IdleState>();

    // 然后添加控制器组件
    var aiController = AddComponent<BossAIControllerComponent>();

    // 控制器会自动获取状态机引用并进行协调
}

// 在其他地方访问AI控制器
var aiController = GetComponent<BossAIControllerComponent>();
var currentState = aiController.StateMachine.CurrentStateType;
```

## 未来扩展

计划中的其他组件：
- **HealthComponent**: 管理生命值和伤害处理
- **AudioComponent**: 管理音效播放

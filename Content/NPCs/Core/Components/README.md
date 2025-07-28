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
- 阶段切换事件处理（自动重置行为树等）
- AI状态监控（确保各组件正常运行）

**核心API：**
- `StateMachine`: 只读属性，获取状态机组件引用
- `PhaseManager`: 只读属性，获取阶段管理组件引用
- `BehaviorTree`: 只读属性，获取行为树组件引用
- 自动在 `Initialize()` 中获取其他AI组件的引用
- 自动订阅 `PhaseManager.OnPhaseChanged` 事件

**使用示例：**
```csharp
// 在BossBase的InitializeComponents中
public override void InitializeComponents()
{
    // 1. 添加基础组件
    var stateMachine = AddComponent<StateMachineComponent>();
    var phaseManager = AddComponent<PhaseManagerComponent>();
    var behaviorTree = AddComponent<BehaviorTreeComponent>();

    // 2. 设置阶段和状态
    // ... 配置阶段和状态 ...

    // 3. 最后添加控制器组件（必须最后添加）
    var aiController = AddComponent<BossAIControllerComponent>();
}
```

#### PhaseManagerComponent.cs (已重构)
阶段管理组件，重构为纯粹的数据容器和状态查询器，使用 BossPhase 数据结构。

**主要功能：**
- 阶段数据管理（注册、查询、切换）
- 阶段生命周期管理（进入/退出事件处理）
- 时间跟踪（为攻击选择和阶段转换提供时间信息）
- 阶段切换事件通知

**核心API：**
- `RegisterPhase(BossPhase phase)`: 注册阶段数据
- `ChangePhase(int phaseId)`: 切换到指定阶段
- `GetCurrentPhase()`: 获取当前阶段数据
- `CurrentPhaseData`: 只读属性，获取当前阶段对象
- `OnPhaseChanged`: 阶段改变时触发的事件

**使用示例：**
```csharp
// 创建和注册阶段
var phase1 = new BossPhase(1, "Phase 1");
phase1.DefaultBehavior = () => CreateIdleBehavior();
phase1.TransitionCondition = (npc) => npc.life <= npc.lifeMax * 0.5f ? 2 : -1;
phase1.AddAttacks(shootAttack, rushAttack);

phaseManager.RegisterPhase(phase1);
```

#### FightingState.cs (新增)
战斗状态类，作为新的战斗逻辑核心，集成阶段管理和攻击选择。

**主要功能：**
- 阶段转换检查（每帧检查当前阶段的转换条件）
- 攻击选择逻辑（根据阶段配置选择合适的攻击模式）
- 行为树管理（将选中的攻击行为设置到行为树组件）
- 默认行为处理（当没有攻击时使用阶段的默认行为）

**核心特性：**
- 自动获取 PhaseManagerComponent 和 BehaviorTreeComponent 引用
- 智能攻击选择（考虑冷却时间、执行条件等）
- 攻击超时处理（防止攻击卡死）
- 最小攻击间隔控制

**使用示例：**
```csharp
// 在状态机中注册战斗状态
stateMachine.RegisterState(new FightingState());

// FightingState 会自动：
// 1. 检查阶段转换条件
// 2. 选择合适的攻击模式
// 3. 将攻击行为设置到行为树
// 4. 处理攻击超时和间隔
```

## 集成架构

### 完整的Boss AI流程

1. **StateMachineComponent** 驱动整体状态（如生成、战斗、死亡）
2. **FightingState** 处理战斗逻辑核心
3. **PhaseManagerComponent** 管理阶段数据和转换
4. **BehaviorTreeComponent** 执行具体的攻击行为
5. **BossAIControllerComponent** 协调所有组件

### 数据流向

```
StateMachine -> FightingState -> PhaseManager -> AttackPattern -> BehaviorTree
     ↓              ↓                ↓              ↓              ↓
  状态驱动      战斗逻辑核心      阶段管理      攻击选择      行为执行
```

#### BossBlackboard.cs (新增)
Boss黑板 - 用于存储所有Boss共享状态的数据容器，实现组件间的解耦通信。

**主要功能：**
- 攻击状态管理（蓄力、冲刺、施法、无敌等）
- 状态强度跟踪（狂暴等级、蓄力进度、生命值百分比）
- 方向和目标信息（瞄准方向、目标位置、移动速度）
- 阶段信息管理（当前阶段、攻击模式、转换进度）
- 视觉效果控制（愤怒特效、受伤特效、颜色调制）

**核心属性：**
- `IsCharging/IsRushing/IsCasting`: 攻击状态标志
- `BerserkLevel/ChargeProgress/HealthPercentage`: 状态强度
- `AimDirection/TargetPosition/MovementVelocity`: 方向和移动信息
- `CurrentPhase/CurrentAttackId`: 阶段和攻击信息
- `ShowAngerEffects/ShowDamageEffects`: 视觉效果控制

**使用示例：**
```csharp
// 在攻击行为树中设置状态
var blackboard = GetComponent<BossAIControllerComponent>().Blackboard;
blackboard.IsCharging = true;
blackboard.ChargeProgress = 0.5f;
blackboard.AimDirection = (player.Center - npc.Center).SafeNormalize();
```

#### AnimationComponent.cs (已增强)
动画组件现在支持响应黑板状态，实现AI驱动的视觉效果。

**新增功能：**
- 黑板状态响应（自动获取BossAIControllerComponent引用）
- 状态驱动的视觉效果（蓄力抖动、冲刺特效、愤怒动画等）
- 智能动画速度调整（根据狂暴等级和攻击状态）
- 自动方向跟踪（根据瞄准方向调整NPC旋转）

**黑板响应逻辑：**
- `IsCharging`: 蓄力抖动 + 动画加速
- `IsRushing`: 强烈抖动 + 高速动画
- `IsCasting`: 轻微抖动效果
- `BerserkLevel`: 动画速度倍数调整
- `ShowAngerEffects`: 持续愤怒抖动
- `AimDirection`: 平滑旋转跟踪

**使用示例：**
```csharp
// AnimationComponent会自动响应黑板状态
// 无需手动调用，只需确保BossAIControllerComponent存在
var animation = AddComponent<AnimationComponent>();
// 当AI设置blackboard.IsCharging = true时，动画会自动响应
```

## 状态共享与动画协调机制

### 单向数据流架构

```
AI组件 -> BossBlackboard -> AnimationComponent
   ↓           ↓                ↓
攻击逻辑    状态存储         视觉响应
```

### 协调流程

1. **AI组件**（如AttackPattern中的行为树节点）修改黑板状态
2. **BossAIControllerComponent**每帧更新黑板的基础信息
3. **AnimationComponent**读取黑板状态并执行相应的视觉逻辑
4. **其他组件**也可以读取黑板状态来协调行为

### 优势

- **解耦设计**: AI逻辑和视觉效果完全分离
- **标准化通信**: 统一的状态共享机制
- **易于扩展**: 新的状态和响应逻辑可以轻松添加
- **调试友好**: 黑板状态可以直接观察和调试

## 未来扩展

计划中的其他组件：
- **HealthComponent**: 管理生命值和伤害处理
- **AudioComponent**: 管理音效播放（也可以响应黑板状态）

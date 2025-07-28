# NPC 组件系统

这个目录包含了用于NPC的组件系统实现，提供了模块化和可重用的NPC功能。

## 组件架构

### 基础接口和类
- **IComponent.cs**: 定义了所有组件必须实现的基本接口
- **Component.cs**: 提供了IComponent接口的抽象基类实现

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

## 未来扩展

计划中的其他组件：
- **HealthComponent**: 管理生命值和伤害处理
- **AIComponent**: 处理AI行为和决策
- **AudioComponent**: 管理音效播放

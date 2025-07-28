# BossBase 架构

这个目录包含了 BossBase 类的实现，它是所有 Boss NPC 的基类。

## 文件结构

- **BossBase.cs**: 主要的 Boss 基类实现
- **Movement.cs**: Boss 移动相关的行为树节点（partial class）- **✅ 已重构**
- **Summon.cs**: Boss 召唤相关的行为树节点（partial class）

## 重构状态

### ✅ 已完成 - BossBase 组件化重构

**重构日期**: 2025-07-28

**重构内容**:
1. **移除旧的移动逻辑**: 删除了 `_movementController`, `snapshotPos`, `_currentTargetPos`, `velocity` 等字段
2. **集成 MovementComponent**: 添加了 `Movement` 属性，通过组件系统管理移动
3. **简化 AI() 方法**: 移除了移动相关代码，委托给组件系统处理
4. **重构 ActivateBoss()**: 删除了移动控制器的初始化代码
5. **更新 FindFrame()**: 使用 MovementComponent 的速度信息进行倾斜动画

**架构改进**:
- BossBase 现在是一个轻量级的组件管理者，而不是庞大的移动逻辑实现者
- 移动逻辑完全封装在 MovementComponent 中，实现了关注点分离
- 为未来添加更多组件（如 AnimationComponent, HealthComponent 等）奠定了基础

### ✅ 已完成 - Movement.cs 组件适配

**重构日期**: 2025-07-28

**重构内容**:
1. **修复 TickMoveTo 方法**: 将直接访问 `_currentTargetPos` 和 `_movementController` 替换为通过 `this.Movement` 组件的API调用
2. **修复 OnceMoveTo 方法**: 使用 `this.Movement.IsAtTarget()` 替换距离检查逻辑
3. **修复 OrbitAround 方法**: 使用 `this.Movement.SetTarget()` 设置环绕目标位置
4. **验证编译成功**: 项目现在可以正常编译，没有任何错误

**架构改进**:
- 所有移动行为节点现在通过组件API工作，实现了完全的解耦
- 从"我就是移动控制器"成功转变为"我命令我的移动组件去移动"
- 高级移动预设（Approach, Chase, OrbitAround 等）自动适配新的组件化API

### ✅ 已完成 - AnimationComponent 提取

**重构日期**: 2025-07-28

**重构内容**:
1. **创建 AnimationComponent**: 将所有视觉表现逻辑从 BossBase 中提取到独立组件
2. **删除动画相关字段**: 移除 `animationSpeedMultiplier` 和 `_shakeOffset` 字段
3. **重构 FindFrame 方法**: 简化为调用 `Animation.UpdateFrame()` 的轻量级方法
4. **删除 UpdateAnimationSpeed 方法**: 动画速度更新逻辑移至组件内部
5. **更新 ActivateBoss 方法**: 使用 `Animation.SetAnimationSpeed()` 设置初始动画速度
6. **重构 Shake 行为节点**: 使用 `Animation.ApplyShake()` API
7. **添加 PostAI 支持**: 在 EnemyBase 中添加 PostAI 方法处理抖动效果应用

**架构改进**:
- BossBase 进一步"瘦身"，向纯粹的组件容器迈进
- 所有视觉表现逻辑完全封装在 AnimationComponent 中
- 抖动效果与移动逻辑正确协作，避免相互覆盖
- 组件间通过明确的接口进行通信（速度信息从 MovementComponent 传递给 AnimationComponent）

### ✅ 已完成 - PhaseManager 和 BehaviorTree 组件提取

**重构日期**: 2025-07-28

**重构内容**:
1. **创建 PhaseManagerComponent**: 将阶段管理逻辑完全提取到独立组件
2. **创建 BehaviorTreeComponent**: 将行为树执行逻辑完全提取到独立组件
3. **删除核心逻辑字段**: 移除 `currentPhase`, `phaseBehaviors`, `BehaviorTree` 字段
4. **重构 InitializeComponents**: 添加新组件并建立组件间通信（事件驱动）
5. **简化 ChangePhase 方法**: 直接委托给 PhaseManagerComponent
6. **简化 AI 方法**: 移除 BehaviorTree.Evaluate() 调用，委托给组件系统
7. **重命名抽象方法**: `CreateBehaviorTree` → `RegisterBehaviors`，更准确地反映职责
8. **更新子类实现**: NightmareCorruptionBehavior 适配新的组件API

**架构改进**:
- BossBase 最终达到理想状态：纯粹的组件容器（从175行减少到113行，-62行，-35%）
- 通过事件系统实现组件间低耦合通信（PhaseManager → BehaviorTreeComponent）
- 所有核心逻辑完全封装在专门的组件中，实现完美的关注点分离
- 声明式的组件组装，BossBase 只负责"组装"组件，不包含任何具体逻辑

## 核心功能

### 阶段管理
BossBase 提供了完整的阶段管理系统：
- 通过 `ChangePhase(int newPhase)` 切换 Boss 阶段
- 每个阶段可以有独立的行为树
- 支持阶段切换时的自定义逻辑

### 行为树系统
- 使用行为树来控制 Boss 的 AI 行为
- 子类需要实现 `CreateBehaviorTree()` 方法来定义具体行为
- 支持复杂的行为组合和状态管理

### 组件系统
- **MovementComponent**: 处理所有移动相关逻辑
- **AnimationComponent**: 处理所有视觉表现逻辑（帧动画、旋转、抖动）
- **PhaseManagerComponent**: 处理阶段管理和切换逻辑
- **BehaviorTreeComponent**: 处理行为树执行逻辑
- 支持动态添加和管理多个组件
- 组件间通过事件系统进行低耦合通信

### 生命周期管理
- 自动激活和初始化
- 防止玩家死亡后 Boss 消失
- 完整的生成和销毁逻辑

## 使用方法

继承 BossBase 并实现必要的抽象方法：

```csharp
public class MyBoss : BossBase
{
    protected override void RegisterBehaviors()
    {
        // 注册出生阶段行为
        PhaseManager.RegisterPhaseBehavior(0, Sequence(
            // 使用 Movement 组件进行移动
            Do(() => {
                Movement.SetTarget(TargetPlayer.Center + new Vector2(0, -200));
                Movement.SetDynamics(1.5f, 0.95f, -0.5f);
                return NodeState.Success;
            }),
            // 使用 Animation 组件添加视觉效果
            Do(() => {
                Animation.ApplyShake(3f, 1f); // 抖动效果
                Animation.SetAnimationSpeed(2f); // 加速动画
                return NodeState.Success;
            }),
            // 切换到第一阶段
            Once(() => {
                ChangePhase(1);
                return NodeState.Success;
            })
        ));

        // 注册第一阶段行为
        PhaseManager.RegisterPhaseBehavior(1, Sequence(
            // 第一阶段的具体行为...
        ));
    }
}
```

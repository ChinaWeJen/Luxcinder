# BossBase 架构

这个目录包含了 BossBase 类的实现，它是所有 Boss NPC 的基类。

## 文件结构

- **BossBase.cs**: 主要的 Boss 基类实现
- **Movement.cs**: Boss 移动相关的行为树节点（partial class）- **待重构**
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

### ⚠️ 待修复 - Movement.cs 适配

**状态**: Movement.cs 文件仍在使用已删除的字段，需要在下一步中适配到新的组件系统。

**编译错误**:
- `_currentTargetPos` 不存在
- `_movementController` 不存在

这些错误将在第四步中通过重构 Movement.cs 来修复，使其使用 MovementComponent 的 API。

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
- 支持动态添加和管理多个组件
- 组件间通过明确的接口进行通信

### 生命周期管理
- 自动激活和初始化
- 防止玩家死亡后 Boss 消失
- 完整的生成和销毁逻辑

## 使用方法

继承 BossBase 并实现必要的抽象方法：

```csharp
public class MyBoss : BossBase
{
    protected override void CreateBehaviorTree()
    {
        // 定义 Boss 的行为树
        phaseBehaviors[0] = Sequence(
            // 使用 Movement 组件进行移动
            Do(() => {
                Movement.SetTarget(TargetPlayer.Center);
                Movement.SetDynamics(1.5f, 0.95f, -0.5f);
                return NodeState.Success;
            })
        );
    }
}
```

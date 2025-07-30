# Engine 框架核心 v2.0

Engine 目录包含了一个完全独立、高内聚的组件和系统管理框架，专为 Terraria Mod 开发设计。

## 核心架构 (v2.0 重构)

### 组件容器 - EngineGNPC
- **位置**: `Engine/Core/EngineGNPC.cs`
- **职责**: 作为所有 Engine 组件的容器，提供组件的添加、获取和检查功能
- **特性**:
  - 每个 NPC 实例独立 (`InstancePerEntity = true`)
  - 类型安全的组件管理
  - 轻量级设计，不再直接调度系统

### 系统接口 - INpcSystem
- **位置**: `Engine/Core/Systems/INpcSystem.cs`
- **职责**: 定义所有 NPC 系统的通用接口
- **特性**:
  - 统一的 Update(NPC, GameTime) 方法签名
  - 支持依赖倒置原则
  - 便于系统的单元测试

### 系统调度器 - EngineSystem (重构)
- **位置**: `Engine/Systems/EngineSystem.cs`
- **职责**: 纯粹的系统调度器，无业务逻辑
- **特性**:
  - 接口驱动的系统管理
  - 统一的 PostUpdateNPCs 调度循环
  - 零耦合的系统注册机制

### 具体系统实现

#### MovementSystem
- **位置**: `Engine/Systems/MovementSystem.cs`
- **职责**: 处理 MoveToPositionIntent，实现平滑移动
- **特性**: 基于 SecondOrderDynamics 的物理模拟

#### ShootingSystem
- **位置**: `Engine/Systems/ShootingSystem.cs`
- **职责**: 处理 ShootProjectileIntent，执行射击逻辑
- **特性**: 支持同步随机数和多种射击模式

## 设计原则 (v2.0 强化)

### 单一职责原则
- 每个系统只负责一种特定的行为逻辑
- EngineSystem 纯粹作为调度器，不包含业务逻辑
- 组件容器与系统执行完全分离

### 开闭原则
- 通过 INpcSystem 接口轻松添加新系统
- 无需修改现有代码即可扩展功能
- 系统间完全解耦

### 依赖倒置原则
- EngineSystem 依赖抽象接口而非具体实现
- 便于单元测试和模块替换
- 清晰的依赖关系

## 使用示例

```csharp
// 为 NPC 添加 AI 组件
var aiComponent = npc.GetGlobalNPC<EngineGNPC>().AddComponent(new AIComponent());

// 设置移动意图
aiComponent.CurrentIntent = new MoveToPositionIntent(targetPosition);

// 设置射击意图
aiComponent.CurrentIntent = new ShootProjectileIntent(
    () => npc.Center,
    () => Main.player[npc.target].Center,
    ProjectileID.Bullet, 10f, 20, 1f);

// 系统会在 PostUpdateNPCs 中自动处理所有意图
```

## 添加新系统

```csharp
// 1. 实现 INpcSystem 接口
public class MyCustomSystem : INpcSystem
{
    public void Update(NPC npc, GameTime gameTime)
    {
        // 你的系统逻辑
    }
}

// 2. 在 EngineSystem.Load() 中注册
_npcSystems.Add(new MyCustomSystem());
```

## 目录结构

- `Core/` - 核心框架类
  - `Systems/` - 系统接口定义
  - `EngineGNPC.cs` - 组件容器
- `Components/` - 可重用组件
- `Systems/` - 系统实现
  - `EngineSystem.cs` - 系统调度器
  - `MovementSystem.cs` - 移动系统
  - `ShootingSystem.cs` - 射击系统
- `Core/AI/` - AI 相关核心功能

## v2.0 重构成果

这次重构实现了：
- **完全的关注点分离**: 每个系统只负责自己的逻辑
- **零耦合的系统架构**: 系统间无直接依赖
- **极简的调度器**: EngineSystem 只有两层循环，极其干净
- **完美的可扩展性**: 添加新系统只需实现接口并注册

## 性能优化记录

### EventBus 性能优化 (2025-07-30)
- **优化内容**: 将 EventBus 从使用 `Dictionary<Type, List<Delegate>>` + `DynamicInvoke` 重构为使用 `Dictionary<Type, Delegate>` + 多播委托
- **性能提升**:
  - 消除了 `DynamicInvoke` 的反射开销
  - 使用强类型委托调用 `((Action<T>)handler)(eventInstance)`
  - 减少了内存分配（不再需要委托列表）
- **关键改进**:
  - `Subscribe<T>`: 使用 `Delegate.Combine` 合并委托
  - `Unsubscribe<T>`: 使用 `Delegate.Remove` 移除委托
  - `Publish<T>`: 直接强类型转换并调用，编译成直接方法调用
  - `GetSubscriberCount<T>`: 使用 `GetInvocationList().Length` 获取订阅者数量
- **测试验证**: 创建了 `EventBusTest.cs` 验证功能正确性和性能表现

这个 v2.0 架构为复杂的 Mod 开发提供了工业级的基础框架。

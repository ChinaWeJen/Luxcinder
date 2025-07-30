# Engine 框架重构总结

## 重构目标

将 Engine 框架从"组件容器"模型重构为更高效的"数据驱动"ECS 模型，解决性能瓶颈。

## 问题分析

### 原有架构问题

1. **性能瓶颈**: `foreach(npc){ foreach(system) }` 的 O(N*M) 调度循环
2. **无效调用**: 系统处理所有 NPC，即使 NPC 没有所需组件
3. **组件获取开销**: 频繁的 `GetComponent<T>()` 调用
4. **缺乏依赖声明**: 系统无法声明所需的组件类型

### 性能影响

- 每帧调用次数: N(NPC数量) × M(系统数量)
- 组件查找次数: N × M × C(平均组件查找次数)
- 大量无效的系统调用

## 解决方案

### 核心概念

1. **原型 (Archetype)**: 组件类型的集合，用于对 NPC 进行分类
2. **依赖声明**: 系统通过 `RequiresAttribute` 声明所需组件
3. **智能调度**: 只处理拥有所需组件的 NPC
4. **事件驱动**: 组件变更时自动更新缓存

### 架构设计

```
EngineSystem (调度器)
├── 系统-原型映射 (Dictionary<INpcSystem, Archetype>)
├── 原型缓存 (Dictionary<Archetype, List<NPC>>)
└── NPC-原型映射 (Dictionary<int, Archetype>)

GlobalEventBus (全局通信)
├── NpcComponentsChangedEvent
└── 其他跨系统事件

EngineGNPC (组件管理)
├── AddComponent/RemoveComponent
└── 事件发布
```

## 实现细节

### 新增文件

1. **Engine/Core/ECS/Archetype.cs**
   - 组件类型集合的封装
   - 支持相等性比较和匹配检查
   - 提供便捷的静态创建方法

2. **Engine/Core/ECS/RequiresAttribute.cs**
   - 系统依赖声明特性
   - 自动转换为 Archetype

3. **Engine/Core/Messaging/Events/NpcComponentsChangedEvent.cs**
   - 组件变更事件
   - 包含 NPC、组件类型、操作类型信息

4. **Engine/Core/Messaging/GlobalEventBus.cs**
   - 全局事件总线
   - 支持跨系统通信

5. **Engine/Core/ECS/ArchetypeTest.cs**
   - ECS 功能测试
   - 验证重构正确性

### 修改文件

1. **Engine/Core/EngineGNPC.cs**
   - 添加 `RemoveComponent` 方法
   - 组件变更时发布事件
   - 支持获取所有组件类型

2. **Engine/Systems/EngineSystem.cs**
   - 重构调度逻辑
   - 添加原型缓存管理
   - 实现智能 NPC 过滤

3. **Engine/Systems/MovementSystem.cs**
   - 添加 `[Requires(typeof(AIComponent))]`

4. **Engine/Systems/ShootingSystem.cs**
   - 添加 `[Requires(typeof(AIComponent))]`

## 性能改进

### 调度优化

- **原来**: `O(N × M)` - 每个 NPC 运行所有系统
- **现在**: `O(M × N_filtered)` - 每个系统只处理匹配的 NPC
- **改进**: N_filtered << N，大幅减少无效调用

### 缓存机制

- **原型缓存**: 预先计算每个原型对应的 NPC 列表
- **增量更新**: 只在组件变更时更新缓存
- **事件驱动**: 自动响应组件添加/移除

### 内存优化

- **共享原型**: 相同组件集合的 NPC 共享原型对象
- **延迟计算**: 只在需要时计算 NPC 的原型
- **智能清理**: 自动移除非活跃 NPC

## 兼容性

### 向后兼容

- 保持 `INpcSystem` 接口不变
- 现有系统无需修改即可运行
- 没有 `RequiresAttribute` 的系统处理所有 NPC

### 迁移指南

1. **为现有系统添加依赖声明**:
   ```csharp
   [Requires(typeof(ComponentA), typeof(ComponentB))]
   public class MySystem : INpcSystem { ... }
   ```

2. **使用新的组件管理方法**:
   ```csharp
   engineGNPC.AddComponent(component, npc);  // 发布事件
   engineGNPC.RemoveComponent<T>(npc);       // 发布事件
   ```

## 测试验证

### 功能测试

- `ArchetypeTest.RunAllTests()`: 验证 ECS 核心功能
- `EventBusTest.RunAllTests()`: 验证事件系统
- 编译测试: 确保所有代码正常编译

### 性能测试

- 理论分析: O(N×M) → O(M×N_filtered)
- 实际测试: 需要在游戏中验证性能改进

## 扩展性

### 新功能支持

1. **复杂依赖**: 支持多组件依赖声明
2. **动态系统**: 运行时添加/移除系统
3. **条件过滤**: 基于组件状态的高级过滤
4. **性能监控**: 系统执行时间统计

### 未来优化

1. **并行处理**: 系统间的并行执行
2. **内存池**: 组件对象池化
3. **序列化**: 组件状态的保存/加载
4. **网络同步**: 多人游戏的组件同步

## 总结

本次重构成功实现了以下目标：

✅ **性能优化**: 从 O(N×M) 优化为 O(M×N_filtered)  
✅ **架构清晰**: 引入标准 ECS 概念和模式  
✅ **向后兼容**: 现有代码无需修改即可运行  
✅ **扩展性强**: 支持未来功能扩展  
✅ **测试完备**: 提供完整的测试用例  

重构后的 Engine 框架具备了更好的性能、可维护性和扩展性，为后续开发奠定了坚实基础。

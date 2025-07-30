# Engine 框架核心

Engine 目录包含了一个完全独立、高内聚的组件和系统管理框架，专为 Terraria Mod 开发设计。

## 核心架构

### 组件容器 - EngineGNPC
- **位置**: `Engine/Core/EngineGNPC.cs`
- **职责**: 作为所有 Engine 组件的容器，提供组件的添加、获取和检查功能
- **特性**: 
  - 每个 NPC 实例独立 (`InstancePerEntity = true`)
  - 类型安全的组件管理
  - 自动调度到 EngineSystem

### 系统调度器 - EngineSystem
- **位置**: `Engine/Systems/EngineSystem.cs`
- **职责**: 统一管理和调度所有 Engine 内的系统
- **特性**:
  - 集中式系统注册和初始化
  - 统一的 NPC 更新循环
  - 意图系统的执行器

## 设计原则

### 高内聚
- 所有框架代码严格限制在 Engine/ 目录内
- 组件和系统之间通过明确的接口通信
- 独立的生命周期管理

### 低耦合
- 不修改项目根目录下的任何文件
- 通过 ModContent.GetInstance 进行系统间通信
- 清晰的依赖关系

### 可扩展性
- 新系统只需在 EngineSystem 中注册
- 组件可以独立开发和测试
- 支持意图驱动的行为模式

## 使用示例

```csharp
// 为 NPC 添加 AI 组件
var aiComponent = npc.GetGlobalNPC<EngineGNPC>().AddComponent(new AIComponent());

// 设置移动意图
aiComponent.CurrentIntent = new MoveToPositionIntent(targetPosition);

// 系统会自动处理更新和执行
```

## 目录结构

- `Core/` - 核心框架类
- `Components/` - 可重用组件
- `Systems/` - 系统实现
- `Core/AI/` - AI 相关核心功能

这个架构确保了框架的独立性和可维护性，为复杂的 Mod 开发提供了坚实的基础。

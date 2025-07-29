# 数据结构模块

本目录包含项目中使用的核心数据结构。

## Blackboard 黑板系统

### 概述
黑板系统是一个类型安全的键值对数据存储，用于组件之间的数据共享。它替代了组件对 NPC 属性的直接访问，提供了更清晰的数据流和更好的解耦。

### 特性
- **类型安全**: 支持泛型操作，确保类型安全
- **实例隔离**: 每个 EnemyBase 实例都有独立的黑板
- **简单易用**: 提供直观的 Set/Get API
- **错误处理**: 包含完善的空值检查和类型转换

### 基本用法

#### 存储数据
```csharp
// 在组件中通过 Owner.Blackboard 访问
Owner.Blackboard.Set("Target", targetPlayer);
Owner.Blackboard.Set("Health", 100);
Owner.Blackboard.Set("IsAngry", true);
```

#### 获取数据
```csharp
// 获取数据，如果不存在则返回默认值
var target = Owner.Blackboard.Get<Player>("Target");
var health = Owner.Blackboard.Get<int>("Health", 100);
var isAngry = Owner.Blackboard.Get<bool>("IsAngry", false);

// 使用 TryGet 模式
if (Owner.Blackboard.TryGet<Player>("Target", out var player))
{
    // 成功获取到目标玩家
}
```

#### 检查和删除
```csharp
// 检查键是否存在
if (Owner.Blackboard.Has("Target"))
{
    // 键存在
}

// 删除键
Owner.Blackboard.Remove("Target");

// 清空所有数据
Owner.Blackboard.Clear();
```

### 常用键名约定
- `"Target"`: 当前目标玩家 (Player)
- `"Health"`: 当前生命值 (int/float)
- `"Phase"`: 当前阶段 (int/string)
- `"IsAngry"`: 是否愤怒状态 (bool)
- `"LastAttackTime"`: 上次攻击时间 (float)

### 迁移指南
原来直接访问 `Owner.TargetPlayer` 的代码应该改为：
```csharp
// 旧代码
var target = Owner.TargetPlayer;

// 新代码
var target = Owner.Blackboard.Get<Player>("Target");
```

### 注意事项
1. 键名不能为空或 null
2. 类型转换失败时会返回默认值
3. 建议使用常量定义常用的键名
4. 黑板数据在 NPC 生命周期内有效

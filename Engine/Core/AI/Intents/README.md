# AI意图系统 (Intent System)

## 概述

意图系统是Luxcinder框架"意图驱动"AI架构的核心组件。它实现了架构契约中的核心原则3："AI是决策者，不是执行者"。

## 设计原理

### 职责分离
- **AI系统（行为树、状态机等）**: 负责高层决策，生成意图对象
- **执行系统**: 负责读取意图并转化为具体的物理行动
- **意图对象**: 作为两者之间的数据契约，包含执行所需的所有信息

### 数据驱动
意图对象是纯数据容器，不包含任何执行逻辑。这确保了：
- 决策逻辑与执行逻辑完全分离
- 易于测试和调试
- 支持网络同步和序列化

## 当前实现的意图类型

### IIntent
所有意图的基接口，用作类型标记。

### MoveToPositionIntent
用于移动到指定位置的意图。
- `TargetPosition`: 目标位置
- `Speed`: 移动速度
- `ArrivalThreshold`: 到达阈值（默认16像素）

### ShootProjectileIntent
用于发射弹幕的意图。
- `ProjectileType`: 弹幕类型ID
- `Speed`: 弹幕速度
- `Damage`: 伤害值
- `SpawnPositionFunc`: 生成位置函数
- `TargetPositionFunc`: 目标位置函数
- 支持随机角度偏移和同步随机数

## 使用方式

### 在AI系统中生成意图
```csharp
// 在行为树节点中 - MoveToTargetNode示例
public override NodeState Evaluate()
{
    Vector2 target = _targetPositionProvider();

    if (Vector2.DistanceSquared(_npc.Center, target) < _arrivalThreshold * _arrivalThreshold)
    {
        // 到达目标，清除意图
        if (_aiComponent.CurrentIntent is MoveToPositionIntent)
            _aiComponent.CurrentIntent = null;
        return NodeState.Success;
    }

    // 生成移动意图
    _aiComponent.CurrentIntent = new MoveToPositionIntent(target, _speed, _arrivalThreshold);
    return NodeState.Running;
}

// 在行为树节点中 - ShootProjectileNode示例
public override NodeState Evaluate()
{
    // 发出射击意图
    _aiComponent.CurrentIntent = _intentToFire;
    return NodeState.Success;
}
```

### 在执行系统中处理意图
```csharp
// 在GlobalNPC.PreAI或类似钩子中
var aiComponent = npc.GetGlobalNPC<AIComponent>();
if (aiComponent.CurrentIntent is MoveToPositionIntent moveIntent)
{
    // 执行移动逻辑
    Vector2 direction = moveIntent.TargetPosition - npc.Center;
    if (direction.Length() > moveIntent.ArrivalThreshold)
    {
        direction.Normalize();
        npc.velocity = direction * moveIntent.Speed;
    }
}
else if (aiComponent.CurrentIntent is ShootProjectileIntent shootIntent)
{
    // 执行射击逻辑
    Vector2 spawnPos = shootIntent.SpawnPositionFunc();
    Vector2 targetPos = shootIntent.TargetPositionFunc();
    // ... 处理射击逻辑
}
```

## 扩展指南

添加新的意图类型时：
1. 实现`IIntent`接口
2. 包含执行所需的所有数据
3. 使用只读属性确保不可变性
4. 在构造函数中验证参数有效性
5. 更新此文档说明新意图的用途

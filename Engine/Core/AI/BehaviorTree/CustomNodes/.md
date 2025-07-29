# 自定义行为树节点

本目录包含专门为Luxcinder模组设计的自定义行为树节点，用于将硬编码的Boss AI逻辑转化为可配置、可复用的组件。

## 节点列表

### SyncRandomSeedNode.cs
**目的**: 提供标准化的方式在服务器上生成随机种子并通过npc.ai同步给客户端。

**功能**:
- 仅在服务器端生成随机种子
- 支持ai[0-3]和localAI[0-3]索引
- 自动触发网络同步

**用法**:
```csharp
var syncSeed = new SyncRandomSeedNode(npc, 0); // 使用ai[0]存储种子
```

### ShootProjectileNode.cs
**目的**: 高度可配置的弹幕发射节点。

**功能**:
- 支持自定义生成位置和目标位置
- 可配置弹幕类型、速度、伤害和击退
- 支持同步随机数（与SyncRandomSeedNode配合使用）
- 支持随机角度偏移

**用法**:
```csharp
var shootNode = new ShootProjectileNode(
    npc, 
    ProjectileID.Bullet, 
    10f, 
    50,
    useSyncedRand: true,
    randSeedAiIndex: 0,
    randomAngleOffset: 0.2f
);
```

### MoveToTargetNode.cs
**目的**: 控制NPC移动的节点，为未来与MovementComponent集成做准备。

**功能**:
- 支持自定义目标位置函数
- 可配置到达阈值
- 当前使用简单速度实现（占位符）
- 预留MovementComponent接口

**用法**:
```csharp
var moveNode = new MoveToTargetNode(
    npc, 
    () => Main.player[npc.target].Center, 
    32f
);
```

## 设计原则

1. **可复用性**: 每个节点都设计为通用组件，可在不同Boss中重复使用
2. **可配置性**: 通过构造函数参数和委托函数提供高度的自定义能力
3. **网络兼容性**: 考虑多人游戏环境，正确处理客户端/服务器逻辑
4. **扩展性**: 为未来的功能扩展预留接口和结构

## 下一步计划

- 创建MovementComponent以支持更高级的移动逻辑
- 添加更多专用节点（如范围检测、状态切换等）
- 重构现有Boss AI以使用这些通用节点

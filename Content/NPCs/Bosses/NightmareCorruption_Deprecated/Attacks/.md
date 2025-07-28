# NightmareCorruption 攻击模式

本目录包含NightmareCorruption Boss的所有攻击模式实现，基于新的BossBase框架和通用行为树节点。

## 重构概述

NightmareCorruption Boss已完全重构，从硬编码的AI逻辑转换为基于组件和行为树的模块化架构：

### 旧架构问题
- 硬编码的AI状态机
- 紧密耦合的攻击逻辑
- 难以维护和扩展的代码结构
- 网络同步问题

### 新架构优势
- 继承自BossBase，获得完整的组件系统支持
- 模块化的攻击模式，易于添加和修改
- 基于行为树的AI逻辑，更加灵活和可读
- 标准化的网络同步机制

## 当前实现的攻击模式

### ShootTowardPlayerAttack.cs
**描述**: 向玩家发射激光的基础攻击模式

**特性**:
- 使用SyncRandomSeedNode确保网络同步
- 支持随机角度偏移
- 可配置的伤害和速度参数

**行为树结构**:
```
Sequence(
    SyncRandomSeedNode(ai[3]),
    WaitSeconds(0.5f),
    ShootProjectileNode(DeathLaser),
    WaitSeconds(0.2f)
)
```

## 阶段系统

### 阶段 0: 出生阶段
- 持续3秒的出生动画
- 自动转换到阶段1

### 阶段 1: 第一阶段
- 生命值 > 50%时的主要战斗阶段
- 当前包含ShootTowardPlayerAttack
- 使用加权随机选择攻击模式

### 阶段 2: 第二阶段
- 生命值 ≤ 50%时触发
- 改变物理属性（受重力影响，有碰撞）
- 预留更多攻击模式的空间

## 待实现的攻击模式

以下攻击模式将在后续任务中实现：

- **RushTowardsWithBuildUpAttack**: 蓄力冲撞攻击
- **SpiralAttack**: 螺旋弹幕攻击
- **EnhancedShootTowardPlayer**: 增强版射击攻击（二阶段）
- **GroundSlamAttack**: 地面重击攻击（二阶段）
- **CorruptionWaveAttack**: 腐化波攻击（二阶段）

## 移除的旧逻辑

以下功能已从主类中移除，将通过组件系统重新实现：

- **GraspOfTrance召唤机制**: 将通过HealthThresholdEventComponent实现
- **死亡动画处理**: 将通过DeathAnimationComponent实现
- **受击音效**: 将通过AudioComponent实现
- **硬编码的AI状态**: 完全由BossBase的状态机替代

## 设计原则

1. **模块化**: 每个攻击都是独立的类，易于测试和维护
2. **可配置性**: 通过构造函数参数调整攻击行为
3. **网络兼容性**: 使用标准化的同步机制
4. **扩展性**: 新攻击模式可以轻松添加到现有阶段中

这次重构标志着Boss AI架构的重大改进，为未来的Boss开发奠定了坚实的基础。

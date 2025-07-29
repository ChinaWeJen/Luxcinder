# 数据结构系统

这个目录包含了用于数据驱动AI设计的核心数据结构，支持Boss战的复杂阶段管理和攻击模式配置。

## 重构完成状态

**重构日期**: 2025-07-28

**重构内容**: 创建数据驱动的Boss战架构，支持声明式的阶段和攻击配置

## 文件结构

### AttackPattern.cs
攻击模式数据结构，包含攻击行为、冷却时间、执行条件等数据：

**核心属性**:
- `Id`: 攻击模式的唯一标识符
- `BehaviorFactory`: 攻击行为的工厂方法，返回行为树节点
- `CooldownSeconds`: 攻击的冷却时间
- `Weight`: 攻击的权重，用于随机选择
- `ExecutionCondition`: 执行条件检查函数
- `Priority`: 攻击的优先级

**状态管理**:
- 冷却时间跟踪
- 执行状态管理
- 超时检测

### BossPhase.cs
Boss阶段数据结构，包含阶段转换条件、默认行为和可用攻击列表：

**核心属性**:
- `PhaseId`: 阶段的唯一标识符
- `TransitionCondition`: 阶段转换条件函数
- `DefaultBehavior`: 默认行为的工厂方法
- `AttackPatterns`: 可用的攻击模式列表
- `SelectionStrategy`: 攻击选择策略

**攻击选择策略**:
- `Random`: 随机选择
- `WeightedRandom`: 基于权重的随机选择
- `Priority`: 基于优先级选择
- `Sequential`: 顺序选择

## 核心特性

### 数据驱动设计
- 声明式的阶段配置
- 可重用的攻击模式
- 灵活的条件系统

### 攻击管理
- 智能冷却时间管理
- 多种攻击选择策略
- 执行状态跟踪

### 阶段控制
- 自动阶段转换
- 阶段生命周期管理
- 最小/最大持续时间控制

### 网络同步友好
- 确定性的随机选择
- 状态同步支持
- 服务器端决策

## 使用示例

### 创建攻击模式
```csharp
var shootAttack = AttackPattern.CreateWeighted(
    "shoot_toward_player", 
    () => ShootTowardPlayer(), 
    weight: 2.0f, 
    cooldown: 2f,
    condition: (npc) => Vector2.Distance(npc.Center, targetPlayer.Center) < 800f
);
```

### 创建Boss阶段
```csharp
var phase1 = new BossPhase(1, "Phase 1");
phase1.DefaultBehavior = () => CreateIdleBehavior();
phase1.TransitionCondition = (npc) => npc.life <= npc.lifeMax * 0.5f ? 2 : -1;
phase1.SelectionStrategy = AttackSelectionStrategy.WeightedRandom;

phase1.AddAttacks(
    shootAttack,
    rushAttack,
    spiralAttack
);
```

### 阶段事件处理
```csharp
phase2.OnEnterPhase = (npc) =>
{
    Main.NewText("Boss enters Phase 2!", Color.Red);
    npc.noGravity = false;
};

phase2.OnExitPhase = (npc) =>
{
    // 清理阶段特定的效果
};
```

## 设计模式

### 工厂模式
- `BehaviorFactory`: 延迟创建行为树节点
- `DefaultBehavior`: 动态生成默认行为

### 策略模式
- `AttackSelectionStrategy`: 可插拔的攻击选择算法
- `ExecutionCondition`: 可配置的执行条件

### 状态模式
- 阶段作为状态的高级抽象
- 攻击模式的执行状态管理

## 性能优化

### 内存管理
- 延迟实例化行为树节点
- 攻击状态的轻量级跟踪
- 最小化GC压力

### 计算优化
- 缓存昂贵的条件检查
- 智能的攻击选择算法
- 避免重复计算

## 扩展性

### 自定义攻击模式
```csharp
public class CustomAttackPattern : AttackPattern
{
    public float CustomProperty { get; set; }
    
    // 自定义逻辑
}
```

### 自定义阶段行为
```csharp
public class CustomBossPhase : BossPhase
{
    public override AttackPattern SelectNextAttack(NPC npc, float currentTime)
    {
        // 自定义攻击选择逻辑
        return base.SelectNextAttack(npc, currentTime);
    }
}
```

## 最佳实践

1. **攻击设计**: 每个攻击应该有明确的用途和平衡的冷却时间
2. **阶段转换**: 使用健壮的转换条件，避免频繁切换
3. **权重平衡**: 合理设置攻击权重，确保游戏体验的多样性
4. **条件检查**: 优化执行条件的性能，避免每帧重复计算
5. **网络同步**: 确保所有随机决策都是确定性的

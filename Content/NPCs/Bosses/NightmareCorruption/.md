# NightmareCorruption Boss

这个目录包含了新版NightmareCorruption Boss的实现，使用了最新的组件化AI框架。

## 文件结构

- **NightmareCorruption.cs**: 主要的Boss类实现，使用新的组件化架构

## Boss设计概述

### 基本属性
- **生命值**: 8000
- **伤害**: 80
- **防御**: 25
- **尺寸**: 120x120像素
- **特性**: 无重力、无碰撞、Boss级别

### 架构特点

#### 组件化设计
NightmareCorruption使用了完整的组件化AI系统：

1. **StateMachineComponent**: 管理Boss的宏观状态（生成、战斗、死亡）
2. **PhaseManagerComponent**: 管理战斗阶段和阶段转换
3. **BehaviorTreeComponent**: 执行具体的攻击行为
4. **AnimationComponent**: 处理视觉效果和动画
5. **BossAIControllerComponent**: 协调所有AI组件

#### 状态机系统
Boss使用三个主要状态：

- **SpawningState**: 生成状态（3秒），Boss出现时的初始状态
- **FightingState**: 战斗状态，使用通用的战斗逻辑和阶段管理
- **DyingState**: 死亡状态（5秒），Boss死亡时的特效状态

#### 阶段管理
Boss包含三个战斗阶段：

1. **阶段0 "The Awakening"**: 生成阶段，自动转换到阶段1
2. **阶段1 "The Waking Dread"**: 第一战斗阶段（100%-50%生命值）
3. **阶段2 "Writhing Chaos"**: 第二战斗阶段（50%-0%生命值）

### 当前状态

**创建日期**: 2025-07-28

**完成内容**:
- ✅ Boss基础框架和组件配置
- ✅ 状态机设置（SpawningState、FightingState、DyingState）
- ✅ 阶段管理框架（三个阶段的基础配置）
- ✅ 基本属性和生命周期管理

**待完成内容**:
- ⏳ 具体攻击模式实现
- ⏳ 行为树节点定义
- ⏳ 视觉效果和动画
- ⏳ 音效和粒子效果
- ⏳ Boss贴图资源

### 技术特点

#### 声明式配置
Boss的行为通过声明式的方式配置，而不是硬编码的逻辑：
- 阶段转换条件通过函数定义
- 攻击模式通过AttackPattern数据结构配置
- 状态转换通过状态机自动管理

#### 组件间通信
- 使用事件系统实现组件间的低耦合通信
- 通过黑板（Blackboard）系统共享状态信息
- AnimationComponent自动响应AI状态变化

#### 扩展性
- 新的攻击模式可以通过简单的配置添加
- 组件系统支持动态添加新功能
- 状态机支持添加新的状态类型

### 下一步计划

1. **攻击模式实现**: 创建具体的攻击行为树节点
2. **视觉效果**: 添加粒子效果和动画
3. **平衡调整**: 根据测试结果调整数值
4. **资源制作**: 创建Boss贴图和音效

## 使用说明

这个Boss展示了如何使用新的组件化框架创建复杂的Boss AI。开发者可以参考这个实现来创建其他Boss，主要步骤包括：

1. 继承自BossBase
2. 在InitializeComponents中配置所需组件
3. 定义阶段数据和攻击模式
4. 创建自定义状态类（如需要）
5. 实现具体的行为树节点

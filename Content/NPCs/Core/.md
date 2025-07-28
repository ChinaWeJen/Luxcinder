# Luxcinder Mod NPC/Boss 框架设计文档

## 1. 核心设计理念

本框架旨在构建一个高度可扩展、可复用、易于维护的底层系统，用于高效地创建复杂的NPC和Boss。其核心设计理念借鉴了**实体-组件-系统 (ECS)** 的思想，并结合了**策略模式**和**行为树**，实现了以下目标：

*   **数据与逻辑分离**：实体（`ModNPC`）作为组件容器，组件（`IComponent`）存储数据，系统（通过行为树和攻击模式实现）处理逻辑。
*   **组合优于继承**：通过为NPC添加不同的组件来赋予其不同的能力，而不是创建复杂的继承链。
*   **声明式AI设计**：通过配置阶段（Phase）和攻击模式（Attack Pattern），像拼装乐高一样构建Boss战，而不是编写庞大的 `if-else` 或 `switch` 语句。

## 2. 框架结构

### 2.1. 核心基类

*   **`Content/NPCs/Core/EnemyBase.cs`**: 所有自定义敌人的基类。
    *   **职责**：作为组件容器，并将tModLoader的生命周期事件（如 `AI`, `OnKill`, `OnHitBy...`）转发给其拥有的所有组件。它本身不包含任何具体的游戏逻辑。
*   **`Content/NPCs/Core/BossBase/BossBase.cs`**: 所有Boss的基类，继承自 `EnemyBase`。
    *   **职责**：驱动一个基于**阶段（Phase）**和**攻击模式（Attack Pattern）**的AI循环。它管理着Boss战的流程，但对具体的攻击方式一无所知。

### 2.2. 组件系统 (`Core/Components/`)

*   **`IComponent.cs`**: 所有组件都必须实现的接口，定义了组件的生命周期方法。
*   **`ComponentBase.cs`**: `IComponent` 的一个抽象基类，提供了所有方法的空实现，简化了新组件的创建。
*   **未来组件示例**：
    *   `MovementComponent`: 封装复杂的移动逻辑（如使用二阶动力学平滑移动）。
    *   `AnimationComponent`: 管理NPC的动画帧、视觉特效等。
    *   `HealthThresholdEventComponent`: 在生命值达到特定阈值时触发事件（例如，召唤小怪、改变行为）。

### 2.3. Boss AI 系统 (`Content/NPCs/Core/BossBase/`)

这是Boss设计的核心，基于**策略模式**。

*   **`IAttackPattern.cs`**: 攻击模式的接口（策略接口）。定义了一个攻击应该具备的所有属性，如行为（`GetBehavior`）、冷却时间、权重等。
*   **`AttackPattern.cs`**: `IAttackPattern` 的抽象基类，方便创建新的攻击模式。
*   **`BossPhase.cs`**: 定义了Boss的一个战斗阶段。它包含：
    *   一个 `IAttackPattern` 列表（该阶段可用的所有攻击）。
    *   一个攻击选择策略（`AttackSelectionStrategy`），可以是顺序或加权随机。
    *   一个阶段转换条件（`TransitionCondition`），决定何时进入下一阶段。
    *   进入/退出阶段时触发的事件（`OnEnterPhase`, `OnExitPhase`）。

### 2.4. 行为树 (`Core/AI/BehaviorTree/`)

行为树是实现具体攻击逻辑的工具。

*   **`Node.cs`**: 所有行为树节点（如 `SequenceNode`, `FallbackNode`）的基类。
*   **`CustomNodes/`**: 存放我们为游戏逻辑定制的、可复用的节点。
    *   **`ShootProjectileNode.cs`**: 一个高度可配置的、网络同步安全的弹幕发射节点。
    *   **`SyncRandomSeedNode.cs`**: 用于在服务器和客户端之间同步随机数的节点。
    *   **`MoveToTargetNode.cs`**: 用于驱动NPC移动的节点。

## 3. 工作流程：如何添加一个新Boss

使用本框架添加一个新Boss的流程如下：

1.  **创建Boss主类**:
    *   创建一个新类，继承自 `BossBase`。
    *   在 `SetDefaults()` 中设置Boss的基本属性。

2.  **创建攻击模式**:
    *   为Boss的每一种攻击，在 `Content/NPCs/Bosses/YourBossName/Attacks/` 目录下创建一个新的攻击模式类。
    *   该类继承自 `AttackPattern`。
    *   在 `GetBehavior()` 方法中，使用 `NodeBuilder` 和自定义的通用节点来构建这次攻击的行为树。

3.  **配置战斗阶段**:
    *   在Boss主类的 `InitializePhases()` 方法中，创建 `BossPhase` 实例。
    *   为每个阶段设置转换条件和进入/退出事件。
    *   将之前创建的攻击模式实例（`new YourAttackPattern()`）添加到相应的阶段中。

4.  **添加自定义组件 (可选)**:
    *   如果Boss有独特的机制（如护盾、特殊资源条），创建一个新的组件类来实现它。
    *   在Boss主类的 `InitializeComponents()` 方法中，使用 `AddComponent<YourComponent>()` 来添加该组件。

## 4. 结论

这个框架将复杂的Boss AI设计分解为一系列独立的、可管理的、可复用的部分。它提供了一个清晰的、可扩展的蓝图，使开发者能够专注于创造独特而有趣的战斗体验，而不是陷入混乱的代码实现中。
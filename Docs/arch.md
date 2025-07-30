# Luxcinder 模组框架架构契约 (v1.0)

本文档定义了本模组框架的核心设计原则和开发规范。**所有代码贡献者都必须阅读并严格遵守此契约。** 其目的是为了确保代码库的长期可维护性、可扩展性和性能。

---

## 核心原则 1：我们构建的是“框架”，不是“引擎”

- **禁止**: 尝试创建取代 tModLoader 核心功能的系统（如自定义渲染循环、物理引擎、网络同步）。
- **遵守**: 我们的代码必须作为 tModLoader 的扩展而存在。所有功能都必须构建在 tModLoader 提供的钩子（Hooks）和 API 之上。我们的目标是“利用”和“扩展”tModLoader，而不是“对抗”或“绕过”它。

## 核心原则 2：严格的数据与逻辑分离

- **组件 (Components)**:
    - **职责**: 纯粹的数据容器。它们只能包含字段、属性和最基本的数据操作方法。
    - **禁止**: 在组件中包含任何游戏逻辑，如 `Update()`, `Draw()`, `AI()` 等方法。组件不应该知道它们被谁使用，也不应该依赖任何“系统”。
    - **示例**: `ShieldComponent` 存有 `CurrentHealth` 和 `MaxHealth`。`MovementComponent` 存有PID控制器的参数 `Kp`, `Ki`, `Kd`。

- **系统 (Systems) / 逻辑钩子**:
    - **职责**: 实现游戏逻辑。它们负责读取一个或多个组件的数据，执行计算和操作，然后将结果写回组件。
    - **遵守**: 逻辑必须在 tModLoader 的标准钩子（`GlobalNPC.AI`, `ModSystem.PostUpdateEverything`, `GlobalProjectile.PostDraw` 等）中被触发和执行。
    - **推荐**: 系统应该是无状态的。系统本身不应存储任何属于特定实体（如某个NPC）的数据。所有状态都应保存在组件中。

## 核心原则 3：AI是“决策者”，不是“执行者”

- **AI系统 (行为树, FSM等)**:
    - **职责**: 高层决策。AI系统的输出应该是一个清晰的“意图”（Intention）。
    - **禁止**: AI系统直接修改NPC或玩家的物理状态，如 `npc.velocity`, `npc.position`。
    - **示例**: 行为树的一个节点执行后，应该在某个`AIComponent`中设置一个意图，如 `component.Intent = new MoveToIntent(target.Center, MovementProfile.Fast)` 或 `component.Intent = new AttackIntent("MeteorShower")`。

- **运动/执行系统**:
    - **职责**: 将“意图”转化为具体的物理行动。
    - **遵守**: 这个系统（例如，在 `GlobalNPC.PreAI` 的末尾执行）会读取 `AIComponent.Intent`，并根据意图来修改 `npc.velocity`。它可以包含复杂的逻辑，如PID控制器、避障算法等，以确保运动平滑且符合物理规律。

## 核心原则 4：执行顺序由tModLoader钩子驱动

- **遵守**: 框架的更新流程必须由tModLoader的游戏循环来驱动。我们必须清晰地知道哪段逻辑在哪一个钩子中执行。
- **示例执行流**:
    1.  `GlobalNPC.PreAI`:
        - 运行高层决策AI（行为树等），产生“意图”并存入组件。
        - 运行运动系统，读取“意图”，计算并修改 `npc.velocity`。
    2.  tModLoader 内部 `NPC.AI()`: 执行原生的AI逻辑（如果需要的话）。
    3.  `GlobalNPC.PostAI`: 执行AI决策后的逻辑，如更新动画状态。
    4.  `ModSystem.PostUpdateEverything`: 执行与单个实体无关的全局系统逻辑。
    5.  `GlobalNPC.PostDraw`: 执行自定义绘制逻辑，读取组件数据来决定绘制内容。

---

这份契约是动态的。随着框架的发展，我们可以也应该回来更新它。但任何修改都必须经过团队讨论并达成共识。
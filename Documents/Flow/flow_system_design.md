# Luxcinder Flow System（规划稿 / 阶段 0）

本文档用于统一“上层流程脚本（Flow）”相关术语、职责边界与目录/文件约定，便于后续实现运行时触发器、绑定资产与编辑器功能。

## 目标

- 让策划用“事件/流程”方式组织内容：对话、演出、Boss 阶段编排、武器连段编排等。
- 程序提供可组合的“积木”（Actions / Conditions / Presenters），策划负责组合与参数配置。
- 脚本与触发点解耦：脚本内容不写“挂载在哪里”；由 Binding 资产描述“在哪个 onXXX 上运行哪个脚本”。
- 支持快速迭代：脚本与绑定尽量支持热更新（不重载 mod 的情况下，下一次触发即生效）。

## 非目标（阶段 0/1）

- 不把逐帧高频逻辑（弹幕轨迹、物理、路径规划等）脚本化；这些仍应由 C# 实现，并以 Action 形式暴露。
- 不追求多人实时协作编辑；后续以 Git/PR 为主的推送流程再做。

## 核心概念（术语表）

- **Flow Script**：上层流程脚本文件，扩展名为 `.luxflow`。
  - 语义：可挂起/可继续的流程（协程式状态机），通过 `wait/choice/text` 等指令 yield 给宿主。
- **Binding**：绑定资产，描述“触发器 → 脚本（入口）+ 宿主配置”的映射。
  - 文件扩展名：`.json`（按目标拆分，通过目录位置识别语义）。
- **Trigger**：触发器类型（例如 `npcTalk` / `bossPhaseEnter` / `weaponUse`）。
- **Target**：触发器所属的目标实体（例如 `npcId=Siay`、`bossId=SolarChariot`）。
- **Host / Presenter**：宿主/呈现器，负责把脚本 yield 的请求映射到具体表现（NPCChatUI、过场、战斗 HUD 等）。
- **Action**：程序提供的“能力积木”，由脚本 `call` 调用；可以有元数据用于编辑器生成表单。
- **Condition**：条件表达式/谓词，用于 `if`、事件页、或 Trigger 匹配。
- **Context**：运行时上下文（玩家、NPC、世界、任务系统、变量黑板等）。
- **Vars（黑板变量）**：脚本内部的临时变量；不同作用域的持久化由宿主/系统决定（见“变量作用域”）。

## 文件与目录约定（阶段 0 约定）

以“制作/编排资产在 `Assets/`”为主，运行时可通过 override 目录热更新读取。

- Flow 脚本：
  - `Assets/Flow/Scripts/**/*.luxflow`
- Binding 资产（按目标拆分）：
  - `Assets/Flow/Bindings/NPC/<NpcId>.json`
  - `Assets/Flow/Bindings/Boss/<BossId>.json`
  - `Assets/Flow/Bindings/Weapon/<WeaponId>.json`
- Flow 本地化（供编辑器同屏编辑使用）：
  - `Assets/Flow/Localization/<locale>.json`（例如 `zh-Hans.json` / `en-US.json`）
- 工具缓存/中间产物（不进 Git）：
  - `Assets/Flow/.tooling/`（或按子系统放置）

## ID 约定（稳定标识）

Flow 与 Binding 必须引用稳定 ID（避免路径/类名变动导致资产失效）。

阶段 1 推荐最低要求：
- 每个目标实体在 C# 侧提供稳定 ID（例如 `public const string NpcId = "Siay";`），并由运行时触发器上报该 ID。
- 编辑器侧优先通过约定扫描得到 ID；后续可引入旁车 meta 文件提升稳定性与显示信息（头像/分类/显示名 key）。

## 运行时执行模型（概览）

1. 游戏触发某个 `onXXX`（例如玩家点击 NPC 对话）。
2. C# 侧触发器分发：`Raise(Trigger)`，包含 `TriggerType + TargetId + RuntimeContext`。
3. 绑定匹配：加载/缓存对应目标的绑定文件（`Assets/Flow/Bindings/<Type>/<Id>.json`），按优先级/条件挑选一个或多个要运行的入口。
4. 脚本加载：读取 `.luxflow`（支持从 override 目录优先加载，以便热更新）。
5. 解析为 IR：指令列表 + label 表（阶段 1 可先直接解释执行）。
6. 执行：运行到 yield 点（ShowText/Choices/Wait/Signal 等）交给 Host；Host 回调继续推进。

## 绑定资产 schema（阶段 1 最小版）

一个目标文件中包含多个 bindings，每个 binding 对应“一个触发器上的一个入口”。

建议最小字段：
- `id`：唯一标识（用于日志/调试/引用）。
- `trigger`：触发器定义（type + 触发器参数）。
- `entry`：脚本入口（scriptPath + label）。
- `presenter`：宿主配置（type + 可选配置）。
- `when`（可选）：匹配条件（默认恒真）。
- `priority`（可选）：同触发器多条规则时的选择顺序。

示例（NPC 对话）：
```json
{
  "version": 1,
  "target": { "type": "npc", "id": "Siay" },
  "bindings": [
    {
      "id": "siay.talk.default",
      "trigger": { "type": "npcTalk" },
      "entry": { "script": "Scripts/NPC/Siay/siay_main.luxflow", "label": "start" },
      "presenter": { "type": "npcChat", "defaultPortrait": "Luxcinder/Content/NPCs/Siay/SiayPortrait" }
    }
  ]
}
```

## Flow 脚本格式（阶段 1 / v2）

阶段 1 直接使用 LuxFlow Script v2（`.luxflow`），不再支持 `.dlg`（避免双语法体系造成混乱）。

语法与语义以 `Documents/Flow/flow_script_v2.md` 为准。

### 文本写法（v2）

- 最简：`say "你好";`
- 稳定锚点：`say [Siay.ph1.line1] "你好";`
- 多语言块：

```luxflow
say [Siay.ph1.line1] {
  zh "你好";
  en "Hello";
};
```

当存在 `TextId` 时，会按 v2 规则优先从 `Assets/Flow/Localization/<locale>.json` 查找；缺失再回退到脚本内容。

编辑器侧支持在脚本编辑时“同屏编辑本地化”，并可把字面量一键转换为 `@Flow...` 的 Key，自动写入 `Assets/Flow/Localization/<locale>.json`。

后续扩展（阶段 5）：
- 时间/事件：`wait` / `emit` / `await`（或 `signal`）

## 变量作用域（建议）

阶段 1：先区分两类即可：
- `vars`：脚本运行时临时变量（不持久化、不跨会话）。
- “游戏状态”：通过 Actions/Conditions 访问（任务系统、世界进度、玩家数据），由各系统负责持久化与同步。

阶段 5 再扩展更细粒度的 scope：
- 全局/世界、每玩家、每 NPC、每任务实例、每 Boss 实例等。

## 热更新（建议工作流）

目标：不重载 mod 的情况下，策划修改脚本/绑定文件后，“下一次触发”即可看到效果。

建议运行时加载优先级：
1. `Main.SavePath/Mods/<ModName>/flow/...`（override，热更新目录，路径相对 `Assets/Flow/`）
2. 打包在 mod 内的资源（仓库内 `Assets/Flow/...` 在构建后进入 tmod）

编辑器应提供“保存到仓库路径”和“导出/同步到 override 目录”的开关（阶段 2）。

### 开发便利脚本（可选）

Windows 下可通过目录联接（Junction）把 override 目录直接指向仓库 `Assets/Flow/`，避免每次手动复制：

- 脚本：`Tools/Dev/setup_flow_override_link.ps1`
- 效果：`<tML_SavePath>\Mods\<ModName>\flow` -> `<RepoRoot>\Assets\Flow`

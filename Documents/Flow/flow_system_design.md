# Luxcinder Flow System（阶段 0）

本文档用于统一“上层流程脚本（Flow）”相关术语、职责边界与目录/文件约定。

> 2026-01-13 落地口径：当前实现采用“同目录同名 + 类型名绑定”，不依赖 Binding/Presenter 资产；
> 脚本与参数 JSON 都收敛到 `Content/`，`flow/` 与 `defs/` 仅作为热更 override 根目录。

## 目标

- 让策划用“事件/流程”方式组织内容：对话、演出、Boss 阶段编排等。
- 程序提供可组合的“积木”（Actions / Conditions），策划负责组合与参数配置。
- 支持快速迭代：脚本与参数支持热更新（不重载 mod 的情况下，下一次触发即生效）。

## 非目标（阶段 0/1）

- 不把逐帧高频逻辑（弹幕轨迹、物理、路径规划等）脚本化；这些仍应由 C# 实现，并以 Action 形式暴露。
- 不追求多人实时协作编辑；后续以 Git/PR 推送流程为主。

## 核心概念（阶段 0 落地版）

- **LuxScript**：语言层（parser/ast/runner/yield）。
- **Flow**：宿主层（加载/热更/驱动/把脚本动作映射到游戏对象）。
- **Target**：脚本目标实体（按 *类型名* 绑定）。
- **Trigger**：脚本入口块（例如 `npcTalk { ... }` / `bossAI { ... }`）。
- **Action**：程序提供的“能力积木”，由脚本调用（例如 `move.chase` / `mission.accept`）。
- **Condition**：条件表达式/谓词，用于 `if` 等控制流。

> 规划中但未启用：Binding/Profile/Presenter 资产（用于把“触发器→脚本”做成数据驱动），阶段 0 先不引入。

## 文件与目录约定（落地版）

目标：让策划只需要认一个“目标目录”，脚本/参数/宿主代码放一起，默认靠同文件名绑定。

- 脚本：`Content/**/<TypeName>.luxscript`
- 参数：`Content/**/<TypeName>.json`
- 宿主：`Content/**/<TypeName>.cs`（或同目录下其他宿主代码文件）

### override（热更目录）

override 目录与 `Content/` 同构，去掉 `Content/` 前缀：

- 脚本 override：`Main.SavePath/Mods/<ModName>/flow/<ContentRelativePath>`
- 参数 override：`Main.SavePath/Mods/<ModName>/defs/<ContentRelativePath>`

Windows 下建议使用 Junction 让 override 目录直接指向仓库 `Content/`：

- `Tools/Dev/setup_flow_override_link.ps1`
- `Tools/Dev/setup_defs_override_link.ps1`

## 运行时加载优先级（脚本与参数一致）

1. 存档目录 override（`flow/` 或 `defs/`）
2. mod 内置资源（仓库 `Content/` 打包进 tmod）

## 示例

- Boss：`Content/NPCs/Bosses/FleshSacrificedFang/`
  - `FleshSacrificedFang.cs`
  - `FleshSacrificedFang.luxscript`
  - `FleshSacrificedFang.json`
- NPC 对话：`Content/NPCs/TownNPCs/Rania/`
  - `Rania.cs`
  - `Rania.luxscript`
  - `Rania.json`


# Siay (希娅) 系统文档

本文档描述 NPC **Siay** (希娅) 的对话脚本与任务集成实现。

## 1. 系统概述 (System Overview)

- 对话：以 `LuxScript` 为唯一真源（入口为 `npcTalk`），由 `NPCChat` UI 驱动展示与交互
- 任务：基于 `MissionSystem`，脚本通过动作调用任务 API
- 联机：脚本在服务器侧执行；客户端只负责显示文本与选项，任务/变量状态由服务器同步

## 2. 资源与代码结构 (Structure)

- `Content/NPCs/Siay/Siay.cs`：城镇 NPC 主类（聊天入口）
- `Content/NPCs/Siay/Siay.json`：NPC Def（头像路径等）
- `Content/NPCs/Siay/Siay.luxscript`：对话脚本（入口 `npcTalk`）
- `Functions/Flow/NpcTalk/NpcTalkService.cs`：单机/客户端脚本加载与运行
- `Functions/Flow/NpcTalk/NpcTalkNet.cs`：联机脚本会话（服务器驱动、客户端显示）
- `Content/NPCs/Siay/SiayMissions.cs`：任务注册（`MissionRegistry`）

## 3. 脚本运行链路 (Runtime)

- Def 解析：`NpcDefStore` 解析 `Content/NPCs/Siay/Siay.json`
- 脚本绑定：默认同目录同名 `Content/NPCs/Siay/Siay.luxscript`（可用 Def 的 `script` 覆盖）
- 加载：优先读取存档目录 override，其次读取内置资源（Content）
  - `Mods/Luxcinder/defs/NPCs/Siay/Siay.json`
  - `Mods/Luxcinder/flow/NPCs/Siay/Siay.luxscript`
- 解析/校验：`LuxScriptParser` → `LuxScriptValidator`
- 运行：`LuxScriptRunner` 产出 `Text/Choice` yield，`NPCChatAPI` 负责展示与输入转发

脚本台词默认内嵌于 `.luxscript`；如存在对应 `Mods.Luxcinder.LuxScript.*` 本地化键，则运行时会自动覆盖默认文本。

## 4. 任务集成 (Mission Integration)

| 任务 ID | 本地化 Key | 目标 | 触发阶段 |
| :--- | :--- | :--- | :--- |
| `Siay_Help` | `First_Books` | 收集 3 本书 | Phase 1 → 2 |
| `Siay_Tower` | `Tower` | 放置 DeepLightTower | Phase 2 → 3 |
| `Siay_ChaseFlash` | `Chase` | 击败 NightmareCorruption | Phase 3 → 4 |
| `Siay_Shimmer` | `Shimmer` | 处于微光 (Shimmer) | Phase 4 → End |

详见 `Documents/Mission_List.md`。

## 5. 条件与动作约定 (Conventions)

- 任务条件：`mission.accepted` / `mission.completed` / `mission.canComplete`
- 任务动作：`mission.accept(...)` / `mission.complete(...)`
- 临时变量（会话内）：`var.set` / `var.unset` / `var.equals`
- 玩家持久状态：`pflag.set` / `pflag.unset` / `pflag.has`，`pvar.set` / `pvar.unset` / `pvar.equals`
- 世界持久状态：`wflag.set` / `wflag.unset` / `wflag.has`，`wvar.set` / `wvar.unset` / `wvar.equals`

建议为关键 `say/option` 显式声明 `[id]`，避免自动生成 ID 导致存档/分支不可控。

## 6. 示例 (Example)

```luxscript
npcTalk {
  if mission.accepted "Siay_Help" { goto phase1_repeat; }
  goto phase1;
}
```

---

> 文档版本: 4.0
> 最后更新: 2026-01-12

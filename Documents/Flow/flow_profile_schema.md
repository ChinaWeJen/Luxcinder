# LuxFlow Profile（草案 / v2）

Profile（Preset）用于把“脚本语义之外的具体设定”从脚本中剥离出来：能力边界（允许哪些动作/函数）、资源/ID 别名、Presenter 路由、i18n 语言码映射、降级策略等。

脚本：写意图。  
Profile：写“这类脚本在这个场景里能做什么、怎么呈现、怎么解析别名”。  
Binding：只选用哪个 Profile，并决定入口。

脚本语法见：`Documents/Flow/flow_script_v2.md`。

## 1. 文件位置

- `Assets/Flow/Profiles/<profileId>.json`
- override：`<SavePath>/Mods/<ModName>/flow/Profiles/<profileId>.json`

## 2. JSON Schema（最小可用）

```json
{
  "version": 1,
  "id": "npcTalkMux",
  "description": "NPC 对话（NPCChat + 聊天框旁白）",
  "presenter": {
    "type": "npcTalkMux",
    "sinks": ["npcChat", "terraChat"],
    "continueFrom": "npcChat"
  },
  "localeAliases": {
    "zh": "zh-Hans",
    "en": "en-US",
    "ja": "ja-JP"
  },
  "richText": {
    "functions": ["item", "quest", "npc", "boss", "icon", "key", "warn", "title", "em", "hint"],
    "itemAliases": {
      "AlloyRipper": "Luxcinder:AlloyRipper"
    }
  },
  "actions": {
    "allow": ["mission.accept", "mission.complete", "ui.missionAcceptance", "player.giveItem", "close"],
    "aliases": {
      "accept": "mission.accept",
      "complete": "mission.complete"
    }
  }
}
```

### 2.1 字段说明

- `version`：当前固定为 1。
- `id`：ProfileId（Binding 引用）。
- `presenter.type`：
  - `npcChat`：仅 NPCChat UI 输出。
  - `npcTalkMux`：多路输出（MVP 仅支持 npcChat + terraChat），交互来源由 `continueFrom` 决定。
- `presenter.sinks`：输出路由（顺序无语义）。
- `presenter.continueFrom`：交互来源（必须是 sinks 之一，且必须支持交互）。
- `localeAliases`：脚本中使用的短码（`zh/en/ja`）映射到标准 culture（`zh-Hans/en-US/...`）。MVP 阶段用于多语言块匹配与未来编辑器展示。
- `richText.functions`：允许在 RichText 内使用的 `$fn(...)` 名单（不在名单内的函数应当 lint/运行时报错或降级为空）。
- `richText.itemAliases`：把脚本中短名映射到稳定的物品标识（MVP 先支持 `ModName:ItemName`）。
- `actions.allow`：允许在脚本里作为语句调用的动作（对策划必须白名单）。
- `actions.aliases`：动作别名（脚本更短），例如 `accept("X")` 映射到 `mission.accept("X")`。

## 3. 约束（强纪律）

- 对策划脚本：禁止“任意 call”直通 C#。只允许 Profile 白名单动作与别名。
- Presenter 的具体表现（颜色/动效/图标）全部由 Profile 与 Presenter 能力决定，脚本只写语义（例如 `$warn(...)`）。

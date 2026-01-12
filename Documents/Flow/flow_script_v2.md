# LuxFlow Script v2（对话 MVP）

本文档定义 LuxFlow v2 的脚本语法与运行语义，目标是让策划在不接触 C# 与资源路径的前提下编排“流程/对话/选择/循环/收尾”。

Profile 规范见：`Documents/Flow/flow_profile_schema.md`。

## 1. 分层与职责

- Script：只写“流程与意图”；不写资源路径、颜色值、实现细节。
- Profile/Preset：定义能力边界（允许的动作/富文本函数）、资源别名、Presenter、降级策略。
- Binding：只做 trigger → script + 选择 profile + 少量覆写；入口由 trigger 名约定；不承载脚本语义。
- Localization：多语言文本统一写入 `Assets/Flow/Localization/<locale>.json`。

目录建议：
- 脚本：`Assets/Flow/Scripts/**/*.luxscript`
- Profile：`Assets/Flow/Profiles/<ProfileId>.json`
- Binding：`Assets/Flow/Bindings/**/<TargetId>.json`
- 本地化：`Assets/Flow/Localization/<locale>.json`

## 2. 词法与格式

### 2.1 语句与分号

- 所有“简单语句”必须以 `;` 结尾。
- 所有“块语句”使用 `{ ... }` 包裹子语句，块语句自身不需要 `;`。

### 2.2 字符串

- 仅支持双引号字符串：`"..."`。
- 转义最小集：
  - `\\` → `\`
  - `\"` → `"`
  - `\n` `\t` `\r`
  - `\$` → 字面 `$`（不触发插值）

### 2.3 注释（建议）

- 行注释：以 `#` 开头到行尾。

## 3. 顶层：trigger 块（入口）

脚本文件是一个 module，可包含多个 trigger 块作为入口。

- `npcTalk { ... }`：入口名为 `npcTalk`（常用于 TownNPC 对话）。
- `use { ... }`：入口名为 `use`（示例：武器使用）。

实现上入口仍会映射为 IR 的 entry（运行时兼容 `entry xxx {}` 写法），但编辑器侧不再暴露 `entry` 概念。

## 4. 控制结构（MVP）

### 4.1 if / else

```
if <ConditionExpr> { ... }
else { ... }
```

`<ConditionExpr>` 目前可沿用既有 condition 语法（例如 `mission.accepted "Siay_Help"`），作为字符串表达式解析。

### 4.2 loop / break / continue

```
loop { ... }
break;
continue;
```

- `loop`：无限循环。
- `break`：跳出最近一层 `loop`。
- `continue`：回到最近一层 `loop` 顶部。
- `break/continue` 只能出现在 `loop` 内，否则应报错。

### 4.3 return

```
return;
```

结束当前入口（正常结束）。

## 5. 取消与收尾：cancel / defer

### 5.1 cancel

```
cancel { ... }
```

- `cancel` 是块级取消处理器：对当前块内的交互等待点生效。
- 内层块可覆盖外层块。
- 如果没有任何 `cancel` 捕获取消，则由 profile 的默认策略处理（推荐：结束 FlowInstance，状态=Canceled）。

### 5.2 defer

```
defer { ... }
```

- `defer` 是块级收尾：无论正常结束还是取消都执行。
- 多个 `defer` 按 LIFO（后进先出）执行。

## 6. 输出与选择：say / choose / option

### 6.1 say

```
say [<TextId>] "<Text>";
```

- `TextId`：稳定键（用于外置本地化表、调试、复用），可省略。
- 省略 `TextId`：允许运行，但应产生 lint 警告（建议最终补齐）。

### 6.2 choose / option

```
choose {
  option [<OptionId>] "<Label>" { ... }
  option [<OptionId>] "<Label>" { ... }
}
```

- `OptionId`：逻辑键（稳定），同时作为 option label 的本地化 key。
- 没写 `OptionId`：允许自动生成，但应产生 lint 警告；涉及存档/奖励/任务分支时强烈建议显式写。

## 7. RichText（MVP）

脚本中所有“可显示内容”都被视为 RichText。MVP 阶段：
- 仅支持字符串写法；
- 字符串内允许 `$expr` 插值与 `$fn(...)` 富文本函数（由 profile 白名单约束；未允许的函数应 lint/报错）。

## 8. i18n 查找顺序（固定）

- `say`：当存在 `TextId` 时优先从 `Assets/Flow/Localization/<locale>.json` 查找；缺失则回退到脚本文本（基准语言：zh-Hans）。
- `option`：优先用 `OptionId` 到 `Assets/Flow/Localization/<locale>.json` 查找；缺失则回退到脚本文本。

## 9. 示例：对话 Hub（loop + choose）

```luxscript
npcTalk {
  cancel { return; }

  loop {
    say [hub.1] "你想先聊哪件事？";

    choose {
      option [Town.hub.town] "关于城镇……" {
        say [Town.hub.town.1] "表面平静，暗流很深。";
        continue;
      }
      option [Town.hub.accept] "接任务" {
        accept("Siay_Help");
        say [Town.hub.accept.1] "任务已接受。";
        break;
      }
      option [Town.hub.bye] "再见" { break; }
    }
  }

  return;
}
```

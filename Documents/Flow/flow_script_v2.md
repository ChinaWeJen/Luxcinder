# LuxFlow Script v2（草案 / 对话 MVP）

本文档定义 LuxFlow v2 的脚本语法与运行语义，目标是让策划在不接触 C# 与资源路径的前提下编排“流程/对话/选择/循环/收尾”。

Profile 规范见：`Documents/Flow/flow_profile_schema.md`。

## 1. 分层与职责

- Script：只写“流程与意图”；不写资源路径、颜色值、实现细节。
- Profile/Preset：定义能力边界（允许的语句/动作/富文本函数）、资源别名、Presenter、降级策略、i18n 映射。
- Binding：只做 trigger → entry + 选择 profile + 少量覆写；不承载脚本语义。

目录建议：
- 脚本：`Assets/Flow/Scripts/**/*.luxflow`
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

## 3. 顶层：entry（导出入口）

脚本文件是一个 module，可包含多个入口。

- `entry { ... }`：省略入口名，默认入口名为 `start`。
- `entry talk { ... }`：显式入口名。

Binding 只能指向 `entry`，不直接调用内部函数（MVP 暂不引入 `fn`）。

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

结束当前 `entry`（正常结束）。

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
say [<TextId>] <LocRichText>;
```

- `TextId`：稳定键（用于外置本地化表、调试、复用），可省略。
- 省略 `TextId`：允许运行，但应产生 lint 警告（建议最终补齐）。

### 6.2 choose / option

```
choose {
  option [<OptionId>] <LocRichText> { ... }
  option [<OptionId>] <LocRichText> { ... }
}
```

- `OptionId`：逻辑键（稳定）。涉及存档/奖励/任务分支的选择应强制要求显式 `OptionId`。
- 没写 `OptionId`：允许自动生成，但应产生 lint 警告。

## 7. RichText：统一的可渲染内容

脚本中所有“可显示内容”都被视为 RichText（可由 Presenter 渲染为文本/图标/样式等）。MVP 阶段可以先降级为纯字符串渲染。

### 7.1 LocRichText（本地化包装）

两种形态：

1) 单语言：

```
"你好，$player.name。"
```

2) 多语言块（每项必须分号）：

```
{
  zh "你好，$player.name。";
  en "Hello, $player.name.";
}
```

locale 短码（`zh/en/ja`）到标准 culture（`zh-Hans/en-US/...`）由 profile 映射；MVP 可采用前缀匹配（例如 `zh` 匹配所有 `zh-*`）。

### 7.2 `$` 插值与富文本函数

字符串内允许 `$expr`：

- `$obj.prop`：变量/属性引用（转成文本）
- `$fn(arg1, arg2)`：富文本函数调用（返回一段可渲染片段；MVP 可降级为文本）

注意：
- 文本内函数必须写括号（不提供省括号糖）。
- 不允许 `+` 拼接；拼接靠字符串自然拼接。

建议 MVP 先内置这些富文本函数（具体渲染由 profile 决定）：
- 概念引用：`$item(...)` `$quest(...)` `$npc(...)` `$boss(...)` `$icon(...)` `$key(...)`
- 样式包裹：`$warn(...)` `$title(...)` `$em(...)` `$hint(...)`

## 8. i18n 查找顺序（固定）

当存在 `TextId` 时，渲染优先级：
1) override：`Assets/Flow/Localization/<locale>.json`
2) embedded：`Assets/Flow/Localization/<locale>.json`
3) 脚本多语言块（匹配 locale）
4) 脚本默认字符串

当不存在 `TextId`：直接使用脚本文本显示，但应产生 lint 警告。

## 9. 示例：对话 Hub（loop + choose）

```
entry {
  cancel { return; }

  loop {
    say "你想先聊哪件事？";

    choose {
      option [town] "关于城镇……" {
        say "表面平静，暗流很深。";
        continue;
      }
      option [accept] "接任务" {
        accept("Siay_Help");
        say "任务已接受。";
        break;
      }
      option [bye] "再见" { break; }
    }
  }

  return;
}
```

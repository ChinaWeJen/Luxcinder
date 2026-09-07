# LuxScript（对话 / Boss 编排 MVP）

本文档描述当前落地的 LuxScript 脚本用法与运行语义，目标是让策划在不接触 C# 的前提下编排“流程/对话/选择/循环/收尾”。

## 1. 分层与职责

- Script：只写“流程与意图”；不写实现细节。
- Host（Flow）：负责加载/热更/驱动脚本，并把 Action 映射到具体游戏对象（NPCChat、Boss 行为等）。
- Action/Condition：程序提供的“能力积木”，脚本只负责组合与参数。

## 2. 文件位置与热更

默认同目录同名绑定（按类型名）：

- 脚本：`Content/**/<TypeName>.luxscript`
- 参数：`Content/**/<TypeName>.json`

override（热更目录与 `Content/` 同构，去掉 `Content/` 前缀）：

- 脚本 override：`Main.SavePath/Mods/<ModName>/flow/<ContentRelativePath>`
- 参数 override：`Main.SavePath/Mods/<ModName>/defs/<ContentRelativePath>`

## 3. 基本语法

### 3.1 入口块（Trigger Block）

一个脚本文件可包含多个入口块，入口名即 trigger 名：

```luxscript
npcTalk { ... }
bossAI { ... }
```

运行时通过入口名启动（例如 `npcTalk`）。

### 3.2 语句与分号

- 所有“简单语句”必须以 `;` 结尾。
- 所有“块语句”使用 `{ ... }` 包裹子语句，块语句自身不需要 `;`。

### 3.3 注释

- 行注释：以 `#` 开头到行尾。

## 4. 控制结构（MVP）

### 4.1 if / else

```luxscript
if <ConditionExpr> { ... }
else { ... }
```

### 4.2 loop / break / continue

```luxscript
loop {
  ...
  break;
}
```

### 4.3 goto / label

脚本可用 label（块）+ `goto` 做阶段跳转：

```luxscript
main { goto phase1; }

phase1 {
  ...
  goto phase2;
}
```

### 4.4 wait

`wait(n);` 让脚本挂起 `n` tick（60 tick ≈ 1 秒），由 Host 驱动推进。

```luxscript
wait(60);
```

## 5. 对话相关（NPCChat Host）

典型入口：`npcTalk`。

```luxscript
npcTalk {
  say [npc.rania.hello] "你好。";
  choose {
    option [npc.rania.opt1] "再见" { close; return; }
  }
}
```

> `say/choose/option/close` 等并非语言关键字本身，而是 Host 暴露的 Action（对话宿主提供对应实现）。

## 6. i18n（tML Localization）

当 `say/option` 带显式 `[id]` 时，运行时会尝试用 tML 本地化覆盖默认文本（缺失则回退脚本文本）。

- Key 形如：`Mods.<ModName>.LuxScript.<ScriptPathNoExt>.<kind>.<id>`
- `ScriptPathNoExt` 来自脚本源路径（默认以 `Content/` 为根），去掉扩展名并把 `/` 替换为 `.`

示例：脚本 `Content/NPCs/TownNPCs/Rania/Rania.luxscript` 的 `say [Rania.p1.1] ...` 对应：

- `Mods.Luxcinder.LuxScript.NPCs.Rania.Rania.say.Rania.p1.1`


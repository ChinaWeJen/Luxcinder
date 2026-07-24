# Siay 表情头像资源规范（NPCChat2）

## 资源放置

- 静态表情：`Content/NPCs/TownNPCs/Siay/Expression/<Key>.png`
- 动画表情：`Content/NPCs/TownNPCs/Siay/Expression/<Key>_0.png` … `Content/NPCs/TownNPCs/Siay/Expression/<Key>_N.png`

其中 `<Key>` 是“表情键”，用于在脚本里引用。

## 脚本用法（`.luxscript2`）

脚本级默认头像：

```
avatar <Key>
```

段落内临时切换头像：

```
avatar <Key>
```

## 命名约定

- 推荐 `<Key>` 使用 **PascalCase**：`Default` / `Angry` / `Surprised` / `Blink` …
- 也接受全小写英文：`angry`（会自动归一化为 `Angry`）

## 回退行为

当 `<Key>` 对应的资源不存在时，会回退到默认头像：`Content/NPCs/TownNPCs/Siay/Assets/UI/SiayPortrait_Still.png`。

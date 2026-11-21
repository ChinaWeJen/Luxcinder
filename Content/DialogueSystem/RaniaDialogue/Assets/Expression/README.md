# Rania 对话头像资源规范

## 部件表情

冉妮娅默认头像使用 `Assets/Avatar/Rania/FaceLayout.json` 组装。眉毛与嘴型可独立替换或组合，详细规范见该目录的 `README.md`。

添加对应部件和表情配置后，可在段落中使用 `avatar Face.<Key>`；`avatar Face.Default` 恢复默认组合。未带 `Face.` 前缀的表情键继续使用下方的整图表情方式。

## 资源放置

- 静态表情：`Content/DialogueSystem/RaniaDialogue/Assets/Expression/<Key>.png`
- 动画表情：`Content/DialogueSystem/RaniaDialogue/Assets/Expression/<Key>_0.png` … `Content/DialogueSystem/RaniaDialogue/Assets/Expression/<Key>_N.png`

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

当 `<Key>` 对应的资源不存在时，会回退到默认头像：`Content/DialogueSystem/RaniaDialogue/Assets/Avatar/RaniaAvatar01.png`。

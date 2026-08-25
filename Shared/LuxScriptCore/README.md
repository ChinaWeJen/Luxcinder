# LuxScript Core（纯语言层）

这里是 **LuxScript 语言的“纯核心”**：AST / 解析 / 校验 / 富文本扫描。

特点：
- **不依赖 Terraria / tModLoader**，可以被 `Tools/` 下的编辑器、lint、单测工程直接引用。
- 命名空间使用 `Luxcinder.Functions.Scripting.LuxScript`，表示 LuxScript 脚本功能域。

相关：
- 运行时（依赖 Terraria）的执行器/上下文在 `Functions/Scripting/LuxScript/`。
- 对话脚本（`.luxscript2`）属于 Dialogue 功能，自有解析与运行时，不使用这里的解析器。

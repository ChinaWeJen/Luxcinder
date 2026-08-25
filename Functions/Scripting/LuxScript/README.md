# LuxScript Runtime（游戏运行时层）

这里是 **LuxScript 的游戏侧运行时**：把脚本核心（`Shared/LuxScriptCore`）解析出来的 AST 跑起来，并把脚本与 tModLoader/游戏对象（`Player` / `NPC` / 本地化等）连接起来。

定位：
- 主要服务于 `Functions/Scripting/Flow/` 下的 Boss/流程脚本。
- 依赖 Terraria / tModLoader，**不适合作为纯工具库引用**（所以脚本核心被拆在 `Shared/LuxScriptCore`）。

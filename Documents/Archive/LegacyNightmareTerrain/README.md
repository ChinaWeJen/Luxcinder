# 旧腐化 Boss 地形归档

新世界使用 `Content/World/NightmareCorruption/` 中的程序化洞穴生成器。此目录保存替换前的原始文件，不再参与编译或资源打包。

- `NightmarePlaceCorruptionGen.cs`：旧结构导入、落位及标记处理源码。
- `nightmare.shstruct`：原 `Assets/Structures/nightmare.shstruct`。
- `CorruptBossArena.wld`：原 `Content/World/CustomBuildingAndSite/CorruptBossArena.wld`，保留供编辑器查看和取材。
- `manifest.json`：原路径与 SHA-256，归档后已逐项核对。

已有世界保留原地形与旧存档锚点，不自动重新挖掘或覆盖。恢复归档文件本身不会重新启用旧生成器；需要显式修改生成接入。

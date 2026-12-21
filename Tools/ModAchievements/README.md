# 模组成就（Mod Achievements）

`ModAchievements.tmod` 可以独立启用。打开 Terraria 的成就界面，点击左侧图标查看原版或对应模组的成就。泰拉瑞亚在最上面，启用 Luxcinder 时第二个图标打开 Luxcinder 成就。

其他模组使用 tModLoader 的 `ModAchievement` 注册成就后，侧栏会自动使用该模组的名称和图标。Luxcinder 在启用本模组后会显示自己的成就页。[Luxcinder 成就规则与图标格式](../../Documents/Design/Achievements/README.md)。

在仓库根目录运行 `Dev.ps1 -StageOnly`，可在 `bin/Packages/Development/Mods/ModAchievements.tmod` 取得独立包。生产构建将它放入对应的 `Production/Mods` 目录。`Dev.ps1 -InstallStaged` 会随 Luxcinder 安装这个包。在模组管理中启用「Mod Achievements」，进入原版成就界面后选择 Luxcinder。

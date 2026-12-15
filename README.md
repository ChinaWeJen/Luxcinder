# 🌟 Luxcinder - 圣光之塔

## 开发者快速入口

本仓库同时包含游戏本体、独立开发工具和仅在开发构建中启用的桥接源码。克隆一份仓库即可，无需单独下载工具仓库；克隆目录请命名为 `Luxcinder`。

```powershell
# 在仓库根目录执行；替换为你自己的 tModLoader 安装目录。
# 首次构建需 .NET 8+ SDK。-StageOnly 只打包到 bin，不影响运行中的游戏。
powershell -ExecutionPolicy Bypass -File .Dev.ps1 -TmlInstall "D:SteamLibrarysteamappscommon	ModLoader" -StageOnly
# 保存并退出游戏后安装开发版：
powershell -ExecutionPolicy Bypass -File .Dev.ps1 -InstallStaged
```

启动游戏启用 Luxcinder 和 LuxcinderDevTools，进入单人测试世界：**F10** 打开面板，**F8** 刷新资源。开发版提供 BOSS 测试、实时参数和已有资源热重载。HERO’s Mod 是可选入口，不是必需依赖。

只试玩的人可以使用 `bin/Packages/Development/Mods/` 中匹配的两份 `.tmod`；要修改源码资源并热重载，则使用完整仓库。发布普通玩家版本时执行 `Dev.ps1 -Flavor Production -TmlInstall "你的安装目录" -StageOnly`，只分发生成的正式 Luxcinder 包。不要在游戏中普通重建本体代替 Development 构建。

完整流程、目录说明和验证命令见 [开发工具说明](Tools/LuxcinderDevTools/README.md)。本体和工具仍是两个独立 Mod，正式构建不包含新增开发桥接。

> *"在光明与黑暗的哲学思辨中，成为宇宙的修正者"*

![Mod Logo](icon.png) ![Workshop Icon](icon_workshop.png)

**Luxcinder** 是一款基于希腊神话剧情的深度剧情向泰拉瑞亚模组，由 **Eirna Team** 精心打造。融合精美视觉效果、丰富游戏机制和深刻哲学内涵，为玩家带来前所未有的泰拉瑞亚体验。

[![Build Status](https://img.shields.io/badge/build-2.1.0--beta.1-blue)]() [![TModLoader](https://img.shields.io/badge/tModLoader-Compatible-green)]() [![License](https://img.shields.io/badge/license-MIT-orange)]()

## 🎯 核心亮点

### 🏰 **全新建筑系统 - 圣光之塔**
- **四阶段可升级建筑**：选址 → 阶梯 → 中枢 → 竣工
- **智能材料检测**：实时显示所需材料数量和库存状态
- **沉浸式交互**：右键升级、粒子特效、音效反馈
- **阶段材料需求**：
  - 📍 **选址**：20×石块 + 10×木材
  - 🔧 **阶梯**：30×石块 + 10×铁锭 + 50×木材  
  - ⚡ **中枢**：50×石块 + 10×金锭/铂金锭

### ⚔️ **史诗级Boss战**
- **梦魇核心 (NightmareCore)**：双阶段空中霸主，具备幻影生成、瞬移冲刺等复杂AI
- **神明微光 (GoddessDimLight)**：多形态转换，考验玩家策略思维
- **光蚀之眼 (LightEclipseEye)**：动态难度调整，每次战斗都充满挑战

### 🎭 **深度剧情系统**
- **Rania NPC**：5阶段剧情对话，逐步揭示"蚀痕之人"的真相
- **任务链系统**：收集、探索、征服三大类任务，推动剧情发展
- **双语支持**：完整中英文本地化，文化细节精心打磨

### ✨ **视听盛宴**
- **动态主菜单**：背景轮换、极光粒子、呼吸光晕效果
- **专属音轨**：深海洋主题音乐、Boss战紧张配乐
- **粒子特效**：升级光效、战斗轨迹、环境氛围

### 🛡️ **装备与合成**
- **泽铁系列**：全套武器防具，独特属性加成
- **任务装备**：冰之吻、失落古坠、源灵之弓等剧情物品
- **智能配方**：RecipeSystem动态解锁合成配方

## 🚀 快速开始

### 自动安装 (推荐)
1. 安装 [tModLoader](https://github.com/tModLoader/tModLoader) 最新版本
2. 启动游戏，进入 **Mods** 菜单
3. 搜索 **"Luxcinder"** 或 **"圣光之塔"**
4. 点击 **Download** → **Enable** → **Restart Game**

### 手动安装
```bash
# 1. 下载最新 .tmod 文件
# 2. 复制到模组文件夹
cp Luxcinder.tmod ~/Documents/My\ Games/Terraria/tModLoader/Mods/
# 3. 在游戏中启用模组
```

### 首次体验建议
- 开局手持《蚀光挽歌》，右键阅读。到奥林匹斯山脉找到残破的远古深光传送门。
- 触碰残门并击败石蝎神像。拿着奇异石，准备 50 石块和 30 木材修复传送门，再手持奇异石激活。
- 冉妮娅到来后，修复遗迹找齐三本书。空岛的无言之海遗迹要先打赢幽海神像。交齐书后，建造幽光庇护所。
- 腐化世界挑战梦魇之核，猩红世界挑战血肉祭牙。把战后拾到的古坠带回交谈，接取净化任务后投入微光，捡回交给冉妮娅。

## ⚙️ 配置与定制

### 模组设置 (Mod Config)
- **难度模式**：休闲/普通/困难/噩梦
- **视觉效果**：粒子密度、光影质量、UI透明度
- **音频设置**：背景音乐音量、音效开关、语音语言
- **建筑系统**：升级提示、材料高亮、自动收集

### 快捷键
- `Ctrl + R`：快速打开食谱界面
- `Alt + S`：切换圣光之塔建造模式
- `F8`：调试信息显示 (开发者模式)

## 👥 社区与贡献

### 参与方式
- 🐛 **Bug报告**：详细描述复现步骤和环境信息
- 💡 **功能建议**：分享您的创意，我们一起实现
- 🎨 **美术资源**：提供图标、音效、纹理素材
- 💻 **代码贡献**：遵循编码规范，提交Pull Request
- 🌍 **本地化**：协助翻译更多语言版本

### 开发环境搭建
```bash
# 1. 克隆项目
git clone https://github.com/EirnaTeam/Luxcinder.git
cd Luxcinder

# 2. 安装依赖
# 确保已安装 tModLoader Dev Environment

# 3. 编译项目
msbuild Luxcinder.sln
# 或使用 Visual Studio/Rider 打开解决方案
```

### 编码规范
- 遵循现有代码风格和命名约定
- 添加详细注释，特别是复杂逻辑
- 提交前运行测试，确保兼容性
- 大型改动请先在Issues讨论

## 📜 开源协议

本项目采用 **MIT License** 开源协议 - 允许自由使用、修改和分发。

```
Copyright (c) 2025 Eirna Team

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files..., see LICENSE file.
```

## 🌐 联系我们

- 📖 **项目主页**：[GitHub Repository](https://github.com/EirnaTeam/Luxcinder)
- 🐛 **问题追踪**：[GitHub Issues](https://github.com/EirnaTeam/Luxcinder/issues)
- 💬 **社区讨论**：[官方论坛 Thread](https://forums.terraria.org/index.php?threads/luxcinder.120000/)
- 🎮 **Discord**：[Eirna Team 服务器]([https://discord.gg/eirna](https://discord.gg/EZsa6jZB3))
- 📧 **邮箱联系**：team@eirna.studio

### 致谢
特别感谢所有测试者、贡献者和泰拉瑞亚社区的支持！

---

## 📁 项目架构概览 (开发者参考)
```markdown
Luxcinder/ (根目录)
├── Assets/                                # 静态资源库
│   ├── Music/                             # 游戏内与菜单音乐
│   │   ├── Boss/                          # 按 Boss 内容命名
│   │   ├── Menu/                          # 主菜单曲目
│   │   ├── MainStory/                     # 主线场景音乐
│   │   └── MountOlympus/                  # 奥林匹斯山脉音乐
│   ├── Sounds/                            # 游戏音效
│   │   ├── Boss/                          # Boss 音效
│   │   ├── Building/                      # 建造音效
│   │   ├── Enemies/                       # 敌人音效
│   │   ├── Menu/                          # 菜单音效
│   │   ├── NPC/                           # NPC 语音
│   │   ├── UI/                            # 界面音效
│   │   └── Weapons/                       # 武器音效
│   ├── Shaders/                           # 着色器源文件
│   ├── Textures/                          # 通用纹理（粒子、UI、通用贴图）
│   └── Register/                          # 纹理/着色器运行时注册
│
├── Common/                                # 通用基础模块
├── Content/                               # 游戏核心内容
│   ├── Buffs/                             # 状态效果
│   ├── Dusts/                             # 粒子效果
│   ├── Dynamic/                           # 动态生成资源
│   ├── Effects/                           # 特效系统
│   ├── Items/                             # 物品系统 (待实现)
│   │   ├── BOSS_Booty/                    # Boss战斗AI
│   │   │   ├── FleshSacrificeFang/        #
│   │   │   ├── LightEclipseEyeItems/      #
│   │   │   └── NightmareCore/                 #
│   │   ├── CompoundAccessories/           # 
│   │   ├── ForgedSteelSeries/             # 工具类型
│   │   │   └── Armor/                     # 
│   │   ├── GoldenGuardsItems/             # 黄金守卫物品
│   │   ├── Mission/                       # 任务
│   │   ├── Placement/                     #
│   │   ├── QuenchedSeries/                # 
│   │   └── Weapons/                       #
│   │
│   ├── Menu/                              # 菜单界面
│   │   ├── Backgrounds/                   # 背景界面
│   │   └── MainMenuUI/                    # 主菜单UI
│   │
│   ├── NPCs/                              # 非玩家角色
│   │   ├── Bosses/                        # Boss逻辑
│   │   │   ├── EndDemon/                  # 
│   │   │   ├── FleshSacrificedFang/       # 
│   │   │   ├── GoddessDimLight/           # 
│   │   │   ├── LightEclipseEye/           # 
│   │   │   ├── NightmareCorruption/       # 
│   │   │   └── SolarChariot/              # 
│   │   ├── Core/                          # 核心逻辑 
│   │   │   └── BossBase/                  # 
│   │   ├── GoldenGuards/                  #
│   │   │   ├── Guard/               #
│   │   │   │   └── NPC_Death_Fragments/   # 
│   │   │   ├── HolyRelicDome/       # 
│   │   │   └── MechanicalFly/       # 
│   │   └── Rania/                        #
│   │       └── Localization/              # 
│   │
│   ├── Page/                              # 
│   ├── Players/                           # 玩家扩展
│   ├── Projectiles/                       # 弹幕系统
│   │   ├── Bosses/                        # Boss弹幕
│   │   ├── LightEclipseEye/               # 
│   │   └── SeaAttack/                     #
│   │
│   ├── Tiles/                             # 地形
│   │   ├── Block/                         # 物块
│   │   └── Building/                      # 建筑
│   │
│   ├── UI/                                # 界面
│   └── World/                             # 世界生成
│
├── Core/                                  # 核心系统 
│   └── World/                             # 
│
├── Extensions/                            # 功能扩展
├── Functions/                             # 工具函数
│   ├── Features/                          # 游戏功能
│   │   ├── Missions/                      # 任务系统
│   │   └── Dialogue/                      # NPC 对话
│   ├── Animation/Skeletal/                # Spine 骨骼动画适配层
│   └── UI/                                # UI 框架
│
├── Localization/                          # 本地化文件
├── Properties/                            # 项目属性
├── Templates/                             # 项目模板文件
├── .editorconfig                          # 编码规范配置
├── .gitignore                             # Git忽略规则
├── arch.md                                # 架构设计文档
├── build.txt                              # 构建说明
├── description.txt                        # 模组描述
├── icon.png                               # 模组图标
├── icon_workshop.png                      # 创意工坊图标
├── Luxcinder.cs                           # 主入口文件
├── Luxcinder.csproj                       # C#项目文件
├── Luxcinder.sln                          # Visual Studio解决方案
├── README.md                              # 项目说明文档
├── RecipeSystem.cs                        # 合成系统逻辑
├── Terraria_Armor_Details.md              # 护甲设计文档
└── tmodproject.json                       # Terraria模组配置文件
```

---

> © 2025 Luxcinder开发团队 | 保持更新，享受游戏！

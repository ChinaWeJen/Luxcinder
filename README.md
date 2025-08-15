# Luxcinder Mod for Terraria

![Mod Logo](https://via.placeholder.com/150) <!-- 替换为实际logo路径 -->

一个为Terraria添加全新内容和功能的综合性模组，专注于提供独特的游戏体验和平衡的游戏玩法。

## ✨ 主要特性

- **全新武器系统**：添加多系列独特武器，包括：
  - PureEdge系列能量武器
  - 元素魔法武器
  - 特殊机制近战武器

- **装备系统**：
  - 10+套全新盔甲套装
  - 30+种饰品和配件
  - 独特的套装效果和组合

- **游戏体验改进**：
  - 优化的UI界面
  - 新增游戏机制
  - 平衡性调整

## 🛠️ 安装指南

### 通过tModLoader安装
1. 确保已安装最新版[tModLoader](https://github.com/tModLoader/tModLoader)
2. 在模组浏览器中搜索"Luxcinder"
3. 点击"下载"按钮
4. 启用模组并重启游戏

### 手动安装
1. 下载最新版本模组文件(.tmod)
2. 将文件放入`Documents/My Games/Terraria/ModLoader/Mods`目录
3. 在tModLoader中启用模组

## 🎮 使用说明

### 基础内容
- 所有新增内容可通过正常游戏进程获得
- 部分高级物品需要特定条件解锁

### 配置选项
在模组配置界面(`Mod Config`菜单)中可调整：
- 游戏难度设置
- 内容生成频率
- 视觉效果选项

## 🤝 贡献指南

我们欢迎各种形式的贡献！参与方式包括：
- 提交问题报告
- 提出功能建议
- 提交代码改进

### 开发环境设置
1. 克隆仓库
2. 安装tModLoader开发环境
3. 使用Visual Studio或Rider打开项目

## 📜 许可证

本项目采用[MIT License](LICENSE.md)开源协议。

## 📞 联系方式

- 问题追踪: [GitHub Issues](https://github.com/yourusername/Luxcinder/issues)
- 讨论区: [官方论坛](https://forums.terraria.org/)
- Discord: [加入服务器](https://discord.gg/yourinvite)

## 项目结构（开发者参考）
```markdown
Luxcinder/ (根目录)
├── Assets/                                # 静态资源库
│   ├── MenuSounds/                        # 菜单界面音效
│   │   ├── MenuMusic/                     # 菜单背景音乐
│   │   ├── MainMenuSwitching.ogg          # 主菜单切换音乐
│   │   └── WindSound.ogg                  # 风声背景
│   ├── Music/                             # 游戏内音乐
│   │   ├── Boss/                          # BOSS战音乐
│   │   │   ├── Blood/                     # 血系BOSS音乐
│   │   │   ├── EndDemon/                  # 终结恶魔音乐
│   │   │   ├── SGZY/                      # 自定义分类音乐
│   │   │   └── TYSC/                      # 自定义分类音乐
│   │   ├── GoddessDimLightBossMusic.ogg   # 神明微光boss背景音乐
│   │   └── MainMenuBackgroundMusic.ogg    # 主菜单背景音乐
│   ├── Sounds/                            # 游戏音效
│   │   ├── Custom/                        # 自定义音效
│   │   ├── GoldenGuardSounds/             # 黄金守卫音效
│   │   ├── LightEclipseEyeSounds/         # 光蚀之眼音效
│   │   └── WeaponSounds/                  # 武器音效
│   │       └── BlackWeapons/              # 暗黑武器音效
│   └── Textures/                          # 纹理资源
│       └── Tiles/                         # 瓦片纹理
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
│   │   │   └── NightMare/                 #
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
│   │   │   ├── GuardFolder/               #
│   │   │   │   └── NPC_Death_Fragments/   # 
│   │   │   ├── HolyRelicDomeFolder/       # 
│   │   │   └── MechanicalFlyFolder/       # 
│   │   └── Sylvia/                        #
│   │       └── Localization/              # 
│   │
│   ├── Page/                              # ? 
│   ├── Players/                           # 玩家扩展?
│   ├── Projectiles/                       # 弹幕系统
│   │   ├── Bosses/                        # 黄金守卫物品
│   │   ├── LightEclipseEye/               # 任务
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
├── Extensions/                            # 功能扩展 (未展开)
├── Functions/                             # 工具函数 (未展开)
│   ├── MissionSystem/                     # 任务系统
│   ├── NPCChat/                           # NPC对话
│   ├── Skeleton2D/                        # 2D骨架
│   └── UISystem/                          # UI系统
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
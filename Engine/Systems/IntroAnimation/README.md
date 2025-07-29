# Luxcinder 入场动画系统

## 概述

这个系统为Luxcinder模组提供了进入游戏时的入场动画效果。当玩家进入世界时，会播放一个包含Logo、文本和粒子效果的动画。

## ✅ 实现状态

**已完成功能：**
- ✅ 基础动画系统框架
- ✅ 自动触发机制（进入世界时）
- ✅ 分阶段动画效果（淡入→展示→淡出）
- ✅ 可配置的动画参数
- ✅ 音效支持
- ✅ 粒子效果
- ✅ 调试命令系统
- ✅ 完整的配置界面

**测试命令：**
- `/luxintro play` - 手动播放动画
- `/luxintro stop` - 停止动画
- `/luxintro status` - 查看状态
- `/luxintro config` - 显示配置

## 文件结构

```
Engine/Systems/IntroAnimation/
├── IntroAnimationSystem.cs    # 主要的动画系统类
├── IntroAnimationUI.cs        # 动画UI绘制层
└── README.md                  # 本文档
```

## 功能特性

- **自动触发**: 玩家进入世界时自动播放
- **分阶段动画**: 淡入 → 保持 → 淡出三个阶段
- **多元素效果**: Logo、文本、粒子效果组合
- **资源适配**: 自动适配现有资源，提供备用方案
- **性能优化**: 动画结束后自动清理，不影响游戏性能

## 动画流程

1. **检测触发**: 玩家进入世界且未播放过动画
2. **淡入阶段** (0-30%): Logo从小到大淡入
3. **展示阶段** (30-70%): 显示完整内容，Logo轻微旋转
4. **淡出阶段** (70-100%): 所有元素淡出
5. **结束清理**: 移除动画层，恢复正常游戏

## 自定义配置

### 修改动画时长
在 `IntroAnimationSystem.cs` 中修改：
```csharp
private const int ANIMATION_DURATION = 300; // 当前为5秒 (60fps * 5)
```

### 修改动画文本
在 `IntroAnimationUI.cs` 的 `DrawText()` 方法中修改：
```csharp
string welcomeText = "欢迎来到 Luxcinder 的世界";
string subText = "正在加载模组内容...";
```

### 添加自定义资源
将以下文件放置在对应路径：
- Logo: `Content/Menu/标题.png`
- 背景: `Content/Menu/背景.png`
- 粒子: `Content/Menu/粒子.png`

## 技术实现

### 系统架构
- `IntroAnimationSystem`: 继承自ModSystem，管理动画生命周期
- `IntroAnimationUI`: 继承自LuxcinderUILayer，负责绘制

### 关键钩子函数
- `OnWorldLoad()`: 重置动画状态
- `PostUpdateEverything()`: 检测触发条件和更新计时器
- `ModifyInterfaceLayers()`: 添加动画UI层

### 动画参数计算
使用进度值(0.0-1.0)驱动所有动画效果：
- 透明度变化
- 缩放效果
- 旋转动画
- 粒子运动

## 扩展建议

### 添加音效
在 `StartIntroAnimation()` 中添加自定义音效：
```csharp
SoundEngine.PlaySound(ModContent.Request<SoundStyle>("Assets/Sounds/IntroMusic"));
```

### 添加更多动画效果
可以在 `UpdateAnimationParameters()` 中添加：
- 更复杂的缓动函数
- 多层粒子效果
- 背景滚动效果
- 文字打字机效果

### 条件触发
可以修改触发条件，例如：
- 仅在首次进入世界时播放
- 根据玩家进度播放不同动画
- 添加跳过功能

## 注意事项

1. **性能考虑**: 动画仅在需要时激活，结束后立即清理
2. **兼容性**: 使用现有UI系统，与其他模组兼容
3. **资源管理**: 提供备用资源方案，避免缺失资源导致错误
4. **用户体验**: 动画时长适中，不会过度干扰游戏体验

## 故障排除

### 动画不显示
1. 检查资源文件是否存在
2. 确认ModSystem是否正确加载
3. 查看日志中的错误信息

### 动画卡住
1. 检查动画计时器是否正常递增
2. 确认 `ANIMATION_DURATION` 设置合理
3. 验证 `EndIntroAnimation()` 是否被调用

### 资源加载失败
1. 确认资源文件路径正确
2. 检查文件格式是否支持
3. 查看控制台错误日志

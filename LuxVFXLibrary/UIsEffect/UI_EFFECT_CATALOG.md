# UI 动画与特效目录

这是 `VFXLibrary/UIsEffect` 的首要检索入口。需要选用效果时先读本文件，不必逐个打开实现源码。

## 约定

- ID 是稳定名称，需求可以直接写“使用 `ui.interaction.click_ripple`”或“使用【点击涟漪】”。
- `Animation` 只计算状态；`Composition` 管理多个 UI 元素；`Drawing` 直接绘制；`Advanced` 会切换 SpriteBatch Shader。
- 时间默认使用秒，位置与尺寸默认使用 UI 缩放前像素。
- 带 Settings 的效果通常支持 `CreateSubtle()`、默认实例、`CreateEmphasized()` 三档强度。
- 调用方负责业务状态、生命周期、输入和资源；效果库只负责插值与绘制。
- `Advanced` 必须传入已处于绘制状态的 `SpriteBatchX`。Shader 不可用时会自动退回普通绘制。

## 快速索引

### 动画与组合

| ID | 中文名 | 类型 | 用途 | 源码 |
|---|---|---|---|---|
| `ui.motion.easing` | 缓动曲线 | Animation | 把线性进度转为自然速度曲线 | `Animation/UIEasing.cs` |
| `ui.motion.approach` | 指数平滑追踪 | Animation | 帧率无关地追向连续变化目标 | `Animation/UIExponentialApproach.cs` |
| `ui.motion.fade_timeline` | 生命周期淡化 | Animation | 淡入、停留、淡出的统一透明度 | `Animation/UIFadeTimeline.cs` |
| `ui.interaction.hover_press` | 悬停按压反馈 | Animation | 按钮悬停与按压的缩放、抬升和亮度 | `Animation/UIHoverPressAnimation.cs` |
| `ui.motion.popup` | 弹跳浮字 | Animation | 浮字、气泡和头顶提示的弹跳漂移 | `Animation/UIPopupAnimation.cs` |
| `ui.transition.slide_fade` | 滑移淡化 | Animation | Toast、侧栏和通知的单轴进出 | `Animation/UISlideFadeTransition.cs` |
| `ui.motion.spring` | 弹簧回弹 | Animation | 尺寸、位置等连续值的柔性跟随 | `Animation/UISpringAnimation.cs` |
| `ui.transition.scale_fade` | 缩放淡化入场 | Animation | 弹窗、菜单和浮层的缩放加淡化进出 | `Animation/UIScaleFadeTransition.cs` |
| `ui.motion.error_shake` | 错误反馈抖动 | Animation | 输入错误、操作拒绝时的确定性衰减抖动 | `Animation/UIErrorShakeAnimation.cs` |
| `ui.motion.stagger` | 列表错峰入场 | Animation | 为列表项生成依次错开的局部进度 | `Animation/UIStaggerAnimation.cs` |
| `ui.motion.number_tween` | 数值平滑滚动 | Animation | 金币、经验、伤害等数值平滑更新 | `Animation/UINumberTweenAnimation.cs` |
| `ui.text.reveal` | 文字渐进显现 | Animation | 打字机式显示并在中英文标点处停顿 | `Animation/UITextRevealAnimation.cs` |
| `ui.navigation.tab_indicator` | 标签指示器滑移 | Animation | 选项卡下划线的位置与宽度弹性跟随 | `Animation/UITabIndicatorAnimation.cs` |
| `ui.composition.tree_fade` | 元素树整体淡化 | Composition | 保留原始颜色并整体淡化 UI 树 | `Composition/UIElementTreeFadeEffect.cs` |
| `ui.composition.text_crossfade` | 文本交叉淡化 | Composition | 旧文本淡出时让新文本淡入 | `Composition/UITextCrossFadeEffect.cs` |

### 常规绘制

| ID | 中文名 | 类型 | 用途 | 源码 |
|---|---|---|---|---|
| `ui.draw.edge_fade` | 边缘渐暗 | Drawing | 在矩形两侧或上下绘制柔和暗边 | `Drawing/UIEdgeFadeEffect.cs` |
| `ui.draw.horizontal_reveal` | 软边横向揭示 | Drawing | 从左向右显示纹理并带柔和边缘 | `Drawing/UIHorizontalRevealEffect.cs` |
| `ui.draw.orbiting_meteor` | 紫晶双轨流星 | Drawing | 淡紫双线流星环绕重点目标 | `Drawing/UIOrbitingMeteorEffect.cs` |
| `ui.draw.pulse` | 周期脉冲 | Drawing helper | 统一生成呼吸式透明度、颜色或缩放值 | `Drawing/UIPulseEffect.cs` |
| `ui.draw.soft_center_glow` | 双色中心柔光 | Drawing | 图标或焦点区域的主光与偏移辅光 | `Drawing/UISoftCenterGlowEffect.cs` |
| `ui.transition.tear_reveal` | 中线撕裂揭示 | Drawing | 全屏画面从中线向两侧噪声撕开 | `Drawing/UITextureTearRevealEffect.cs` |
| `ui.interaction.click_ripple` | 点击涟漪 | Drawing | 点击点向外扩散并淡出的轻量反馈 | `Drawing/UIClickRippleEffect.cs` |
| `ui.interaction.focus_ring` | 焦点描边 | Drawing | 键盘或手柄焦点的可访问性脉冲描边 | `Drawing/UIFocusRingEffect.cs` |
| `ui.loading.shimmer` | 骨架屏扫光 | Drawing | 加载占位区域上的循环渐变扫光 | `Drawing/UIShimmerEffect.cs` |
| `ui.loading.indeterminate_bar` | 不定进度条 | Drawing | 无法计算百分比时显示持续移动进度段 | `Drawing/UIIndeterminateProgressEffect.cs` |
| `ui.feedback.highlight_sweep` | 高光掠过 | Drawing | 解锁、升级或首次出现时的一次性高光 | `Drawing/UIHighlightSweepEffect.cs` |
| `ui.feedback.checkmark` | 成功勾选动画 | Drawing | 保存、领取和完成操作的分段勾选反馈 | `Drawing/UICheckmarkEffect.cs` |

### 高级 Shader

| ID | 中文名 | 类型 | 用途 | 源码 |
|---|---|---|---|---|
| `ui.advanced.brightness` | Shader 亮度高光 | Advanced | 悬停、选中或强调时提升纹理亮度 | `Advanced/UIBrightnessShaderEffect.cs` |
| `ui.advanced.pixelation` | Shader 像素化 | Advanced | 故障、回忆、传送等低分辨率过渡 | `Advanced/UIPixelationShaderEffect.cs` |
| `ui.advanced.flow` | Shader 流动纹理 | Advanced | 能量条、光带和特殊进度条的纹理流动 | `Advanced/UIFlowShaderEffect.cs` |
| `ui.advanced.fog_panel` | 雾气面板 | Advanced | 半透明流雾面板与按钮底座 | `Advanced/UIFogPanelEffect.cs` |
| `ui.advanced.fog` | 雾气 | Advanced | 在文字后方绘制轻雾，或在大面板内容下方绘制深色流雾 | `Advanced/UIFogEffect.cs` |

## 选用建议

- 普通按钮优先组合 `ui.interaction.hover_press` 与 `ui.interaction.click_ripple`；键盘或手柄导航再加 `ui.interaction.focus_ring`。
- 弹窗使用 `ui.transition.scale_fade`，侧栏使用 `ui.transition.slide_fade`，列表项叠加 `ui.motion.stagger`。
- 已知进度用普通确定进度条；未知进度才用 `ui.loading.indeterminate_bar`，内容骨架才用 `ui.loading.shimmer`。
- 成功用 `ui.feedback.checkmark`，错误用 `ui.motion.error_shake`。不要用持续闪烁替代清晰反馈。
- `ui.feedback.highlight_sweep` 是一次性强调；持续重点物品使用 `ui.draw.orbiting_meteor`，两者不应同时常驻。
- Shader 效果用于低频重点区域。密集列表、每个小按钮和每帧大量实例应使用常规绘制，避免频繁切换渲染批次。
- 全屏转场才使用 `ui.transition.tear_reveal`；小控件揭示使用 `ui.draw.horizontal_reveal`。

## 参数速查

| ID | 主要 API / 状态 | 推荐起点与注意事项 |
|---|---|---|
| `ui.motion.easing` | `UIEasing.*` | 位移用 `EaseOutCubic`，淡化用 `SmootherStep`，弹出用 `EaseOutBack` |
| `ui.motion.approach` | `Update(current, target, response, dt)` | 柔和 `8..12`，标准 `14..20`，迅速 `24..36` |
| `ui.motion.fade_timeline` | `GetAlpha(age, fadeIn, hold, fadeOut)` | 短提示可从 `0.15 / 1.5 / 0.4` 秒开始 |
| `ui.interaction.hover_press` | 长期持有实例并每帧 `Update` | 按压缩放通常保持 `0.92..0.98` |
| `ui.motion.popup` | `Sample(age, totalDuration, settings)` | 输出 `Offset` 和 `ScaleMultiplier`，透明度另用时间线 |
| `ui.transition.slide_fade` | `Enter` / `Exit` | 单轴位置与透明度，进度为 `0..1` |
| `ui.motion.spring` | `Update(ref value, ref velocity, ...)` | 调用方必须长期保存 velocity，不能逐帧重置 |
| `ui.transition.scale_fade` | `Sample(progress, entering, settings)` | 返回缩放、透明度和垂直偏移；默认隐藏缩放 `0.94` |
| `ui.motion.error_shake` | `Sample(elapsedSeconds, settings)` | 标准时长 `0.38s`，无需随机数，结果可复现 |
| `ui.motion.stagger` | `GetItemProgress(groupProgress, index, count, delay)` | 默认项间延迟 `0.08`，输入输出均为归一化进度 |
| `ui.motion.number_tween` | `Sample` / `SampleInteger` | 只负责插值，格式化与单位留给调用方 |
| `ui.text.reveal` | `GetVisibleCharacterCount(...)` | 建议 `20..36` 字符/秒；返回可显示 UTF-16 字符数 |
| `ui.navigation.tab_indicator` | 长期持有实例并 `Update(target, dt)` | 目标矩形变化时自动跟随位置和宽度 |
| `ui.composition.tree_fade` | `Capture`、`Apply`、`Clear` | 动画期间不要由其他系统同时覆盖相同元素颜色 |
| `ui.composition.text_crossfade` | `Begin`、`Update`、`GetOpacity` | 快速段落切换建议每段 `0.12..0.2s` |
| `ui.draw.edge_fade` | `DrawHorizontal` / `DrawVertical` | 默认单方向最多约 28 次绘制 |
| `ui.draw.horizontal_reveal` | `Draw(... progress, blurWidth, steps)` | 软边宽度可从 `4..12px` 开始 |
| `ui.draw.orbiting_meteor` | `Draw(... time, scale, phase, settings)` | 重点物品使用，绘制量约为轨道数乘尾迹采样数 |
| `ui.draw.pulse` | `Sample(time, min, max, period, phase)` | 重复控件用不同 phase，避免全页同步闪烁 |
| `ui.draw.soft_center_glow` | `Draw(... intensity, colors, settings)` | 需要中心透明、边缘柔和的粒子纹理 |
| `ui.transition.tear_reveal` | `DrawInside` / `DrawOutside` / `DrawOutsideMask` | 条带数有上限；仅用于大范围转场 |
| `ui.interaction.click_ripple` | `Draw(... center, color, progress, settings)` | 需要柔和圆形纹理；持续时间建议 `0.28..0.45s` |
| `ui.interaction.focus_ring` | `Draw(... target, color, time, settings)` | 默认 `2px`，用于真实焦点而非普通悬停 |
| `ui.loading.shimmer` | `Draw(... area, color, time, settings)` | 默认周期 `1.35s`；同屏骨架应共享时间 |
| `ui.loading.indeterminate_bar` | `Draw(... track, colors, time, settings)` | 默认周期 `1.25s`，进度段宽度约 `32%` |
| `ui.feedback.highlight_sweep` | `Draw(... area, color, progress, settings)` | 进度从 0 到 1 只播放一次 |
| `ui.feedback.checkmark` | `Draw(... center, size, thickness, color, progress)` | 两段路径依次绘制，进度为 `0..1` |
| `ui.advanced.brightness` | `Draw(... brightness, opacity)` | 亮度建议 `1.05..1.3`；Shader 缺失时保留透明度回退 |
| `ui.advanced.pixelation` | `Draw(... targetResolution)` | 目标分辨率越小像素块越大；至少为 `1 x 1` |
| `ui.advanced.flow` | `Draw(... color, time, settings)` | 默认 `0.35` UV 周期/秒，可调首尾淡化比例 |
| `ui.advanced.fog_panel` | `UIFogPanelEffect.Draw(batch, bounds, seconds, style)` | 时间单位为秒。可调底色、雾色、高光、圆角、透明度和边缘强调。绘制完再提交文字和图标 |
| `ui.advanced.fog` | `UIFogEffect.Draw(batch, contentBounds, seconds, shade, mist, opacity, depth)` | `depth: 0f` 用于文字，`depth: 1f` 用于大面板。雾会从内容区域向外消散 |
| `ui.advanced.fog` 滚动条 | `UIFogEffect.DrawScrollbar(batch, track, thumb, seconds, enabled, dragging)` | 轨道以低对比薄雾融入面板，滑块以缓慢打旋的雾团标示当前位置，拖动时略微提亮 |

## 高级效果边界

- 高级效果通过 `UIShaderEffectUtility` 保存并恢复当前 SpriteBatch 状态，调用方可在同一批次继续绘制。
- 自动回退只处理资源未加载、已释放、设备不匹配或参数缺失；真正的绘制逻辑错误不会被静默吞掉。
- 一次 Shader 绘制至少产生一次批次切换。连续绘制大量同类元素时，应在更高层批量组织，而不是逐元素调用本库入口。
- `ui.advanced.flow` 复用现有 `StandardFlowShader`，纹理需要能横向无缝重复，否则流动接缝会明显。
- `ui.advanced.fog` 在着色器不可用时由调用方继续绘制文字与图标。

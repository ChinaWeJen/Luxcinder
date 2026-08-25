# UIsEffect Library

可复用、无业务状态的 UI 动画与绘制效果库。

效果 ID、中文名、适用场景、参数范围和源码位置统一登记在 `UI_EFFECT_CATALOG.md`。后续选型先读取目录，不需要逐文件分析实现。

## 目录职责

- `Animation`：只计算进度、位置、缩放、透明度等动画状态。
- `Composition`：协调多个 UI 元素的复合状态。
- `Drawing`：使用普通 SpriteBatch 绘制轻量效果。
- `Advanced`：复用模组 Shader，通过 `SpriteBatchX` 安全切换并恢复渲染状态。

调用方负责激活条件、生命周期、输入、资源与业务状态。效果库负责数学插值和渲染算法，两者不得互相渗透。

## 基础示例

```csharp
float opacity = UIFadeTimeline.GetAlpha(age, 0.15f, 1.5f, 0.4f);
float eased = UIEasing.EaseOutCubic(progress);
value = UIExponentialApproach.Update(value, target, 14f, elapsedSeconds);
```

有状态动画由调用方长期持有：

```csharp
private readonly UIHoverPressAnimation _interaction = new();

_interaction.Update(isHovered, isPressed, elapsedSeconds);
float scale = _interaction.GetScale();
```

绘制效果由调用方提供纹理与布局：

```csharp
UIClickRippleEffect.Draw(spriteBatch, softCircle, clickCenter, color, progress);
```

高级效果必须使用当前 UI 绘制链中的 `SpriteBatchX`：

```csharp
UIBrightnessShaderEffect.Draw(spriteBatchX, texture, destination, null, Color.White, 1.15f);
```

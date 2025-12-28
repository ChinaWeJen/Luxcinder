# Luxcinder UI 系统文档

本文档详细介绍了 Luxcinder Mod 中使用的自定义 UI 系统。该系统基于 Terraria 的 UI 框架进行了封装和扩展，提供了更灵活的布局管理、依赖属性支持以及更方便的 UI 层管理。

> **返回**: [Arch.md](Arch.md) - 查看完整项目架构

## 1. 核心架构 (Core Architecture)

UI 系统主要由以下几个核心部分组成：

*   **LuxUISystem**: UI 系统的核心管理器（`ModSystem`），负责管理所有注册的 UI 层（`LuxcinderUILayer`），并将它们插入到游戏的界面层（Interface Layers）中。
*   **LuxcinderUILayer**: 所有自定义 UI 层的基类。每个 UI 层代表游戏中的一个独立界面层级（如 HUD、弹窗等）。
*   **LuxUI**: 类似于 Terraria 原生的 `UserInterface` 类，负责管理当前的 UI 状态（`LuxUIState`）以及输入事件的分发（点击、悬停等）。
*   **LuxUIContainer**: UI 元素的基础容器，支持嵌套、相对布局和事件处理。所有具体的 UI 组件都继承自此类。
*   **LuxUIState**: 继承自 `LuxUIContainer`，代表一个完整的 UI 界面状态。

## 2. 核心类详解

### 2.1 LuxUISystem
*   **位置**: `Functions/UISystem/LuxUISystem.cs`
*   **功能**:
    *   维护一个 `LoadedUIs` 字典，存储所有注册的 UI 层。
    *   `RegisterUI(LuxcinderUILayer ui)`: 注册一个新的 UI 层。
    *   `Toggle<T>()` / `SetActive<T>(bool active)`: 方便地通过泛型开启或关闭指定的 UI 层。
    *   `ModifyInterfaceLayers`: 在 `Vanilla: Inventory` 层之前插入自定义 UI 的绘制逻辑。

### 2.2 LuxcinderUILayer
*   **位置**: `Functions/UISystem/LuxcinderUILayer.cs`
*   **UI层基类**，用于定义一个独立的 UI 层级。
*   **主要成员**:
    *   `InterfaceLayerName`: 指定在游戏 Interface Layers 中的名称。
    *   `Initialize()`: 初始化逻辑（加载后执行一次）。
    *   `OnActivate()` / `OnDeactivate()`: 界面显示/隐藏时触发。
    *   `Update(GameTime)`: 每帧逻辑更新。
    *   `Draw(SpriteBatch)`: 绘制逻辑。

### 2.3 LuxUIContainer (UI 元素基类)
*   **位置**: `Functions/UISystem/UICore/LuxUIContainer.cs`
*   **功能**:
    *   **布局属性**: 使用 `StyleDimension` 结构体定义位置和大小。
        *   `Top`, `Left`: 定位。
        *   `Width`, `Height`: 尺寸。
        *   支持像素 (Pixels) 和百分比 (Percent) 混合定位 (e.g., `Width.Set(0, 0.5f)` 表示 50% 宽度)。
    *   **盒模型**: 支持 `Margin` (外边距) 和 `Padding` (内边距)。
    *   **依赖属性**: 内部使用 `DependencyProperty` 处理布局计算，确保依赖关系正确解析。
    *   **事件**: 提供了丰富的事件回调：
        *   `OnLeftClick`, `OnRightClick`, `OnLeftDoubleClick`
        *   `OnMouseOver`, `OnMouseOut`
        *   `OnScrollWheel`
    *   **层级管理**: 通过 `Children` 列表管理子元素，使用 `AddChild()` 添加。

## 3. 布局系统 (Layout System)

UI 系统的布局采用了灵活的混合模式：

### StyleDimension
每个尺寸或位置属性由 `Pixels`（绝对像素值）和 `Percent`（相对父容器的百分比）组成。

```csharp
// 示例：设置宽度为父容器的 50% 减去 20 像素
element.Width.Set(-20f, 0.5f);

// 示例：设置绝对高度 200 像素
element.Height.Set(200f, 0f);
```

### 自动布局
通过使用布局组件（如 `LuxUIVertialAlign`）可以实现自动排列子元素，无需手动计算每个子元素的坐标。

## 4. 组件参考 (Component Reference)

以下是系统中可用的所有 UI 组件及其功能说明。

### 4.1 基础组件 (Basic Nodes)

#### LuxUIPanel
*   **功能**: 基础面板，常用于作为背景容器。
*   **特性**:
    *   支持九宫格 (9-slice) 绘制，确保边角不随拉伸变形。
    *   `Color`: 设置面板颜色。

#### LuxUIText
*   **功能**: 显示文本。
*   **特性**:
    *   `SetText(string/LocalizedText)`: 设置显示的文本。
    *   `TextColor`: 文本颜色。
    *   `ShadowColor`: 阴影颜色。
    *   `TextScale`: 缩放比例。
    *   `TextLayout`: 布局模式。
        *   `Inline`: 单行，根据内容自适应宽高。
        *   `AutoWrap`: 自动换行。
        *   `Block`: 使用容器定义的宽高。
    *   构造函数支持指定是否使用大字体 (`large` 参数)。

#### LuxUIImage
*   **功能**: 显示静态图片。
*   **特性**:
    *   `SetImage(Asset<Texture2D>)`: 设置纹理。
    *   `ImageScale`: 图片缩放。
    *   `Rotation`: 旋转角度。
    *   `ScaleToFit`: 是否缩放以填充容器。
    *   `AllowResizingDimensions`: 如果为 true，容器尺寸会自动设为图片尺寸。

#### LuxUIFramedImage
*   **功能**: 显示带帧动画或分帧的图片。
*   **特性**:
    *   `Frames`: 总帧数。
    *   `FrameTime`: 帧切换时间（动画速度）。
    *   自动播放动画。

#### LuxUICheckBox
*   **功能**: 复选框/开关。
*   **特性**:
    *   `Checked`: 获取当前选中状态。
    *   `SetChecked(bool)`: 设置选中状态。
    *   `Toggle()`: 切换状态。
    *   `CanInteract`: 是否允许交互。

#### LuxUIItemSlot
*   **功能**: 显示游戏内的物品（Item）。
*   **特性**:
    *   构造时传入 `Item` 对象。
    *   自动处理物品的绘制、悬停提示 (Tooltip) 和动画。
    *   `_scale`: 缩放比例。

### 4.2 布局组件 (Layout Nodes)

这些组件用于辅助布局，自动管理子元素的位置。

#### LuxUIHorizontalAlign (UINodes/Layout)
*   **功能**: 将子元素水平排列。
*   **特性**:
    *   自动计算子元素的 `Left` 属性。
    *   `isAutoHeight`: 构造函数参数。如果为 true，容器高度会自动适应最高的子元素。

#### LuxUIVertialAlign (UINodes/Layout)
*   **功能**: 将子元素垂直排列。
*   **特性**:
    *   自动计算子元素的 `Top` 属性。
    *   容器高度通常会自动适应所有子元素的总高度。

#### LuxUIHorizontalSplit (UINodes/Layout)
*   **功能**: 将空间水平分割为左右两个部分。
*   **特性**:
    *   构造函数: `LuxUIHorizontalSplit(float splitPoint, LuxUIContainer c1, LuxUIContainer c2, bool autoHeight)`。
    *   `splitPoint`: 分割点比例（0-1），例如 0.4 表示左侧占 40%。
    *   自动创建两个内部子容器分别容纳 `c1` 和 `c2`。

#### LuxUISplit4Container (UINodes/Layout)
*   **功能**: 将空间均分为 2x2 的四个象限。
*   **特性**:
    *   前 4 个添加的子元素会被依次放置在左上、右上、左下、右下。

#### LuxUIAnchor (UINodes/Layout)
*   **功能**: 锚点定位容器。
*   **特性**:
    *   构造函数: `LuxUIAnchor(LuxUIContainer element, Vector2 anchor, Vector2 origin)`。
    *   允许你将一个元素 (`element`) 以特定的锚点 (`anchor`) 和自身原点 (`origin`) 放置。
    *   例如：`anchor=(0.5, 0.5)` 且 `origin=(0.5, 0.5)` 可以实现完美居中。

## 5. 如何创建新的 UI (示例)

### 步骤 1: 创建 UIState
```csharp
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;

public class MyCustomUIState : LuxUIState
{
    public override void OnInitialize()
    {
        // 1. 创建背景面板
        LuxUIPanel panel = new LuxUIPanel(ModContent.Request<Texture2D>("Path/To/PanelBg"));
        panel.Width.Set(400, 0f);
        panel.Height.Set(300, 0f);
        panel.Left.Set(-200, 0.5f); // 水平居中 (相对屏幕中心左移一半宽度)
        panel.Top.Set(-150, 0.5f);  // 垂直居中
        Append(panel);

        // 2. 使用垂直布局容器
        LuxUIVertialAlign list = new LuxUIVertialAlign();
        list.Width.Set(0, 1f); // 占满面板宽度
        list.PaddingLeft = 10;
        panel.AddChild(list);

        // 3. 添加文本
        LuxUIText title = new LuxUIText("My UI Title", 1.2f, true);
        title.TextOriginX = 0.5f; // 文本内部居中
        list.AddChild(title);

        // 4. 添加图片
        LuxUIImage img = new LuxUIImage(ModContent.Request<Texture2D>("Path/To/Icon"));
        img.ImageScale = 0.8f;
        list.AddChild(img);
    }
}
```

### 步骤 2: 创建 Layer 并注册
创建一个继承自 `LuxcinderUILayer` 的类，它会自动被系统加载。

```csharp
public class MyCustomUILayer : LuxcinderUILayer
{
    private LuxUI _ui;
    public override string InterfaceLayerName => "Luxcinder: MyUI";

    public override void Initialize()
    {
        _ui = new LuxUI();
        _ui.SetState(new MyCustomUIState());
    }

    public override void Update(GameTime gameTime)
    {
        if (IsActive) _ui.Update(gameTime);
    }

    public override void Draw(SpriteBatch sb)
    {
        if (IsActive) _ui.Draw(sb, Main.gameTimeCache);
    }
}
```

### 步骤 3: 调用
```csharp
LuxUISystem.Toggle<MyCustomUILayer>();
```

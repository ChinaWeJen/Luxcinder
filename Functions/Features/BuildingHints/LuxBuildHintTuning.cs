#nullable enable
using Microsoft.Xna.Framework;

namespace Luxcinder.Functions.Features.BuildingHints;

/// <summary>
/// 建造/修复提示 UI 的关键可调数值。
/// <para>这里的值只影响提示 UI 的外观与交互手感，不影响实际“能否修复/升级”的游戏逻辑。</para>
/// </summary>
internal static class LuxBuildHintTuning
{
    /// <summary>
    /// 提示 UI 的淡入淡出速度（0..1），越大越“跳”，越小越“黏”。
    /// </summary>
    public const float FadeLerpSpeed = 0.08f;

    /// <summary>
    /// 呼吸缩放强度，0 表示无呼吸。
    /// </summary>
    public const float PulseStrength = 0.08f;

    /// <summary>
    /// 呼吸缩放周期（tick），越小越抖，越大越稳。
    /// </summary>
    public const float PulsePeriodTicks = 12f;

    /// <summary>
    /// 背景贴图缩放：最终 scale = Base * Pulse * (Min + Max * alpha)。
    /// <para>调 Min/Max 可以控制 alpha=0 时“是否还保留一点存在感”。</para>
    /// </summary>
    public const float BackgroundBaseScale = 1f;
    public const float BackgroundScaleMin = 0.6f;
    public const float BackgroundScaleMax = 0.4f;

    /// <summary>
    /// 提示 UI 相对鼠标指针的偏移，避免遮挡光标/物体。
    /// </summary>
    public static readonly Vector2 CursorOffset = new(32f, 32f);

    /// <summary>
    /// 材料图标缩放。
    /// </summary>
    public const float RequirementIconScale = 1.2f;

    /// <summary>
    /// 材料列表每行的垂直间距（像素）。
    /// </summary>
    public const float RequirementSpacingY = 40f;

    /// <summary>
    /// 材料图标相对背景中心的 X 偏移（像素，负值表示靠左）。
    /// </summary>
    public const float RequirementIconOffsetX = -24f;

    /// <summary>
    /// 材料文本相对图标的 X 偏移（像素）。
    /// </summary>
    public const float RequirementTextOffsetX = 28f;

    /// <summary>
    /// 材料文本相对材料行的 Y 偏移（像素），用于视觉对齐。
    /// </summary>
    public const float RequirementTextOffsetY = -6f;

    /// <summary>
    /// 勾选（Tick）图标缩放。
    /// </summary>
    public const float TickScale = 0.8f;

    /// <summary>
    /// 勾选（Tick）距离材料文本的额外间距（像素）。
    /// </summary>
    public const float TickPaddingX = 12f;
}

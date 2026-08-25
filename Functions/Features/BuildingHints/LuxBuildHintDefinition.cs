#nullable enable
using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Functions.Features.BuildingHints;

public delegate bool LuxTryGetTopLeft(int tileX, int tileY, out Point topLeft);

/// <summary>
/// 一个“建筑提示 UI”的数据定义。
/// <para>用途：鼠标指向建筑时，提示“是否已解锁 / 还缺哪些材料”。</para>
/// </summary>
public sealed class LuxBuildHintDefinition
{
    /// <summary>
    /// 给定任意一格（通常是鼠标指向的那格），解析出多格建筑的左上角坐标。
    /// <para>如果不是该建筑或坐标无效，返回 false。</para>
    /// </summary>
    public required LuxTryGetTopLeft TryGetTopLeft { get; init; }

    /// <summary>
    /// 建筑宽度（格）。用于计算中心点与 UI 提示逻辑。
    /// </summary>
    public required int WidthTiles { get; init; }

    /// <summary>
    /// 建筑高度（格）。用于计算中心点与 UI 提示逻辑。
    /// </summary>
    public required int HeightTiles { get; init; }

    /// <summary>
    /// 交互距离（像素），超出则不显示提示。
    /// <para>建议与 RightClick/修复逻辑的距离阈值保持一致，避免 UI 显示但点不到。</para>
    /// </summary>
    public required float InteractionRangePixels { get; init; }

    /// <summary>
    /// 解锁条件（可选）。返回 true 视为“已解锁/可建造(或可修复)”。
    /// <para>如果为 null，则默认未解锁（提示会保持在 Tip 状态）。</para>
    /// </summary>
    public Func<Player, bool>? IsUnlocked { get; init; }

    /// <summary>
    /// 材料需求清单（必填）。
    /// <para>当解锁后：齐全则显示 ClickToBuild；缺少则显示 ClickToBuild02。</para>
    /// <para>材料清单的绘制时机由系统统一控制（当前：解锁后无论足不足都显示）。</para>
    /// </summary>
    public required LuxBuildHintRequirement[] Requirements { get; init; }

    /// <summary>
    /// 从左上角计算建筑中心（世界坐标，像素）。
    /// </summary>
    public Vector2 GetWorldCenterFromTopLeft(Point topLeft)
    {
        return new Vector2(
            (topLeft.X + WidthTiles * 0.5f) * 16f,
            (topLeft.Y + HeightTiles * 0.5f) * 16f
        );
    }
}

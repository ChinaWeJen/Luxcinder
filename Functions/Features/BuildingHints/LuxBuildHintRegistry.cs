#nullable enable
using System.Collections.Generic;

namespace Luxcinder.Functions.Features.BuildingHints;

/// <summary>
/// BuildHint 注册表：把 “tileType -> 提示定义” 关联起来。
/// <para>约定：同一个 tileType 允许覆盖注册（后注册覆盖先注册）。</para>
/// </summary>
public static class LuxBuildHintRegistry
{
    private static readonly Dictionary<int, LuxBuildHintDefinition> _byTileType = new();

    /// <summary>
    /// 清空注册表（通常用于 Mod 卸载时释放引用）。
    /// </summary>
    public static void Clear()
    {
        _byTileType.Clear();
    }

    /// <summary>
    /// 注册一个 Tile 的提示定义。
    /// <para>建议在对应 <c>ModTile.SetStaticDefaults()</c> 里调用。</para>
    /// </summary>
    public static void RegisterTile(int tileType, LuxBuildHintDefinition definition)
    {
        _byTileType[tileType] = definition;
    }

    /// <summary>
    /// 获取某个 Tile 的提示定义。
    /// </summary>
    public static bool TryGetTile(int tileType, out LuxBuildHintDefinition definition)
    {
        return _byTileType.TryGetValue(tileType, out definition!);
    }
}

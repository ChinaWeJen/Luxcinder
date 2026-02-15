namespace Luxcinder.Core;

internal static class LuxDebugConstants
{
    /// <summary>
    /// “不可破坏建筑”统一使用的 MinPick 门槛。
    /// <para>约定：正常游戏流程不会提供这么高的镐力；只有调试工具（例如 AIIWA 调试镐）能达到。</para>
    /// <para>如果你希望让某些建筑“高镐力可挖”，可以把它们的 MinPick 设为更低的值而不使用该常量。</para>
    /// </summary>
    public const int UnbreakableBuildingMinPickPower = 9999;
}

#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Systems;

/// <summary>
/// 梦魇建筑环境音乐：玩家进/出 <see cref="NightmarePlaceCorruptionGen.BuildingBounds"/> 范围时播放 nightmare.ogg。
/// 迟滞边距防止在建筑边缘来回触发/取消切歌。
/// </summary>
internal sealed class NightmareBuildingMusicSystem : ModSystem
{
    internal const string MusicPath = "Assets/Music/Nightmare/nightmare";
    internal const float EnterMarginTiles = 8f;
    internal const float ExitMarginTiles = 20f;

    private static int _musicSlot = -1;
    private static bool _wasInRange;

    internal static int MusicSlot => _musicSlot;

    public override void OnModLoad()
    {
        if (!Main.dedServ)
            _musicSlot = MusicLoader.GetMusicSlot(Mod, MusicPath);
    }

    public override void OnModUnload()
        => _musicSlot = -1;

    public override void OnWorldLoad()
        => _wasInRange = false;

    public override void OnWorldUnload()
        => _wasInRange = false;

    /// <summary>
    /// 迟滞判断：进圈用小边距（EnterMarginTiles），出圈用大边距（ExitMarginTiles），
    /// 由上一次状态决定用哪一边，防止门口来回抽搐。
    /// </summary>
    internal static bool IsPlayerInRange(Player player)
    {
        if (Main.dedServ || Main.gameMenu || player == null || !player.active || player.dead)
        {
            _wasInRange = false;
            return false;
        }

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty)
        {
            _wasInRange = false;
            return false;
        }

        // BuildingBounds 是 tile 坐标（Right/Bottom 为排他边界），玩家坐标换算成 tile 再比
        float px = player.Center.X / 16f;
        float py = player.Center.Y / 16f;
        float margin = _wasInRange ? ExitMarginTiles : EnterMarginTiles;
        bool inRange = px >= bounds.Left - margin && px <= bounds.Right + margin &&
                       py >= bounds.Top - margin && py <= bounds.Bottom + margin;
        _wasInRange = inRange;
        return inRange;
    }
}

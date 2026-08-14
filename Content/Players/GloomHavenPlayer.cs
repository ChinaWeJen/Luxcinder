using Luxcinder.Content.Buffs;
using Luxcinder.Content.Tiles.Building.DimLightSanctuary;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players;

public sealed class GloomHavenPlayer : ModPlayer
{
    private const int SanctuaryRangeTiles = 12;
    private const int BuffRefreshTicks = 30;

    public override void PostUpdate()
    {
        if (Main.dayTime || !Player.active || Player.dead)
            return;
        if (!IsNearSanctuary(Player))
            return;

        Player.AddBuff(ModContent.BuffType<GloomHaven>(), BuffRefreshTicks);
    }

    private static bool IsNearSanctuary(Player player)
    {
        Rectangle hitbox = player.Hitbox;
        int left = Utils.Clamp(hitbox.Left / 16 - SanctuaryRangeTiles, 1, Main.maxTilesX - 2);
        int right = Utils.Clamp((hitbox.Right - 1) / 16 + SanctuaryRangeTiles, 1, Main.maxTilesX - 2);
        int top = Utils.Clamp(hitbox.Top / 16 - SanctuaryRangeTiles, 1, Main.maxTilesY - 2);
        int bottom = Utils.Clamp((hitbox.Bottom - 1) / 16 + SanctuaryRangeTiles, 1, Main.maxTilesY - 2);
        int sanctuaryType = ModContent.TileType<DimLightSanctuary>();

        for (int x = left; x <= right; x++)
        {
            for (int y = top; y <= bottom; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile != null && tile.HasTile && tile.TileType == sanctuaryType)
                    return true;
            }
        }

        return false;
    }
}

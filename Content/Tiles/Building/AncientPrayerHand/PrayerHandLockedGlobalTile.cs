#nullable enable
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientPrayerHand;

public sealed class AncientPrayerHandLockedGlobalTile : GlobalTile
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch)
    {
        bool handHidden = type == ModContent.TileType<AncientPrayerHandTile>() && PrayerHandRevealSystem.IsHidden(i, j);
        bool foundationHidden = type == TileID.StoneSlab && PrayerHandRevealSystem.IsFoundationTile(i, j);
        if (!handHidden && !foundationHidden)
            return true;

        Vector2 position = new Vector2(i * 16f, j * 16f) - Main.screenPosition;
        if (!Main.drawToScreen)
            position += new Vector2(Main.offScreenRange);

        if (handHidden)
        {
            Tile tile = Main.tile[i, j];
            spriteBatch.Draw(
                TextureAssets.Tile[type].Value,
                position,
                new Rectangle(tile.TileFrameX, tile.TileFrameY, 16, 16),
                Color.Black);
        }
        else
        {
            spriteBatch.Draw(
                TextureAssets.MagicPixel.Value,
                new Rectangle((int)position.X, (int)position.Y, 16, 16),
                Color.Black);
        }

        return false;
    }
}
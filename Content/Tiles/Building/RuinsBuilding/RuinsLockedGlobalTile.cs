using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.RuinsBuilding;

public sealed class RuinsLockedGlobalTile : GlobalTile
{
    public override void DrawEffects(int i, int j, int type, SpriteBatch spriteBatch, ref TileDrawInfo drawData)
    {
        float maskAmount = RuinsRestorationWorldSystem.GetTileMaskAmount(i, j, type);
        if (maskAmount > 0f)
            drawData.tileLight = Color.Lerp(drawData.tileLight, Color.Black, maskAmount);
    }

    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch)
    {
        if (!RuinsBuildingShared.TryGetSiteId(type, out RuinsSiteId id))
            return true;

        if (!RuinsRestorationWorldSystem.TryGetSite(id, out RuinsSiteState site) ||
            site.Phase != RuinsRestorationPhase.Locked)
        {
            return true;
        }

        RuinsSiteInfo info = RuinsBuildingShared.GetInfo(id);
        if (i < site.TopLeft.X || i >= site.TopLeft.X + info.Width ||
            j < site.TopLeft.Y || j >= site.TopLeft.Y + info.Height)
        {
            return true;
        }

        Tile tile = Main.tile[i, j];
        if (tile is not { HasTile: true })
            return true;

        Vector2 position = new Vector2(i * 16f, j * 16f) - Main.screenPosition;
        if (!Main.drawToScreen)
            position += new Vector2(Main.offScreenRange);

        spriteBatch.Draw(
            TextureAssets.Tile[type].Value,
            position,
            new Rectangle(tile.TileFrameX, tile.TileFrameY, 16, 16),
            Color.Black);

        return false;
    }
}

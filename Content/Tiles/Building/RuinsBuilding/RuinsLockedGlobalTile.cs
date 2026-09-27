using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.DataStructures;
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
}

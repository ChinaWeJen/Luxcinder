using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Blueprints;

/// <summary>建造期间隐藏蓝图 Tile 的原版绘制，防止动画贴图与原贴图重叠。</summary>
public sealed class StrangeConstructionGlobalTile : GlobalTile
{
    public override void DrawEffects(int i, int j, int type, SpriteBatch spriteBatch, ref TileDrawInfo drawData)
    {
        if (StrangeConstructionAnimationSystem.IsAnimating(i, j))
            drawData.tileLight = Color.Transparent;
    }
}

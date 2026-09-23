using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Blueprints;

public sealed class StrangeConstructionGlobalTile : GlobalTile
{
    public override bool PreDraw(int i, int j, int type, SpriteBatch spriteBatch)
    {
        if (StrangeConstructionAnimationSystem.IsAnimating(i, j))
            return false;
        return true;
    }
}

using Luxcinder.Common.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;

namespace Luxcinder.Content.Projectiles.Malice
{
    public static class MaliceTrailHelper
    {
        public static void DrawTrails(Projectile proj, Asset<Texture2D> useTex, Color drawColor, float multipleSize = 1f, float alphaValue = 1f, float offsetHeight = 1f, float laserLength = 50f)
            => FlowTrailRenderer.Draw(proj, useTex, drawColor, multipleSize, alphaValue, offsetHeight, laserLength);
    }
}
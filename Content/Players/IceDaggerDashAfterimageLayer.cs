using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
    public class IceDaggerDashAfterimageLayer : PlayerDrawLayer
    {
        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.Wings);

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            var lp = player.GetModPlayer<LuxcinderPlayer>();
            var trail = lp.IceDaggerDashAfterimages;
            if (trail == null || trail.Count == 0) return;
            if (drawInfo.DrawDataCache == null || drawInfo.DrawDataCache.Count == 0) return;

            var snapshot = new System.Collections.Generic.List<DrawData>(drawInfo.DrawDataCache);
            int count = trail.Count;
            Vector2 playerWorldCenter = player.Center;

            for (int i = 0; i < count; i++)
            {
                Vector2 oldWorld = trail[i];
                Vector2 offset = oldWorld - playerWorldCenter;
                float t = (i + 1) / (float)count;
                float opacity = MathHelper.Lerp(0.12f, 0.42f, t);
                if (lp.IceDaggerDashTime <= 0) opacity *= 0.7f;
                Color blue = new Color(80, 200, 255) * opacity;

                foreach (DrawData orig in snapshot)
                {
                    if (orig.texture == null) continue;
                    DrawData ghost = orig;
                    ghost.position = orig.position + offset;
                    ghost.color = blue * (orig.color.A / 255f);
                    ghost.color = Color.Lerp(ghost.color, Color.White * opacity * 0.25f, 0.15f);
                    drawInfo.DrawDataCache.Add(ghost);
                }
            }
        }
    }
}

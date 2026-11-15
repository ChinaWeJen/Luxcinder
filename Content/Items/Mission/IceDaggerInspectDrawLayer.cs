using Luxcinder.Content.Players;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission
{
    public class IceDaggerInspectDrawLayer : PlayerDrawLayer
    {
        private static readonly float InspectTiltBase = MathHelper.ToRadians(50f);

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            return player != null
                && player.HeldItem.type == ModContent.ItemType<IceDagger>()
                && player.GetModPlayer<LuxcinderPlayer>().IceDaggerInspecting;
        }

        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            var lp = player.GetModPlayer<LuxcinderPlayer>();
            float angle = lp.IceDaggerInspectAngle;
            Vector2 pos = lp.GetInspectHandPosition() - Main.screenPosition;
            pos = new Vector2((int)pos.X, (int)pos.Y);

            var tex = TextureAssets.Item[ModContent.ItemType<IceDagger>()];
            bool facingLeft = player.direction < 0;
            Vector2 origin = tex.Size() * 0.5f + new Vector2(-8f, 13f);
            if (facingLeft)
                origin.X = tex.Value.Width - origin.X;
            SpriteEffects effects = facingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

            float rotation = -(angle - InspectTiltBase) * player.direction;
            float idleGlow = 1f + 0.06f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2f);

            if (lp.IceDaggerInspectSpinning)
            {
                const int ghostCount = 10;
                const float ghostSweep = 1.6f;
                for (int i = 1; i <= ghostCount; i++)
                {
                    float t = i / (float)ghostCount;
                    float ghostRot = -(angle - t * ghostSweep - InspectTiltBase) * player.direction;
                    float ghostAlpha = MathHelper.Lerp(0.50f, 0.06f, t) * 0.8f;
                    drawInfo.DrawDataCache.Add(new DrawData(
                        tex.Value, pos, null, new Color(120, 220, 255) * ghostAlpha,
                        ghostRot, origin, 1f - t * 0.15f, effects, 0));
                }
            }

            drawInfo.DrawDataCache.Add(new DrawData(
                tex.Value, pos, null, new Color(70, 170, 255) * 0.35f,
                rotation, origin, 1.18f * idleGlow, effects, 0));
            drawInfo.DrawDataCache.Add(new DrawData(
                tex.Value, pos, null, new Color(120, 220, 255) * 0.65f,
                rotation, origin, 1.08f * idleGlow, effects, 0));
            drawInfo.DrawDataCache.Add(new DrawData(
                tex.Value,
                pos,
                null,
                Color.White,
                rotation,
                origin,
                1.0f,
                effects,
                0));
        }
    }
}
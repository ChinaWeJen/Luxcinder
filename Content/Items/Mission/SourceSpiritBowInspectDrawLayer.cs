using Luxcinder.Content.Players;
using Luxcinder.Core.Handlers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission
{
    /// <summary>
    /// 源灵之弓 · 检视绘制层：悬浮弓本体（三层金白辉光）+ 绕弓上升金尘。
    /// 弓从手边"缓缓升起"到头顶 15 格（升起过程缓慢自转一整圈），随后头顶悬停摇摆。
    /// ExampleMod 官方裁定（ExamplePlayerDrawLayer）：层内禁用 SpriteBatch，只能排队 DrawData。
    /// 星环（PortalOrbit shader）走本地弹幕 SourceSpiritOrbitRing 的 PreDraw，不在本层。
    /// </summary>
    public class SourceSpiritBowInspectDrawLayer : PlayerDrawLayer
    {
        private static Texture2D _pixel;
        private static Asset<Texture2D> _orbTex;

        public override bool GetDefaultVisibility(PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            if (player == null || player.HeldItem.type != ModContent.ItemType<SourceSpiritBow>())
                return false;
            var lp = player.GetModPlayer<LuxcinderPlayer>();
            return lp.SourceSpiritBowInspecting;
        }

        public override Position GetDefaultPosition() => new AfterParent(PlayerDrawLayers.HeldItem);

        protected override void Draw(ref PlayerDrawSet drawInfo)
        {
            Player player = drawInfo.drawPlayer;
            var lp = player.GetModPlayer<LuxcinderPlayer>();
            if (!lp.SourceSpiritBowInspecting)
                return;

            if (_pixel is null)
            {
                _pixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                _pixel.SetData(new[] { Color.White });
            }
            _orbTex ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_ShinyOrb", AssetRequestMode.ImmediateLoad);

            var tex = TextureAssets.Item[ModContent.ItemType<SourceSpiritBow>()];

            // —— 阶段 0：按原版持弓的精确变换绘制（位置/origin/旋转/缩放全照 PlayerDrawLayers 的 useStyle==5 分支）——
            if (lp.BowInspectPhase <= 0)
            {
                Item held = player.HeldItem;
                Vector2 holdout = Main.DrawPlayerItemPos(player.gravDir, held.type);
                int anchorX = (int)holdout.X;
                float holdScale = player.GetAdjustedItemScale(held);
                float holdRotation = player.itemRotation;
                SpriteEffects holdEffect = drawInfo.itemEffect;

                Vector2 holdPos = new(
                    (int)(drawInfo.ItemLocation.X - Main.screenPosition.X),
                    (int)(drawInfo.ItemLocation.Y - Main.screenPosition.Y + holdout.Y));

                // 原版：右向 origin = (-anchorX, 半高)，左向 = (宽 + anchorX, 半高)
                Vector2 holdOrigin = player.direction == -1
                    ? new Vector2(tex.Value.Width + anchorX, tex.Value.Height / 2f)
                    : new Vector2(-anchorX, tex.Value.Height / 2f);

                drawInfo.DrawDataCache.Add(new DrawData(tex.Value, holdPos, null,
                    new Color(255, 205, 110) * 0.35f, holdRotation, holdOrigin, holdScale * 1.18f, holdEffect, 0));
                drawInfo.DrawDataCache.Add(new DrawData(tex.Value, holdPos, null,
                    new Color(255, 232, 180) * 0.65f, holdRotation, holdOrigin, holdScale * 1.08f, holdEffect, 0));
                drawInfo.DrawDataCache.Add(new DrawData(tex.Value, holdPos, null,
                    Color.White, holdRotation, holdOrigin, holdScale, holdEffect, 0));
                return;
            }

            Vector2 pos = lp.BowInspectFloatPos - Main.screenPosition;
            pos = new Vector2((int)pos.X, (int)pos.Y);

            float itemScale = player.HeldItem.scale;
            bool facingLeft = player.direction < 0;
            SpriteEffects effects = facingLeft ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            float idleGlow = 1f + 0.06f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2f);

            // 升起过程中缓慢自转一整圈（结束回到正立），悬停后轻微摇摆
            float spin = EasingHandler.EaseInOutQuad(MathHelper.Clamp(lp.BowInspectLift, 0f, 1f)) * MathHelper.TwoPi;
            float sway = lp.BowInspectPhase == 2 ? MathF.Sin(Main.GlobalTimeWrappedHourly * 1.1f) * 0.10f : 0f;
            float rotation = spin + sway;

            // —— 弓本体：三层金白辉光 + 本体（IceDagger 检视同款叠法）——
            Vector2 origin = tex.Size() * 0.5f;
            drawInfo.DrawDataCache.Add(new DrawData(tex.Value, pos, null,
                new Color(255, 205, 110) * 0.35f, rotation, origin, itemScale * 1.18f * idleGlow, effects, 0));
            drawInfo.DrawDataCache.Add(new DrawData(tex.Value, pos, null,
                new Color(255, 232, 180) * 0.65f, rotation, origin, itemScale * 1.08f * idleGlow, effects, 0));
            drawInfo.DrawDataCache.Add(new DrawData(tex.Value, pos, null,
                Color.White, rotation, origin, itemScale, effects, 0));

            // —— 绕弓上升金尘：五粒错相，正弦横摆 + 上升渐隐 ——
            float time = Main.GlobalTimeWrappedHourly;
            Vector2 dustOrigin = _orbTex.Size() * 0.5f;
            for (int i = 0; i < 5; i++)
            {
                float k = (time * (0.55f + 0.09f * i) + i * 0.37f) % 1f;
                float swayX = MathF.Sin(time * 1.2f + i * (MathHelper.TwoPi / 5f)) * (13f + 3f * i);
                Vector2 offset = new Vector2(swayX, 22f - k * 52f);
                float alpha = MathF.Sin(k * MathHelper.Pi);
                if (alpha <= 0.01f)
                    continue;
                drawInfo.DrawDataCache.Add(new DrawData(_orbTex.Value, pos + offset, null,
                    new Color(255, 205, 110) * (0.55f * alpha),
                    0f, dustOrigin, 0.12f + 0.05f * (1f - k), SpriteEffects.None, 0));
            }
        }
    }
}

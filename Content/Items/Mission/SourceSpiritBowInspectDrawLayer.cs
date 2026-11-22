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
            Vector2 texSize = tex.Size();
            Vector2 texCenter = texSize * 0.5f;

            // —— 原版持弓变换（PlayerDrawLayers 的 useStyle == 5 分支，逐项照抄）——
            Item held = player.HeldItem;
            Vector2 holdout = Main.DrawPlayerItemPos(player.gravDir, held.type);
            int anchorX = (int)holdout.X;

            Vector2 holdPos = new(
                (int)(drawInfo.ItemLocation.X - Main.screenPosition.X),
                (int)(drawInfo.ItemLocation.Y - Main.screenPosition.Y + holdout.Y));

            // 原版：右向 origin = (-anchorX, 半高)，左向 = (宽 + anchorX, 半高)
            Vector2 holdOrigin = player.direction == -1
                ? new Vector2(texSize.X + anchorX, texSize.Y / 2f)
                : new Vector2(-anchorX, texSize.Y / 2f);

            float holdRotation = player.itemRotation;
            float holdScale = player.GetAdjustedItemScale(held);
            SpriteEffects holdEffect = drawInfo.itemEffect;

            // DrawData 的 pos 是 origin 的落点：纹理中心 = 落点 + (中心 - origin) 旋转缩放后的偏移
            Vector2 holdCenter = holdPos + (texCenter - holdOrigin).RotatedBy(holdRotation) * holdScale;

            // —— 阶段 0：完全按原版持弓画（三层辉光共用同一变换）——
            if (lp.BowInspectPhase <= 0)
            {
                AddBowLayers(drawInfo, tex.Value, holdPos, holdOrigin, holdRotation, holdScale, 1f, holdEffect);
                return;
            }

            // —— 阶段 1/2：手持 → 悬浮 连续插值 ——
            // 位置/旋转/缩放/辉光全部吃同一条上升曲线：blend = 0 时每一项都与上面的手持分支逐像素重合，
            // 所以"松手瞬间"不会有位置跳变、角度跳变或大小跳变。
            float blend = MathHelper.Clamp(lp.BowInspectLift, 0f, 1f);
            float hoverIn = lp.BowInspectPhase == 2
                ? MathHelper.Clamp(lp.BowInspectTimer / (float)LuxcinderPlayer.BowHoverEaseFrames, 0f, 1f)
                : 0f;

            float spin = EasingHandler.EaseInOutQuad(blend) * MathHelper.TwoPi;
            float sway = MathF.Sin(Main.GlobalTimeWrappedHourly * 1.1f) * 0.10f * hoverIn;
            float idleGlow = 1f + 0.06f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2f) * hoverIn;

            Vector2 floatCenter = lp.BowInspectFloatPos - Main.screenPosition;
            SpriteEffects floatEffect = player.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

            Vector2 center = Vector2.Lerp(holdCenter, floatCenter, blend);
            float rotation = MathHelper.Lerp(holdRotation, spin + sway, blend);
            float scale = MathHelper.Lerp(holdScale, held.scale, blend);
            float glowScale = MathHelper.Lerp(1f, idleGlow, blend);
            SpriteEffects effects = lp.BowInspectPhase == 2 ? floatEffect : holdEffect;

            AddBowLayers(drawInfo, tex.Value, center, texCenter, rotation, scale, glowScale, effects);

            // —— 绕弓上升金尘：五粒错相，正弦横摆 + 上升渐隐（跟着插值后的弓心走）——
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
                drawInfo.DrawDataCache.Add(new DrawData(_orbTex.Value, center + offset, null,
                    new Color(255, 205, 110) * (0.55f * alpha),
                    0f, dustOrigin, 0.12f + 0.05f * (1f - k), SpriteEffects.None, 0));
            }
        }

        /// <summary>三层金白辉光 + 本体，共用同一套变换（IceDagger 检视同款叠法）。</summary>
        private static void AddBowLayers(PlayerDrawSet drawInfo, Texture2D texture, Vector2 pos, Vector2 origin,
            float rotation, float scale, float glowScale, SpriteEffects effects)
        {
            drawInfo.DrawDataCache.Add(new DrawData(texture, pos, null,
                new Color(255, 205, 110) * 0.35f, rotation, origin, scale * 1.18f * glowScale, effects, 0));
            drawInfo.DrawDataCache.Add(new DrawData(texture, pos, null,
                new Color(255, 232, 180) * 0.65f, rotation, origin, scale * 1.08f * glowScale, effects, 0));
            drawInfo.DrawDataCache.Add(new DrawData(texture, pos, null,
                Color.White, rotation, origin, scale, effects, 0));
        }
    }
}

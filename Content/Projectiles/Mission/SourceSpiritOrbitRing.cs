using Luxcinder.Assets.Register;
using Luxcinder.Content.Players;
using Luxcinder.Core.Handlers;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission
{
    /// <summary>
    /// 源灵之弓 · 检视星环弹幕：贴着悬浮弓（头顶 15 格）画两条倾斜的 PortalOrbit 金色椭圆环，
    /// 与名字 tooltip 星环同 shader（LuxShader.PortalOrbit）的世界空间版。
    /// 出生后 70 帧内"慢慢变大"（scale 0.3 → 1、uProgress 0 → 1），旋转由 shader 的 uTime 驱动（与 tooltip 一致）。
    /// 批次体操范本：Content/Projectiles/Mission/IceRiftPortalFx.cs
    /// （End → Immediate/Additive/LinearWrap 效果相 → 设参 → Apply → Textures[1] 绑噪声 → 画 → End → 还原）。
    /// 生命周期：由 LuxcinderPlayer 检视状态机生成（EnsureBowInspectRing）；
    /// AI 每帧跟随浮弓并续 timeLeft，检视结束 / 弓落地 / 断供 1 秒即自灭。
    /// </summary>
    public class SourceSpiritOrbitRing : ModProjectile
    {
        private const string NoiseTexturePath = "Luxcinder/Assets/Textures/SoftNoise";

        // 环几何（与 tooltip 版同源）：两环同比例放大 1.4x（rx:ry 不变，椭圆性质保留）、两环 ±0.32 倾角
        private const float RingRx = 64f;
        private const float RingRy = 24f;
        private const float RingTilt = 0.32f;
        private const int ExpandFrames = 70;

        public override string Texture => "Luxcinder/Common/Empty"; // 空贴图：本体完全由 PreDraw 程序绘制

        private static Texture2D _whitePixel;
        private static Asset<Texture2D> _noise;

        /// <summary>展开进度 0~1（出生后慢慢变大）。</summary>
        private ref float ExpandT => ref Projectile.localAI[0];

        public override void SetDefaults()
        {
            Projectile.width = 20;
            Projectile.height = 20;
            Projectile.aiStyle = -1;
            Projectile.tileCollide = false;
            Projectile.friendly = false;
            Projectile.hostile = false;
            Projectile.damage = 0;
            Projectile.penetrate = -1;
            Projectile.timeLeft = 60; // AI 每帧续 60，异常断供 1 秒后自灭兜底
        }

        public override void AI()
        {
            Projectile.timeLeft = 60;

            if (Projectile.owner < 0 || Projectile.owner >= Main.maxPlayers)
            {
                Projectile.Kill();
                return;
            }

            Player owner = Main.player[Projectile.owner];
            var lp = owner.GetModPlayer<LuxcinderPlayer>();
            if (!owner.active || owner.dead || !lp.SourceSpiritBowInspecting || lp.BowInspectPhase < 1)
            {
                Projectile.Kill();
                return;
            }

            // 跟随浮弓位置（头顶 15 格），轻微平滑防抖
            Projectile.Center = Vector2.Lerp(Projectile.Center, lp.BowInspectFloatPos, 0.35f);

            ExpandT = MathHelper.Clamp(ExpandT + 1f / ExpandFrames, 0f, 1f);

            Lighting.AddLight(Projectile.Center, 0.55f, 0.40f, 0.18f);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Effect effect = LuxShader.PortalOrbit;
            if (effect is not { IsDisposed: false })
                return false;

            _noise ??= ModContent.Request<Texture2D>(NoiseTexturePath, AssetRequestMode.ImmediateLoad);
            if (_whitePixel is null)
            {
                _whitePixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
                _whitePixel.SetData(new[] { Color.White });
            }

            // 慢慢变大：展开进度吃 EaseOutCubic，scale 0.3 → 1
            float expand = EasingHandler.EaseOutCubic(MathHelper.Clamp(ExpandT, 0f, 1f));
            float sizeFactor = MathHelper.Lerp(0.3f, 1f, expand);

            // shader 里环落在归一化半径 0.3705 处 → 精灵尺寸 = 环半径 / 0.3705
            Vector2 scale = new Vector2(RingRx / 0.3705f, RingRy / 0.3705f) * sizeFactor;

            SpriteBatch spriteBatch = Main.spriteBatch;
            Matrix view = Main.GameViewMatrix.TransformationMatrix;
            Matrix projection = Matrix.CreateOrthographicOffCenter(
                0f,
                Main.instance.GraphicsDevice.Viewport.Width,
                Main.instance.GraphicsDevice.Viewport.Height,
                0f,
                0f,
                1f);

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearWrap, DepthStencilState.None, Main.Rasterizer, null, view);

            effect.Parameters["MatrixTransform"].SetValue(view * projection);
            effect.Parameters["uTime"].SetValue(Main.GlobalTimeWrappedHourly); // 旋转/流光：与 tooltip 同款
            effect.Parameters["uProgress"].SetValue(expand);                   // 随展开点亮
            // 像素距离场按屏幕像素算：世界精灵经 GameViewMatrix 缩放，uSpriteSize 补乘 zoom
            effect.Parameters["uSpriteSize"].SetValue(scale * new Vector2(view.M11, view.M22));
            effect.Parameters["uColorMain"].SetValue(new Vector3(0.62f, 0.38f, 0.10f));
            effect.Parameters["uColorSecondary"].SetValue(new Vector3(1.0f, 0.86f, 0.48f));
            effect.CurrentTechnique.Passes[0].Apply();
            // sampler 参数不在 Parameters 集合里（运行时实证），噪声在 Apply() 之后绑 Textures[1]
            Main.instance.GraphicsDevice.Textures[1] = _noise.Value;

            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            drawPos = new Vector2((int)drawPos.X, (int)drawPos.Y);
            Vector2 origin = new(0.5f);
            // 环 1：长轴沿 +倾角对角线；环 2：−倾角（屏幕坐标 Y 向下，正角=顺时针）
            spriteBatch.Draw(_whitePixel, drawPos, null, Color.White, RingTilt, origin, scale, SpriteEffects.None, 0f);
            spriteBatch.Draw(_whitePixel, drawPos, null, Color.White, -RingTilt, origin, scale, SpriteEffects.None, 0f);

            spriteBatch.End();
            spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer, null, view);
            return false;
        }
    }
}

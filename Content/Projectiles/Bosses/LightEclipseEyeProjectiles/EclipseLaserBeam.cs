using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using LightEclipseEyeBoss = Luxcinder.Content.NPCs.Bosses.LightEclipseEye.LightEclipseEye;

namespace Luxcinder.Content.Projectiles.Bosses.LightEclipseEyeProjectiles
{
    public sealed class EclipseLaserBeam : ModProjectile
    {
        public const int TrackingTicks = 50;
        public const int LockTicks = 40;
        public const int WarmupTicks = TrackingTicks + LockTicks;
        public const int ActiveTicks = 120;
        public const float BeamLength = 1500f;

        private const int ParentIndexOffset = 1;
        private const float BeamOriginOffset = 42f;
        private const float BeamScale = 1f;
        private const float CollisionWidth = 52f;

        private static readonly Rectangle StartSource = new(3, 40, 83, 53);
        private static readonly Rectangle MiddleSource = new(19, 40, 63, 52);
        private static readonly Rectangle EndSource = new(18, 4, 103, 126);

        private static readonly SoundStyle FireSound = new("Luxcinder/Assets/Sounds/Boss/LightEclipseEye/Rumble")
        {
            Volume = 1.1f,
            Pitch = -0.15f
        };
        private static readonly SoundStyle ChargeSound = new("Luxcinder/Assets/Sounds/Boss/LightEclipseEye/BulletScreenLaunch")
        {
            Volume = 0.8f,
            Pitch = -0.45f
        };

        private int ParentIndex => (int)Projectile.ai[0] - ParentIndexOffset;
        private float SweepSpeed => Projectile.ai[2];
        private int Age => (int)Projectile.localAI[0];
        private float LockedAngle
        {
            get => Projectile.ai[1];
            set => Projectile.ai[1] = value;
        }
        private bool IsActive => Age >= WarmupTicks;

        public override string Texture => "Luxcinder/Content/Projectiles/Bosses/LightEclipseEyeProjectiles/EclipseMid";

        public override void SetDefaults()
        {
            Projectile.width = 2;
            Projectile.height = 2;
            Projectile.aiStyle = -1;
            Projectile.hostile = true;
            Projectile.friendly = false;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.penetrate = -1;
            Projectile.timeLeft = WarmupTicks + ActiveTicks;
            Projectile.hide = true;
        }

        public override bool ShouldUpdatePosition() => false;

        public override void SendExtraAI(BinaryWriter writer) => writer.Write(Projectile.localAI[0]);

        public override void ReceiveExtraAI(BinaryReader reader)
            => Projectile.localAI[0] = System.Math.Clamp(reader.ReadSingle(), 0f, WarmupTicks + ActiveTicks);

        public override void AI()
        {
            if (!TryGetParent(out NPC parent))
            {
                Projectile.Kill();
                return;
            }

            int age = Age;
            if (age < TrackingTicks && parent.HasValidTarget)
            {
                Player target = Main.player[parent.target];
                float sweepArc = System.Math.Abs(SweepSpeed) * ActiveTicks;
                float sweepDirection = System.Math.Sign(SweepSpeed);
                LockedAngle = (target.Center - parent.Center).ToRotation() - sweepArc * 0.5f * sweepDirection;
            }
            else if (age == TrackingTicks && Main.netMode != NetmodeID.MultiplayerClient)
            {
                Projectile.netUpdate = true;
            }

            float activeAge = MathHelper.Max(0f, age - WarmupTicks);
            Projectile.rotation = LockedAngle + SweepSpeed * activeAge;
            Projectile.Center = parent.Center + Projectile.rotation.ToRotationVector2() * BeamOriginOffset;
            Projectile.localAI[0]++;

            if (age == 0 && Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(ChargeSound, Projectile.Center);

            if (age == WarmupTicks && Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(FireSound, Projectile.Center);

            if (age == WarmupTicks && Main.netMode != NetmodeID.MultiplayerClient)
                Projectile.netUpdate = true;

            if (Main.netMode == NetmodeID.Server)
                return;

            Vector2 direction = Projectile.rotation.ToRotationVector2();
            Lighting.AddLight(Projectile.Center + direction * 300f, 1.1f, 0.82f, 0.2f);

            if (!IsActive && Main.rand.NextBool(2))
            {
                float progress = age / (float)WarmupTicks;
                float radius = MathHelper.Lerp(300f, 24f, progress);
                Vector2 radial = Main.rand.NextVector2Unit() * radius;
                int dustType = Main.rand.NextBool() ? DustID.GoldFlame : DustID.PurpleTorch;
                Dust dust = Dust.NewDustPerfect(
                    parent.Center + radial,
                    dustType,
                    -radial.SafeNormalize(Vector2.Zero) * MathHelper.Lerp(3f, 9f, progress),
                    80,
                    default,
                    Main.rand.NextFloat(1.1f, 2.1f));
                dust.noGravity = true;
            }
            else if (IsActive && Main.rand.NextBool(2))
            {
                Dust dust = Dust.NewDustPerfect(
                    Projectile.Center + direction * Main.rand.NextFloat(BeamLength),
                    DustID.GoldFlame,
                    Main.rand.NextVector2Circular(1.5f, 1.5f),
                    100,
                    default,
                    Main.rand.NextFloat(0.9f, 1.5f));
                dust.noGravity = true;
            }
        }

        public override bool CanHitPlayer(Player target) => IsActive;

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            if (!IsActive)
                return false;

            Vector2 end = Projectile.Center + Projectile.rotation.ToRotationVector2() * BeamLength;
            float collisionPoint = 0f;
            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                Projectile.Center,
                end,
                CollisionWidth,
                ref collisionPoint);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Vector2 direction = Projectile.rotation.ToRotationVector2();
            Main.spriteBatch.End();
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.Additive,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Main.GameViewMatrix.TransformationMatrix);

            if (!IsActive)
            {
                DrawTelegraph(direction);
            }
            else
            {
                float fadeIn = MathHelper.Clamp((Age - WarmupTicks) / 8f, 0f, 1f);
                float fadeOut = MathHelper.Clamp(Projectile.timeLeft / 12f, 0f, 1f);
                float opacity = fadeIn * fadeOut;
                float wave = (float)System.Math.Sin(Main.GlobalTimeWrappedHourly * 8f);
                float colorWave = 0.5f + 0.5f * (float)System.Math.Sin(Main.GlobalTimeWrappedHourly * 3.4f);
                Vector2 normal = direction.RotatedBy(MathHelper.PiOver2);

                Color outerPurple = AdditiveColor(new Color(95, 28, 255), 0.30f * opacity);
                Color outerGold = AdditiveColor(new Color(255, 145, 22), 0.38f * opacity);
                Color purpleFlow = AdditiveColor(new Color(195, 75, 255), 0.52f * opacity);
                Color goldFlow = AdditiveColor(new Color(255, 205, 62), 0.62f * opacity);
                Color core = AdditiveColor(Color.Lerp(new Color(255, 224, 128), new Color(222, 158, 255), colorWave), 0.95f * opacity);

                DrawThreePartBeam(direction, outerPurple, 1.48f);
                DrawThreePartBeam(direction, outerGold, 1.20f);
                DrawThreePartBeam(direction, purpleFlow, 0.90f, normal * wave * 7f);
                DrawThreePartBeam(direction, goldFlow, 0.72f, -normal * wave * 5f);
                DrawThreePartBeam(direction, core, 0.42f);
            }

            Main.spriteBatch.End();
            Main.spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                null,
                Main.GameViewMatrix.TransformationMatrix);
            return false;
        }

        private void DrawTelegraph(Vector2 direction)
        {
            float pulse = 0.55f + 0.35f * (float)System.Math.Sin(Age * 0.45f);
            float readiness = MathHelper.Clamp(Age / (float)WarmupTicks, 0f, 1f);
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            Vector2 start = Projectile.Center - Main.screenPosition;
            Color purple = AdditiveColor(new Color(155, 55, 255), pulse * readiness * 0.8f);
            Color gold = AdditiveColor(new Color(255, 205, 70), pulse * readiness);
            DrawLine(pixel, start, purple, 5f + readiness * 12f);
            DrawLine(pixel, start, gold, 2f + readiness * 5f);

            Texture2D startTexture = ModContent.Request<Texture2D>(
                "Luxcinder/Content/Projectiles/Bosses/LightEclipseEyeProjectiles/EclipseStart").Value;
            float chargeScale = MathHelper.Lerp(0.35f, 1.35f, readiness) * (0.9f + pulse * 0.15f);
            Vector2 origin = Projectile.Center - Main.screenPosition;
            Main.EntitySpriteDraw(startTexture, origin, StartSource, purple, Projectile.rotation, StartSource.Size() * 0.5f, chargeScale * 1.35f, SpriteEffects.None);
            Main.EntitySpriteDraw(startTexture, origin, StartSource, gold, Projectile.rotation, StartSource.Size() * 0.5f, chargeScale, SpriteEffects.None);
            if (Age >= TrackingTicks)
                Main.EntitySpriteDraw(startTexture, origin, StartSource, AdditiveColor(new Color(245, 205, 255), readiness * 0.8f), Projectile.rotation, StartSource.Size() * 0.5f, chargeScale * 0.55f, SpriteEffects.None);
        }

        private void DrawLine(Texture2D pixel, Vector2 start, Color color, float width)
        {
            Main.EntitySpriteDraw(pixel, start, new Rectangle(0, 0, 1, 1), color, Projectile.rotation, new Vector2(0f, 0.5f), new Vector2(BeamLength, width), SpriteEffects.None);
        }

        private static Color AdditiveColor(Color color, float intensity)
        {
            byte alpha = (byte)(255f * MathHelper.Clamp(intensity, 0f, 1f));
            return new Color(color.R, color.G, color.B, alpha);
        }

        private void DrawThreePartBeam(Vector2 direction, Color color, float widthScale, Vector2 offset = default)
        {
            Texture2D startTexture = ModContent.Request<Texture2D>(
                "Luxcinder/Content/Projectiles/Bosses/LightEclipseEyeProjectiles/EclipseStart").Value;
            Texture2D middleTexture = TextureAssets.Projectile[Type].Value;
            Texture2D endTexture = ModContent.Request<Texture2D>(
                "Luxcinder/Content/Projectiles/Bosses/LightEclipseEyeProjectiles/EclipseEnd").Value;

            float startLength = StartSource.Width * BeamScale;
            float middleLength = MiddleSource.Width * BeamScale;
            float endLength = EndSource.Width * BeamScale;
            Vector2 drawPosition = Projectile.Center;

            DrawSegment(startTexture, StartSource, drawPosition + offset, color, 1f, widthScale);
            drawPosition += direction * startLength;

            float middleEnd = BeamLength - endLength;
            for (float distance = startLength; distance < middleEnd; distance += middleLength)
            {
                float remaining = middleEnd - distance;
                float horizontalScale = MathHelper.Min(1f, remaining / middleLength);
                DrawSegment(middleTexture, MiddleSource, drawPosition + offset, color, horizontalScale, widthScale);
                drawPosition += direction * middleLength * horizontalScale;
            }

            DrawSegment(endTexture, EndSource, Projectile.Center + direction * middleEnd + offset, color, 1f, widthScale);
        }

        private void DrawSegment(Texture2D texture, Rectangle source, Vector2 worldPosition, Color color, float horizontalScale, float widthScale)
        {
            Main.EntitySpriteDraw(
                texture,
                worldPosition - Main.screenPosition,
                source,
                color,
                Projectile.rotation,
                new Vector2(0f, source.Height * 0.5f),
                new Vector2(BeamScale * horizontalScale, BeamScale * widthScale),
                SpriteEffects.None);
        }

        private bool TryGetParent(out NPC parent)
        {
            if ((uint)ParentIndex >= Main.maxNPCs)
            {
                parent = null;
                return false;
            }

            parent = Main.npc[ParentIndex];
            return parent.active && parent.life > 0 && parent.type == ModContent.NPCType<LightEclipseEyeBoss>();
        }
    }
}

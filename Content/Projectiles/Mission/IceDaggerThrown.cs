using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Enums;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Players;
using Luxcinder.Core.Primitives.Trail;
using Luxcinder.Functions.Utilities.Drawing;
using HJScarletRework.Core.PixelatedRender;

namespace Luxcinder.Content.Projectiles.Mission
{
    public class IceDaggerThrown : ModProjectile, IPixelatedRenderer
    {
        public BlendState BlendState => BlendState.Additive;
        public DrawLayer LayerToRenderTo => DrawLayer.BeforeDusts;
        private const float FlyDistance = 40f * 16f;
        private const int GroundedTime = 300;
        private const int FadeTime = 30;

        private bool _grounded = false;
        private bool _fadeFlying;
        private int _fadeFlyTimer;
        public bool IsGrounded => _grounded;
        private static readonly Vector2 TipVecRight = new Vector2(21, -37);
        private Vector2 TipVec => new Vector2(21 * Projectile.direction, -37);
        private static readonly Vector2 BodyVecRight = new Vector2(13, -17);
        private Vector2 BodyVec => new Vector2(13 * Projectile.direction, -17);
        private Vector2 _start;
        private int _groundTimer = 0;

        public override string Texture => "Luxcinder/Content/Items/Mission/IceDagger";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 12;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 14;
            Projectile.height = 14;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.timeLeft = 600;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 10;
        }

        public override bool TileCollideStyle(ref int width, ref int height, ref bool fallThrough, ref Vector2 hitboxCenterFrac)
        {
            width = height = 4;
            fallThrough = true;
            return false;
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            _start = Projectile.Center;
            Projectile.direction = Projectile.velocity.X >= 0 ? 1 : -1;
            Projectile.spriteDirection = Projectile.direction;
            Projectile.rotation = Projectile.velocity.ToRotation() - BodyVec.ToRotation();
        }

        public override bool ShouldUpdatePosition() => !_grounded;

        public override void AI()
        {
            if (!_grounded)
            {
                Vector2 oldCenter = Projectile.Center;
                Projectile.ai[0] = Projectile.velocity.X;
                Projectile.ai[1] = Projectile.velocity.Y;
                if (Vector2.Distance(_start, Projectile.Center) >= FlyDistance)
                    _fadeFlying = true;
                Projectile.rotation = Projectile.velocity.ToRotation() - BodyVec.ToRotation();

                if (_fadeFlying)
                {
                    _fadeFlyTimer++;
                    float p = 1f - _fadeFlyTimer / (float)FadeTime;
                    Projectile.Opacity = p;
                    Projectile.damage = 0;
                    if (p <= 0f)
                        Projectile.Kill();
                    return;
                }

                if (TryProbeGround(oldCenter))
                    return;
            }
            else
            {
                Projectile.velocity = Vector2.Zero;

                Vector2 stored = new Vector2(Projectile.ai[0], Projectile.ai[1]);
                if (stored != Vector2.Zero) Projectile.rotation = stored.ToRotation() - BodyVec.ToRotation();

                _groundTimer++;
                if (_groundTimer > GroundedTime - FadeTime)
                {
                    float p = 1f - (_groundTimer - (GroundedTime - FadeTime)) / (float)FadeTime;
                    Projectile.Opacity = p;
                    if (Projectile.Opacity <= 0)
                        Projectile.Kill();
                }
                if (_groundTimer >= GroundedTime)
                    Projectile.Kill();
                Projectile.damage = 0;
            }
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if (_grounded || _fadeFlying) return false;
            DoGround(Projectile.Center);
            return false;
        }

        private const float ProbeAhead = 15f;
        private const float ProbeStep = 4f;
        private const int ProbeSize = 4;

        private bool TryProbeGround(Vector2 oldCenter)
        {
            Vector2 dir = Projectile.velocity.SafeNormalize(Vector2.Zero);
            if (dir == Vector2.Zero) return false;

            Vector2 start = oldCenter;
            Vector2 end = Projectile.Center + dir * ProbeAhead;
            float dist = Vector2.Distance(start, end);
            int steps = Math.Max(1, (int)Math.Ceiling(dist / ProbeStep));
            for (int i = 1; i <= steps; i++)
            {
                Vector2 probe = Vector2.Lerp(start, end, i / (float)steps);
                if (IsSolidGround(probe))
                {
                    DoGround(probe - dir * ProbeStep);
                    return true;
                }
            }
            return false;
        }

        private bool IsSolidGround(Vector2 point)
        {
            Point tilePos = point.ToTileCoordinates();
            if (!WorldGen.InWorld(tilePos.X, tilePos.Y, 2))
                return false;
            Tile tile = Framing.GetTileSafely(tilePos);
            if (!tile.HasTile || tile.IsActuated)
                return false;
            int type = tile.TileType;
            if (TileID.Sets.Platforms[type] || (!Main.tileSolid[type] && !Main.tileSolidTop[type]))
                return false;
            return true;
        }

        private void DoGround(Vector2 contactTip)
        {
            if (_grounded) return;
            Vector2 stored = new Vector2(Projectile.ai[0], Projectile.ai[1]);
            if (stored == Vector2.Zero) stored = BodyVec.RotatedBy(Projectile.rotation);
            Vector2 dir = stored.SafeNormalize(Vector2.UnitY);
            float targetRot = dir.ToRotation() - BodyVec.ToRotation();

            Projectile.ai[0] = stored.X;
            Projectile.ai[1] = stored.Y;
            _grounded = true;
            _groundTimer = 0;
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            Projectile.Center = contactTip + dir * 2f - TipVec.RotatedBy(targetRot);
            Projectile.rotation = targetRot;
            SoundEngine.PlaySound(SoundID.Item27, Projectile.Center);
            for (int i = 0; i < 8; i++)
                Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.IceTorch);
        }

        private SoundStyle? _prevHitSound;

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            _prevHitSound = target.HitSound;
            target.HitSound = null;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (_prevHitSound != null)
            {
                target.HitSound = _prevHitSound;
                _prevHitSound = null;
            }

            if (target.HitSound != null)
                SoundEngine.PlaySound(target.HitSound, target.Center);
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle src = tex.Frame(1, 1);
            Vector2 grip = new Vector2(6, 37);
            Vector2 origin = grip;
            SpriteEffects fx = Projectile.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            if (fx == SpriteEffects.FlipHorizontally)
                origin = new Vector2(tex.Width - grip.X, grip.Y);

            if (!_grounded && Projectile.oldPos[1] != Vector2.Zero)
            {
                Vector2 tipOrigin = fx == SpriteEffects.FlipHorizontally
                    ? new Vector2(tex.Width - 27f, 0f)
                    : new Vector2(27f, 0f);
                for (int i = 1; i < Projectile.oldPos.Length; i++)
                {
                    if (Projectile.oldPos[i] == Vector2.Zero) continue;
                    float progress = i / (float)(Projectile.oldPos.Length - 1);
                    float ghostAlpha = (1f - progress) * 0.55f;
                    if (ghostAlpha <= 0f) continue;
                    Vector2 tipWorld = Projectile.oldPos[i] + new Vector2(Projectile.width * 0.5f, Projectile.height * 0.5f) + TipVec.RotatedBy(Projectile.oldRot[i]);
                    Color ghostColor = Lighting.GetColor(tipWorld.ToTileCoordinates()) * Projectile.Opacity * ghostAlpha;
                    float ghostScale = MathHelper.Lerp(1f, 0.82f, progress);
                    Main.EntitySpriteDraw(tex, tipWorld - Main.screenPosition, src,
                        ghostColor, Projectile.oldRot[i], tipOrigin, Projectile.scale * ghostScale, fx, 0);
                }
            }

            if (_grounded)
            {
                PixelatedRenderManager.BeginDrawProj = true;
            }

            Color col = Lighting.GetColor(Projectile.Center.ToTileCoordinates()) * Projectile.Opacity;
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, src, col, Projectile.rotation, origin, Projectile.scale, fx, 0);
            return false;
        }

        public void RenderPixelated(SpriteBatch sb)
        {
            if (!_grounded) return;
            if (Main.graphics?.GraphicsDevice == null) return;
            Effect eff = LuxShader.RingTrail;
            if (eff == null || eff.IsDisposed) eff = LuxShader.MaliceTrail;
            if (eff == null || eff.IsDisposed) return;
            Texture2D noise = ProceduralNoises.TurbulentNoise;
            if (noise == null || noise.IsDisposed) noise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise").Value;
            if (noise == null || noise.IsDisposed) noise = Terraria.GameContent.TextureAssets.MagicPixel.Value;
            int segs = 64;
            float baseRadius = 30f * 16f;
            float pulse = 1f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f);
            float radius = baseRadius * pulse;
            float alphaPulse = 0.88f + 0.12f * MathF.Sin(Main.GlobalTimeWrappedHourly * 2.8f + 0.6f);
            Color ringColor = new Color(80, 220, 255) * alphaPulse * Projectile.Opacity;
            var worldPoints = new System.Collections.Generic.List<Vector2>(segs + 1);
            for (int i = 0; i < segs; i++)
            {
                float a = i / (float)segs * MathHelper.TwoPi;
                worldPoints.Add(Projectile.Center + a.ToRotationVector2() * radius);
            }
            worldPoints.Add(worldPoints[0]);
            var trail = new LuxPrimitiveTrail(
                _ => 3f,
                _ => ringColor,
                eff, 26, false);
            RenderingExtensions.EnterShaderAreaPixel(BlendState.Additive);
            try
            {
                trail.Draw(worldPoints, -Main.screenPosition, noise, (float)Main.time * 0.02f, true);
            }
            catch
            {
            }
            RenderingExtensions.EndShaderAreaPixel();
        }

        public override void OnKill(int timeLeft)
        {
            Player p = Main.player[Projectile.owner];
            var lp = p.GetModPlayer<LuxcinderPlayer>();
            if (lp.IceDaggerThrownWhoAmI == Projectile.whoAmI)
                lp.IceDaggerThrownWhoAmI = -1;
            if (timeLeft > 1 && !_grounded)
            {
                for (int i = 0; i < 6; i++)
                    Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.IceTorch);
            }
        }
    }
}

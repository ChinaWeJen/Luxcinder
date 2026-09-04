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
        private const float FlyDistance = 20f * 16f; // 320px
        private const float FallSpeed = 18f;
        private const int GroundedTime = 300; // 5s
        private const int FadeTime = 30;

        private bool _falling = false;
        private bool _grounded = false;
        public bool IsGrounded => _grounded;
        private static readonly Vector2 TipVecRight = new Vector2(21, -28); // 右向 grip(6,37)->tip(27,9) a0≈-53° 对齐 VerticalSwing
        private Vector2 TipVec => new Vector2(21 * Projectile.direction, -28); // 镜像：左向尖朝 -X
        private Vector2 _start;
        private int _groundTimer = 0;

        public override string Texture => "Luxcinder/Content/Items/Mission/IceDagger";

        public override void SetStaticDefaults()
        {
            ProjectileID.Sets.TrailCacheLength[Type] = 20;
            ProjectileID.Sets.TrailingMode[Type] = 2;
        }

        public override void SetDefaults()
        {
            Projectile.width = 14;
            Projectile.height = 14;
            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.penetrate = 1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.DamageType = DamageClass.Melee;
            Projectile.timeLeft = 600;
            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 10;
        }

        public override void OnSpawn(Terraria.DataStructures.IEntitySource source)
        {
            _start = Projectile.Center;
            Projectile.direction = Projectile.velocity.X >= 0 ? 1 : -1;
            Projectile.spriteDirection = Projectile.direction;
            Projectile.rotation = Projectile.velocity.ToRotation() - TipVec.ToRotation();
        }

        public override bool ShouldUpdatePosition() => !_grounded;

        public override void AI()
        {
            if (!_falling && !_grounded)
            {

                Projectile.ai[0] = Projectile.velocity.X;
                Projectile.ai[1] = Projectile.velocity.Y;
                if (Vector2.Distance(_start, Projectile.Center) >= FlyDistance)
                    StartFalling();
                Projectile.rotation = Projectile.velocity.ToRotation() - TipVec.ToRotation();
                Vector2 tip = Projectile.Center + TipVec.RotatedBy(Projectile.rotation);
                Vector2 prevTip = tip - Projectile.velocity;
                if (IsSolidAlongTip(prevTip, tip) || Collision.SolidCollision(Projectile.position, Projectile.width, Projectile.height))
                {
                    DoGround();
                    return;
                }
            }
            else if (_falling && !_grounded)
            {
                Projectile.velocity.X = 0f;
                Projectile.velocity.Y = Math.Min(Projectile.velocity.Y + 4.5f, FallSpeed);
                Projectile.ai[0] = Projectile.velocity.X;
                Projectile.ai[1] = Projectile.velocity.Y;
                float targetRot = MathHelper.PiOver2 - TipVec.ToRotation();
                Projectile.rotation = MathHelper.Lerp(Projectile.rotation, targetRot, 0.30f);
                Vector2 tip = Projectile.Center + TipVec.RotatedBy(Projectile.rotation);
                Vector2 prevTip = tip - Projectile.velocity;
                if (IsSolidAlongTip(prevTip, tip) || Collision.SolidCollision(Projectile.position, Projectile.width, Projectile.height))
                    DoGround();
            }
            else if (_grounded)
            {
                Projectile.velocity = Vector2.Zero;
 
                Vector2 stored = new Vector2(Projectile.ai[0], Projectile.ai[1]);
                if (stored != Vector2.Zero) Projectile.rotation = stored.ToRotation() - TipVec.ToRotation();
      
                if (!Collision.SolidCollision(Projectile.position, Projectile.width, Projectile.height))
                {

                }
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

        private void StartFalling()
        {
            if (_falling) return;
            _falling = true;
            Projectile.tileCollide = true;
            Projectile.velocity = new Vector2(0f, 3f);
        }

        private bool IsSolidAlongTip(Vector2 from, Vector2 to)
        {
            float dist = Vector2.Distance(from, to);
            int steps = Math.Max(1, (int)(dist / 8f) + 1);
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
                if (Collision.SolidCollision(p - new Vector2(4, 4), 8, 8))
                    return true;
                Point pt = p.ToTileCoordinates();
                Tile tile = Framing.GetTileSafely(pt.X, pt.Y);
                if (tile.HasTile && Main.tileSolid[tile.TileType] && !TileID.Sets.Platforms[tile.TileType] && !tile.IsActuated)
                    return true;
            }
            return false;
        }

        private void DoGround(Vector2? oldVel = null)
        {
            if (_grounded) return;
            Vector2 stored = oldVel ?? new Vector2(Projectile.ai[0], Projectile.ai[1]);
            if (stored == Vector2.Zero) stored = TipVec.RotatedBy(Projectile.rotation);
            Projectile.ai[0] = stored.X;
            Projectile.ai[1] = stored.Y;
            bool wasFalling = _falling;
            Vector2 tipDir;
            float targetRot;
            if (wasFalling)
            {
                tipDir = Vector2.UnitY;
                targetRot = MathHelper.PiOver2 - TipVec.ToRotation();
            }
            else
            {
                tipDir = stored.SafeNormalize(Vector2.UnitY);
                targetRot = tipDir.ToRotation() - TipVec.ToRotation();
            }
            Vector2 tip = Projectile.Center + TipVec.RotatedBy(Projectile.rotation);
            Vector2 bestPos = tip;
            bool found = false;
            for (int d = 0; d < 32; d++)
            {
                Vector2 probe = tip + tipDir * d;
                Point pt = probe.ToTileCoordinates();
                Tile tile = Framing.GetTileSafely(pt.X, pt.Y);
                if (tile.HasTile && Main.tileSolid[tile.TileType] && !TileID.Sets.Platforms[tile.TileType] && !tile.IsActuated)
                {
                    bestPos = probe;
                    found = true;
                    break;
                }
            }
            _grounded = true;
            _falling = true;
            _groundTimer = 0;
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            if (found)
                Projectile.Center = bestPos - TipVec.RotatedBy(targetRot) - tipDir * 1f;
            else
                Projectile.Center += tipDir * 1f;
            Projectile.rotation = targetRot;
            SoundEngine.PlaySound(SoundID.Item27, Projectile.Center);
            for (int i = 0; i < 8; i++)
                Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.IceTorch);
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            if (!_grounded)
            {
              
                Projectile.position += oldVelocity;
                
                if (Projectile.wet) Projectile.position -= oldVelocity * 0.5f;
                DoGround(oldVelocity);
                return false;
            }
            return false;
        }

        public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
        {
            if (!_falling && !_grounded)
                StartFalling();
        }

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (!_grounded && Projectile.oldPos[1] != Vector2.Zero)
            {
                Effect trailEffect = LuxShader.MaliceTrail;
                Texture2D noise = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/SoftNoise").Value;
                var trail = new LuxPrimitiveTrail(
                    completionRatio => MathHelper.SmoothStep(14f, 3f, completionRatio),
                    completionRatio => Color.Lerp(new Color(100, 180, 255), new Color(20, 40, 120), completionRatio) * Projectile.Opacity,
                    trailEffect, 26, true);
                try { Main.spriteBatch.End(); } catch { }
                trail.Draw(Projectile.oldPos, Projectile.Size * 0.5f - Main.screenPosition, noise, (float)Main.time * 0.5f + Projectile.whoAmI * 0.37f);
                Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Main.GameViewMatrix.TransformationMatrix);
            }

            if (_grounded)
            {
                PixelatedRenderManager.BeginDrawProj = true;
            }

            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle src = tex.Frame(1, 1);
            Vector2 grip = new Vector2(6, 37);
            Vector2 origin = grip;
            SpriteEffects fx = Projectile.direction < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            if (fx == SpriteEffects.FlipHorizontally)
                origin = new Vector2(tex.Width - grip.X, grip.Y);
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

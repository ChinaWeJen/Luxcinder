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
        // 2026-12-12 DxP：肉后加强 —— 投掷距离 40 → 52 格，插地停留 5s → 8s
        private const float FlyDistance = 52f * 16f;
        private const int GroundedTime = 480;
        private const int FadeTime = 30;

        private bool _grounded = false;
        private bool _fadeFlying;
        private int _fadeFlyTimer;
        public bool IsGrounded => _grounded;

        // 2026-12-12 DxP：可以插在敌人身上。ai[2] = NPC.whoAmI + 1（0 = 没插敌人），随弹幕同步。
        private int StuckNpcIndex => (int)Projectile.ai[2] - 1;
        public bool IsStuckInNpc => Projectile.ai[2] > 0f;
        /// <summary>插在地上或敌人身上都算"已经钉住"，可以右键闪现过去。</summary>
        public bool IsStuck => _grounded || IsStuckInNpc;
        // 贴图：握点(6,37) → 刀尖(27,0)，刀身向量固定为 (21,-37)。
        // 不再按 direction 做 X 镜像：SpriteEffects 翻转 + 镜像 origin 的补偿一直对不上，
        // 朝左投掷时刀尖会翘起来。现在统一用正常贴图 + 旋转，刀尖永远顺着飞行方向。
        private static readonly Vector2 TipVec = new(21f, -37f);
        private static readonly Vector2 GripPx = new(6f, 37f);
        private static readonly Vector2 TipPx = new(27f, 0f);

        /// <summary>让刀身（握点→刀尖）严格对准飞行方向。</summary>
        private static float AimRotation(Vector2 direction) => direction.ToRotation() - TipVec.ToRotation();
        /// <summary>刀柄停在敌人近侧表面再往外 1px：整把匕首是「插在敌人身上」，不浮在外面也不埋进去。</summary>
        private const float HiltGap = 1f;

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
            Projectile.rotation = AimRotation(Projectile.velocity);
        }

        public override bool ShouldUpdatePosition() => !_grounded && !IsStuckInNpc;

        public override void AI()
        {
            if (IsStuckInNpc)
            {
                UpdateStuckInNpc();
                return;
            }

            if (!_grounded)
            {
                Vector2 oldCenter = Projectile.Center;
                Projectile.ai[0] = Projectile.velocity.X;
                Projectile.ai[1] = Projectile.velocity.Y;
                if (Vector2.Distance(_start, Projectile.Center) >= FlyDistance)
                    _fadeFlying = true;
                Projectile.rotation = AimRotation(Projectile.velocity);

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
                if (stored != Vector2.Zero) Projectile.rotation = AimRotation(stored);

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
            if (stored == Vector2.Zero) stored = TipVec.RotatedBy(Projectile.rotation);
            Vector2 dir = stored.SafeNormalize(Vector2.UnitY);
            float targetRot = AimRotation(dir);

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
            // 训练假人只有判定箱会动：大伤害会绕过 knockBackResist 把它撞飞（贴图在 tile entity 上不动），
            // 看起来像"碰撞箱掉出来了"。对假人禁击退。
            if (target.type == NPCID.TargetDummy)
                modifiers.Knockback *= 0f;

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

            // 还在飞的时候撞到敌人：直接插在它身上（之后右键可以闪现到这个敌人）
            if (!_grounded && !IsStuckInNpc && !_fadeFlying)
                StickToNpc(target);
        }

        /// <summary>把匕首钉到目标身上：坐标每帧跟着敌人中心，伤害清零。</summary>
        private void StickToNpc(NPC target)
        {
            // 定格在这一帧的飞行方向上（刀尖严格顺着投掷方向）
            if (Projectile.velocity != Vector2.Zero)
                Projectile.rotation = AimRotation(Projectile.velocity);

            Projectile.ai[2] = target.whoAmI + 1f;
            Projectile.netUpdate = true;

            _groundTimer = 0;
            Projectile.velocity = Vector2.Zero;
            Projectile.tileCollide = false;
            Projectile.damage = 0;
            Projectile.Center = StuckCenter(target);

            SoundEngine.PlaySound(SoundID.Item27, Projectile.Center);
            for (int i = 0; i < 8; i++)
                Dust.NewDust(Projectile.position, Projectile.width, Projectile.height, DustID.IceTorch);
        }

        /// <summary>
        /// 插在敌人身上的锚点（刀柄位置）：刀柄贴在敌人近侧表面，刃身整段插进身体里。
        /// </summary>
        private Vector2 StuckCenter(NPC target)
        {
            Vector2 stored = new(Projectile.ai[0], Projectile.ai[1]);
            Vector2 aim = stored.SafeNormalize(new Vector2(Projectile.direction == 0 ? 1f : Projectile.direction, 0f));

            // 目标命中箱沿投掷方向的半长（近似）
            float halfExtent = MathF.Abs(aim.X) * target.width * 0.5f + MathF.Abs(aim.Y) * target.height * 0.5f;
            return target.Center - aim * (halfExtent + HiltGap);
        }

        /// <summary>插着的敌人（插地/目标已死时返回 null）。给右键撕裂用来延长命中线。</summary>
        public NPC StuckNPC
        {
            get
            {
                int index = StuckNpcIndex;
                return IsStuckInNpc && index >= 0 && index < Main.maxNPCs ? Main.npc[index] : null;
            }
        }

        /// <summary>插在敌人身上时的每帧维护：跟住目标 + 到期淡出；目标死了就原地钉住。</summary>
        private void UpdateStuckInNpc()
        {
            int index = StuckNpcIndex;
            NPC target = index >= 0 && index < Main.maxNPCs ? Main.npc[index] : null;

            Projectile.velocity = Vector2.Zero;
            Projectile.damage = 0;

            if (target is null || !target.active || target.life <= 0)
            {
                // 目标没了：就地转成"插地"状态，仍可右键召回
                Projectile.ai[2] = 0f;
                Projectile.netUpdate = true;
                _grounded = true;
                _groundTimer = 0;
                Projectile.tileCollide = false;
                return;
            }

            Projectile.Center = StuckCenter(target);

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
        }

        public override bool PreDraw(ref Color lightColor)
        {
            Texture2D tex = TextureAssets.Projectile[Type].Value;
            Rectangle src = tex.Frame(1, 1);
            Vector2 origin = GripPx;
            SpriteEffects fx = SpriteEffects.None;

            if (!IsStuck && Projectile.oldPos[1] != Vector2.Zero)
            {
                Vector2 tipOrigin = TipPx;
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

            if (IsStuck)
            {
                PixelatedRenderManager.BeginDrawProj = true;
            }

            Color col = Lighting.GetColor(Projectile.Center.ToTileCoordinates()) * Projectile.Opacity;
            Main.EntitySpriteDraw(tex, Projectile.Center - Main.screenPosition, src, col, Projectile.rotation, origin, Projectile.scale, fx, 0);
            return false;
        }

        public void RenderPixelated(SpriteBatch sb)
        {
            if (!IsStuck) return;
            if (Main.graphics?.GraphicsDevice == null) return;
            Effect eff = LuxShader.RingTrail;
            if (eff == null || eff.IsDisposed) eff = LuxShader.MaliceTrail;
            if (eff == null || eff.IsDisposed) return;
            Texture2D noise = ProceduralNoises.TurbulentNoise;
            if (noise == null || noise.IsDisposed) noise = TextureCache.Get("Luxcinder/Assets/Textures/SoftNoise");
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

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics;
using Luxcinder.Content.Items.Mission;

namespace Luxcinder.Content.Projectiles.Mission
{

    public class IceDaggerVerticalSwing : ModProjectile
    {

        // 2026-12-12 DxP：肉后加强 —— 斩击 12→10 帧、蓄力 48→36 帧、刀身 40→44、命中倍率 1.5→1.75
        private const int SwingPhaseDuration = 10;
        private const int ChargePhaseDuration = 36;
        private const int ChargeFrameCount = 9;
        private const int FrameHeight = 128;
        private const float SwingRange = MathHelper.Pi * 2f / 3f;
        private const float BladeLength = 44f;

        private static readonly Vector2 SwingGrip = new Vector2(6, 37);

        private const float GripToTipAngle = -53.13f;

        private const float FlipCompensate = 73.74f;

        private const float RightBias = 1.1f;

        private static readonly Vector2[] ChargeGripPoints =
        {
            new Vector2(44, 62),
            new Vector2(47, 61),
            new Vector2(37, 65),
            new Vector2(25, 65),
            new Vector2(52, 65),
            new Vector2(62, 65),
            new Vector2(44, 64),
            new Vector2(41, 65),
            new Vector2(41, 59),
        };
        private const float ChargeForward = 7f;

        public override string Texture => "Luxcinder/Content/Items/Mission/IceDagger";
        private Texture2D _chargeTex;

        private int _phase;
        private int _swingCount = 0;
        private bool _firedBolt = false;
        private Vector2 _aimDir;
        private int _lockedDir;

        public override void SetDefaults()
        {
            Projectile.width = 4;
            Projectile.height = 4;
            Projectile.aiStyle = -1;

            Projectile.friendly = true;
            Projectile.hostile = false;
            Projectile.penetrate = -1;
            Projectile.tileCollide = false;
            Projectile.ignoreWater = true;
            Projectile.ownerHitCheck = true;
            Projectile.DamageType = DamageClass.Melee;

            Projectile.usesLocalNPCImmunity = true;
            Projectile.localNPCHitCooldown = 9999;

            DrawHeldProjInFrontOfHeldItemAndArms = false;

            Projectile.timeLeft = 3600;
        }

        public override void SetStaticDefaults()
        {}

        public override void AI()
        {
            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead)
            {
                Projectile.Kill();
                return;
            }

            if (Projectile.localAI[1] == 0f)
            {
                Projectile.localAI[1] = 1f;
                _chargeTex = TextureCache.Get("Luxcinder/Content/Dynamic/WeaponsDynamic/IceDaggerDynamic");
                _aimDir = new Vector2(MathF.Cos(Projectile.ai[0]), MathF.Sin(Projectile.ai[0]));
                _lockedDir = Projectile.ai[1] >= 0f ? 1 : -1;

                _swingCount = (int)Projectile.ai[2];
                if (_swingCount >= 2)
                    _phase = 1;
            }

            player.heldProj = Projectile.whoAmI;
            player.ChangeDir(_lockedDir);

            int age = (int)Projectile.localAI[0]++;

            if (_phase == 0)
            {

                SwingPhase(player, age);
            }
            else
            {

                ChargePhase(player, age);
            }

            player.itemTime = 2;
            player.itemAnimation = 2;
            player.heldProj = Projectile.whoAmI;
        }

        private void SwingPhase(Player player, int age)
        {
            if (age >= SwingPhaseDuration)
            {

                player.itemAnimation = 0;
                player.itemTime = 0;
                player.heldProj = -1;
                Projectile.Kill();
                return;
            }

            float t = age / (float)(SwingPhaseDuration - 1);
            float eased = EaseInOutQuad(t);

            float bladeRot;
            if (_swingCount == 0)
            {

                bladeRot = MathHelper.Lerp(-SwingRange / 2f, SwingRange / 2f, eased);
            }
            else
            {

                bladeRot = MathHelper.Lerp(SwingRange / 2f, -SwingRange / 2f, eased);
            }

            float mouseAngle = _aimDir.ToRotation();
            float swingOffset = bladeRot * _lockedDir;
            float bladeAngle = mouseAngle + swingOffset;

            float ArmRotationOffset = MathHelper.ToRadians(-130f);
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                bladeAngle + ArmRotationOffset);

            Vector2 handPos = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, player.compositeFrontArm.rotation);
            handPos.Y += player.gfxOffY;

            Projectile.Center = handPos - bladeAngle.ToRotationVector2() * 4f;
            Projectile.velocity = bladeAngle.ToRotationVector2();
            Projectile.rotation = bladeAngle;
        }

        private void ChargePhase(Player player, int age)
        {
            if (age >= ChargePhaseDuration)
            {

                player.itemAnimation = 0;
                player.itemTime = 0;
                player.heldProj = -1;
                Projectile.Kill();
                return;
            }

            float chargeT = age / (float)(ChargePhaseDuration - 1);
            int frameIdx = 5 + (int)MathF.Round(chargeT * (ChargeFrameCount - 1));
            frameIdx = (int)MathHelper.Clamp(frameIdx, 5, 13);
            Projectile.frame = frameIdx;

            Vector2 toMouse = _aimDir;
            float armAngle = toMouse.ToRotation();
            player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full,
                armAngle + MathHelper.PiOver2 * -_lockedDir + (_lockedDir < 0 ? MathHelper.Pi : 0));

            Vector2 handPos = player.GetFrontHandPosition(Player.CompositeArmStretchAmount.None, player.compositeFrontArm.rotation);
            handPos.Y += player.gfxOffY;

            Projectile.Center = handPos;
            Projectile.velocity = Vector2.Zero;
            Projectile.rotation = toMouse.ToRotation();

            if (!_firedBolt && age >= ChargePhaseDuration - 3)
            {
                _firedBolt = true;
                FireBolt(player, toMouse);
            }
        }

        private void FireBolt(Player player, Vector2 dir)
        {
            var source = player.GetSource_ItemUse(player.HeldItem);
            // 肉后加强：冰锥额外 1.25 倍面板伤害
            int boltDamage = Math.Max(1, (int)(Projectile.damage * 1.25f));
            float knockback = player.HeldItem?.knockBack ?? 4.5f;

            Vector2 boltVel = dir.SafeNormalize(Vector2.UnitX) * 12f;
            Projectile.NewProjectile(
                source,
                player.Center + boltVel.SafeNormalize(Vector2.UnitX) * 14f,
                boltVel,
                ModContent.ProjectileType<IceDaggerBolt>(),
                boltDamage,
                knockback * 0.6f,
                player.whoAmI,
                0.5f);
        }

        public override bool? CanDamage()
        {

            return _phase == 0 ? (bool?)null : false;
        }

        public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
        {
            Player player = Main.player[Projectile.owner];
            if (!player.active || player.dead)
                return false;

            Vector2 center = player.Center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * 40f;
            float radius = BladeLength * Projectile.scale;

            float collisionPoint = 0f;
            return Collision.CheckAABBvLineCollision(
                targetHitbox.TopLeft(),
                targetHitbox.Size(),
                player.MountedCenter,
                center + Projectile.velocity.SafeNormalize(Vector2.UnitX) * radius,
                8f,
                ref collisionPoint
            );
        }

        public override bool PreDraw(ref Color lightColor)
        {
            if (_chargeTex == null) return false;

            Texture2D bladeTex;
            Rectangle source;
            Vector2 origin;
            SpriteEffects effects;
            float spriteRot;

            if (_phase == 0)
            {

                bladeTex = TextureAssets.Projectile[Type].Value;
                source = bladeTex.Frame(1, 1);

                bool dirFlip = _lockedDir < 0;
                bool slashFlip = (_swingCount == 1);
                bool totalFlip = dirFlip ^ slashFlip;

                effects = totalFlip ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
                origin = totalFlip
                    ? new Vector2(bladeTex.Width - SwingGrip.X, SwingGrip.Y)
                    : SwingGrip;

                float bias = 0f;
                if (!dirFlip) bias = slashFlip ? MathHelper.ToRadians(-RightBias) : MathHelper.ToRadians(RightBias);
                float total = Projectile.rotation - MathHelper.ToRadians(GripToTipAngle)
                    + (totalFlip ? MathHelper.ToRadians(FlipCompensate) : 0f) + bias;
                spriteRot = total;
            }
            else
            {

                bladeTex = _chargeTex;
                int frameH = Math.Max(1, bladeTex.Height / 14);
                source = new Rectangle(0, Projectile.frame * frameH, bladeTex.Width, frameH);
                effects = _lockedDir > 0 ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
                Vector2 grip = ChargeGripPoints[(int)MathHelper.Clamp(Projectile.frame - 5, 0, ChargeFrameCount - 1)];

                origin = _lockedDir > 0
                    ? new Vector2(grip.X + ChargeForward - 6f, grip.Y)
                    : new Vector2(bladeTex.Width - grip.X + ChargeForward - 6f, grip.Y);
                float add = _lockedDir < 0 ? MathHelper.Pi : 0f;
                spriteRot = Projectile.rotation + add;
            }

            Vector2 drawPos = Projectile.Center - Main.screenPosition;
            Color drawColor = Lighting.GetColor(Projectile.Center.ToTileCoordinates());

            if (_phase == 0)
            {

                Main.EntitySpriteDraw(bladeTex, drawPos, source, new Color(70, 170, 255) * 0.35f,
                    spriteRot, origin, Projectile.scale * 1.18f, effects, 0);
                Main.EntitySpriteDraw(bladeTex, drawPos, source, new Color(120, 220, 255) * 0.65f,
                    spriteRot, origin, Projectile.scale * 1.08f, effects, 0);
            }
            Main.EntitySpriteDraw(bladeTex, drawPos, source, drawColor,
                spriteRot, origin, Projectile.scale, effects, 0);

            return false;
        }

        private static float EaseInOutQuad(float t)
        {
            return t < 0.5f ? 2f * t * t : 1f - MathF.Pow(-2f * t + 2f, 2f) / 2f;
        }

        private SoundStyle? _prevHitSound;

        public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
        {
            // 训练假人的 NPC 只是判定箱（贴图由 tile entity 画在瓦片上）。大伤害命中时原版会走
            // 「damage*10 > lifeMax」的强击退分支、绕过 knockBackResist 把 NPC 撞飞，
            // 结果假人贴图还在原地、判定箱却"掉"出去了。这里直接禁掉对假人的击退。
            if (target.type == NPCID.TargetDummy)
                modifiers.Knockback *= 0f;

            // 肉后加强：1.5 → 1.75
            modifiers.FinalDamage *= 1.75f;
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
            SoundStyle slash = _swingCount == 0
                ? new SoundStyle("Luxcinder/Assets/Sounds/Weapons/IceSlash")
                : new SoundStyle("Luxcinder/Assets/Sounds/Weapons/IceSlash2");
            SoundEngine.PlaySound(slash with { PitchVariance = 0.12f }, target.Center);
            var player = Main.player[Projectile.owner];
            if (player.HeldItem?.ModItem is IceDagger item)
                item.OnHitNPC(player, target, hit, damageDone);
        }
    }
}
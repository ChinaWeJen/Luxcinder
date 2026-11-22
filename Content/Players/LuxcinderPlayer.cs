using Luxcinder.Content.Items.Debug;
using Luxcinder.Core.Handlers;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Players
{
    public class LuxcinderPlayer : ModPlayer
    {
        public int shieldCooldown = 0;

        public int IceDaggerSwing = 0;

        public int IceDaggerThrownWhoAmI = -1;
        public int IceDaggerThrowCooldown = 0;
        public int IceDaggerTeleportIFrame = 0;
        public int IceDaggerDashTime = 0;
        public Vector2 IceDaggerDashEnd = Vector2.Zero;
        public int IceDaggerChaosFxTime = 0;
        public readonly System.Collections.Generic.List<Vector2> IceDaggerDashAfterimages = new();

        public bool IceDaggerInspecting = false;
        public float IceDaggerInspectAngle = 0f;
        public bool IceDaggerInspectSpinning => InspectPhaseSpinning;
        private int InspectPhaseTimer = 0;
        private float InspectPhaseSpinStart = 0f;
        private bool InspectPhaseSpinning = false;
        private const int InspectHoldFrames = 60;
        private const int InspectSpinFrames = 20;
        private const int InspectAnticFrames = 14;
        private static readonly float InspectHoldAngle = MathHelper.ToRadians(-15f);
        private static readonly float InspectAnticAngle = MathHelper.ToRadians(-38f);

        // —— 源灵之弓 · 检视（星灵演出：射弹 → 星尘 → 弓升顶 → 星环展开）——
        public bool SourceSpiritBowInspecting = false;
        public int BowInspectPhase = 0;          // 0=视觉弹飞行/悬停 1=弓升起 2=头顶悬停展示
        public int BowInspectTimer = 0;
        public float BowInspectLift = 0f;        // 升起进度 0~1（绘制层用它做旋转/位移）
        public Vector2 BowInspectFloatPos = Vector2.Zero; // 浮弓世界位置（绘制层 / 星环弹幕读取）
        public int BowInspectRingWhoAmI = -1;

        private const int BowWaitFrames = 140;   // 视觉弹飞行 ~18f + 悬停 120f
        private const int BowLiftFrames = 70;
        private const float BowFloatHeight = 15f * 16f; // 停在头顶 15 格

        // 视觉弹阶段模拟"原版射击动作"：手动驱动 use 动画，升起瞬间清掉恢复常态
        private const int BowInspectShotAnimMax = 20;
        private const int BowInspectShotAnimHold = 12;
        private bool _bowInspectDrivingUse;

        private static readonly Color DebugNoDeathTextColor = new(120, 255, 140);

        public override void ResetEffects()
        {
            shieldCooldown = 0;
        }

        public override void ProcessTriggers(Terraria.GameInput.TriggersSet triggersSet)
        {
            if (global::Luxcinder.Luxcinder.InspectKeybind?.JustPressed == true &&
                Player.HeldItem.type == ModContent.ItemType<Content.Items.Mission.IceDagger>() &&
                Player.itemAnimation <= 0 &&
                Player.itemTime <= 0)
            {
                IceDaggerInspecting = true;
                IceDaggerInspectAngle = InspectHoldAngle;
                InspectPhaseTimer = 0;
                InspectPhaseSpinning = false;
            }
            else if (global::Luxcinder.Luxcinder.InspectKeybind?.JustPressed == true &&
                Player.HeldItem.type == ModContent.ItemType<Content.Items.Mission.SourceSpiritBow>() &&
                Player.itemAnimation <= 0 &&
                Player.itemTime <= 0 &&
                !SourceSpiritBowInspecting)
            {
                SourceSpiritBowInspecting = true;
                BowInspectPhase = 0;
                BowInspectTimer = 0;
                BowInspectLift = 0f;
                BowInspectFloatPos = GetBowInspectHandAnchor();
                if (Player.whoAmI == Main.myPlayer)
                {
                    // 向前射一发无伤害、无碰撞箱的视觉弹（10 格处悬停 2 秒后化星尘）
                    Vector2 dir = new Vector2(Player.direction, 0f);
                    Vector2 muzzle = Player.Center + new Vector2(Player.direction * 18f, -10f);
                    Projectile.NewProjectile(
                        Player.GetSource_ItemUse(Player.HeldItem),
                        muzzle, dir * 9f,
                        ModContent.ProjectileType<Content.Projectiles.Mission.SourceSpiritInspectShot>(),
                        0, 0f, Player.whoAmI);
                    SoundEngine.PlaySound(SoundID.Item5 with { Pitch = -0.35f, Volume = 0.55f }, Player.Center);
                }
            }
        }

        private void UpdateIceDaggerInspect()
        {
            if (!IceDaggerInspecting)
                return;

            bool stillHolding = Player.HeldItem.type == ModContent.ItemType<Content.Items.Mission.IceDagger>();
            if (!stillHolding || Player.dead || Player.itemAnimation > 0)
            {
                IceDaggerInspecting = false;
                return;
            }

            if (!InspectPhaseSpinning)
            {
                InspectPhaseTimer++;
                int anticStart = InspectHoldFrames - InspectAnticFrames;
                if (InspectPhaseTimer >= anticStart && InspectPhaseTimer < InspectHoldFrames)
                {
                    float a = (InspectPhaseTimer - anticStart) / (float)InspectAnticFrames;
                    IceDaggerInspectAngle = MathHelper.Lerp(
                        InspectHoldAngle,
                        InspectAnticAngle,
                        EasingHandler.EaseInOutQuad(a));
                }
                if (InspectPhaseTimer >= InspectHoldFrames)
                {
                    InspectPhaseSpinning = true;
                    InspectPhaseSpinStart = IceDaggerInspectAngle;
                    InspectPhaseTimer = 0;
                }
            }
            else
            {
                InspectPhaseTimer++;
                float t = InspectPhaseTimer / (float)InspectSpinFrames;
                if (t >= 1f)
                {
                    IceDaggerInspectAngle = InspectHoldAngle;
                    InspectPhaseSpinning = false;
                    InspectPhaseTimer = 0;
                    if (Player.whoAmI == Main.myPlayer)
                        SoundEngine.PlaySound(SoundID.Item71);
                }
                else
                {
                    float eased = EasingHandler.EaseInOutQuad(t);
                    IceDaggerInspectAngle = InspectPhaseSpinStart + MathHelper.TwoPi * eased;
                }
            }
            IceDaggerInspectAngle %= MathHelper.TwoPi;
            SetInspectArmPose();
        }

        private float GetInspectHandAngle()
        {
            return Player.direction > 0 ? MathHelper.ToRadians(35f) : MathHelper.Pi - MathHelper.ToRadians(35f);
        }

        private void SetInspectArmPose()
        {
            Player.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, GetInspectHandAngle() - MathHelper.PiOver2);
        }

        public Vector2 GetInspectHandPosition()
        {
            Vector2 handPos = Player.GetFrontHandPosition(Player.CompositeArmStretchAmount.Full, GetInspectHandAngle() - MathHelper.PiOver2);
            handPos.Y += Player.gfxOffY;
            return handPos;
        }

        // —— 源灵之弓 · 检视（星灵演出）——

        private Vector2 GetBowInspectHandAnchor()
        {
            // 直接用原版当帧算好的持弓位置（Player.itemLocation = MountedCenter + 手势偏移，
            // 会跟随射击动作的手臂），不再手工猜像素偏移。升起动画也从这个点起步。
            return Player.itemLocation;
        }

        private Vector2 GetBowInspectHeadAnchor()
        {
            // 头顶 15 格 + 轻微上下呼吸（跟随玩家）
            return Player.Top + new Vector2(0f, -BowFloatHeight + MathF.Sin(Main.GlobalTimeWrappedHourly * 1.6f) * 4f);
        }

        private void UpdateSourceSpiritBowInspect()
        {
            if (!SourceSpiritBowInspecting)
                return;

            bool stillHolding = Player.HeldItem.type == ModContent.ItemType<Content.Items.Mission.SourceSpiritBow>();
            // 视觉弹阶段我们自己维持射击动作，别把它当成"玩家又用了武器"而取消检视
            bool externalUse = (Player.itemAnimation > 0 || Player.itemTime > 0) && !_bowInspectDrivingUse;
            if (!stillHolding || Player.dead || externalUse)
            {
                CancelSourceSpiritBowInspect(spawnDust: true);
                return;
            }

            BowInspectTimer++;
            if (BowInspectPhase == 0)
            {
                // 视觉弹飞行 + 悬停 2 秒：弓在手里，并保持原版射击动作
                BowInspectFloatPos = GetBowInspectHandAnchor();
                DriveBowInspectShotPose();
                if (BowInspectTimer >= BowWaitFrames)
                {
                    ClearBowInspectShotPose();
                    BowInspectPhase = 1;
                    BowInspectTimer = 0;
                    if (Player.whoAmI == Main.myPlayer)
                        SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.5f, Volume = 0.5f }, Player.Center);
                }
            }
            else if (BowInspectPhase == 1)
            {
                // 弓缓缓升起：手边 → 头顶 15 格（EaseInOutQuad）
                float t = MathHelper.Clamp(BowInspectTimer / (float)BowLiftFrames, 0f, 1f);
                BowInspectLift = EasingHandler.EaseInOutQuad(t);
                BowInspectFloatPos = Vector2.Lerp(GetBowInspectHandAnchor(), GetBowInspectHeadAnchor(), BowInspectLift);
                if (t >= 1f)
                {
                    BowInspectPhase = 2;
                    BowInspectTimer = 0;
                }
            }
            else
            {
                // 头顶悬停展示（跟随玩家，呼吸浮动）
                BowInspectLift = 1f;
                BowInspectFloatPos = GetBowInspectHeadAnchor();
            }

            EnsureBowInspectRing();
        }

        /// <summary>
        /// 取消检视：弓立刻回手（原版绘制恢复），浮弓与星环化为星尘消散。
        /// 供攻击（CanUseItem）、换武器、死亡统一调用。
        /// </summary>
        public void CancelSourceSpiritBowInspect(bool spawnDust)
        {
            if (spawnDust && SourceSpiritBowInspecting && BowInspectPhase >= 1)
            {
                // 弓本体位置的光尘 + 星环半径附近再补一圈（64 = 新星环长轴半径，与 SourceSpiritOrbitRing.RingRx 同步）
                Content.Projectiles.Mission.SourceSpiritInspectVfx.SpawnStarDust(BowInspectFloatPos, 20, 10f);
                Content.Projectiles.Mission.SourceSpiritInspectVfx.SpawnStarDust(BowInspectFloatPos, 10, 64f);
            }

            SourceSpiritBowInspecting = false;
            BowInspectPhase = 0;
            BowInspectTimer = 0;
            BowInspectLift = 0f;
            ClearBowInspectShotPose();
            KillBowInspectRing();
        }

        /// <summary>视觉弹阶段模拟原版射击动作（bodyFrame / 手臂姿势由 use 动画驱动）。</summary>
        private void DriveBowInspectShotPose()
        {
            Player.itemAnimationMax = BowInspectShotAnimMax;
            Player.itemAnimation = BowInspectShotAnimHold;
            Player.itemTimeMax = BowInspectShotAnimMax;
            Player.itemTime = BowInspectShotAnimHold;
            _bowInspectDrivingUse = true;
        }

        /// <summary>弓升起瞬间清掉射击动作，玩家回到正常站姿。</summary>
        private void ClearBowInspectShotPose()
        {
            if (!_bowInspectDrivingUse)
                return;

            _bowInspectDrivingUse = false;
            if (Player.itemAnimation <= BowInspectShotAnimMax)
                Player.itemAnimation = 0;
            if (Player.itemTime <= BowInspectShotAnimMax)
                Player.itemTime = 0;
        }

        private void EnsureBowInspectRing()
        {
            if (BowInspectPhase < 1)
                return;
            if (BowInspectRingWhoAmI >= 0 && BowInspectRingWhoAmI < Main.maxProjectiles)
            {
                Projectile ring = Main.projectile[BowInspectRingWhoAmI];
                if (ring.active && ring.type == ModContent.ProjectileType<Content.Projectiles.Mission.SourceSpiritOrbitRing>() && ring.owner == Player.whoAmI)
                    return;
            }
            BowInspectRingWhoAmI = Projectile.NewProjectile(
                Player.GetSource_ItemUse(Player.HeldItem),
                BowInspectFloatPos,
                Vector2.Zero,
                ModContent.ProjectileType<Content.Projectiles.Mission.SourceSpiritOrbitRing>(),
                0, 0f, Player.whoAmI);
        }

        public void KillBowInspectRing()
        {
            if (BowInspectRingWhoAmI >= 0 && BowInspectRingWhoAmI < Main.maxProjectiles)
            {
                Projectile ring = Main.projectile[BowInspectRingWhoAmI];
                if (ring.active && ring.type == ModContent.ProjectileType<Content.Projectiles.Mission.SourceSpiritOrbitRing>())
                    ring.Kill();
            }
            BowInspectRingWhoAmI = -1;
        }

        public override void PreUpdateMovement()
        {
            if (IceDaggerDashTime <= 0)
                return;

            Player.velocity = Vector2.Zero;
            IceDaggerDashTime--;
            if (IceDaggerDashTime > 0)
                return;

            Player.Center = IceDaggerDashEnd;
            IceDaggerTeleportIFrame = 12;

            SpawnArrivalChaosBurst();
            IceDaggerChaosFxTime = 200;
        }

        private void SpawnArrivalChaosBurst()
        {
            Rectangle rect = Player.getRect();
            int count = rect.Width * rect.Height / 5;
            for (int i = 0; i < count; i++)
            {
                int dustIndex = Dust.NewDust(
                    new Vector2(rect.X, rect.Y), rect.Width, rect.Height,
                    DustID.TeleportationPotion, 0f, 0f, 0,
                    new Color(130, 190, 255), 1f);
                Main.dust[dustIndex].scale = Main.rand.Next(20, 70) * 0.01f;
                if (i < 10)
                    Main.dust[dustIndex].scale += 0.25f;
                if (i < 5)
                    Main.dust[dustIndex].scale += 0.25f;
            }
        }

        public override void PostUpdate()
        {
            UpdateIceDaggerInspect();
            UpdateSourceSpiritBowInspect();

            if (IceDaggerThrowCooldown > 0)
                IceDaggerThrowCooldown--;

            if (IceDaggerChaosFxTime > 0)
            {
                IceDaggerChaosFxTime--;
                float teleportTime = IceDaggerChaosFxTime / 200f;
                if ((float)Main.rand.Next(100) <= 100f * teleportTime)
                {
                    Rectangle rect = Player.getRect();
                    int dustIndex = Dust.NewDust(
                        new Vector2(rect.X, rect.Y), rect.Width, rect.Height,
                        DustID.TeleportationPotion, 0f, 0f, 0,
                        new Color(130, 190, 255), 1f);
                    Main.dust[dustIndex].scale = teleportTime * 1.5f;
                    Main.dust[dustIndex].noGravity = true;
                    Main.dust[dustIndex].velocity *= 1.1f;
                }
            }

            bool dashing = IceDaggerDashTime > 0;
            if (dashing)
                Player.velocity = Vector2.Zero;
            if (dashing || IceDaggerTeleportIFrame > 0)
            {
                Player.immune = true;
                Player.immuneNoBlink = true;
                Player.immuneTime = Math.Max(Player.immuneTime, 2);
                Player.noFallDmg = true;
                IceDaggerDashAfterimages.Add(Player.Center);
                if (IceDaggerDashAfterimages.Count > 6)
                    IceDaggerDashAfterimages.RemoveAt(0);
            }
            else
            {
                if (IceDaggerDashAfterimages.Count > 0)
                    IceDaggerDashAfterimages.RemoveAt(0);
            }
            if (IceDaggerTeleportIFrame > 0)
            {
                IceDaggerTeleportIFrame--;
            }
            if (IceDaggerThrownWhoAmI >= 0)
            {
                if (IceDaggerThrownWhoAmI >= Main.maxProjectiles || !Main.projectile[IceDaggerThrownWhoAmI].active ||
                    Main.projectile[IceDaggerThrownWhoAmI].type != ModContent.ProjectileType<Content.Projectiles.Mission.IceDaggerThrown>())
                    IceDaggerThrownWhoAmI = -1;
            }
        }

        public bool HasActiveIceDaggerThrown()
        {
            if (IceDaggerThrownWhoAmI < 0 || IceDaggerThrownWhoAmI >= Main.maxProjectiles) return false;
            Projectile p = Main.projectile[IceDaggerThrownWhoAmI];
            return p.active && p.type == ModContent.ProjectileType<Content.Projectiles.Mission.IceDaggerThrown>();
        }

        public override bool PreKill(double damage, int hitDirection, bool pvp, ref bool playSound, ref bool genGore, ref PlayerDeathReason damageSource)
        {
            if (!HasDebugPickaxeInInventory(Player))
                return true;

            Player.statLife = Player.statLifeMax2;
            const string key = "Mods.Luxcinder.Debug.NoDeathText";
            bool isZh = Language.ActiveCulture.Name.StartsWith("zh");
            string msg = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(msg) || string.Equals(msg, key, StringComparison.Ordinal))
                msg = isZh ? "阻止死亡生效" : "No-death debug prevented death";
            CombatText.NewText(Player.getRect(), DebugNoDeathTextColor, msg);
            return false;
        }

        private static bool HasDebugPickaxeInInventory(Player player)
        {
            if (player == null)
                return false;

            int type = ModContent.ItemType<AiiwaDebugPickaxe>();
            for (int i = 0; i < player.inventory.Length; i++)
            {
                Item item = player.inventory[i];
                if (item != null && item.type == type)
                    return true;
            }
            return false;
        }
    }
}

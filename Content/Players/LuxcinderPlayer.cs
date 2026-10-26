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

        private static readonly Color DebugNoDeathTextColor = new(120, 255, 140);

        public override void ResetEffects()
        {
            shieldCooldown = 0;
        }

        public override void ProcessTriggers(Terraria.GameInput.TriggersSet triggersSet)
        {
            if (global::Luxcinder.Luxcinder.IceDaggerInspectKeybind?.JustPressed == true &&
                Player.HeldItem.type == ModContent.ItemType<Content.Items.Mission.IceDagger>() &&
                Player.itemAnimation <= 0 &&
                Player.itemTime <= 0)
            {
IceDaggerInspecting = true;
                IceDaggerInspectAngle = InspectHoldAngle;
                InspectPhaseTimer = 0;
                InspectPhaseSpinning = false;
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

using Luxcinder.Content.Items.Debug;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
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
        public readonly System.Collections.Generic.List<Vector2> IceDaggerDashAfterimages = new();

        private static readonly Color DebugNoDeathTextColor = new(120, 255, 140);

        public override void ResetEffects()
        {
            shieldCooldown = 0;
        }

        public override void PostUpdate()
        {
            if (IceDaggerThrowCooldown > 0)
                IceDaggerThrowCooldown--;
            bool dashing = IceDaggerDashTime > 0;
            if (dashing)
            {
                Vector2 dir = (IceDaggerDashEnd - Player.Center).SafeNormalize(Vector2.UnitX);
                float step = 48f;
                float dist = Vector2.Distance(Player.Center, IceDaggerDashEnd);
                if (dist <= step)
                {
                    Player.Center = IceDaggerDashEnd;
                    Player.velocity = Vector2.Zero;
                    IceDaggerDashTime = 0;
                }
                else
                {
                    Player.Center += dir * step;
                    Player.velocity = dir * step;
                    IceDaggerDashTime--;
                }
                Player.immune = true;
                Player.immuneNoBlink = true;
                Player.immuneTime = Math.Max(Player.immuneTime, 2);
                Player.noFallDmg = true;
            }
            if (IceDaggerTeleportIFrame > 0)
            {
                IceDaggerTeleportIFrame--;
                Player.immune = true;
                Player.immuneNoBlink = true;
                Player.immuneTime = Math.Max(Player.immuneTime, 2);
                Player.noFallDmg = true;
            }
            if (dashing || IceDaggerTeleportIFrame > 0)
            {
                IceDaggerDashAfterimages.Add(Player.Center);
                if (IceDaggerDashAfterimages.Count > 6)
                    IceDaggerDashAfterimages.RemoveAt(0);
            }
            else
            {
                if (IceDaggerDashAfterimages.Count > 0)
                    IceDaggerDashAfterimages.RemoveAt(0);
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

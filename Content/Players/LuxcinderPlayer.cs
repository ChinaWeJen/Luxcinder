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

        private static readonly Color DebugNoDeathTextColor = new(120, 255, 140);

        public override void ResetEffects()
        {
            shieldCooldown = 0;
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

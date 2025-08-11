using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.NightMare
{
    /// <summary>
    /// 腐化夜眼 - 被腐化的夜视饰品
    /// </summary>
    public class DecayedNightEye : ModItem
    {


        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.accessory = true;
            Item.value = Item.sellPrice(0, 0, 75, 0);
            Item.rare = ItemRarityID.Blue;
        }

        public override void UpdateAccessory(Player player, bool hideVisual)
        {
            // 精确判断夜晚时段（下午7:30到上午4:30）
            if (!Main.dayTime || (Main.dayTime && Main.time < 32400))
            {
                player.GetDamage(DamageClass.Ranged) += 0.05f;
                player.GetCritChance(DamageClass.Ranged) += 3;
            }
        }
        }    
    
}
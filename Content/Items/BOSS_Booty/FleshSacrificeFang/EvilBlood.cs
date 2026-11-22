using Terraria;
using Terraria.ModLoader;
using Terraria.ID;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang
{
    public class EvilBlood : ModItem
    {
        public override void SetStaticDefaults()
        {

        }

        public override void SetDefaults()
        {

            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 9999;
            Item.ResearchUnlockCount = 25;
            Item.value = Item.sellPrice(0, 0, 20, 0);
            Item.rare = ItemRarityID.Orange;
        }
    }
}
using Terraria;
using Terraria.ModLoader;
using Terraria.ID;

namespace Luxcinder.Content.Items.BOSSFallingObject.FleshSacrificeFang
{
    public class FleshCrystal : ModItem
    {
        public override void SetStaticDefaults()
        {

        }

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 9999;
            Item.value = Item.sellPrice(0, 0, 50, 0);
            Item.rare = 5;
        }
    }
}
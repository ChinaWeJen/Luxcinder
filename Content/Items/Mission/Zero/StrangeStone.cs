using Terraria;
using Luxcinder.Functions.Features.LockedItems;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Mission
{
    /// <summary>
    /// 奇怪的石头 - 传送门修复任务物品
    /// 右键点击传送门遗迹可将其修复为传送门
    /// </summary>
    public class StrangeStone : ModItem, ILuxLockedItem
    {
        public override string Texture => "Luxcinder/Content/Items/Mission/Zero/StrangeStone";

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 1;
            Item.value = Item.sellPrice(silver: 50);
            Item.rare = ItemRarityID.Blue;
        }
    }

}

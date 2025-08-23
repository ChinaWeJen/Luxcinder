using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.DataStructures;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang
{
    public class FleshSacrifice : ModItem
    {
        public override void SetStaticDefaults()
        {
            ItemID.Sets.BossBag[Type] = true;
        }

        public override void SetDefaults()
        {
            Item.width = 24;
            Item.height = 24;
            Item.maxStack = 999;
            Item.value = Item.sellPrice(0, 5, 0, 0);
            Item.rare = ItemRarityID.Expert;
            Item.consumable = true;
            Item.expert = true;
        }

        public override bool CanRightClick()
        {
            return true;
        }

        public override void RightClick(Player player)
        {
            var source = player.GetSource_OpenItem(Type);

            if (Main.rand.NextFloat() < 0.5f)
            {
                player.QuickSpawnItem(source, ModContent.ItemType<EvilBlood>(), Main.rand.Next(15, 26));
            }
            if (Main.rand.NextFloat() < 0.5f)
            {
                player.QuickSpawnItem(source, ModContent.ItemType<FleshCrystal>(), Main.rand.Next(15, 26));
            }
            if (Main.rand.NextFloat() < 0.5f)
            {
                player.QuickSpawnItem(source, ModContent.ItemType<Bloodfang>(), Main.rand.Next(15, 26));
            }
            if (Main.rand.NextFloat() < 0.2f)
            {
                player.QuickSpawnItem(source, ModContent.ItemType<BloodMangledBones>(), Main.rand.Next(1, 1));
            }
        }
    }
}

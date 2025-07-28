using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Luxcinder.Content.NPCs.Bosses.NightmareCorruption;

namespace Luxcinder.Content.Items.BOSSFallingObject
{
    public class RottenCrystals : ModItem
    {
        public override void SetStaticDefaults()
        {
            ItemID.Sets.SortingPriorityBossSpawns[Item.type] = 12;
        }

        public override void SetDefaults()
        {
            Item.width = 28;
            Item.height = 28;
            Item.maxStack = 20;
            Item.value = Item.sellPrice(0, 0, 0, 0);
            Item.rare = ItemRarityID.Pink;
            Item.useAnimation = 45;
            Item.useTime = 45;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.consumable = true;
        }

        public override bool CanUseItem(Player player)
        {
            // 确保没有其他Boss存活
            // 暂时注释掉，等待迁移到新的Boss框架
            return true; // !NPC.AnyNPCs(ModContent.NPCType<NightmareCorruption>());
        }

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                // 生成BOSS
                // 暂时注释掉，等待迁移到新的Boss框架
                // NPC.SpawnOnPlayer(player.whoAmI, ModContent.NPCType<NightmareCorruption>());

                // 视觉效果和音效
                SoundEngine.PlaySound(SoundID.Roar, player.position);

                // 生成紫色粒子效果
                for (int i = 0; i < 30; i++)
                {
                    Dust.NewDust(player.position, player.width, player.height, DustID.PurpleTorch, 0f, 0f, 100, default, 2f);
                }
            }
            return true;
        }

        public override void AddRecipes()
        {
            Recipe recipe = CreateRecipe();
            recipe.AddIngredient(ItemID.CrystalShard, 10);
            recipe.AddIngredient(ItemID.RottenChunk, 15);
            recipe.AddTile(TileID.DemonAltar);
            recipe.Register();
        }
    }
}

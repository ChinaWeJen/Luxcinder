using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Content.Items.BOSS_Booty.NightmareCore
{
    public class Rottencrystals : ModItem //鑵愮儌姘存櫠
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
            Item.value = Item.sellPrice(0, 1, 0, 0);
            Item.rare = ItemRarityID.Green;
            Item.useAnimation = 45;
            Item.useTime = 45;
            Item.useStyle = ItemUseStyleID.HoldUp;
            Item.consumable = true;
        }

        public override bool CanUseItem(Player player)
        {
            // 纭繚娌℃湁鍏朵粬Boss瀛樻椿
            return !NPC.AnyNPCs(ModContent.NPCType<NPCs.Bosses.NightmaresNucleus.NightmaresNucleus>());
        }

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                // 鐢熸垚BOSS
                NPC.SpawnOnPlayer(player.whoAmI, ModContent.NPCType<NPCs.Bosses.NightmaresNucleus.NightmaresNucleus>());

                // 瑙嗚鏁堟灉鍜岄煶鏁?
                SoundEngine.PlaySound(SoundID.Roar, player.position);

                // 鐢熸垚绱壊绮掑瓙鏁堟灉
                for (int i = 0; i < 30; i++)
                {
                    Dust.NewDust(player.position, player.width, player.height, DustID.PurpleTorch, 0f, 0f, 100, default, 2f);
                }
            }
            return true;
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.CrystalShard, 10)
                .AddIngredient(ItemID.RottenChunk, 15)
                .AddTile(TileID.DemonAltar)
                .Register();

            CreateRecipe()
                .AddIngredient(ItemID.CrystalShard, 10)
                .AddIngredient(ItemID.Vertebrae, 15)
                .AddTile(TileID.DemonAltar)
                .Register();
        }
    }
}

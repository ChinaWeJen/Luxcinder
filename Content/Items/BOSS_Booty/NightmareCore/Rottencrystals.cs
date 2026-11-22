using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Audio;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Common.Systems;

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
            // V2：必须站在梦魇建筑严格黑框内才能召唤（框外哪怕贴脸也不行）
            return NightmarePlaceCorruptionGen.IsInsideArena(player.Center)
                && !NPC.AnyNPCs(ModContent.NPCType<NightmaresNucleusSummon>())
                && !NPC.AnyNPCs(ModContent.NPCType<NightmaresNucleus>());
        }

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                NPC.SpawnOnPlayer(player.whoAmI, ModContent.NPCType<NightmaresNucleusSummon>());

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

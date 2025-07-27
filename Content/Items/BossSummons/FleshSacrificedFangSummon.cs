// using Terraria;
// using Terraria.Audio;
// using Terraria.ID;
// using Terraria.ModLoader;

// namespace Luxcinder.Content.Items.BossSummons
// {
//     public class FleshSacrificedFangSummon : ModItem
//     {
//         public override void SetStaticDefaults()
//         {

//             ItemID.Sets.SortingPriorityBossSpawns[Type] = 12; // 排序优先级
//         }

//         public override void SetDefaults()
//         {
//             Item.width = 20;
//             Item.height = 20;
//             Item.maxStack = 20;
//             Item.value = 100;
//             Item.rare = ItemRarityID.LightRed;
//             Item.useAnimation = 30;
//             Item.useTime = 30;
//             Item.useStyle = ItemUseStyleID.HoldUp;
//             Item.consumable = true;
//         }

//         public override bool CanUseItem(Player player)
//         {
//             // 只能在猩红之地使用
//             return player.ZoneCrimson && !NPC.AnyNPCs(ModContent.NPCType<NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang>());
//         }

//         public override bool? UseItem(Player player)
//         {
//             if (player.whoAmI == Main.myPlayer)
//             {
//                 // 生成Boss
//                 NPC.SpawnOnPlayer(player.whoAmI, ModContent.NPCType<NPCs.Bosses.FleshSacrificedFang.FleshSacrificedFang>());
                
//                 // 播放音效
//                 SoundEngine.PlaySound(SoundID.Roar, player.position);
                
//                 // 显示消息
//                 if (Main.netMode == NetmodeID.SinglePlayer)
//                 {
//                     Main.NewText("血肉献祭之牙已被唤醒!", 175, 75, 255);
//                 }
//             }
//             return true;
//         }

//         public override void AddRecipes()
//         {
//             Recipe recipe = CreateRecipe();
//             recipe.AddIngredient(ItemID.Vertebrae, 5);
//             recipe.AddIngredient(ItemID.CrimtaneBar, 3);
//             recipe.AddIngredient(ItemID.Deathweed, 1);
//             recipe.AddTile(TileID.DemonAltar);
//             recipe.Register();
//         }
//     }
// }
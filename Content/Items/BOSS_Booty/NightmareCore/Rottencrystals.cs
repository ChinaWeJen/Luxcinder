using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Localization;
using Luxcinder.Functions.Networking;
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
            if (!NoEncounterActive())
                return false;

            return NightmarePlaceCorruptionGen.UsesSurfaceFallback
                ? NightmaresNucleusSummon.TryFindSurfaceCoreGround(player, out _)
                : NightmarePlaceCorruptionGen.IsInsideArena(player.Center);
        }

        private static bool NoEncounterActive() =>
            !NPC.AnyNPCs(ModContent.NPCType<NightmaresNucleusSummon>())
            && !NPC.AnyNPCs(ModContent.NPCType<NightmaresNucleus>());

        public override bool ConsumeItem(Player player) => !NightmarePlaceCorruptionGen.UsesSurfaceFallback;

        public override bool? UseItem(Player player)
        {
            if (player.whoAmI == Main.myPlayer)
            {
                if (!NightmarePlaceCorruptionGen.UsesSurfaceFallback)
                    NPC.SpawnOnPlayer(player.whoAmI, ModContent.NPCType<NightmaresNucleusSummon>());
                else if (Main.netMode == NetmodeID.MultiplayerClient)
                {
                    ModPacket packet = Mod.GetPacket();
                    packet.Write((byte)LuxPacketId.Nightmare_RequestFallbackSummon);
                    packet.Send();
                }
                else if (!TrySummonFallback(player))
                    return false;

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

        internal static void ReceiveFallbackSummon(int sender)
        {
            if (Main.netMode == NetmodeID.Server && (uint)sender < Main.maxPlayers)
                TrySummonFallback(Main.player[sender]);
        }

        private static bool TrySummonFallback(Player player)
        {
            if (!NightmarePlaceCorruptionGen.UsesSurfaceFallback || !NoEncounterActive()
                || !NightmaresNucleusSummon.TryFindSurfaceCoreGround(player, out Vector2 ground))
                return false;

            int slot = player.selectedItem;
            int itemType = ModContent.ItemType<Rottencrystals>();
            if ((uint)slot >= player.inventory.Length || player.inventory[slot] is not { stack: > 0 } item
                || item.type != itemType)
                return false;

            int index = NPC.NewNPC(player.GetSource_ItemUse(item), (int)ground.X, (int)ground.Y,
                ModContent.NPCType<NightmaresNucleusSummon>(), Target: player.whoAmI);
            if ((uint)index >= Main.maxNPCs)
                return false;

            LuxNet.ConsumeInventorySlot(player, slot, 1);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: index);
            return true;
        }

        public override void ModifyTooltips(List<TooltipLine> tooltips)
        {
            if (NightmarePlaceCorruptionGen.UsesSurfaceFallback)
                tooltips.Add(new TooltipLine(Mod, "FallbackEncounter",
                    Language.GetTextValue("Mods.Luxcinder.NightmaresNucleus.FallbackEncounterHint")));
        }

        public override void AddRecipes()
        {
            CreateRecipe()
                .AddIngredient(ItemID.RottenChunk, 15)
                .AddIngredient(ItemID.DemoniteBar, 5)
                .AddTile(TileID.DemonAltar)
                .AddCondition(Language.GetText("Mods.Luxcinder.NightmaresNucleus.FallbackRecipeCondition"),
                    () => NightmarePlaceCorruptionGen.UsesSurfaceFallback)
                .Register();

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

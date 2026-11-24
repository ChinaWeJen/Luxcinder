using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Functions.Networking;
using SubworldLibrary;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.BOSS_Booty.FleshSacrificeFang;

public sealed class FangSilkCocoon : ModItem
{
    public override string Texture => "Terraria/Images/Item_" + ItemID.SpiderEgg;
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;

    public override void SetStaticDefaults()
    {
        Item.ResearchUnlockCount = 1;
        ItemID.Sets.SortingPriorityBossSpawns[Type] = 12;
    }

    public override void SetDefaults()
    {
        Item.width = 26;
        Item.height = 26;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Orange;
        Item.useTime = Item.useAnimation = 30;
        Item.useStyle = ItemUseStyleID.HoldUp;
    }

    private static bool CanSummon(Player player)
        => player?.active == true && !player.dead && !FangArenaSystem.HasArena && SubworldSystem.Current == null
            && !NPC.AnyNPCs(ModContent.NPCType<FleshSacrificedFang>());

    public override bool CanUseItem(Player player) => CanSummon(player);

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer || !CanSummon(player)) return null;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            TrySummon(player);
            if (NPC.AnyNPCs(ModContent.NPCType<FleshSacrificedFang>()))
                SoundEngine.PlaySound(SoundID.Roar, player.Center);
        }
        else if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            var packet = Mod.GetPacket();
            packet.Write((byte)LuxPacketId.Fang_Summon);
            packet.Send();
        }
        return true;
    }

    internal static void ReceiveSummon(int sender)
    {
        if (Main.netMode == NetmodeID.Server && BossContentAvailability.FleshSacrificedFang
            && (uint)sender < Main.maxPlayers)
            TrySummon(Main.player[sender]);
    }

    private static void TrySummon(Player player)
    {
        if (CanSummon(player) && player.HeldItem.type == ModContent.ItemType<FangSilkCocoon>())
            NPC.SpawnOnPlayer(player.whoAmI, ModContent.NPCType<FleshSacrificedFang>());
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient(ItemID.Bone, 12).AddIngredient(ItemID.Cobweb, 20)
            .AddTile(TileID.WorkBenches).Register();
    }
}

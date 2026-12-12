using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework;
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

    private static bool CanSummon(Player player, out NPC dormant)
    {
        dormant = null;
        if (player?.active != true || player.dead || SubworldSystem.Current != null ||
            (Main.ActiveWorldFileData?.HasCrimson == true
                ? !player.ZoneCrimson || FangArenaSystem.Contains(player, 48)
                : FangArenaSystem.HasArena))
            return false;

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not FleshSacrificedFang fang)
                continue;
            if (dormant != null || !fang.IsNestDormant || FangArenaSystem.NestClear && FangArenaSystem.KnotClear)
                return false;
            dormant = npc;
        }
        return true;
    }

    public override bool CanUseItem(Player player) => CanSummon(player, out _);

    public override bool? UseItem(Player player)
    {
        if (player.whoAmI != Main.myPlayer || !CanSummon(player, out _)) return null;
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            if (TrySummon(player))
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

    private static bool TrySummon(Player player)
    {
        if (!CanSummon(player, out NPC dormant) || player.HeldItem.type != ModContent.ItemType<FangSilkCocoon>())
            return false;

        Vector2 center = player.Center + new Vector2(player.direction * 480f, -160f);
        int index = NPC.NewNPC(player.GetSource_ItemUse(player.HeldItem), (int)center.X, (int)center.Y,
            ModContent.NPCType<FleshSacrificedFang>(), Target: player.whoAmI);
        if ((uint)index >= Main.maxNPCs)
            return false;

        NPC npc = Main.npc[index];
        npc.Center = center;
        ((FleshSacrificedFang)npc.ModNPC).SetMode(FangMode.Fight);
        if (dormant != null)
        {
            dormant.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: dormant.whoAmI);
        }
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, number: index);
        return true;
    }

    public override void AddRecipes()
    {
        CreateRecipe().AddIngredient(ItemID.Vertebrae, 5).AddIngredient(ItemID.Cobweb, 20)
            .AddTile(TileID.WorkBenches).Register();
        CreateRecipe().AddIngredient(ItemID.Bone, 12).AddIngredient(ItemID.Cobweb, 20)
            .AddTile(TileID.WorkBenches).Register();
    }
}

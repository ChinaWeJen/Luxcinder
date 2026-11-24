using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>Visit the generated nest or start a deliberate test fight; never carve an existing world.</summary>
public sealed class FangArenaCommand : ModCommand
{
    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFangDebug;
    public override string Command => "luxfangarena";
    public override CommandType Type => CommandType.World;
    public override string Usage => "/luxfangarena [fight]";
    public override string Description => Language.GetTextValue("Mods.Luxcinder.FangArena.CommandDescription");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (args.Length > 1 || args.Length == 1 && args[0] != "fight") { caller.Reply(Usage); return; }
        Player player = caller.Player;
        if (player == null || !player.active || player.dead) return;
        if (!FangArenaSystem.HasArena) { Reply(caller, "Missing"); return; }
        NPC resident = FangArenaSystem.Resident;
        // Visiting may reuse the dormant resident; never relocate a participant during a fight.
        if (resident != null && (resident.ModNPC is not FleshSacrificedFang fang || !fang.IsNestDormant))
        { Reply(caller, "BossActive"); return; }
        Vector2 center = FangArenaSystem.EntryAnchor.ToVector2() * 16f + new Vector2(8f);
        Vector2 destination = center - player.Size * .5f;
        if (Collision.SolidCollision(destination, player.width, player.height) ||
            !FangArenaSystem.NestClear)
        { Reply(caller, "Obstructed"); return; }
        player.Teleport(destination, TeleportationStyleID.RodOfDiscord);
        player.velocity = Vector2.Zero;
        player.fallStart = (int)(player.position.Y / 16f);
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.TeleportEntity, number: 0, number2: player.whoAmI, number3: destination.X, number4: destination.Y, number5: TeleportationStyleID.RodOfDiscord);
        resident ??= FangArenaSystem.EnsureResident(player);
        if (resident == null) { Reply(caller, "NoSlot"); return; }
        if (args.Length == 0) { Reply(caller, "Arrived"); return; }
        ((FleshSacrificedFang)resident.ModNPC).SetMode(FangMode.Fight);
        resident.target = player.whoAmI;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: resident.whoAmI);
        Reply(caller, "Fight");
    }

    private static void Reply(CommandCaller caller, string key) => caller.Reply(Language.GetTextValue("Mods.Luxcinder.FangArena." + key));
}

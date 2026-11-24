#if !LUXCINDER_PRODUCTION
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.Troy;

public sealed class TroySubworld : StarflightSubworld
{
    internal override Color StarflightColor => new(243, 177, 105);
    internal static bool Active => SubworldSystem.Current is TroySubworld;
    internal static string Text(string key) => Language.GetTextValue("Mods.Luxcinder.Troy." + key);

    internal static bool CanTravel(Player player, bool returning)
    {
        if (Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer || player.whoAmI != Main.myPlayer || !player.active)
            return false;

        return returning ? Active : !player.dead && !SubworldSystem.AnyActive();
    }

    internal static bool TryTravel(Player player, bool returning)
    {
        if (!CanTravel(player, returning))
            return false;
        if (!returning)
            return SubworldSystem.Enter<TroySubworld>();

        SubworldSystem.Exit();
        return true;
    }

    public override int Width => 1850;
    public override int Height => 540;
    public override bool ShouldSave => true;
    public override List<GenPass> Tasks => [new PassLegacy("Luxcinder_TroyValley", (progress, _) =>
    {
        progress.Message = Text("Generating");
        TroyLayout.Generate();
        BuildingStudioIntegrations.Apply("Troy", new(160, 120, 1530, 385));
    })];

    public override void OnLoad()
    {
        Main.dayTime = true;
        Main.time = 47100;
        Main.raining = false;
        Main.cloudAlpha = 0f;
        TroyLayout.RestoreRoute();
        ModContent.GetInstance<TroySceneryInstallation>().Install();
    }
}

public sealed class TroyCommand : ModCommand
{
    public override string Command => "luxtroy";
    public override CommandType Type => CommandType.Chat;
    public override string Usage => "/luxtroy [exit]";
    public override string Description => TroySubworld.Text("Command");

    public override void Action(CommandCaller caller, string input, string[] args)
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            caller.Reply(TroySubworld.Text("SinglePlayer"));
            return;
        }
        if (args.Length == 1 && args[0].Equals("exit", System.StringComparison.OrdinalIgnoreCase) && TroySubworld.Active)
        {
            TroySubworld.TryTravel(caller.Player, returning: true);
            return;
        }
        if (args.Length != 0) { caller.Reply(Usage); return; }
        if (TroySubworld.Active) { caller.Reply(TroySubworld.Text("Inside")); return; }
        if (!TroySubworld.TryTravel(caller.Player, returning: false))
            caller.Reply(TroySubworld.Text("Busy"));
    }
}
#endif

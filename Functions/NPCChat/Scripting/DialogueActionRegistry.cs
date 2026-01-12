#nullable enable
using System;
using System.Collections.Generic;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.MissionSystem.UI;
using Luxcinder.Functions.Net;
using Luxcinder.Functions.UISystem;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public sealed class DialogueActionContext
{
    public required DialogueScriptContext Context { get; init; }
    public required string ActionName { get; init; }
    public required IReadOnlyList<string> Args { get; init; }

    public string GetString(int index, string? defaultValue = null)
    {
        if (index < 0 || index >= Args.Count)
            return defaultValue ?? string.Empty;
        return Args[index];
    }

    public int GetInt(int index, int defaultValue = 0)
    {
        string raw = GetString(index, "");
        return int.TryParse(raw, out int value) ? value : defaultValue;
    }
}

public static class DialogueActionRegistry
{
    private static readonly Dictionary<string, Action<DialogueActionContext>> Actions = new(StringComparer.OrdinalIgnoreCase);
    private static bool _builtinsRegistered;

    public static void Register(string name, Action<DialogueActionContext> action)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Action name is empty.", nameof(name));
        Actions[name] = action ?? throw new ArgumentNullException(nameof(action));
    }

    public static bool TryInvoke(string name, DialogueActionContext ctx, out string? error)
    {
        EnsureBuiltinsRegistered();

        if (!Actions.TryGetValue(name, out Action<DialogueActionContext>? action))
        {
            error = $"Unknown action '{name}'.";
            return false;
        }

        try
        {
            action(ctx);
            error = null;
            return true;
        }
        catch (Exception ex)
        {
            error = $"{ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private static void EnsureBuiltinsRegistered()
    {
        if (_builtinsRegistered)
            return;
        _builtinsRegistered = true;

        Register("close", _ =>
        {
            if (Main.netMode == NetmodeID.Server)
                return;
            NPCChatAPI.Close();
        });

        Register("mission.accept", ctx =>
        {
            string id = ctx.GetString(0);
            if (string.IsNullOrWhiteSpace(id))
                return;

            Player player = ctx.Context.Player;
            Mission? mission = MissionRegistry.CreateMission(id);
            if (mission == null)
                return;

            player.GetModPlayer<MissionPlayer>().AcceptMission(mission);

            if (Main.netMode == NetmodeID.Server)
                LuxNet.SendMissionStatus(ctx.Context.Mod, player.whoAmI, id, MissionStatus.InProgress);
        });

        Register("mission.complete", ctx =>
        {
            string id = ctx.GetString(0);
            if (string.IsNullOrWhiteSpace(id))
                return;

            Player player = ctx.Context.Player;
            player.GetModPlayer<MissionPlayer>().CompleteMission(id);

            if (Main.netMode == NetmodeID.Server)
                LuxNet.SendMissionStatus(ctx.Context.Mod, player.whoAmI, id, MissionStatus.Completed);
        });

        Register("ui.missionAcceptance", ctx =>
        {
            if (Main.netMode == NetmodeID.Server)
            {
                LuxNet.SendUiOpenMissionAcceptance(ctx.Context.Mod, ctx.Context.Player.whoAmI);
                return;
            }

            LuxUISystem.SetActive<MissionAcceptanceLayer>(true);
        });

        Register("player.giveItem", ctx =>
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            string raw = ctx.GetString(0);
            int count = Math.Max(1, ctx.GetInt(1, 1));
            if (string.IsNullOrWhiteSpace(raw))
                return;

            string fullName = raw.Replace(":", "/");
            if (!ModContent.TryFind(fullName, out ModItem modItem))
                return;

            Player player = ctx.Context.Player;
            player.QuickSpawnItem(player.GetSource_GiftOrReward(), modItem.Type, count);
        });

        Register("var.set", ctx =>
        {
            string key = ctx.GetString(0);
            if (string.IsNullOrWhiteSpace(key))
                return;
            string value = ctx.GetString(1);
            ctx.Context.Vars[key] = value;
        });

        Register("var.unset", ctx =>
        {
            string key = ctx.GetString(0);
            if (string.IsNullOrWhiteSpace(key))
                return;
            ctx.Context.Vars.Remove(key);
        });
    }
}

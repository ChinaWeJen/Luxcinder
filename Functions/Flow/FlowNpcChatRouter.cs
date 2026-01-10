#nullable enable
using System;
using System.Linq;
using Luxcinder.Functions.NPCChat.Scripting;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Flow;

public static class FlowNpcChatRouter
{
    public static bool TryStartNpcTalk(Mod mod, NPC npc, string npcId)
    {
        if (!FlowBindingStore.TryGetNpcBindings(mod, npcId, out FlowBindingFile? file, out string? error))
        {
            if (!string.IsNullOrWhiteSpace(error))
                mod.Logger.Warn($"[Flow] Bindings load failed (npc:{npcId}): {error}");
            return false;
        }

        FlowBinding? selected = file?.Bindings?
            .Where(b => string.Equals(b.Trigger?.Type, "npcTalk", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(b => b.Priority)
            .FirstOrDefault();

        if (selected?.Entry == null)
            return false;

        string presenter = selected.Presenter?.Type ?? "npcChat";
        string? profileId = selected.Presenter?.Profile;

        // Default profiles by presenter type (MVP).
        if (string.IsNullOrWhiteSpace(profileId) &&
            string.Equals(presenter, "npcTalkMux", StringComparison.OrdinalIgnoreCase))
        {
            profileId = "npcTalkMux";
        }

        FlowProfileFile? profile = null;
        if (!string.IsNullOrWhiteSpace(profileId))
        {
            bool explicitProfile = !string.IsNullOrWhiteSpace(selected.Presenter?.Profile);
            if (!FlowProfileStore.TryGet(mod, profileId!, out profile, out string? perr))
            {
                if (!string.IsNullOrWhiteSpace(perr))
                    mod.Logger.Warn($"[Flow] Profile load failed ({profileId}): {perr}");
                if (explicitProfile)
                    return false;
                profile = null;
            }
        }

        bool alsoToTerraChat = false;
        string effectivePresenter = profile?.Presenter?.Type ?? presenter;
        if (string.Equals(effectivePresenter, "npcTalkMux", StringComparison.OrdinalIgnoreCase))
            alsoToTerraChat = true;
        else if (profile?.Presenter?.Sinks?.Any(s => string.Equals(s, "terraChat", StringComparison.OrdinalIgnoreCase)) == true)
            alsoToTerraChat = true;

        if (!string.Equals(presenter, "npcTalkMux", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(presenter, "npcChat", StringComparison.OrdinalIgnoreCase))
        {
            mod.Logger.Warn($"[Flow] Unsupported presenter '{presenter}' for npc:{npcId} ({selected.Id})");
            return false;
        }

        string script = selected.Entry.Script ?? string.Empty;
        string label = string.IsNullOrWhiteSpace(selected.Entry.Label) ? "start" : selected.Entry.Label;
        string? portrait = selected.Presenter?.DefaultPortrait;

        if (string.IsNullOrWhiteSpace(script))
        {
            mod.Logger.Warn($"[Flow] Binding missing entry.script for npc:{npcId} ({selected.Id})");
            return false;
        }

        // MVP: npcTalk 仍复用 NPCChat 宿主；不同 presenter 仅影响输出路由。
        NPCChatScriptAPI.Start(
            npc,
            mod,
            script,
            entryLabel: label,
            defaultAvatarPath: portrait,
            alsoToTerraChat: alsoToTerraChat,
            profile: profile
        );
        return true;
    }
}

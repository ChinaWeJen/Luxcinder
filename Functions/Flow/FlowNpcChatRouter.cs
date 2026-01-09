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
        if (!string.Equals(presenter, "npcChat", StringComparison.OrdinalIgnoreCase))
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

        // For now we reuse NPCChatScript runner as the presenter implementation.
        NPCChatScriptAPI.Start(npc, mod, script, entryLabel: label, defaultAvatarPath: portrait);
        return true;
    }
}


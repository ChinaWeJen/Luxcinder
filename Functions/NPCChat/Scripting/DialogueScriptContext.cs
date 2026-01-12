#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public sealed class DialogueScriptContext
{
    public DialogueScriptContext(Mod mod, NPC? npc, Player player, string? defaultAvatarPath)
    {
        Mod = mod ?? throw new ArgumentNullException(nameof(mod));
        Npc = npc;
        Player = player ?? throw new ArgumentNullException(nameof(player));
        DefaultAvatarPath = defaultAvatarPath;
    }

    public Mod Mod { get; }
    public NPC? Npc { get; }
    public Player Player { get; }
    public string? DefaultAvatarPath { get; }

    public Dictionary<string, object?> Vars { get; } = new(StringComparer.OrdinalIgnoreCase);

    public DialogueStatePlayer PlayerState => Player.GetModPlayer<DialogueStatePlayer>();

    public DialogueStateSystem WorldState => ModContent.GetInstance<DialogueStateSystem>();
}

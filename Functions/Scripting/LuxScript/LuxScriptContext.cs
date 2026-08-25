#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Scripting.LuxScript;

public class LuxScriptContext
{
    public LuxScriptContext(Mod mod, NPC? npc, Player player, string? defaultPortraitPath)
    {
        Mod = mod ?? throw new ArgumentNullException(nameof(mod));
        Npc = npc;
        Player = player ?? throw new ArgumentNullException(nameof(player));
        DefaultPortraitPath = defaultPortraitPath;
    }

    public Mod Mod { get; }

    public NPC? Npc { get; set; }

    public Player Player { get; set; }

    public string? DefaultPortraitPath { get; }

    public Dictionary<string, object?> Vars { get; } = new(StringComparer.OrdinalIgnoreCase);
}


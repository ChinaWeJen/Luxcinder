#nullable enable
using System;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Functions.LuxScript;

namespace Luxcinder.Functions.NPCChat.Scripting;

public sealed class DialogueScriptContext : LuxScriptContext
{
    public DialogueScriptContext(Mod mod, NPC? npc, Player player, string? defaultAvatarPath)
        : base(mod, npc, player, defaultAvatarPath)
    {
    }

    public DialogueStatePlayer PlayerState => Player.GetModPlayer<DialogueStatePlayer>();

    public DialogueStateSystem WorldState => ModContent.GetInstance<DialogueStateSystem>();
}

#nullable enable
using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat.Scripting;

public readonly record struct DialogueText(DialogueTextKind Kind, string Value)
{
    public static DialogueText Literal(string text) => new(DialogueTextKind.Literal, text ?? string.Empty);
    public static DialogueText Loc(string key) => new(DialogueTextKind.LocalizationKey, key ?? string.Empty);
}

public enum DialogueTextKind
{
    Literal = 0,
    LocalizationKey = 1,
}

public sealed class DialogueScript
{
    public required IReadOnlyList<DialogueInstruction> Instructions { get; init; }
    public required IReadOnlyDictionary<string, int> Labels { get; init; }
    public required string SourceName { get; init; }
}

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

    public string ResolveText(DialogueText text)
    {
        string raw = text.Kind switch
        {
            DialogueTextKind.LocalizationKey => Mod.GetLocalization(text.Value).Value,
            _ => text.Value,
        };

        return Interpolate(raw);
    }

    private string Interpolate(string raw)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        return raw
            .Replace("{playerName}", Player.name)
            .Replace("{npcName}", Npc?.GivenOrTypeName ?? string.Empty);
    }
}

public enum DialogueOp
{
    Say = 0,
    Choice = 1,
    Set = 2,
    Call = 3,
    Jump = 4,
    If = 5,
    End = 6,
}

public sealed class DialogueInstruction
{
    public required DialogueOp Op { get; init; }
    public int SourceLine { get; init; }

    public DialogueText SayText { get; init; }

    public List<DialogueChoiceOption>? ChoiceOptions { get; init; }

    public string? SetVarName { get; init; }
    public object? SetValue { get; init; }

    public string? CallName { get; init; }
    public List<string>? CallArgs { get; init; }

    public string? JumpLabel { get; init; }
    public int JumpTargetIndex { get; set; } = -1;

    public DialogueCondition? IfCondition { get; init; }
    public int IfJumpIfFalseIndex { get; set; } = -1;
}

public sealed class DialogueChoiceOption
{
    public required DialogueText Text { get; init; }
    public required string Target { get; init; }
    public int TargetIndex { get; set; } = -1;
}


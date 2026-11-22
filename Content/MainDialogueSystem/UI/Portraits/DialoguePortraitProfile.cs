#nullable enable
using System;
using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Microsoft.Xna.Framework;
using Terraria;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;

namespace Luxcinder.Content.MainDialogueSystem.UI.Portraits;

public sealed class DialoguePortraitProfile
{
    public string Id { get; }
    public int Priority { get; }

    public Func<NPC?, string?, bool> MatchesDialogue { get; }

    public string DefaultAvatarPath { get; }

    public string? ExpressionRoot { get; }

    public Func<string?, DialogueAvatarStyle?>? AvatarStyleResolver { get; }

    public DialogueHeaderStyle HeaderStyle { get; }

    public DialogueTypewriterKind TypewriterKind { get; }

    public string? TypewriterSoundSetId { get; }

    public DialogueTypewriterSettings TypewriterSettings { get; }

    public DialogueLayoutStyle LayoutStyle { get; }

    public Func<DialogueLayoutStyle>? LayoutStyleResolver { get; }

    public IDialogueLayoutEditStrategy? LayoutEditStrategy { get; }

    public Func<DialogueHistorySettings>? HistorySettingsResolver { get; }

    public Func<bool>? AllowGameplayActionsResolver { get; }

    public string? DialoguePanelTexturePath { get; }

    public bool UseCenterStretchPanel { get; }

    public Vector2 LegacyAvatarScale2D { get; }

    public Vector2 LegacyAvatarOffsetPixels { get; }

    public DialoguePortraitProfile(
        string id,
        Func<NPC?, string?, bool> matchesDialogue,
        string defaultAvatarPath,
        string? expressionRoot,
        DialogueHeaderStyle headerStyle,
        Func<string?, DialogueAvatarStyle?>? avatarStyleResolver = null,
        Vector2? legacyAvatarScale2D = null,
        Vector2? legacyAvatarOffsetPixels = null,
        DialogueTypewriterKind typewriterKind = DialogueTypewriterKind.StoryNpc,
        string? typewriterSoundSetId = null,
        DialogueTypewriterSettings? typewriterSettings = null,
        DialogueLayoutStyle? layoutStyle = null,
        Func<DialogueLayoutStyle>? layoutStyleResolver = null,
        IDialogueLayoutEditStrategy? layoutEditStrategy = null,
        Func<DialogueHistorySettings>? historySettingsResolver = null,
        Func<bool>? allowGameplayActionsResolver = null,
        string? dialoguePanelTexturePath = null,
        bool useCenterStretchPanel = false,
        int priority = 0)
    {
        Id = id ?? throw new ArgumentNullException(nameof(id));
        MatchesDialogue = matchesDialogue ?? throw new ArgumentNullException(nameof(matchesDialogue));
        DefaultAvatarPath = defaultAvatarPath ?? throw new ArgumentNullException(nameof(defaultAvatarPath));
        ExpressionRoot = expressionRoot;
        HeaderStyle = headerStyle;
        AvatarStyleResolver = avatarStyleResolver;
        LegacyAvatarScale2D = legacyAvatarScale2D ?? Vector2.One;
        LegacyAvatarOffsetPixels = legacyAvatarOffsetPixels ?? Vector2.Zero;
        TypewriterKind = typewriterKind;
        TypewriterSoundSetId = typewriterSoundSetId;
        TypewriterSettings = typewriterSettings ?? DialogueTypewriterSettings.Default;
        LayoutStyle = layoutStyle ?? DialogueLayoutStyle.Default;
        LayoutStyleResolver = layoutStyleResolver;
        LayoutEditStrategy = layoutEditStrategy;
        HistorySettingsResolver = historySettingsResolver;
        AllowGameplayActionsResolver = allowGameplayActionsResolver;
        DialoguePanelTexturePath = dialoguePanelTexturePath;
        UseCenterStretchPanel = useCenterStretchPanel;
        Priority = priority;
    }
}

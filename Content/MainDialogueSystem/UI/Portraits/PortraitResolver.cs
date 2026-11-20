#nullable enable
using System;
using Luxcinder.Content.MainDialogueSystem.UI.Avatars;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Content.MainDialogueSystem.UI.Typewriter;

namespace Luxcinder.Content.MainDialogueSystem.UI.Portraits;

public static class PortraitResolver
{
    public static DialoguePortraitProfile? ResolveProfile(NPC? npc, string? scriptSourcePath)
        => PortraitProfileRegistry.Resolve(npc, scriptSourcePath);

    public static DialogueHeaderStyle GetHeaderStyle(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.HeaderStyle ?? default;

    public static bool ShouldPlayOptionPromptSound(NPC? npc, string? scriptSourcePath)
        => GetHeaderStyle(npc, scriptSourcePath).EnableOptionPromptSound;

    public static DialogueTypewriterKind GetTypewriterKind(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.TypewriterKind ?? DialogueTypewriterKind.StoryNpc;

    public static string? GetTypewriterSoundSetId(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.TypewriterSoundSetId;

    public static DialogueTypewriterSettings GetTypewriterSettings(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.TypewriterSettings ?? DialogueTypewriterSettings.Default;

    public static DialogueLayoutStyle GetLayoutStyle(NPC? npc, string? scriptSourcePath)
    {
        var profile = ResolveProfile(npc, scriptSourcePath);
        if (profile?.LayoutStyleResolver != null)
            return profile.LayoutStyleResolver();
        return profile?.LayoutStyle ?? DialogueLayoutStyle.Default;
    }

    public static IDialogueLayoutEditStrategy? GetLayoutEditStrategy(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.LayoutEditStrategy;

    public static DialogueHistorySettings GetHistorySettings(NPC? npc, string? scriptSourcePath)
    {
        var resolver = ResolveProfile(npc, scriptSourcePath)?.HistorySettingsResolver;
        return resolver?.Invoke() ?? DialogueHistorySettings.Disabled;
    }

    public static bool AllowGameplayActions(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.AllowGameplayActionsResolver?.Invoke() == true;

    public static string GetDialoguePanelTexturePath(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.DialoguePanelTexturePath
            ?? DialogueAssetPaths.DialoguePanel;

    public static bool UseCenterStretchPanel(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.UseCenterStretchPanel == true;

    public static Vector2 GetLegacyAvatarScale2D(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.LegacyAvatarScale2D ?? Vector2.One;

    public static Vector2 GetLegacyAvatarOffsetPixels(NPC? npc, string? scriptSourcePath)
        => ResolveProfile(npc, scriptSourcePath)?.LegacyAvatarOffsetPixels ?? Vector2.Zero;

    public static DialogueAvatarStyle? ResolveAvatarStyle(NPC? npc, string? scriptSourcePath, string? avatarKey, string? fallbackAvatarKey)
    {
        var profile = ResolveProfile(npc, scriptSourcePath);
        var resolver = profile?.AvatarStyleResolver;
        if (resolver == null)
            return null;

        return resolver(avatarKey) ?? resolver(fallbackAvatarKey) ?? resolver(null);
    }

    public static string ResolveAvatarId(NPC? npc, string? scriptSourcePath, string? avatarId, string? fallbackAvatarId)
    {
        var profile = ResolveProfile(npc, scriptSourcePath);
        if (profile == null)
            return avatarId ?? fallbackAvatarId ?? string.Empty;

        if (TryResolveExpressionKey(profile, avatarId, out string resolved))
            return resolved;

        if (!string.IsNullOrWhiteSpace(avatarId) && avatarId.Contains('/'))
            return avatarId;

        if (TryResolveExpressionKey(profile, fallbackAvatarId, out string fallbackResolved))
            return fallbackResolved;

        if (!string.IsNullOrWhiteSpace(fallbackAvatarId) && fallbackAvatarId.Contains('/'))
            return fallbackAvatarId;

        return profile.DefaultAvatarPath;
    }

    private static bool TryResolveExpressionKey(DialoguePortraitProfile profile, string? avatarKey, out string avatarId)
    {
        avatarId = string.Empty;

        if (string.IsNullOrWhiteSpace(avatarKey))
            return false;

        if (avatarKey.Contains('/'))
            return false;

        if (profile == null || string.IsNullOrWhiteSpace(profile.ExpressionRoot))
            return false;

        string normalizedKey = NormalizeExpressionKey(avatarKey);
        string candidate = $"{profile.ExpressionRoot}/{normalizedKey}";
        if (!ModContent.HasAsset(candidate) && !ModContent.HasAsset(candidate + "_0"))
            return false;

        avatarId = candidate;
        return true;
    }

    private static string NormalizeExpressionKey(string key)
    {
        key = key.Trim();
        if (key.Length == 0)
            return key;

        bool allLetters = true;
        bool allLower = true;
        for (int i = 0; i < key.Length; i++)
        {
            char c = key[i];
            if (!char.IsLetter(c))
            {
                allLetters = false;
                break;
            }
            if (!char.IsLower(c))
            {
                allLower = false;
            }
        }

        if (!allLetters || !allLower)
            return key;

        if (key.Length == 1)
            return char.ToUpperInvariant(key[0]).ToString();

        return char.ToUpperInvariant(key[0]) + key[1..];
    }
}

using Luxcinder.Content.NPCs.Siay;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.NPCChat2.UI.Portraits;

public static class PortraitResolver
{
    private const string SiayDialogueFolderMarker = "/Content/NPCs/Siay/Dialogues/";

    public const string SiayDefaultAvatarPath = "Luxcinder/Content/NPCs/Siay/SiayPortrait";
    public const string SiayExpressionRoot = "Luxcinder/Content/NPCs/Siay/Expression";
    public const string SiayDhkTexturePath = "Luxcinder/Content/NPCs/Siay/DHK";

    public const float SiayHeaderOffsetY = 30f;
    public const float SiayNameplateOffsetX = 20f;

    public static bool IsSiay(NPC npc)
    {
        return npc != null && npc.type == ModContent.NPCType<Siay>();
    }

    public static bool IsSiayDialogue(NPC npc, string scriptSourcePath)
    {
        if (IsSiay(npc))
            return true;

        if (string.IsNullOrWhiteSpace(scriptSourcePath))
            return false;

        string normalized = scriptSourcePath.Replace('\\', '/');
        normalized = "/" + normalized.TrimStart('/');
        return normalized.Contains(SiayDialogueFolderMarker, StringComparison.OrdinalIgnoreCase);
    }

    public static float GetHeaderOffsetY(NPC npc, string scriptSourcePath)
    {
        return IsSiayDialogue(npc, scriptSourcePath) ? SiayHeaderOffsetY : 0f;
    }

    public static float GetNameplateOffsetX(NPC npc, string scriptSourcePath)
    {
        return IsSiayDialogue(npc, scriptSourcePath) ? SiayNameplateOffsetX : 0f;
    }

    public static string ResolveAvatarId(NPC npc, string scriptSourcePath, string avatarId, string fallbackAvatarId)
    {
        if (!IsSiayDialogue(npc, scriptSourcePath))
            return avatarId ?? fallbackAvatarId;

        if (TryResolveSiayAvatarKey(avatarId, out string resolved))
            return resolved;

        if (!string.IsNullOrWhiteSpace(avatarId) && avatarId.Contains('/'))
            return avatarId;

        if (TryResolveSiayAvatarKey(fallbackAvatarId, out string fallbackResolved))
            return fallbackResolved;

        if (!string.IsNullOrWhiteSpace(fallbackAvatarId) && fallbackAvatarId.Contains('/'))
            return fallbackAvatarId;

        return SiayDefaultAvatarPath;
    }

    private static bool TryResolveSiayAvatarKey(string avatarKey, out string avatarId)
    {
        avatarId = null;

        if (string.IsNullOrWhiteSpace(avatarKey))
            return false;

        if (avatarKey.Contains('/'))
            return false;

        string normalizedKey = NormalizeExpressionKey(avatarKey);
        string candidate = $"{SiayExpressionRoot}/{normalizedKey}";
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

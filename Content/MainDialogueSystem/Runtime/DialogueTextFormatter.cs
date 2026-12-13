using System;
using Luxcinder.Common.Systems;
using Terraria;
using Terraria.Localization;

namespace Luxcinder.Content.MainDialogueSystem.Runtime;

internal static class DialogueTextFormatter
{
    private const string PlayerNameFallbackKey = "Mods.Luxcinder.NPCChat2.PlayerNameFallback";
    private const string PlayerNameToken = "【玩家名称】";

    public static string FormatForDisplay(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        // 仅做极小替换：保持脚本语言“无状态”，避免引入复杂的变量系统。
        if (text.Contains(PlayerNameToken))
        {
            string replacement = GetPlayerDisplayName();
            text = text.Replace(PlayerNameToken, replacement);
        }

        return text;
    }

    private static string GetPlayerDisplayName()
    {
        var p = Main.LocalPlayer;
        if (p != null && !string.IsNullOrWhiteSpace(p.name))
            return p.name;

        string fallback = Language.GetTextValue(PlayerNameFallbackKey);
        if (string.IsNullOrWhiteSpace(fallback) || string.Equals(fallback, PlayerNameFallbackKey, StringComparison.Ordinal))
            fallback = LuxcinderLanguageSystem.CultureName.StartsWith("zh") ? "玩家" : "Player";

        return fallback;
    }
}

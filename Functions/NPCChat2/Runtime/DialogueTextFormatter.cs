using Terraria;

namespace Luxcinder.Functions.NPCChat2.Runtime;

internal static class DialogueTextFormatter
{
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
        if (p == null)
            return "玩家";
        return string.IsNullOrWhiteSpace(p.name) ? "玩家" : p.name;
    }
}

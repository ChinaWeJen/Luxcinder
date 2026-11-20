using System;
using Terraria;

namespace Luxcinder.Content.DialogueSystem.RaniaDialogue;

public static class RaniaDialogueService
{
    public static bool IsRaniaDialogueScript(string scriptPath)
    {
        if (string.IsNullOrWhiteSpace(scriptPath))
            return false;

        string normalized = scriptPath.Replace('\\', '/').TrimStart('/');
        return normalized.StartsWith(RaniaStoryFlow.DialoguePath, StringComparison.OrdinalIgnoreCase);
    }

    public static string GetDialogueScriptPath(Player player = null)
        => RaniaDialogueSelector.GetDialogueScriptPath(player);

    public static void OnDialogueCompleted(string scriptPath)
        => RaniaStoryFlow.OnDialogueCompleted(scriptPath);
}

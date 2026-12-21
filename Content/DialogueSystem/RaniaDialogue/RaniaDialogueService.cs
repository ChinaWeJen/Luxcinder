using System;
using Luxcinder.Content.Achievements;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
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
        => RaniaDialogueSelector.GetDialogueScriptPath(player, turnedInBooks: false);

    internal static string PrepareDialogue(Player player)
    {
        LuxAchievementProgress.OnRaniaDialogue(player);
        bool turnedInBooks = RaniaHelpBooksTurnIn.TryAutoTurnInAndMaybeComplete(player, out _);
        return RaniaDialogueSelector.GetDialogueScriptPath(player, turnedInBooks);
    }

    public static void OnDialogueCompleted(string scriptPath)
        => RaniaStoryFlow.OnDialogueCompleted(scriptPath);
}

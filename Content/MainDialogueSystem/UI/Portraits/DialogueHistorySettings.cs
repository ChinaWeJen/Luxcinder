namespace Luxcinder.Content.MainDialogueSystem.UI.Portraits;

public readonly record struct DialogueHistorySettings(bool Enabled, int MaxCount, float BoxSpacing)
{
    public static DialogueHistorySettings Disabled => new(false, 1, 10f);
}

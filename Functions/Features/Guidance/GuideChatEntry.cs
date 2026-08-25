using Terraria.Localization;

namespace Luxcinder.Functions.Features.Guidance;

public enum GuideChatSpeaker
{
    UnknownGuide,
    Player,
    Guide,
}

public sealed class GuideChatEntry
{
    public GuideChatEntry(string dialogueId, GuideChatSpeaker speaker, string text)
    {
        DialogueId = dialogueId ?? string.Empty;
        Speaker = speaker;
        Text = text ?? string.Empty;
    }

    public string DialogueId { get; }
    public GuideChatSpeaker Speaker { get; }
    public string Text { get; }

    public string GetSpeakerName() => Speaker switch
    {
        GuideChatSpeaker.Player => Language.GetTextValue("Mods.Luxcinder.Guidance.Chat.Player"),
        GuideChatSpeaker.Guide => Language.GetTextValue("Mods.Luxcinder.Guidance.Name"),
        _ => Language.GetTextValue("Mods.Luxcinder.Guidance.Chat.UnknownGuide"),
    };
}

using Terraria.Localization;

namespace Luxcinder.Functions.Features.GloomMessenger;

public enum GloomMessengerChatSpeaker
{
    UnknownGloomMessenger,
    Player,
    GloomMessenger,
}

public sealed class GloomMessengerChatEntry
{
    public GloomMessengerChatEntry(string dialogueId, GloomMessengerChatSpeaker speaker, string text)
    {
        DialogueId = dialogueId ?? string.Empty;
        Speaker = speaker;
        Text = text ?? string.Empty;
    }

    public string DialogueId { get; }
    public GloomMessengerChatSpeaker Speaker { get; }
    public string Text { get; }

    public string GetSpeakerName() => Speaker switch
    {
        GloomMessengerChatSpeaker.Player => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Chat.Player"),
        GloomMessengerChatSpeaker.GloomMessenger => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Name"),
        _ => Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Chat.UnknownGloomMessenger"),
    };
}

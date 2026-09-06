using System.Collections.Generic;

namespace Luxcinder.Functions.Features.GloomMessenger.Story;

internal sealed class GloomMessengerStoryDialogue
{
    public GloomMessengerStoryDialogue(string id, string openingText, IReadOnlyList<GloomMessengerStoryOption> options)
    {
        Id = id;
        OpeningText = openingText;
        Options = options;
    }

    public string Id { get; }
    public string OpeningText { get; }
    public IReadOnlyList<GloomMessengerStoryOption> Options { get; }
}

internal sealed class GloomMessengerStoryOption
{
    public GloomMessengerStoryOption(string playerText, string messengerReply)
    {
        PlayerText = playerText;
        MessengerReply = messengerReply;
    }

    public string PlayerText { get; }
    public string MessengerReply { get; }
}

internal sealed class GloomMessengerStoryDialogueSession
{
    public GloomMessengerStoryDialogueSession(GloomMessengerStoryDialogue dialogue)
    {
        Dialogue = dialogue;
    }

    public GloomMessengerStoryDialogue Dialogue { get; }
    public bool IsAwaitingChoice { get; private set; } = true;

    public GloomMessengerStoryOption SelectOption(int index)
    {
        if (!IsAwaitingChoice || index < 0 || index >= Dialogue.Options.Count)
            return null;

        IsAwaitingChoice = false;
        return Dialogue.Options[index];
    }
}

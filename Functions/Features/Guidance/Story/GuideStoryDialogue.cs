using System.Collections.Generic;

namespace Luxcinder.Functions.Features.Guidance.Story;

internal sealed class GuideStoryDialogue
{
    public GuideStoryDialogue(string id, string openingText, IReadOnlyList<GuideStoryOption> options)
    {
        Id = id;
        OpeningText = openingText;
        Options = options;
    }

    public string Id { get; }
    public string OpeningText { get; }
    public IReadOnlyList<GuideStoryOption> Options { get; }
}

internal sealed class GuideStoryOption
{
    public GuideStoryOption(string playerText, string guideReply)
    {
        PlayerText = playerText;
        GuideReply = guideReply;
    }

    public string PlayerText { get; }
    public string GuideReply { get; }
}

internal sealed class GuideStoryDialogueSession
{
    public GuideStoryDialogueSession(GuideStoryDialogue dialogue)
    {
        Dialogue = dialogue;
    }

    public GuideStoryDialogue Dialogue { get; }
    public bool IsAwaitingChoice { get; private set; } = true;

    public GuideStoryOption SelectOption(int index)
    {
        if (!IsAwaitingChoice || index < 0 || index >= Dialogue.Options.Count)
            return null;

        IsAwaitingChoice = false;
        return Dialogue.Options[index];
    }
}

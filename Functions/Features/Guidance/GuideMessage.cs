namespace Luxcinder.Functions.Features.Guidance;

public sealed class GuideMessage
{
    public GuideMessage(string id, string title, string body, bool recordInChat = true)
    {
        Id = id;
        Title = title;
        Body = body;
        RecordInChat = recordInChat;
    }

    public string Id { get; }
    public string Title { get; }
    public string Body { get; }
    public bool RecordInChat { get; }

    public GuideMessage AsReplay() => new(Id, Title, Body, recordInChat: false);
}

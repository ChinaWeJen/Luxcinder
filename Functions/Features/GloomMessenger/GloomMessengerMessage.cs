namespace Luxcinder.Functions.Features.GloomMessenger;

public sealed class GloomMessengerMessage
{
    public GloomMessengerMessage(string id, string title, string body, bool recordInChat = true)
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

    public GloomMessengerMessage AsReplay() => new(Id, Title, Body, recordInChat: false);
}

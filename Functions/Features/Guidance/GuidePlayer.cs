using System.Collections.Generic;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.Features.Guidance;

public sealed class GuidePlayer : ModPlayer
{
    private const string SeenMessageIdsKey = "seenGuideMessages";
    private const string ChatHistoryKey = "guideChatHistoryV2";
    private const string LegacyHistoryKey = "guideHistory";
    private const string RevivedKey = "guideRevived";
    private const int MaxChatEntries = 256;
    private readonly HashSet<string> _seenMessageIds = new(System.StringComparer.Ordinal);
    private readonly List<GuideChatEntry> _chatHistory = new();

    public IReadOnlyList<GuideChatEntry> ChatHistory => _chatHistory;
    public bool IsGuideRevived { get; private set; }

    public bool HasSeen(string messageId) =>
        !string.IsNullOrWhiteSpace(messageId) && _seenMessageIds.Contains(messageId);

    public void MarkSeen(string messageId)
    {
        if (!string.IsNullOrWhiteSpace(messageId))
            _seenMessageIds.Add(messageId);
    }

    public void AddChatEntry(string dialogueId, GuideChatSpeaker speaker, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        _chatHistory.Add(new GuideChatEntry(dialogueId, speaker, text));
        if (_chatHistory.Count > MaxChatEntries)
            _chatHistory.RemoveRange(0, _chatHistory.Count - MaxChatEntries);
    }

    internal bool TryReviveGuide()
    {
        if (IsGuideRevived)
            return false;

        ActivateGuide();
        return true;
    }

    internal void DebugAddGuide() => ActivateGuide();

    internal void DebugRemoveGuide()
    {
        IsGuideRevived = false;
        GuideSystem.DebugReset();
    }

    internal void DebugResetGuide()
    {
        DebugRemoveGuide();
        _seenMessageIds.Clear();
        _chatHistory.Clear();
    }

    private void ActivateGuide()
    {
        IsGuideRevived = true;
        GuideSystem.BeginActivation();
    }

    public override void SaveData(TagCompound tag)
    {
        if (IsGuideRevived)
            tag[RevivedKey] = true;

        if (_seenMessageIds.Count > 0)
            tag[SeenMessageIdsKey] = new List<string>(_seenMessageIds);

        if (_chatHistory.Count > 0)
        {
            List<TagCompound> entries = new(_chatHistory.Count);
            foreach (GuideChatEntry entry in _chatHistory)
            {
                entries.Add(new TagCompound
                {
                    ["id"] = entry.DialogueId,
                    ["speaker"] = (int)entry.Speaker,
                    ["text"] = entry.Text,
                });
            }
            tag[ChatHistoryKey] = entries;
        }

    }

    public override void LoadData(TagCompound tag)
    {
        IsGuideRevived = tag.ContainsKey(RevivedKey);
        _seenMessageIds.Clear();
        _chatHistory.Clear();
        if (tag.ContainsKey(SeenMessageIdsKey))
        {
            foreach (string messageId in tag.GetList<string>(SeenMessageIdsKey))
                MarkSeen(messageId);
        }

        if (tag.ContainsKey(ChatHistoryKey))
        {
            foreach (TagCompound entry in tag.GetList<TagCompound>(ChatHistoryKey))
            {
                int speakerValue = entry.GetInt("speaker");
                GuideChatSpeaker speaker = System.Enum.IsDefined(typeof(GuideChatSpeaker), speakerValue)
                    ? (GuideChatSpeaker)speakerValue
                    : GuideChatSpeaker.UnknownGuide;
                AddChatEntry(entry.GetString("id"), speaker, entry.GetString("text"));
            }
            return;
        }

        if (tag.ContainsKey(LegacyHistoryKey))
        {
            foreach (TagCompound entry in tag.GetList<TagCompound>(LegacyHistoryKey))
                AddChatEntry(entry.GetString("id"), GuideChatSpeaker.UnknownGuide, entry.GetString("body"));
        }
    }
}

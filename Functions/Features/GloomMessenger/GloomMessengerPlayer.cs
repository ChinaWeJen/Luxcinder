using System.Collections.Generic;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Functions.Features.GloomMessenger;

[LegacyName("GuidePlayer")]
[LegacyName("bQ")]
public sealed class GloomMessengerPlayer : ModPlayer
{
    private const string SeenMessageIdsKey = "seenGloomMessengerMessages";
    private const string ChatHistoryKey = "gloomMessengerChatHistoryV2";
    private const string RevivedKey = "gloomMessengerRevived";
    private const string LegacySeenMessageIdsKey = "seenGuideMessages";
    private const string LegacyChatHistoryV2Key = "guideChatHistoryV2";
    private const string LegacyChatHistoryKey = "guideHistory";
    private const string LegacyRevivedKey = "guideRevived";
    private const string LegacyIntroductionId = "guide.introduction";
    private const string IntroductionId = "gloom_messenger.introduction";
    private const int MaxChatEntries = 256;
    private readonly HashSet<string> _seenMessageIds = new(System.StringComparer.Ordinal);
    private readonly List<GloomMessengerChatEntry> _chatHistory = new();

    public IReadOnlyList<GloomMessengerChatEntry> ChatHistory => _chatHistory;
    public bool IsGloomMessengerRevived { get; private set; }

    public bool HasSeen(string messageId) =>
        !string.IsNullOrWhiteSpace(messageId) && _seenMessageIds.Contains(messageId);

    public void MarkSeen(string messageId)
    {
        if (!string.IsNullOrWhiteSpace(messageId))
            _seenMessageIds.Add(messageId);
    }

    public void AddChatEntry(string dialogueId, GloomMessengerChatSpeaker speaker, string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        _chatHistory.Add(new GloomMessengerChatEntry(dialogueId, speaker, text));
        if (_chatHistory.Count > MaxChatEntries)
            _chatHistory.RemoveRange(0, _chatHistory.Count - MaxChatEntries);
    }

    internal bool TryReviveGloomMessenger()
    {
        if (IsGloomMessengerRevived)
            return false;

        ActivateGloomMessenger();
        return true;
    }

    internal void DebugAddGloomMessenger() => ActivateGloomMessenger();

    internal void DebugRemoveGloomMessenger()
    {
        IsGloomMessengerRevived = false;
        GloomMessengerSystem.DebugReset();
    }

    internal void DebugResetGloomMessenger()
    {
        DebugRemoveGloomMessenger();
        _seenMessageIds.Clear();
        _chatHistory.Clear();
    }

    private void ActivateGloomMessenger()
    {
        IsGloomMessengerRevived = true;
        GloomMessengerSystem.BeginActivation();
    }

    public override void SaveData(TagCompound tag)
    {
        if (IsGloomMessengerRevived)
            tag[RevivedKey] = true;

        if (_seenMessageIds.Count > 0)
            tag[SeenMessageIdsKey] = new List<string>(_seenMessageIds);

        if (_chatHistory.Count > 0)
        {
            List<TagCompound> entries = new(_chatHistory.Count);
            foreach (GloomMessengerChatEntry entry in _chatHistory)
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
        IsGloomMessengerRevived = tag.ContainsKey(RevivedKey) || tag.ContainsKey(LegacyRevivedKey);
        _seenMessageIds.Clear();
        _chatHistory.Clear();
        string seenKey = tag.ContainsKey(SeenMessageIdsKey)
            ? SeenMessageIdsKey
            : LegacySeenMessageIdsKey;
        if (tag.ContainsKey(seenKey))
        {
            foreach (string messageId in tag.GetList<string>(seenKey))
                MarkSeen(NormalizeDialogueId(messageId));
        }

        string chatHistoryKey = tag.ContainsKey(ChatHistoryKey)
            ? ChatHistoryKey
            : LegacyChatHistoryV2Key;
        if (tag.ContainsKey(chatHistoryKey))
        {
            foreach (TagCompound entry in tag.GetList<TagCompound>(chatHistoryKey))
            {
                int speakerValue = entry.GetInt("speaker");
                GloomMessengerChatSpeaker speaker = System.Enum.IsDefined(typeof(GloomMessengerChatSpeaker), speakerValue)
                    ? (GloomMessengerChatSpeaker)speakerValue
                    : GloomMessengerChatSpeaker.UnknownGloomMessenger;
                AddChatEntry(NormalizeDialogueId(entry.GetString("id")), speaker, entry.GetString("text"));
            }
            return;
        }

        if (tag.ContainsKey(LegacyChatHistoryKey))
        {
            foreach (TagCompound entry in tag.GetList<TagCompound>(LegacyChatHistoryKey))
                AddChatEntry(NormalizeDialogueId(entry.GetString("id")), GloomMessengerChatSpeaker.UnknownGloomMessenger, entry.GetString("body"));
        }
    }

    private static string NormalizeDialogueId(string dialogueId)
    {
        if (dialogueId == LegacyIntroductionId)
            return IntroductionId;
        if (dialogueId?.StartsWith(LegacyIntroductionId + ".", System.StringComparison.Ordinal) == true)
            return IntroductionId + dialogueId[LegacyIntroductionId.Length..];
        return dialogueId;
    }
}

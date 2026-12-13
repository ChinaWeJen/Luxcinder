using Luxcinder.Functions.Features.GloomMessenger.UI;
using Luxcinder.Common.Systems;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.VFXLibrary.UIsEffect.Animation;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using ReLogic.Graphics;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.GloomMessenger;

internal sealed partial class GloomMessengerSystem
{
    private const float RecordPanelHeight = 384f;
    private const int RecordHeaderHeight = 84;
    private const float ChatLineHeight = 19f;
    private const float ChatEntrySpacing = 8f;
    private const float TaskRowHeight = 72f;
    private const int TaskGroupHeight = 26;
    private const float RecordScrollStep = 48f;

    private static GloomMessengerPage _recordPanelMode;
    private static GloomMessengerPage _recordPanelVisualMode;
    private static float _recordScroll;
    private static readonly float[] PageScroll = new float[GloomMessengerMenuLayout.Count + 1];
    private static GloomMessengerPage _lastPage;
    private static bool _visitedMemories;
    private static float _tabFade = 1f;
    private static float _tabMarker;

    private static float? _scrollGrab;
    private static bool _completedExpanded;
    private static string _expandedMission;
    private static string _trackedMissionId;
    private static Mission _trackedMission;

    private static bool _scrollToRecordEnd;
    private static readonly List<IReadOnlyList<string>> ChatLayoutLines = new();
    private static int _chatLayoutSignature;
    private static int _chatLayoutWidth;
    private static string _chatLayoutCulture = string.Empty;
    private static float _chatLayoutContentHeight;

    internal static void CloseRecordPanel()
    {
        if (_recordPanelMode == GloomMessengerPage.None)
            return;

        PageScroll[(int)_recordPanelMode] = _recordScroll;
        _recordPanelMode = GloomMessengerPage.None;
        if (PanelEntrance.IsActive && PanelEntrance.Progress < .60f)
            _recordPanelProgress = 0f;
        PanelEntrance.Reset();
        _scrollGrab = null;
        _functionPanelDragging = false;
        _scrollToRecordEnd = false;
        SoundEngine.PlaySound(SoundID.MenuTick with { Volume = 0.5f });
    }

    private static void OpenRecordPanel(GloomMessengerPage page, GloomMessengerSelection selection = default)
    {
        if (_recordPanelMode == page)
            return;

        bool switching = _recordPanelMode != GloomMessengerPage.None;
        if (switching)
            PageScroll[(int)_recordPanelMode] = _recordScroll;
        PanelEntrance.Reset();
        _recordPanelMode = page;
        _recordPanelVisualMode = page;
        _lastPage = page;
        if (!switching)
            _tabMarker = (int)page - 1;
        _recordScroll = PageScroll[(int)page];
        _scrollGrab = null;
        _scrollToRecordEnd = page == GloomMessengerPage.Memories && !_visitedMemories;
        _tabFade = switching && selection.Page == GloomMessengerPage.None ? 0f : 1f;
        if (selection.Page != GloomMessengerPage.None && Menu.Shader != null)
        {
            _recordPanelProgress = 1f;
            PanelEntrance.Start(selection);
        }
        Collapse();
        if (page == GloomMessengerPage.Construction)
            GloomMessengerConstructionPanel.Open();

        SoundEngine.PlaySound(page switch
        {
            GloomMessengerPage.FatePerception => FatePerceptionSound,
            GloomMessengerPage.Construction => ConstructionSound,
            _ => SoundID.MenuTick with { Volume = 0.5f },
        });
    }

    private static Rectangle GetRecordHeaderBounds(Rectangle recordBounds) => new(
        recordBounds.X, recordBounds.Y, recordBounds.Width, 44);

    private static Rectangle GetTabBounds(Rectangle panel, int index)
    {
        Rectangle viewport = GetRecordViewport(panel);
        int left = viewport.Left + viewport.Width * index / GloomMessengerMenuLayout.Count;
        int right = viewport.Left + viewport.Width * (index + 1) / GloomMessengerMenuLayout.Count;
        return new Rectangle(left, panel.Y + 48, Math.Max(1, right - left - 5), 28);
    }

    private static bool HandleRecordTabs(Rectangle panel, Vector2 mouse)
    {
        Point point = mouse.ToPoint();
        for (int i = 0; i < GloomMessengerMenuLayout.Count; i++)
        {
            if (!GetTabBounds(panel, i).Contains(point))
                continue;
            OpenRecordPanel(GloomMessengerMenu.PageAt(i));
            return true;
        }
        return false;
    }

    private static Rectangle GetRecordPanelVisualBounds(Rectangle bounds, out float opacity)
    {
        if (PanelEntrance.IsActive)
        {
            opacity = 1f;
            return bounds;
        }

        float hiddenX = bounds.X - PanelSlidePixels;
        UISlideFadeSample sample = _recordPanelMode != GloomMessengerPage.None
            ? UISlideFadeTransition.Enter(hiddenX, bounds.X, _recordPanelProgress)
            : UISlideFadeTransition.Exit(bounds.X, hiddenX, 1f - _recordPanelProgress);
        opacity = sample.Opacity;
        return new Rectangle((int)MathF.Round(sample.Position), bounds.Y, bounds.Width, bounds.Height);
    }

    private static void DrawRecordPanel(SpriteBatch spriteBatch, Rectangle bounds, float opacity, Vector2 mouse,
        float titleReveal = 1f, float contentReveal = 1f)
    {
        DrawPanelFrame(spriteBatch, _panelFrame.Value, bounds, Color.White * opacity);
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        Rectangle viewport = GetRecordViewport(bounds);
        int count = _recordPanelVisualMode switch
        {
            GloomMessengerPage.Construction => GloomMessengerConstructionPanel.Count,
            GloomMessengerPage.FatePerception => GetRecordedMissions().Count,
            _ => Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().ChatHistory.Count,
        };
        string countText = Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records.Count", count);
        float titleOpacity = titleReveal * opacity;
        Vector2 countSize = font.MeasureString(countText) * 0.66f;
        float countX = viewport.Right - countSize.X;
        string title = FitSingleLine(font, GloomMessengerMenu.PageLabel(_recordPanelVisualMode), countX - viewport.X - 10, .9f);
        Utils.DrawBorderStringFourWay(spriteBatch, font, title,
            viewport.X, bounds.Y + PanelContentTop,
            new Color(226, 217, 255) * titleOpacity, Color.Black * (0.7f * titleOpacity), Vector2.Zero, 0.9f);
        Utils.DrawBorderStringFourWay(spriteBatch, font, countText,
            countX,
            bounds.Y + PanelContentTop + 4f,
            new Color(164, 157, 184) * titleOpacity, Color.Black * (0.65f * titleOpacity), Vector2.Zero, 0.66f);
        DrawRecordTabs(spriteBatch, font, bounds, mouse, titleOpacity);
        opacity *= contentReveal;
        if (opacity <= .002f)
            return;

        spriteBatch.Draw(TextureAssets.MagicPixel.Value,
            new Rectangle(viewport.X, viewport.Y - 8, viewport.Width, 1),
            new Color(116, 101, 137) * (0.5f * opacity));

        if (_recordPanelVisualMode == GloomMessengerPage.Construction)
        {
            GloomMessengerConstructionPanel.Draw(spriteBatch, viewport, font, opacity, mouse, GetUiScale());
            return;
        }

        Rectangle scrollViewport = GetReadingViewport(bounds);
        float maxScroll = _recordPanelVisualMode == GloomMessengerPage.FatePerception
            ? DrawTaskRecords(spriteBatch, scrollViewport, font, opacity, mouse)
            : DrawChatRecords(spriteBatch, scrollViewport, font, opacity);
        DrawRecordScrollbar(spriteBatch, scrollViewport, maxScroll, opacity);
        if (_recordPanelVisualMode == GloomMessengerPage.Memories && maxScroll - _recordScroll > .5f)
            DrawRecordButton(spriteBatch, font, GetLatestBounds(bounds),
                Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records.Latest"), mouse, opacity, false);
        UIEdgeFadeEffect.DrawVertical(spriteBatch, scrollViewport, new Color(65, 49, 76), 12f, 0.27f * opacity);
    }

    private static void DrawRecordTabs(SpriteBatch batch, DynamicSpriteFont font, Rectangle panel, Vector2 mouse, float opacity)
    {
        for (int i = 0; i < GloomMessengerMenuLayout.Count; i++)
        {
            GloomMessengerPage page = GloomMessengerMenu.PageAt(i);
            Rectangle bounds = GetTabBounds(panel, i);
            bool selected = _recordPanelVisualMode == page;
            DrawRecordButton(batch, font, bounds, GloomMessengerMenu.PageLabel(page), mouse, opacity, selected);
        }
        int from = Math.Clamp((int)MathF.Floor(_tabMarker), 0, GloomMessengerMenuLayout.Count - 1);
        int to = Math.Min(from + 1, GloomMessengerMenuLayout.Count - 1);
        Rectangle a = GetTabBounds(panel, from);
        Rectangle b = GetTabBounds(panel, to);
        float t = Math.Clamp(_tabMarker - from, 0f, 1f);
        int x = (int)MathF.Round(MathHelper.Lerp(a.X, b.X, t));
        int width = (int)MathF.Round(MathHelper.Lerp(a.Width, b.Width, t));
        Color accent = Color.Lerp(GloomMessengerMenu.Accent(GloomMessengerMenu.PageAt(from)),
            GloomMessengerMenu.Accent(GloomMessengerMenu.PageAt(to)), t);
        batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(x, a.Bottom - 2, width, 2), accent * opacity);
    }

    private static void DrawRecordButton(SpriteBatch batch, DynamicSpriteFont font, Rectangle bounds,
        string label, Vector2 mouse, float opacity, bool selected)
    {
        bool hovered = bounds.Contains(mouse.ToPoint());
        Color fill = hovered ? new Color(81, 66, 94) : selected ? new Color(65, 52, 78) : new Color(43, 37, 53);
        batch.Draw(TextureAssets.MagicPixel.Value, bounds, fill * (.84f * opacity));
        Vector2 size = font.MeasureString(label);
        float scale = Math.Min(.76f, Math.Max(1, bounds.Width - 8) / Math.Max(1f, size.X));
        Color text = hovered || selected ? Color.White : new Color(204, 198, 216);
        Utils.DrawBorderStringFourWay(batch, font, label, bounds.Center.X, bounds.Center.Y + 6f * scale,
            text * opacity, Color.Black * opacity, size * .5f, scale);
    }

    private static Rectangle GetReadingViewport(Rectangle panel)
    {
        Rectangle bounds = GetRecordViewport(panel);
        if (_recordPanelVisualMode == GloomMessengerPage.Memories)
            bounds.Height = Math.Max(1, bounds.Height - 30);
        return bounds;
    }

    private static Rectangle GetLatestBounds(Rectangle panel)
    {
        Rectangle bounds = GetRecordViewport(panel);
        int width = Math.Min(bounds.Width, 132);
        return new Rectangle(bounds.Right - width, bounds.Bottom - 25, width, 24);
    }

    private static float DrawChatRecords(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity)
    {
        IReadOnlyList<GloomMessengerChatEntry> entries = Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().ChatHistory;
        if (entries.Count == 0)
        {
            DrawRecordEmpty(spriteBatch, viewport, font, opacity,
                "Mods.Luxcinder.GloomMessenger.Records.MemoriesEmpty");
            _recordScroll = 0f;
            return 0f;
        }

        float contentHeight = GetChatContentHeight(font, entries, viewport.Width);
        float maxScroll = Math.Max(0f, contentHeight - viewport.Height);
        if (_scrollToRecordEnd)
        {
            _recordScroll = maxScroll;
            _scrollToRecordEnd = false;
            _visitedMemories = true;
        }
        _recordScroll = MathHelper.Clamp(_recordScroll, 0f, maxScroll);

        float y = viewport.Y - _recordScroll;
        int visibleIndex = 0;
        for (int entryIndex = 0; entryIndex < entries.Count; entryIndex++)
        {
            GloomMessengerChatEntry entry = entries[entryIndex];
            IReadOnlyList<string> lines = ChatLayoutLines[entryIndex];
            float groupGap = GetChatGroupGap(entries, entryIndex);
            float entryHeight = lines.Count * ChatLineHeight + ChatEntrySpacing + groupGap;
            if (y + entryHeight >= viewport.Top && y <= viewport.Bottom)
            {
                float reveal = UIStaggerAnimation.GetItemProgress(
                    _recordPanelProgress, Math.Min(visibleIndex, 6), 7, 0.045f);
                float entryOpacity = opacity * reveal;
                float x = viewport.X + 4f + (1f - reveal) * 10f;
                Color textColor = entry.Speaker == GloomMessengerChatSpeaker.Player
                    ? new Color(224, 225, 235)
                    : new Color(205, 185, 246);
                for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
                {
                    float lineY = y + groupGap + lineIndex * ChatLineHeight;
                    if (lineY < viewport.Top || lineY + ChatLineHeight > viewport.Bottom)
                        continue;
                    Utils.DrawBorderStringFourWay(spriteBatch, font, lines[lineIndex], x + (lineIndex == 0 ? 0f : 8f), lineY,
                        (lineIndex == 0 ? textColor : new Color(231, 227, 238)) * entryOpacity,
                        Color.Black * (0.62f * entryOpacity), Vector2.Zero, lineIndex == 0 ? 0.67f : 0.72f);
                }
                visibleIndex++;
            }
            y += entryHeight;
        }

        return maxScroll;
    }

    private readonly record struct TaskRow(MissionStatus Status, Mission Mission, int Top, int Height);

    private static List<TaskRow> GetTaskRows(int width, out int height)
    {
        var rows = new List<TaskRow>();
        height = 0;
        MissionStatus previous = MissionStatus.NotAccepted;
        foreach (Mission mission in GetRecordedMissions())
        {
            if (mission.Status != previous)
            {
                previous = mission.Status;
                rows.Add(new(previous, null, height, TaskGroupHeight));
                height += TaskGroupHeight;
            }
            if (mission.Status == MissionStatus.Completed && !_completedExpanded)
                continue;

            int rowHeight = (int)TaskRowHeight;
            if (_expandedMission == mission.Id)
            {
                int lines = GetTaskDescriptionLines(FontAssets.MouseText.Value, mission, width, true).Count;
                rowHeight = Math.Max(rowHeight, 44 + lines * 16);
            }
            rows.Add(new(mission.Status, mission, height, rowHeight));
            height += rowHeight;
        }
        return rows;
    }

    private static float DrawTaskRecords(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity, Vector2 mouse)
    {
        List<TaskRow> rows = GetTaskRows(viewport.Width, out int height);
        if (rows.Count == 0)
            DrawRecordEmpty(spriteBatch, viewport, font, opacity, "Mods.Luxcinder.GloomMessenger.Records.FatePerceptionEmpty");

        float maxScroll = Math.Max(0f, height - viewport.Height);
        _recordScroll = MathHelper.Clamp(_recordScroll, 0f, maxScroll);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        foreach (TaskRow row in rows)
        {
            Rectangle bounds = GetTaskRowBounds(viewport, row);
            Rectangle clipped = Rectangle.Intersect(bounds, viewport);
            if (clipped.Height <= 0)
                continue;

            Mission mission = row.Mission;
            Color statusColor = GetMissionStatusColor(row.Status);
            bool hovered = clipped.Contains(mouse.ToPoint());
            if (mission == null)
            {
                string label = row.Status == MissionStatus.CanComplete
                    ? Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records.ReadyToTurnIn")
                    : GetMissionStatusText(row.Status);
                if (row.Status == MissionStatus.Completed)
                {
                    label = (_completedExpanded ? "\u25BE " : "\u25B8 ") + label;
                    spriteBatch.Draw(pixel, clipped, new Color(69, 55, 83) * ((hovered ? .65f : .35f) * opacity));
                }
                DrawLine(label, bounds.Y + 2, statusColor, .72f);
                continue;
            }

            bool expanded = mission.Id == _expandedMission;
            bool tracked = mission.Id == _trackedMissionId;
            bool showPin = (expanded || tracked) && GloomMessengerTracker.CanTrack(mission);
            spriteBatch.Draw(pixel, clipped, new Color(82, 66, 100) * ((hovered || expanded ? .54f : .24f) * opacity));
            spriteBatch.Draw(pixel, new Rectangle(clipped.X, clipped.Y, 2, clipped.Height), statusColor * (.63f * opacity));
            DrawLine(FitSingleLine(font, (expanded ? "\u25BE " : "\u25B8 ") + (mission.Name?.Value ?? mission.Id),
                viewport.Width - (showPin ? 56 : 18), .78f), bounds.Y + 3, new Color(231, 227, 238), .78f);
            if (mission.Conditions.Count > 0 && mission.Status != MissionStatus.Completed)
                DrawLine(GloomMessengerTracker.PersonalProgressText(mission),
                    bounds.Y + 22, statusColor, .64f);

            Rectangle pin = GetTaskPinBounds(bounds);
            if (showPin && viewport.Contains(pin))
            {
                DrawRecordButton(spriteBatch, font, pin, tracked ? "\u25C6" : "\u25C7", mouse, opacity, tracked);
                if (pin.Contains(mouse.ToPoint()))
                    Main.instance.MouseText(Language.GetTextValue("Mods.Luxcinder.GloomMessenger.Records." +
                        (tracked ? "Untrack" : "Track")));
            }
            IReadOnlyList<string> lines = GetTaskDescriptionLines(font, mission, viewport.Width, expanded);
            for (int i = 0; i < lines.Count; i++)
                DrawLine(lines[i], bounds.Y + 40 + i * 16, new Color(191, 184, 202), .67f);

            void DrawLine(string line, int top, Color color, float scale)
            {
                if (top >= viewport.Top && top + 18 <= viewport.Bottom)
                    Utils.DrawBorderStringFourWay(spriteBatch, font, line, bounds.X + 8, top,
                        color * opacity, Color.Black * (.62f * opacity), Vector2.Zero, scale);
            }
        }

        return maxScroll;
    }

    private static Rectangle GetTaskRowBounds(Rectangle viewport, TaskRow row) =>
        new(viewport.X, viewport.Y + row.Top - (int)MathF.Round(_recordScroll), viewport.Width, row.Height);

    private static Rectangle GetTaskPinBounds(Rectangle row) => new(row.Right - 34, row.Y + 3, 30, 23);

    private static IReadOnlyList<string> GetTaskDescriptionLines(DynamicSpriteFont font, Mission mission, int width, bool expanded) =>
        WrapText(font, mission.Description?.Value ?? string.Empty, width - 18, .67f, expanded ? int.MaxValue : 2);

    private static void DrawRecordEmpty(SpriteBatch spriteBatch, Rectangle viewport,
        DynamicSpriteFont font, float opacity, string localizationKey)
    {
        string empty = Language.GetTextValue(localizationKey);
        Utils.DrawBorderStringFourWay(spriteBatch, font, empty, viewport.X + 4f, viewport.Y + 16f,
            new Color(174, 169, 188) * opacity,
            Color.Black * (0.62f * opacity), Vector2.Zero, 0.74f);
    }

    private static void DrawRecordScrollbar(SpriteBatch spriteBatch, Rectangle viewport,
        float maxScroll, float opacity)
    {
        if (maxScroll <= 0.5f)
            return;

        Rectangle track = GetScrollbarTrack(viewport);
        Rectangle thumb = GetScrollbarThumb(track, maxScroll);
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, track,
            new Color(72, 62, 84) * (0.55f * opacity));
        spriteBatch.Draw(TextureAssets.MagicPixel.Value, thumb,
            new Color(184, 164, 218) * (0.82f * opacity));
    }

    private static Rectangle GetScrollbarTrack(Rectangle viewport) => new(viewport.Right + 5, viewport.Y, 6, viewport.Height);

    private static Rectangle GetScrollbarThumb(Rectangle track, float maxScroll)
    {
        int height = Math.Clamp((int)(track.Height * track.Height / (track.Height + maxScroll)), Math.Min(22, track.Height), track.Height);
        int y = track.Y + (int)((track.Height - height) * Math.Clamp(_recordScroll / maxScroll, 0f, 1f));
        return new Rectangle(track.X, y, track.Width, height);
    }

    private static bool HandleRecordNavigation(Rectangle panel, Vector2 mouse, bool leftDown, bool leftPressed)
    {
        if (!leftDown)
        {
            _scrollGrab = null;
            return false;
        }
        if (!leftPressed && !_scrollGrab.HasValue)
            return false;

        Rectangle viewport = GetReadingViewport(panel);
        Point point = mouse.ToPoint();
        Rectangle track = GetScrollbarTrack(viewport);
        Rectangle hit = track;
        hit.Inflate(4, 0);
        bool memories = _recordPanelMode == GloomMessengerPage.Memories;
        if (_scrollGrab.HasValue || hit.Contains(point) || memories && GetLatestBounds(panel).Contains(point))
        {
            float maxScroll = GetRecordMaxScroll(viewport);
            if (maxScroll <= .5f)
            {
                _scrollGrab = null;
                return false;
            }
            if (!_scrollGrab.HasValue && !hit.Contains(point))
            {
                if (maxScroll - _recordScroll <= .5f)
                    return false;
                _recordScroll = maxScroll;
                _scrollToRecordEnd = false;
                return true;
            }
            Rectangle thumb = GetScrollbarThumb(track, maxScroll);
            _scrollGrab ??= point.Y >= thumb.Top && point.Y < thumb.Bottom ? mouse.Y - thumb.Y : thumb.Height * .5f;
            _recordScroll = maxScroll * MathHelper.Clamp((mouse.Y - track.Y - _scrollGrab.Value) /
                Math.Max(1, track.Height - thumb.Height), 0f, 1f);
            _scrollToRecordEnd = false;
            return true;
        }

        if (!memories && viewport.Contains(point))
        {
            foreach (TaskRow row in GetTaskRows(viewport.Width, out _))
            {
                Rectangle bounds = GetTaskRowBounds(viewport, row);
                if (!bounds.Contains(point))
                    continue;
                if (row.Mission != null)
                {
                    string id = row.Mission.Id;
                    Rectangle pin = GetTaskPinBounds(bounds);
                    if (GloomMessengerTracker.CanTrack(row.Mission) && (_expandedMission == id || _trackedMissionId == id) &&
                        viewport.Contains(pin) && pin.Contains(point))
                    {
                        _trackedMissionId = _trackedMissionId == id ? null : id;
                        Tracker.Reset();
                        PlayFocusSound();
                    }
                    else
                        _expandedMission = _expandedMission == id ? null : id;
                }
                else if (row.Status == MissionStatus.Completed)
                    _completedExpanded = !_completedExpanded;
                return true;
            }
        }
        return false;
    }

    private static float GetRecordMaxScroll(Rectangle viewport)
    {
        float height;
        if (_recordPanelVisualMode == GloomMessengerPage.FatePerception)
        {
            GetTaskRows(viewport.Width, out int taskHeight);
            height = taskHeight;
        }
        else
        {
            height = GetChatContentHeight(FontAssets.MouseText.Value,
                Main.LocalPlayer.GetModPlayer<GloomMessengerPlayer>().ChatHistory, viewport.Width);
        }
        return Math.Max(0f, height - viewport.Height);
    }

    private static void HandleRecordScroll(Rectangle bounds)
    {
        int wheel = PlayerInput.ScrollWheelDeltaForUI;
        if (wheel == 0)
            return;

        Rectangle viewport = GetReadingViewport(bounds);
        float maxScroll = GetRecordMaxScroll(viewport);
        _recordScroll = MathHelper.Clamp(
            _recordScroll + (wheel < 0 ? RecordScrollStep : -RecordScrollStep), 0f, maxScroll);
        _scrollToRecordEnd = false;
        PlayerInput.ScrollWheelDeltaForUI = 0;
    }

    private static Rectangle GetRecordViewport(Rectangle bounds)
    {
        int inset = GetPanelContentInset(bounds);
        return new Rectangle(bounds.X + inset, bounds.Y + RecordHeaderHeight,
            Math.Max(1, bounds.Width - inset * 2 - 12),
            Math.Max(1, bounds.Height - RecordHeaderHeight - PanelContentBottom));
    }

    private static float GetChatContentHeight(DynamicSpriteFont font,
        IReadOnlyList<GloomMessengerChatEntry> entries, float width)
    {
        int layoutWidth = Math.Max(1, (int)MathF.Round(width));
        string culture = LuxcinderLanguageSystem.CultureName;
        int signature = ComputeChatLayoutSignature(entries);
        if (_chatLayoutSignature == signature && _chatLayoutWidth == layoutWidth &&
            string.Equals(_chatLayoutCulture, culture, StringComparison.Ordinal))
            return _chatLayoutContentHeight;

        ChatLayoutLines.Clear();
        _chatLayoutContentHeight = 0f;
        for (int i = 0; i < entries.Count; i++)
        {
            var lines = new List<string> { entries[i].GetSpeakerName() };
            lines.AddRange(WrapText(font, entries[i].Text, width - 16f, 0.72f, int.MaxValue));
            ChatLayoutLines.Add(lines);
            _chatLayoutContentHeight += lines.Count * ChatLineHeight + ChatEntrySpacing + GetChatGroupGap(entries, i);
        }

        _chatLayoutSignature = signature;
        _chatLayoutWidth = layoutWidth;
        _chatLayoutCulture = culture;
        return _chatLayoutContentHeight;
    }

    private static float GetChatGroupGap(IReadOnlyList<GloomMessengerChatEntry> entries, int index) =>
        index > 0 && entries[index].DialogueId != entries[index - 1].DialogueId ? 10f : 0f;

    private static int ComputeChatLayoutSignature(IReadOnlyList<GloomMessengerChatEntry> entries)
    {
        HashCode hash = new();
        hash.Add(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            hash.Add(entries[i].Speaker);
            hash.Add(entries[i].DialogueId, StringComparer.Ordinal);
            hash.Add(entries[i].Text, StringComparer.Ordinal);
        }
        return hash.ToHashCode();
    }

    private static List<Mission> GetRecordedMissions()
    {
        List<Mission> missions = Main.LocalPlayer.GetModPlayer<MissionPlayer>().GetAllMissions()
            .Where(mission => mission != null && mission.Status != MissionStatus.NotAccepted &&
                mission.Status != MissionStatus.Rejected)
            .ToList();
        missions.Sort((left, right) =>
        {
            int status = GetMissionStatusWeight(left.Status).CompareTo(GetMissionStatusWeight(right.Status));
            return status != 0 ? status : string.CompareOrdinal(left.Id, right.Id);
        });
        return missions;
    }

    private static int GetMissionStatusWeight(MissionStatus status) => status switch
    {
        MissionStatus.CanComplete => 0,
        MissionStatus.InProgress => 1,
        MissionStatus.Completed => 2,
        _ => 3,
    };

    private static string GetMissionStatusText(MissionStatus status) => Language.GetTextValue(
        "Mods.Luxcinder.GloomMessenger.Records.Status." + status);

    private static Color GetMissionStatusColor(MissionStatus status) => status switch
    {
        MissionStatus.CanComplete => new Color(173, 226, 174),
        MissionStatus.Completed => new Color(157, 153, 168),
        _ => new Color(217, 205, 236),
    };
}

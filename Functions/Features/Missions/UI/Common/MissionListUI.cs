#nullable enable
using System;
using Luxcinder.Common.Systems;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Layout;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI.Chat;

namespace Luxcinder.Functions.Features.Missions.UI;

/// <summary>
/// 任务日志左侧“任务列表”：纯文字按钮 + 点击选中显示详情。
/// </summary>
public sealed class MissionListUI : LuxUIContainer
{
    private const float HeaderHeight = 26f;
    private const float ScrollStepPixelsPerNotch = 22f;
    private const float EmptyHintTextScale = 0.95f;

    private LuxUIText _title = null!;
    private LuxUIContainer _viewport = null!;
    private LuxUIVerticalAlign _list = null!;
    private LuxUIText _emptyHint = null!;

    private string? _selectedMissionId;
    private float _scrollOffset;
    private int _lastListHash;

    public Action<Mission?>? OnMissionSelected;

    public override void OnInitialize()
    {
        Width.Set(0, 1f);
        Height.Set(0, 1f);

        _title = new LuxUIText(Language.GetText("Mods.Luxcinder.MissionSystem.Journal.MissionListTitle"))
        {
            TextColor = Color.Gold,
            TextLayout = TextLayout.Block,
        };
        _title.Left.Set(6, 0f);
        _title.Top.Set(4, 0f);
        _title.Width.Set(-12, 1f);
        AddChild(_title);

        _viewport = new LuxUIContainer { OverflowHidden = true };
        _viewport.Left.Set(0, 0f);
        _viewport.Top.Set(HeaderHeight, 0f);
        _viewport.Width.Set(0, 1f);
        _viewport.Height.Set(-HeaderHeight, 1f);
        _viewport.OnScrollWheel += HandleScrollWheel;
        AddChild(_viewport);

        _list = new LuxUIVerticalAlign();
        _list.Width.Set(0, 1f);
        _list.Height.SetAuto(true);
        _viewport.AddChild(_list);

        _emptyHint = new LuxUIText("")
        {
            TextColor = Color.Silver,
            TextLayout = TextLayout.Inline,
            Visible = false,
        };
        _viewport.AddChild(_emptyHint);
    }

    public void SetSelectedMission(string? missionId)
    {
        _selectedMissionId = string.IsNullOrWhiteSpace(missionId) ? null : missionId;
        UpdateEntrySelection();
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        var missions = BuildSortedMissionList();
        int hash = ComputeListHash(missions);
        if (hash != _lastListHash)
        {
            _lastListHash = hash;
            Rebuild(missions);
        }

        ClampScroll();
    }

    private void Rebuild(List<Mission> missions)
    {
        _list.ClearChildren();
        _list.Visible = true;
        _emptyHint.Visible = false;

        if (missions.Count == 0)
        {
            const string emptyKey = "Mods.Luxcinder.MissionSystem.Journal.Empty";
            string fallbackEmpty = LuxcinderLanguageSystem.CultureName == "zh-Hans"
                ? "\u4f60\u8fd8\u6ca1\u6709\u9047\u5230\u90a3\u4e2a\u4eba\u4e48\uff1f"
                : "Haven't you met that person yet?";
            string emptyText = GetSafeText(emptyKey, fallbackEmpty);

            _list.Visible = false;
            SetCenteredInlineText(_emptyHint, emptyText, EmptyHintTextScale);
            _emptyHint.Visible = true;

            _scrollOffset = 0f;
            _list.Top.Set(0, 0f);
            return;
        }

        string? currentChapterId = null;
        foreach (var mission in missions)
        {
            if (!string.Equals(currentChapterId, mission.ChapterId, StringComparison.Ordinal))
            {
                currentChapterId = mission.ChapterId;
                _list.AddChild(new MissionChapterHeaderUI(
                    MissionRegistry.GetChapter(currentChapterId),
                    MissionRegistry.CalculateChapterProgress(currentChapterId, missions)));
            }

            var entry = new MissionListTextEntryUI(mission);
            entry.SetSelected(IsSelected(mission));
            entry.OnClicked += () =>
            {
                _selectedMissionId = mission?.Id;
                UpdateEntrySelection();
                OnMissionSelected?.Invoke(mission);
            };
            _list.AddChild(entry);
        }

        if (_selectedMissionId == null || missions.All(m => !IsSelected(m)))
        {
            var first =
                missions.FirstOrDefault(m => m.Status == MissionStatus.CanComplete || m.Status == MissionStatus.InProgress)
                ?? missions[0];
            _selectedMissionId = first?.Id;
            UpdateEntrySelection();
            OnMissionSelected?.Invoke(first);
        }

        _scrollOffset = 0f;
        _list.Top.Set(0, 0f);
    }

    private void UpdateEntrySelection()
    {
        foreach (var c in _list.Children)
        {
            if (c is MissionListTextEntryUI e)
                e.SetSelected(IsSelected(e.Mission));
        }
    }

    private bool IsSelected(Mission? mission)
        => mission != null && !string.IsNullOrWhiteSpace(mission.Id) && string.Equals(mission.Id, _selectedMissionId, StringComparison.Ordinal);

    private void HandleScrollWheel(LuxUIScrollWheelEvent evt, LuxUIContainer listeningElement)
    {
        int notch = evt.ScrollWheelValue / 120;
        if (notch == 0)
            return;

        _scrollOffset -= notch * ScrollStepPixelsPerNotch;
        ClampScroll();
    }

    private void ClampScroll()
    {
        float viewportHeight = _viewport.ResolvedInnerHeight;
        float listHeight = _list.ResolvedOuterHeight;
        float max = Math.Max(0f, listHeight - viewportHeight);

        _scrollOffset = MathHelper.Clamp(_scrollOffset, 0f, max);
        _list.Top.Set(-_scrollOffset, 0f);
    }

    private static List<Mission> BuildSortedMissionList()
    {
        var mp = Main.LocalPlayer?.GetModPlayer<MissionPlayer>();
        var missions = mp?.GetAllMissions()?.Where(m => m != null && !string.IsNullOrWhiteSpace(m.Id)).ToList()
                       ?? new List<Mission>();

        missions.Sort((a, b) =>
        {
            int chapterA = MissionRegistry.GetChapter(a.ChapterId)?.Order ?? int.MaxValue;
            int chapterB = MissionRegistry.GetChapter(b.ChapterId)?.Order ?? int.MaxValue;
            int cmp = chapterA.CompareTo(chapterB);
            if (cmp != 0) return cmp;

            cmp = a.OrderInChapter.CompareTo(b.OrderInChapter);
            if (cmp != 0) return cmp;

            return string.CompareOrdinal(a.Id, b.Id);
        });

        return missions;
    }

    private static int ComputeListHash(List<Mission> missions)
    {
        unchecked
        {
            int hash = LuxcinderLanguageSystem.CultureName.GetHashCode(StringComparison.Ordinal);
            for (int i = 0; i < missions.Count; i++)
            {
                hash = hash * 31 + (missions[i].Id?.GetHashCode(StringComparison.Ordinal) ?? 0);
                hash = hash * 31 + (int)missions[i].Status;
                hash = hash * 31 + (missions[i].ChapterId?.GetHashCode(StringComparison.Ordinal) ?? 0);
                hash = hash * 31 + missions[i].OrderInChapter;
            }
            return hash;
        }
    }

    private static string GetSafeText(string key, string fallback)
    {
        if (string.IsNullOrWhiteSpace(key))
            return fallback ?? string.Empty;

        string s = Language.GetTextValue(key);
        if (string.IsNullOrWhiteSpace(s) || string.Equals(s, key, StringComparison.Ordinal))
            return fallback ?? string.Empty;

        return s;
    }

    private static void SetCenteredInlineText(LuxUIText text, string value, float scale)
    {
        value ??= string.Empty;
        scale = Math.Max(0.1f, scale);

        text.SetText(value, scale, large: false);
        text.TextLayout = TextLayout.Inline;

        Vector2 size = ChatManager.GetStringSize(FontAssets.MouseText.Value, value, Vector2.One) * scale;
        float left = -MathF.Round(size.X / 2f);
        float top = -MathF.Round(size.Y / 2f);

        text.Left.Set(left, 0.5f);
        text.Top.Set(top, 0.5f);
    }
}

internal sealed class MissionChapterHeaderUI : LuxUIContainer
{
    private const float RowHeight = 30f;

    public MissionChapterHeaderUI(MissionChapter? chapter, MissionChapterProgress progress)
    {
        Width.Set(0, 1f);
        Height.Set(RowHeight, 0f);
        MarginTop = 4f;

        string? title = chapter?.Title?.Value;
        if (string.IsNullOrWhiteSpace(title))
            title = progress.ChapterId;

        var text = new LuxUIText($"{title}  {progress.CompletedMissions}/{progress.TotalMissions}", 0.92f)
        {
            TextColor = progress.IsCompleted ? Color.LightGreen : Color.Gold,
            TextLayout = TextLayout.Block,
        };
        text.Left.Set(4f, 0f);
        text.Top.Set(6f, 0f);
        text.Width.Set(-8f, 1f);
        AddChild(text);
    }
}

internal sealed class MissionListTextEntryUI : LuxUIContainer
{
    private const float RowHeight = 28f;

    private LuxUIText _text = null!;
    private bool _selected;
    private MissionStatus _lastStatusSeen;

    public Mission Mission { get; }
    public event Action? OnClicked;

    public MissionListTextEntryUI(Mission mission)
    {
        Mission = mission;
        Width.Set(0, 1f);
        Height.Set(RowHeight, 0f);
        MarginBottom = 2f;

        OnLeftClick += (_, _) => OnClicked?.Invoke();
    }

    public override void OnInitialize()
    {
        _text = Mission?.Name is { } name
            ? new LuxUIText(name, 0.9f)
            : new LuxUIText(Mission?.Id ?? string.Empty, 0.9f);
        _text.TextLayout = TextLayout.Block;
        _text.Left.Set(8, 0f);
        _text.Top.Set(6, 0f);
        _text.Width.Set(-16, 1f);
        AddChild(_text);

        _lastStatusSeen = Mission?.Status ?? MissionStatus.NotAccepted;
        RefreshVisual(forceText: true);
    }

    public void SetSelected(bool selected)
    {
        _selected = selected;
        RefreshVisual(forceText: false);
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

        if (Mission == null)
            return;

        if (Mission.Status != _lastStatusSeen)
        {
            _lastStatusSeen = Mission.Status;
            RefreshVisual(forceText: false);
        }

        UpdateTextColor();
    }

    private void RefreshVisual(bool forceText)
    {
        if (Mission == null)
            return;

        if (forceText)
        {
            if (Mission.Name is { } name)
                _text.SetText(name);
            else
                _text.SetText(Mission.Id ?? string.Empty);
        }

        UpdateTextColor();
    }

    private void UpdateTextColor()
    {
        if (_text == null || Mission == null)
            return;

        if (_selected)
        {
            _text.TextColor = Color.Gold;
            return;
        }

        if (IsMouseHovering)
        {
            _text.TextColor = Color.LightGoldenrodYellow;
            return;
        }

        _text.TextColor = Mission.Status switch
        {
            MissionStatus.CanComplete => Color.Lime,
            MissionStatus.Completed => Color.Silver,
            _ => Color.White,
        };
    }
}

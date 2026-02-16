#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Functions.MissionSystem;
using Luxcinder.Functions.MissionSystem.Core;
using Luxcinder.Functions.UISystem.UICore;
using Luxcinder.Functions.UISystem.UINodes;
using Luxcinder.Functions.UISystem.UINodes.Layout;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.MissionSystem.UI;

/// <summary>
/// 任务日志左侧“任务列表”：纯文字按钮 + 点击选中显示详情。
/// </summary>
public sealed class MissionListUI : LuxUIContainer
{
    private const float HeaderHeight = 26f;
    private const float ScrollStepPixelsPerNotch = 22f;

    private LuxUIText _title = null!;
    private LuxUIContainer _viewport = null!;
    private LuxUIVertialAlign _list = null!;

    private string? _selectedMissionId;
    private float _scrollOffset;
    private int _lastListHash;

    public Action<Mission?>? OnMissionSelected;

    public override void OnInitialize()
    {
        Width.Set(0, 1f);
        Height.Set(0, 1f);

        const string titleKey = "Mods.Luxcinder.MissionSystem.Journal.MissionListTitle";
        string fallbackTitle = LanguageManager.Instance.ActiveCulture.Name == "zh-Hans" ? "任务列表" : "Missions";
        string titleText = Language.Exists(titleKey) ? Language.GetTextValue(titleKey) : fallbackTitle;

        _title = new LuxUIText(titleText)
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

        _list = new LuxUIVertialAlign();
        _list.Width.Set(0, 1f);
        _list.Height.SetAuto(true);
        _viewport.AddChild(_list);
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

        if (missions.Count == 0)
        {
            var empty = new LuxUIText(Language.GetTextValue("Mods.Luxcinder.MissionSystem.Journal.Empty"))
            {
                TextColor = Color.Silver,
                TextLayout = TextLayout.Block,
            };
            empty.Left.Set(6, 0f);
            empty.Top.Set(4, 0f);
            empty.Width.Set(-12, 1f);
            _list.AddChild(empty);
            _scrollOffset = 0f;
            _list.Top.Set(0, 0f);
            return;
        }

        foreach (var mission in missions)
        {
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
            int wa = Weight(a.Status);
            int wb = Weight(b.Status);
            int cmp = wa.CompareTo(wb);
            if (cmp != 0) return cmp;
            return string.CompareOrdinal(a.Id, b.Id);
        });

        return missions;

        static int Weight(MissionStatus st) => st switch
        {
            MissionStatus.CanComplete => 0,
            MissionStatus.InProgress => 1,
            MissionStatus.Completed => 2,
            _ => 3,
        };
    }

    private static int ComputeListHash(List<Mission> missions)
    {
        unchecked
        {
            int hash = 17;
            for (int i = 0; i < missions.Count; i++)
            {
                hash = hash * 31 + (missions[i].Id?.GetHashCode(StringComparison.Ordinal) ?? 0);
                hash = hash * 31 + (int)missions[i].Status;
            }
            return hash;
        }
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
        _text = new LuxUIText(Mission?.Name?.Value ?? Mission?.Id ?? string.Empty, 0.9f)
        {
            TextLayout = TextLayout.Block,
        };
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
            _text.SetText(Mission.Name?.Value ?? Mission.Id ?? string.Empty);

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


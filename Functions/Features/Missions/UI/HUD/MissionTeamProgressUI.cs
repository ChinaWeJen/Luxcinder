#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Core.Renderer;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Multiplayer;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.Functions.Networking;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Layout;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Missions.UI;

/// <summary>
/// 多人世界共享任务：显示“谁能交/队伍总进度/各玩家进度”的 UI。
/// 
/// 数据来源：
/// - 多人客户端无法可靠获取其他玩家背包内容，所以由服务器计算并下发快照。
/// </summary>
public sealed class MissionTeamProgressUI : LuxUIContainer
{
    private Mission? _mission;
    private ulong _lastServerTickSeen;
    private ulong _lastRequestTick;

    private LuxUIText? _title;
    private LuxUIVerticalAlign? _content;

	private void UpdateVisibility()
	{
		Visible = _mission != null &&
			_mission.Status != MissionStatus.Completed &&
			Main.netMode == NetmodeID.MultiplayerClient;
		if (_title != null)
			_title.Visible = Visible;
		if (_content != null)
			_content.Visible = Visible;
	}

    public override void OnInitialize()
    {
        Width.Set(0, 1f);
        Height.SetAuto(true);
        MarginTop = 12f;

        _title = new LuxUIText(Language.GetTextValue("Mods.Luxcinder.MissionSystem.TeamProgress.Title"));
        _title.TextColor = Color.Gold;
        _title.Width.Set(0, 1f);
        AddChild(_title);

        _content = new LuxUIVerticalAlign();
        _content.Width.Set(0, 1f);
        _content.Height.SetAuto(true);
        _content.MarginTop = 6f;
        AddChild(_content);

		UpdateVisibility();
    }

    public void SetMission(Mission mission)
    {
        _mission = mission;
        _lastServerTickSeen = 0;
        _lastRequestTick = 0;
		UpdateVisibility();
        Rebuild(null);
    }

    public override void Update(GameTime gameTime)
    {
        base.Update(gameTime);

		UpdateVisibility();
        if (!Visible || _mission == null)
            return;

        // 轻量轮询：UI 打开时每秒请求一次（避免狂刷网络包）
        if (Main.GameUpdateCount - _lastRequestTick > 60)
        {
            _lastRequestTick = Main.GameUpdateCount;
            LuxNet.RequestMissionTeamProgress(ModContent.GetInstance<Luxcinder>(), _mission.Id);
        }

        var snapshot = ModContent.GetInstance<MissionTeamProgressCache>().GetSnapshot(_mission.Id);
        if (snapshot == null)
        {
            if (_lastServerTickSeen != 1)
            {
                _lastServerTickSeen = 1;
                Rebuild(null);
            }
            return;
        }

        if (snapshot.ServerTick != _lastServerTickSeen)
        {
            _lastServerTickSeen = snapshot.ServerTick;
            Rebuild(snapshot);
        }
    }

    private void Rebuild(MissionTeamProgressSnapshot? snapshot)
    {
        if (_content == null)
            return;

        _content.ClearChildren();

        if (_mission == null)
            return;

        if (snapshot == null)
        {
            var loading = new LuxUIText(Language.GetTextValue("Mods.Luxcinder.MissionSystem.TeamProgress.Loading"))
            {
                TextColor = Color.Silver
            };
            loading.Width.Set(0, 1f);
            _content.AddChild(loading);
            return;
        }

        bool distributed = MissionWorldSystem.DistributedTurnInAcrossOnlinePlayers &&
                           _mission.AllowDistributedTurnIn;

        // 1) 只有允许分摊交付时，队伍物品合计才代表真实的可交付进度。
        if (distributed)
        {
            var totalsTitle = new LuxUIText(Language.GetTextValue("Mods.Luxcinder.MissionSystem.TeamProgress.TeamTotal"))
            {
                TextColor = Color.LightSkyBlue,
            };
            totalsTitle.Width.Set(0, 1f);
            _content.AddChild(totalsTitle);

            var totalsList = new LuxUIVerticalAlign();
            totalsList.Width.Set(0, 1f);
            totalsList.Height.SetAuto(true);
            totalsList.MarginTop = 4f;
            _content.AddChild(totalsList);

            for (int i = 0; i < snapshot.Conditions.Count; i++)
            {
                var condInfo = snapshot.Conditions[i];
                if (condInfo.Kind != MissionTeamConditionKind.ItemCount)
                    continue;

                string itemName = GetItemNameSafe(condInfo.ItemType);
                string line = Language.GetTextValue(
                    "Mods.Luxcinder.MissionSystem.TeamProgress.ItemTotalLine",
                    itemName,
                    condInfo.TeamTotal,
                    condInfo.Required);

                var row = new LuxUIContainer();
                row.Width.Set(0, 1f);
                row.Height.Set(28, 0f);
                row.MarginBottom = 2f;

                var icon = new LuxUIImage(TextureAssets.Item[condInfo.ItemType])
                {
                    AllowResizingDimensions = true,
                    ScaleToFit = true,
                    ImageScale = 0.55f,
                    NormalizedOrigin = Vector2.One * 0.5f,
                    RemoveFloatingPointsFromDrawPosition = true,
                };
                icon.Width.Set(26, 0f);
                icon.Height.Set(26, 0f);
                icon.Left.Set(0, 0f);
                icon.Top.Set(1, 0f);
                row.AddChild(icon);

                var text = new LuxUIText(line)
                {
                    TextColor = condInfo.TeamTotal >= condInfo.Required ? Color.Lime : Color.White
                };
                text.Left.Set(30, 0f);
                text.Top.Set(4, 0f);
                row.AddChild(text);

                totalsList.AddChild(row);
            }
        }

        // 2) 谁能交 / 每个玩家进度
        var playersTitle = new LuxUIText(Language.GetTextValue("Mods.Luxcinder.MissionSystem.TeamProgress.Players"))
        {
            TextColor = Color.LightGoldenrodYellow,
            MarginTop = 10f
        };
        playersTitle.Width.Set(0, 1f);
        _content.AddChild(playersTitle);

        var playersList = new LuxUIVerticalAlign();
        playersList.Width.Set(0, 1f);
        playersList.Height.SetAuto(true);
        playersList.MarginTop = 4f;
        _content.AddChild(playersList);

        bool teamReady = distributed && CanTurnInTeam(snapshot);

        var recommended = ChooseBestPlayer(snapshot);
        byte recommendedWho = recommended?.WhoAmI ?? (byte)255;

        foreach (var p in snapshot.Players
                     .OrderByDescending(x => teamReady && x.WhoAmI == recommendedWho)
                     .ThenByDescending(x => GetProgressPercent(snapshot, x))
                     .ThenBy(x => x.Name))
        {
            playersList.AddChild(BuildPlayerRow(snapshot, p, distributed, teamReady, recommendedWho));
        }
    }

    public override void Draw(SpriteBatchX spriteBatch)
    {
        if (!Visible)
            return;
        base.Draw(spriteBatch);
    }

    private LuxUIContainer BuildPlayerRow(MissionTeamProgressSnapshot snapshot, MissionTeamPlayerInfo playerInfo, bool distributedTurnIn, bool teamReady, byte recommendedWho)
    {
        var row = new LuxUIContainer();
        row.Width.Set(0, 1f);
        row.Height.Set(52, 0f);
        row.MarginBottom = 3f;

        var portrait = new LuxUIPlayerPortrait(playerInfo.WhoAmI)
        {
            PortraitScale = 0.95f
        };
        portrait.Left.Set(0, 0f);
        portrait.Top.Set(2, 0f);
        row.AddChild(portrait);

        var nameText = new LuxUIText(string.IsNullOrWhiteSpace(playerInfo.Name) ? $"P{playerInfo.WhoAmI}" : playerInfo.Name)
        {
            TextColor = Color.White
        };
        nameText.Left.Set(40, 0f);
        nameText.Top.Set(3, 0f);
        row.AddChild(nameText);

        bool showTurnIn = distributedTurnIn ? (teamReady && playerInfo.WhoAmI == recommendedWho) : CanTurnIn(playerInfo);
        string rightText = showTurnIn
            ? Language.GetTextValue("Mods.Luxcinder.MissionSystem.TeamProgress.CanTurnIn")
            : Language.GetTextValue("Mods.Luxcinder.MissionSystem.TeamProgress.Progress", $"{GetProgressPercent(snapshot, playerInfo):0}");

        var right = new LuxUIText(rightText)
        {
            TextColor = showTurnIn ? Color.Lime : Color.Silver
        };

        var anchor = new LuxUIAnchor(right, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
        row.AddChild(anchor);

        // 小型“完成条件点阵”：用 ✓/· 表示每个条件是否满足（直观告诉“差哪一条”）
        string dots = distributedTurnIn ? BuildTeamConditionDotsSafe(snapshot) : BuildConditionDotsSafe(snapshot, playerInfo);
        var dotsText = new LuxUIText(dots)
        {
            TextColor = Color.LightGray
        };
        dotsText.Left.Set(40, 0f);
        dotsText.Top.Set(20, 0f);
        row.AddChild(dotsText);

        string itemCountsLine = BuildItemCountsLineSafe(snapshot, playerInfo);
        if (!string.IsNullOrWhiteSpace(itemCountsLine))
        {
            var itemText = new LuxUIText(itemCountsLine)
            {
                TextColor = Color.Silver,
                TextLayout = TextLayout.AutoWrap
            };
            itemText.Left.Set(40, 0f);
            itemText.Top.Set(34, 0f);
            itemText.Width.Set(-40, 1f);
            row.AddChild(itemText);
        }

        return row;
    }

    private static string BuildConditionDots(MissionTeamProgressSnapshot snapshot, MissionTeamPlayerInfo p)
    {
        if (snapshot?.Conditions == null || snapshot.Conditions.Count == 0 || p?.Satisfied == null)
            return string.Empty;

        // 例：✓·✓✓ 代表 4 条条件里第 2 条未满足
        char[] chars = new char[snapshot.Conditions.Count];
        for (int i = 0; i < chars.Length; i++)
        {
            bool ok = i < p.Satisfied.Length && p.Satisfied[i];
            chars[i] = ok ? '✓' : '·';
        }
        return new string(chars);
    }

    private static string BuildItemCountsLine(MissionTeamProgressSnapshot snapshot, MissionTeamPlayerInfo p)
    {
        if (snapshot?.Conditions == null || p?.ItemCounts == null)
            return string.Empty;

        List<string>? parts = null;
        for (int i = 0; i < snapshot.Conditions.Count; i++)
        {
            var c = snapshot.Conditions[i];
            if (c.Kind != MissionTeamConditionKind.ItemCount || c.Required <= 0)
                continue;

            parts ??= new List<string>();
            int have = i < p.ItemCounts.Length ? p.ItemCounts[i] : 0;
            string itemName = GetItemNameSafe(c.ItemType);
            parts.Add($"{itemName} {have}/{c.Required}");
        }

        return parts == null ? string.Empty : string.Join("  ·  ", parts);
    }

    private static bool CanTurnIn(MissionTeamPlayerInfo p)
    {
        if (p?.Satisfied == null || p.Satisfied.Length == 0)
            return false;

        for (int i = 0; i < p.Satisfied.Length; i++)
        {
            if (!p.Satisfied[i])
                return false;
        }
        return true;
    }

    private static bool CanTurnInTeam(MissionTeamProgressSnapshot snapshot)
    {
        if (snapshot?.Conditions == null || snapshot.Conditions.Count == 0)
            return false;

        for (int i = 0; i < snapshot.Conditions.Count; i++)
        {
            var c = snapshot.Conditions[i];
            if (c.Kind == MissionTeamConditionKind.ItemCount && c.Required > 0)
            {
                if (c.TeamTotal < c.Required)
                    return false;
            }
            else
            {
                bool any = snapshot.Players != null && snapshot.Players.Any(p => p.Satisfied != null && i < p.Satisfied.Length && p.Satisfied[i]);
                if (!any)
                    return false;
            }
        }

        return true;
    }

    private static float GetProgressPercent(MissionTeamProgressSnapshot snapshot, MissionTeamPlayerInfo p)
    {
        if (snapshot == null || p == null || snapshot.Conditions == null || p.Satisfied == null)
            return 0f;

        // 优先用 ItemCollect 的“数量进度”，其他条件用 0/1
        float cur = 0f;
        float max = 0f;

        for (int i = 0; i < snapshot.Conditions.Count; i++)
        {
            var c = snapshot.Conditions[i];
            if (c.Kind == MissionTeamConditionKind.ItemCount && c.Required > 0)
            {
                int have = (p.ItemCounts != null && i < p.ItemCounts.Length) ? p.ItemCounts[i] : 0;
                cur += Math.Min(have, c.Required);
                max += c.Required;
            }
            else
            {
                cur += (i < p.Satisfied.Length && p.Satisfied[i]) ? 1f : 0f;
                max += 1f;
            }
        }

        if (max <= 0.001f)
            return 0f;

        return cur / max * 100f;
    }

    private static MissionTeamPlayerInfo? ChooseBestPlayer(MissionTeamProgressSnapshot snapshot)
    {
        if (snapshot?.Players == null || snapshot.Players.Count == 0)
            return null;

        MissionTeamPlayerInfo? best = null;
        float bestScore = -1f;
        foreach (var p in snapshot.Players)
        {
            float score = GetProgressPercent(snapshot, p);
            if (score > bestScore)
            {
                bestScore = score;
                best = p;
            }
        }
        return best;
    }

    private static string GetItemNameSafe(int itemType)
    {
        try
        {
            if (itemType <= 0 || itemType >= TextureAssets.Item.Length)
                return $"Item:{itemType}";

            Item item = new Item();
            item.SetDefaults(itemType);
            return item.Name;
        }
        catch
        {
            return $"Item:{itemType}";
        }
    }

    private static string BuildConditionDotsSafe(MissionTeamProgressSnapshot snapshot, MissionTeamPlayerInfo p)
    {
        if (snapshot?.Conditions == null || snapshot.Conditions.Count == 0 || p?.Satisfied == null)
            return string.Empty;

        char[] chars = new char[snapshot.Conditions.Count];
        for (int i = 0; i < chars.Length; i++)
        {
            bool ok = i < p.Satisfied.Length && p.Satisfied[i];
            chars[i] = ok ? '\u2713' : '\u00B7';
        }
        return new string(chars);
    }

    private static string BuildTeamConditionDotsSafe(MissionTeamProgressSnapshot snapshot)
    {
        if (snapshot?.Conditions == null || snapshot.Conditions.Count == 0)
            return string.Empty;

        char[] chars = new char[snapshot.Conditions.Count];
        for (int i = 0; i < chars.Length; i++)
        {
            var c = snapshot.Conditions[i];
            bool ok;
            if (c.Kind == MissionTeamConditionKind.ItemCount && c.Required > 0)
                ok = c.TeamTotal >= c.Required;
            else
                ok = snapshot.Players != null && snapshot.Players.Any(p => p.Satisfied != null && i < p.Satisfied.Length && p.Satisfied[i]);

            chars[i] = ok ? '\u2713' : '\u00B7';
        }

        return new string(chars);
    }

    private static string BuildItemCountsLineSafe(MissionTeamProgressSnapshot snapshot, MissionTeamPlayerInfo p)
    {
        if (snapshot?.Conditions == null || p?.ItemCounts == null)
            return string.Empty;

        List<string>? parts = null;
        for (int i = 0; i < snapshot.Conditions.Count; i++)
        {
            var c = snapshot.Conditions[i];
            if (c.Kind != MissionTeamConditionKind.ItemCount || c.Required <= 0)
                continue;

            parts ??= new List<string>();
            int have = i < p.ItemCounts.Length ? p.ItemCounts[i] : 0;
            string itemName = GetItemNameSafe(c.ItemType);
            parts.Add($"{itemName} {have}/{c.Required}");
        }

        return parts == null ? string.Empty : string.Join("  \u2022  ", parts);
    }
}

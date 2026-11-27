using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.UI.Core;
using Luxcinder.Functions.UI.Components;
using Luxcinder.Functions.UI.Layout;
using Terraria.Localization;
using Terraria.UI;

namespace Luxcinder.Functions.Features.Missions.UI;
public class MissionContentUI : LuxUIContainer
{
	private LuxUIText _missionName;
	private LuxUIText _missionDescription;
	private LuxUIText _missionStatusText;
	private LuxUIText _missionReturnText;
	private LuxUIAnchor _missionReturnAnchor;

	private LuxUIVerticalAlign _missionConditionList;
	private MissionTeamProgressUI _teamProgressUI;
	private Mission _mission;
	private MissionStatus _lastStatusSeen = MissionStatus.NotAccepted;
	private ulong _lastDynamicRefreshTick;

	public Mission Mission { get => _mission; }

	public MissionContentUI()
	{
		LuxUIVerticalAlign luxUIVertialAlign = new LuxUIVerticalAlign();
		luxUIVertialAlign.Width.Set(0, 1f);
		luxUIVertialAlign.Height.SetAuto(true);
		AddChild(luxUIVertialAlign);

		_missionName = new LuxUIText("Mission.Name");
		_missionName.Width.Set(0, 1f);
		luxUIVertialAlign.AddChild(_missionName);

		_missionDescription = new LuxUIText("Mission.Description");
		_missionDescription.Width.Set(0, 1f);
		_missionDescription.TextLayout = TextLayout.AutoWrap;
		luxUIVertialAlign.AddChild(_missionDescription);

		_missionConditionList = new LuxUIVerticalAlign();
		_missionConditionList.Width.Set(0, 1f);
		luxUIVertialAlign.AddChild(_missionConditionList);

		_teamProgressUI = new MissionTeamProgressUI();
		_teamProgressUI.Width.Set(0, 1f);
		_teamProgressUI.Height.SetAuto(true);
		luxUIVertialAlign.AddChild(_teamProgressUI);

		_missionStatusText = new LuxUIText("Mission.Status");
		var anchor = new LuxUIAnchor(_missionStatusText, Vector2.One * 0.5f, Vector2.One * 0.5f);
		anchor.Height.Set(38, 0);
		luxUIVertialAlign.AddChild(anchor);

		_missionReturnText = new LuxUIText("Mission.ReturnText");
		_missionReturnAnchor = new LuxUIAnchor(_missionReturnText, Vector2.One * 0.5f, Vector2.One * 0.5f);
		_missionReturnAnchor.Height.Set(32, 0);
		luxUIVertialAlign.AddChild(_missionReturnAnchor);

	}
	public override void Update(GameTime gameTime)
	{
		base.Update(gameTime);

		if (_mission == null)
			return;

		bool showReturn = _mission.Status == MissionStatus.CanComplete;
		_missionReturnText.Visible = showReturn;
		// LuxUIVerticalAlign 不会因为 Visible=false 自动回收高度，所以这里显式调整占位高度。
		_missionReturnAnchor.Height.Set(showReturn ? 32f : 16f, 0f);

		// 状态变化立即刷新；否则定期刷新一次进度（背包/世界 Flag 变化都能体现在 UI 上）
		if (_mission.Status != _lastStatusSeen)
		{
			_lastStatusSeen = _mission.Status;
			RefreshDynamicParts(force: true);
			return;
		}

		if (Main.GameUpdateCount - _lastDynamicRefreshTick > 15)
		{
			_lastDynamicRefreshTick = Main.GameUpdateCount;
			RefreshDynamicParts(force: false);
		}
	}

	public void SetMission(Mission mission)
	{
		_mission = mission;
		_teamProgressUI.SetMission(mission);
		if (mission == null)
		{
			_missionName.SetText("");
			_missionDescription.SetText("");
			_missionStatusText.SetText("");
			_missionReturnText.SetText("");
			_missionReturnText.Visible = false;
			_missionReturnAnchor?.Height.Set(16f, 0f);
			_missionConditionList.ClearChildren();
			_lastStatusSeen = MissionStatus.NotAccepted;
			_lastDynamicRefreshTick = 0;
		}
		else
		{
			_missionName.SetText($"\u3010{mission.Name.Value}\u3011");

			// 使用本地化 Key: Mods.Luxcinder.MissionSystem.ReturnText
			_missionReturnText.SetText(Language.GetTextValue("Mods.Luxcinder.MissionSystem.ReturnText"));
			_lastStatusSeen = mission.Status;
			_lastDynamicRefreshTick = Main.GameUpdateCount;
			RefreshDynamicParts(force: true);
		}
	}

	private static string NormalizeText(string value)
	{
		if (string.IsNullOrEmpty(value))
			return string.Empty;

		// 兼容：未加引号的 hjson 文本中写的 \n（不会被解析为换行）
		return value
			.Replace("\r\n", "\n")
			.Replace("\\r\\n", "\n")
			.Replace("\\n", "\n")
			.Replace("\\t", "    ");
	}

	private void RefreshDynamicParts(bool force)
	{
		if (_mission == null)
			return;

		string description = NormalizeText(_mission.Description.Value);
		if (_mission.Id == RaniaMissions.Chase && _mission.Status == MissionStatus.InProgress &&
			NightmarePlaceCorruptionGen.UsesSurfaceFallback)
		{
			description += "\n\n" + Language.GetTextValue("Mods.Luxcinder.NightmaresNucleus.FallbackEncounterHint");
		}

		if (_missionDescription.Text != description)
			_missionDescription.SetText(description);

		if (force)
		{
			string statusKey = $"Mods.Luxcinder.MissionSystem.Statuses.{_mission.Status}";
			string statusText = Language.Exists(statusKey) ? Language.GetTextValue(statusKey) : _mission.Status.ToString();
			string statusLabelKey = "Mods.Luxcinder.MissionSystem.StatusLabel";
			_missionStatusText.SetText(Language.Exists(statusLabelKey)
				? Language.GetTextValue(statusLabelKey, statusText)
				: statusText);

			// 只有在“强制刷新”（切换任务/状态变化）时才重建条件 UI。
			// 条件进度的动态变化（背包数量/世界 Flag）应由各自的 UI 节点自更新，避免频繁 ClearChildren 导致闪烁。
			_missionConditionList.ClearChildren();
			if (_mission.Status == MissionStatus.Completed)
				return;

			for (int i = 0; i < _mission.Conditions.Count; i++)
			{
				var condition = _mission.Conditions[i];
				if (condition != null && condition.NeedUIRepresentation)
					_missionConditionList.AddChild(condition.GetProgressUI(Main.LocalPlayer));
			}
		}
	}

	public void RefreshMissionUI()
	{
		if (_mission != null)
		{
			SetMission(_mission);
		}
	}

	public override void InitializeDependencies()
	{
		base.InitializeDependencies();
	}
	public override void ResolveDependencies()
	{
		base.ResolveDependencies();
	}
}

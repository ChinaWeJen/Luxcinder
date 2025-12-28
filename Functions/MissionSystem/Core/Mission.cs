using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Terraria.Localization;

namespace Luxcinder.Functions.MissionSystem.Core;
public enum MissionStatus
{
	NotAccepted,
	InProgress,
	CanComplete,
	Completed,
	Rejected
}


public class Mission
{
	public string Id { get; set; }
	public LocalizedText Name { get; set; }
	public LocalizedText Description { get; set; }

	public List<MissionCondition> Conditions = new();
	public MissionStatus Status = MissionStatus.NotAccepted;
	
	// 奖励 ID 已移除，直接通过 MissionRegistry.GiveReward(Id) 使用任务 ID 获取
	
	// 保留旧的 RewardAction 以兼容，但建议使用注册表奖励
	[Obsolete("建议使用 MissionRegistry.RegisterMission 注册奖励")]
	public Action<Player> RewardAction;

	public bool CheckCanComplete(Player player)
	{
		if (Status != MissionStatus.InProgress && Status != MissionStatus.CanComplete)
		{
			return false;
		} else
		{
			foreach (var cond in Conditions)
			{
				if (!cond.IsAccomplished(player))
				{
					return false;
				}
			}
			Status = MissionStatus.CanComplete;
			return true;
		}
	}

	public void GiveReward(Player player)
	{
		if (Status == MissionStatus.CanComplete)
		{
			// 优先使用注册表奖励 (使用任务 ID)
			MissionRegistry.GiveReward(Id, player);
			
			// 兼容旧的 RewardAction
			#pragma warning disable CS0618
			RewardAction?.Invoke(player);
			#pragma warning restore CS0618
			
			Status = MissionStatus.Completed;
		}
	}
}
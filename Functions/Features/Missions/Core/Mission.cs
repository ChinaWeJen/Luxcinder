using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.Missions.Core;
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
	public string ChapterId { get; set; } = string.Empty;
	public int OrderInChapter { get; set; }

	/// <summary>
	/// 最后一次完成该任务的玩家名字（世界共享任务：用于 UI 显示“谁完成的”）。
	/// </summary>
	public string LastCompletedByName { get; set; }

	/// <summary>
	/// 最后一次完成该任务的服务器 Tick（仅用于 UI/调试，不参与逻辑判断）。
	/// </summary>
	public ulong LastCompletedAtServerTick { get; set; }

	/// <summary>
	/// 最后完成者的 whoAmI（仅网络会话内可用，存档不保证可靠；离线/换槽位时会回退为名字匹配/占位头像）。
	/// </summary>
	public byte LastCompletedByWhoAmI { get; set; } = 255;

	public List<MissionCondition> Conditions = new();
	public MissionStatus Status = MissionStatus.NotAccepted;
	public bool AllowDistributedTurnIn { get; set; } = true;
	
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

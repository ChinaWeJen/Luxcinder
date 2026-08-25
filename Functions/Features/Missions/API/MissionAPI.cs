using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.Functions.Features.Missions.Runtime;
using Luxcinder.Functions.Networking;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Missions.API;

/// <summary>
/// 任务系统静态 API - 简化外部调用
/// </summary>
public static class MissionAPI
{
    private static MissionPlayer LocalPlayerCache => Main.LocalPlayer?.GetModPlayer<MissionPlayer>();

    private static MissionWorldSystem WorldSystem => ModContent.GetInstance<MissionWorldSystem>();

    private static bool UsesWorldAuthority =>
        Main.netMode == NetmodeID.Server || Main.netMode == NetmodeID.SinglePlayer;

    /// <summary>
    /// 接受任务（通过已注册的任务 ID）
    /// </summary>
    public static void Accept(string missionId)
    {
        if (string.IsNullOrWhiteSpace(missionId))
            return;

        // 多人客户端：只发请求，真实接取由服务器执行并同步
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestAcceptMission(ModContent.GetInstance<Luxcinder>(), missionId);
            return;
        }

        int requestClient = Main.netMode == NetmodeID.SinglePlayer ? Main.myPlayer : -1;
        WorldSystem.Accept(missionId, requestClient);

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            LocalPlayerCache?.SyncFromWorldSystem(missionId);
            // 单机同样先显示任务接取，再把任务附带的解锁奖励加入提示队列。
            MissionRegistry.NotifyAccepted(missionId, Main.LocalPlayer);
        }
    }

    /// <summary>
    /// 接受任务（直接传入任务对象）
    /// </summary>
    public static void Accept(Mission mission)
    {
        if (mission == null)
            return;

        Accept(mission.Id);
    }

    /// <summary>
    /// 完成任务
    /// </summary>
    public static void Complete(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            LuxNet.RequestCompleteMission(ModContent.GetInstance<Luxcinder>(), id);
            return;
        }

        int completingPlayer = Main.netMode == NetmodeID.SinglePlayer ? Main.myPlayer : -1;
        WorldSystem.TryComplete(id, completingPlayer);

        if (Main.netMode == NetmodeID.SinglePlayer)
            LocalPlayerCache?.SyncFromWorldSystem();
    }

    /// <summary>
    /// 检查任务是否已接受
    /// </summary>
    public static bool IsAccepted(string id)
    {
        if (UsesWorldAuthority)
            return WorldSystem.IsAccepted(id);

        return LocalPlayerCache?.IsMissionAccepted(id) ?? false;
    }

    /// <summary>
    /// 检查任务是否已完成
    /// </summary>
    public static bool IsCompleted(string id)
    {
        if (UsesWorldAuthority)
            return WorldSystem.IsCompleted(id);

        return LocalPlayerCache?.IsMissionCompleted(id) ?? false;
    }

    /// <summary>
    /// 检查任务是否可以完成
    /// </summary>
    public static bool CanComplete(string id)
    {
        if (UsesWorldAuthority)
            return WorldSystem.IsCanComplete(id);

        return LocalPlayerCache?.IsMissionCanComplete(id) ?? false;
    }

    /// <summary>
    /// 获取任务对象
    /// </summary>
    public static Mission Get(string id)
    {
        if (UsesWorldAuthority)
            return WorldSystem.Get(id);

        return LocalPlayerCache?.GetMission(id);
    }

    /// <summary>
    /// 检查是否有未完成的任务
    /// </summary>
    public static bool HasIncompleteMission() => LocalPlayerCache?.HasIncompletedMission() ?? false;

    /// <summary>
    /// 获取第一个未完成的任务
    /// </summary>
    public static Mission GetFirstIncompleteMission() => LocalPlayerCache?.GetFirstIncompleteMission();
}

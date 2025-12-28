using Luxcinder.Functions.MissionSystem.Core;
using Terraria;

namespace Luxcinder.Functions.MissionSystem;

/// <summary>
/// 任务系统静态 API - 简化外部调用
/// </summary>
public static class MissionAPI
{
    private static MissionPlayer Player => Main.LocalPlayer.GetModPlayer<MissionPlayer>();

    /// <summary>
    /// 接受任务（通过已注册的任务 ID）
    /// </summary>
    public static void Accept(string missionId)
    {
        var mission = MissionRegistry.CreateMission(missionId);
        if (mission != null)
        {
            Player.AcceptMission(mission);
        }
    }

    /// <summary>
    /// 接受任务（直接传入任务对象）
    /// </summary>
    public static void Accept(Mission mission) => Player.AcceptMission(mission);

    /// <summary>
    /// 完成任务
    /// </summary>
    public static void Complete(string id) => Player.CompleteMission(id);

    /// <summary>
    /// 检查任务是否已接受
    /// </summary>
    public static bool IsAccepted(string id) => Player.IsMissionAccepted(id);

    /// <summary>
    /// 检查任务是否已完成
    /// </summary>
    public static bool IsCompleted(string id) => Player.IsMissionCompleted(id);

    /// <summary>
    /// 检查任务是否可以完成
    /// </summary>
    public static bool CanComplete(string id) => Player.IsMissionCanComplete(id);

    /// <summary>
    /// 获取任务对象
    /// </summary>
    public static Mission Get(string id) => Player.GetMission(id);

    /// <summary>
    /// 检查是否有未完成的任务
    /// </summary>
    public static bool HasIncompleteMission() => Player.HasIncompletedMission();

    /// <summary>
    /// 获取第一个未完成的任务
    /// </summary>
    public static Mission GetFirstIncompleteMission() => Player.GetFirstIncompleteMission();
}

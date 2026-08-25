using System;
using System.Collections.Generic;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Missions.Multiplayer;

/// <summary>
/// 客户端缓存：服务器下发的“队伍任务进度快照”。
/// 
/// 重要：
/// - 多人模式下，客户端无法可靠读取其他玩家背包，所以必须由服务器计算并下发。
/// - UI 只读这个缓存，不直接推断别人的材料数量。
/// </summary>
public sealed class MissionTeamProgressCache : ModSystem
{
    private readonly Dictionary<string, MissionTeamProgressSnapshot> _snapshots = new(StringComparer.Ordinal);

    public override void OnWorldUnload() => _snapshots.Clear();

    public void SetSnapshot(MissionTeamProgressSnapshot snapshot)
    {
        if (snapshot == null || string.IsNullOrWhiteSpace(snapshot.MissionId))
            return;

        _snapshots[snapshot.MissionId] = snapshot;
    }

    public MissionTeamProgressSnapshot GetSnapshot(string missionId)
        => !string.IsNullOrWhiteSpace(missionId) && _snapshots.TryGetValue(missionId, out var s) ? s : null;
}

public sealed class MissionTeamProgressSnapshot
{
    public string MissionId { get; init; }
    public ulong ServerTick { get; init; }

    public List<MissionTeamConditionInfo> Conditions { get; set; } = new();
    public List<MissionTeamPlayerInfo> Players { get; set; } = new();
}

public enum MissionTeamConditionKind : byte
{
    Bool = 0,
    ItemCount = 1,
}

public sealed class MissionTeamConditionInfo
{
    public MissionTeamConditionKind Kind { get; init; }

    // 仅 ItemCount 有意义
    public int ItemType { get; init; }
    public int Required { get; init; }
    public int TeamTotal { get; init; }
}

public sealed class MissionTeamPlayerInfo
{
    public byte WhoAmI { get; init; }
    public string Name { get; init; }

    // 条件完成情况（按 mission.Conditions 索引对齐）
    public bool[] Satisfied { get; init; }

    // 仅 ItemCount 条件会填（同样按索引对齐；非 ItemCount 位置为 0）
    public int[] ItemCounts { get; init; }
}

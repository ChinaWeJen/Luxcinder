using Luxcinder.Functions.Features.Missions.Runtime;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.Missions.Core;

/// <summary>
/// 任务构建器 - 链式 API 简化任务创建
/// </summary>
public class MissionBuilder
{
    private readonly Mission _mission = new() { Status = MissionStatus.NotAccepted };

    /// <summary>
    /// 设置任务 ID
    /// </summary>
    public MissionBuilder Id(string id)
    {
        _mission.Id = id;
        return this;
    }

    /// <summary>
    /// 设置任务名称
    /// </summary>
    public MissionBuilder Name(LocalizedText name)
    {
        _mission.Name = name;
        return this;
    }

    /// <summary>
    /// 设置任务描述
    /// </summary>
    public MissionBuilder Description(LocalizedText description)
    {
        _mission.Description = description;
        return this;
    }

    public MissionBuilder Chapter(string chapterId, int orderInChapter)
    {
        _mission.ChapterId = chapterId ?? string.Empty;
        _mission.OrderInChapter = orderInChapter;
        return this;
    }

    /// <summary>
    /// 添加完成条件
    /// </summary>
    public MissionBuilder Condition(MissionCondition condition)
    {
        _mission.Conditions.Add(condition);
        return this;
    }

    public MissionBuilder DistributedTurnIn(bool enabled)
    {
        _mission.AllowDistributedTurnIn = enabled;
        return this;
    }

    /// <summary>
    /// 构建并返回任务实例
    /// </summary>
    public Mission Build() => _mission;
}

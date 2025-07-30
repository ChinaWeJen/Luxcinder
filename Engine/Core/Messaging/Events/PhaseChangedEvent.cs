using Luxcinder.Engine.Core.DataStructures;

namespace Luxcinder.Engine.Core.Messaging.Events
{
    /// <summary>
    /// 阶段改变事件 - 当Boss阶段发生变化时发布
    /// 用于解耦阶段管理组件和其他AI组件之间的依赖关系
    /// </summary>
    public struct PhaseChangedEvent : IEvent
    {
        /// <summary>
        /// 旧阶段ID
        /// </summary>
        public readonly int OldPhase;

        /// <summary>
        /// 新阶段ID
        /// </summary>
        public readonly int NewPhase;

        /// <summary>
        /// 新阶段的数据对象
        /// </summary>
        public readonly BossPhase NewPhaseData;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="oldPhase">旧阶段ID</param>
        /// <param name="newPhase">新阶段ID</param>
        /// <param name="newPhaseData">新阶段的数据对象</param>
        public PhaseChangedEvent(int oldPhase, int newPhase, BossPhase newPhaseData)
        {
            OldPhase = oldPhase;
            NewPhase = newPhase;
            NewPhaseData = newPhaseData;
        }
    }
}

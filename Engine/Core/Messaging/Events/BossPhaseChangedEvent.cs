namespace Luxcinder.Engine.Core.Messaging.Events
{
    /// <summary>
    /// Boss 阶段变化事件
    /// 当 Boss 进入新阶段时发布此事件
    /// </summary>
    public class BossPhaseChangedEvent : IEvent
    {
        /// <summary>
        /// 新阶段编号
        /// </summary>
        public int NewPhase { get; set; }

        /// <summary>
        /// 旧阶段编号
        /// </summary>
        public int OldPhase { get; set; }

        /// <summary>
        /// 阶段变化的原因（可选）
        /// </summary>
        public string Reason { get; set; }

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="newPhase">新阶段编号</param>
        /// <param name="oldPhase">旧阶段编号</param>
        /// <param name="reason">变化原因</param>
        public BossPhaseChangedEvent(int newPhase, int oldPhase, string reason = null)
        {
            NewPhase = newPhase;
            OldPhase = oldPhase;
            Reason = reason;
        }
    }
}

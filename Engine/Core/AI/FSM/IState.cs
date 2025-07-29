using Terraria;

namespace Luxcinder.Engine.Core.AI.FSM
{
    /// <summary>
    /// 状态接口，定义状态机中每个状态必须实现的基本方法
    /// </summary>
    public interface IState
    {
        /// <summary>
        /// 状态进入时调用
        /// </summary>
        /// <param name="npc">关联的NPC实例</param>
        void OnEnter(NPC npc);

        /// <summary>
        /// 状态退出时调用
        /// </summary>
        /// <param name="npc">关联的NPC实例</param>
        void OnExit(NPC npc);

        /// <summary>
        /// 状态更新，每帧调用
        /// </summary>
        /// <param name="npc">关联的NPC实例</param>
        /// <returns>建议的下一个状态类型，如果返回null则保持当前状态</returns>
        System.Type Update(NPC npc);
    }
}

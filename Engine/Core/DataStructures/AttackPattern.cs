using System;
using Luxcinder.Engine.Core.BehaviorTree;
using Terraria;

namespace Luxcinder.Engine.Core.DataStructures
{
    /// <summary>
    /// 攻击模式数据结构，包含攻击行为、冷却时间、执行条件等数据
    /// </summary>
    public class AttackPattern
    {
        #region 公共属性
        /// <summary>
        /// 攻击模式的唯一标识符
        /// </summary>
        public string Id { get; set; }

        /// <summary>
        /// 攻击模式的显示名称
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// 攻击行为的工厂方法，返回行为树节点
        /// </summary>
        public Func<Node> BehaviorFactory { get; set; }

        /// <summary>
        /// 攻击的冷却时间（秒）
        /// </summary>
        public float CooldownSeconds { get; set; }

        /// <summary>
        /// 攻击的权重，用于随机选择时的概率计算
        /// </summary>
        public float Weight { get; set; } = 1.0f;

        /// <summary>
        /// 执行条件检查函数，返回true表示可以执行此攻击
        /// </summary>
        public Func<NPC, bool> ExecutionCondition { get; set; }

        /// <summary>
        /// 攻击的优先级，数值越高优先级越高
        /// </summary>
        public int Priority { get; set; } = 0;

        /// <summary>
        /// 是否可以被打断
        /// </summary>
        public bool CanBeInterrupted { get; set; } = true;

        /// <summary>
        /// 攻击的最小间隔时间（秒），防止同一攻击过于频繁
        /// </summary>
        public float MinIntervalSeconds { get; set; } = 0f;

        /// <summary>
        /// 攻击的最大持续时间（秒），超时后强制结束
        /// </summary>
        public float MaxDurationSeconds { get; set; } = 30f;
        #endregion

        #region 内部状态
        /// <summary>
        /// 上次执行时间（游戏时间）
        /// </summary>
        internal float LastExecutionTime { get; set; } = -1f;

        /// <summary>
        /// 当前是否正在执行
        /// </summary>
        internal bool IsExecuting { get; set; } = false;

        /// <summary>
        /// 开始执行的时间
        /// </summary>
        internal float ExecutionStartTime { get; set; } = -1f;
        #endregion

        #region 构造函数
        /// <summary>
        /// 创建攻击模式实例
        /// </summary>
        /// <param name="id">攻击模式ID</param>
        /// <param name="name">攻击模式名称</param>
        /// <param name="behaviorFactory">行为工厂方法</param>
        public AttackPattern(string id, string name, Func<Node> behaviorFactory)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Name = name ?? throw new ArgumentNullException(nameof(name));
            BehaviorFactory = behaviorFactory ?? throw new ArgumentNullException(nameof(behaviorFactory));
        }

        /// <summary>
        /// 创建攻击模式实例（简化构造函数）
        /// </summary>
        /// <param name="id">攻击模式ID</param>
        /// <param name="behaviorFactory">行为工厂方法</param>
        public AttackPattern(string id, Func<Node> behaviorFactory) : this(id, id, behaviorFactory)
        {
        }
        #endregion

        #region 状态检查方法
        /// <summary>
        /// 检查攻击是否在冷却中
        /// </summary>
        /// <param name="currentTime">当前游戏时间</param>
        /// <returns>是否在冷却中</returns>
        public bool IsOnCooldown(float currentTime)
        {
            if (LastExecutionTime < 0)
                return false;
            return (currentTime - LastExecutionTime) < CooldownSeconds;
        }

        /// <summary>
        /// 检查攻击是否满足最小间隔要求
        /// </summary>
        /// <param name="currentTime">当前游戏时间</param>
        /// <returns>是否满足最小间隔</returns>
        public bool MeetsMinInterval(float currentTime)
        {
            if (LastExecutionTime < 0)
                return true;
            return (currentTime - LastExecutionTime) >= MinIntervalSeconds;
        }

        /// <summary>
        /// 检查攻击是否超时
        /// </summary>
        /// <param name="currentTime">当前游戏时间</param>
        /// <returns>是否超时</returns>
        public bool IsTimedOut(float currentTime)
        {
            if (!IsExecuting || ExecutionStartTime < 0)
                return false;
            return (currentTime - ExecutionStartTime) > MaxDurationSeconds;
        }

        /// <summary>
        /// 检查攻击是否可以执行
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <param name="currentTime">当前游戏时间</param>
        /// <returns>是否可以执行</returns>
        public bool CanExecute(NPC npc, float currentTime)
        {
            // 检查冷却时间
            if (IsOnCooldown(currentTime))
                return false;

            // 检查最小间隔
            if (!MeetsMinInterval(currentTime))
                return false;

            // 检查执行条件
            if (ExecutionCondition != null && !ExecutionCondition(npc))
                return false;

            return true;
        }
        #endregion

        #region 执行控制方法
        /// <summary>
        /// 标记攻击开始执行
        /// </summary>
        /// <param name="currentTime">当前游戏时间</param>
        public void StartExecution(float currentTime)
        {
            IsExecuting = true;
            ExecutionStartTime = currentTime;
            LastExecutionTime = currentTime;
        }

        /// <summary>
        /// 标记攻击执行结束
        /// </summary>
        public void EndExecution()
        {
            IsExecuting = false;
            ExecutionStartTime = -1f;
        }

        /// <summary>
        /// 重置攻击状态
        /// </summary>
        public void Reset()
        {
            IsExecuting = false;
            ExecutionStartTime = -1f;
            LastExecutionTime = -1f;
        }

        /// <summary>
        /// 创建攻击行为的实例
        /// </summary>
        /// <returns>行为树节点</returns>
        public Node CreateBehavior()
        {
            return BehaviorFactory?.Invoke();
        }
        #endregion

        #region 静态工厂方法
        /// <summary>
        /// 创建简单的攻击模式
        /// </summary>
        /// <param name="id">攻击ID</param>
        /// <param name="behaviorFactory">行为工厂</param>
        /// <param name="cooldown">冷却时间</param>
        /// <param name="condition">执行条件</param>
        /// <returns>攻击模式实例</returns>
        public static AttackPattern Create(string id, Func<Node> behaviorFactory, float cooldown = 0f, Func<NPC, bool> condition = null)
        {
            return new AttackPattern(id, behaviorFactory)
            {
                CooldownSeconds = cooldown,
                ExecutionCondition = condition
            };
        }

        /// <summary>
        /// 创建带权重的攻击模式
        /// </summary>
        /// <param name="id">攻击ID</param>
        /// <param name="behaviorFactory">行为工厂</param>
        /// <param name="weight">权重</param>
        /// <param name="cooldown">冷却时间</param>
        /// <param name="condition">执行条件</param>
        /// <returns>攻击模式实例</returns>
        public static AttackPattern CreateWeighted(string id, Func<Node> behaviorFactory, float weight, float cooldown = 0f, Func<NPC, bool> condition = null)
        {
            return new AttackPattern(id, behaviorFactory)
            {
                Weight = weight,
                CooldownSeconds = cooldown,
                ExecutionCondition = condition
            };
        }
        #endregion

        #region 重写方法
        public override string ToString()
        {
            return $"AttackPattern[{Id}]: {Name} (Weight: {Weight}, Cooldown: {CooldownSeconds}s)";
        }

        public override bool Equals(object obj)
        {
            return obj is AttackPattern other && Id == other.Id;
        }

        public override int GetHashCode()
        {
            return Id?.GetHashCode() ?? 0;
        }
        #endregion
    }
}

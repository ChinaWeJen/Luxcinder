using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Engine.Core.BehaviorTree;
using Terraria;

namespace Luxcinder.Engine.Core.DataStructures
{
    /// <summary>
    /// Boss阶段数据结构，包含阶段转换条件、默认行为和可用攻击列表
    /// </summary>
    public class BossPhase
    {
        #region 公共属性
        /// <summary>
        /// 阶段的唯一标识符
        /// </summary>
        public int PhaseId { get; set; }

        /// <summary>
        /// 阶段的显示名称
        /// </summary>
        public string Name { get; set; }

        /// <summary>
        /// 阶段转换条件，返回下一个阶段ID，如果返回-1则保持当前阶段
        /// </summary>
        public Func<NPC, int> TransitionCondition { get; set; }

        /// <summary>
        /// 默认行为的工厂方法，当没有攻击执行时使用
        /// </summary>
        public Func<Node> DefaultBehavior { get; set; }

        /// <summary>
        /// 可用的攻击模式列表
        /// </summary>
        public List<AttackPattern> AttackPatterns { get; set; } = new List<AttackPattern>();

        /// <summary>
        /// 阶段进入时的回调
        /// </summary>
        public Action<NPC> OnEnterPhase { get; set; }

        /// <summary>
        /// 阶段退出时的回调
        /// </summary>
        public Action<NPC> OnExitPhase { get; set; }

        /// <summary>
        /// 攻击选择策略
        /// </summary>
        public AttackSelectionStrategy SelectionStrategy { get; set; } = AttackSelectionStrategy.WeightedRandom;

        /// <summary>
        /// 阶段的最小持续时间（秒），防止阶段切换过于频繁
        /// </summary>
        public float MinDurationSeconds { get; set; } = 0f;

        /// <summary>
        /// 阶段的最大持续时间（秒），超时后强制检查转换条件
        /// </summary>
        public float MaxDurationSeconds { get; set; } = float.MaxValue;
        #endregion

        #region 内部状态
        /// <summary>
        /// 阶段开始时间
        /// </summary>
        internal float StartTime { get; set; } = -1f;

        /// <summary>
        /// 当前执行的攻击模式
        /// </summary>
        internal AttackPattern CurrentAttack { get; set; }

        /// <summary>
        /// 上次攻击选择的时间
        /// </summary>
        internal float LastAttackSelectionTime { get; set; } = -1f;
        #endregion

        #region 构造函数
        /// <summary>
        /// 创建Boss阶段实例
        /// </summary>
        /// <param name="phaseId">阶段ID</param>
        /// <param name="name">阶段名称</param>
        public BossPhase(int phaseId, string name = null)
        {
            PhaseId = phaseId;
            Name = name ?? $"Phase {phaseId}";
        }
        #endregion

        #region 攻击管理方法
        /// <summary>
        /// 添加攻击模式
        /// </summary>
        /// <param name="attackPattern">攻击模式</param>
        public void AddAttack(AttackPattern attackPattern)
        {
            if (attackPattern == null)
                throw new ArgumentNullException(nameof(attackPattern));
            AttackPatterns.Add(attackPattern);
        }

        /// <summary>
        /// 添加多个攻击模式
        /// </summary>
        /// <param name="attackPatterns">攻击模式数组</param>
        public void AddAttacks(params AttackPattern[] attackPatterns)
        {
            if (attackPatterns == null)
                throw new ArgumentNullException(nameof(attackPatterns));
            AttackPatterns.AddRange(attackPatterns);
        }

        /// <summary>
        /// 移除攻击模式
        /// </summary>
        /// <param name="attackId">攻击ID</param>
        /// <returns>是否成功移除</returns>
        public bool RemoveAttack(string attackId)
        {
            return AttackPatterns.RemoveAll(a => a.Id == attackId) > 0;
        }

        /// <summary>
        /// 获取指定ID的攻击模式
        /// </summary>
        /// <param name="attackId">攻击ID</param>
        /// <returns>攻击模式，如果未找到则返回null</returns>
        public AttackPattern GetAttack(string attackId)
        {
            return AttackPatterns.FirstOrDefault(a => a.Id == attackId);
        }
        #endregion

        #region 攻击选择方法
        /// <summary>
        /// 选择下一个要执行的攻击
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <param name="currentTime">当前游戏时间</param>
        /// <returns>选中的攻击模式，如果没有可用攻击则返回null</returns>
        public AttackPattern SelectNextAttack(NPC npc, float currentTime)
        {
            // 获取所有可执行的攻击
            var availableAttacks = AttackPatterns.Where(a => a.CanExecute(npc, currentTime)).ToList();

            if (availableAttacks.Count == 0)
                return null;

            return SelectionStrategy switch
            {
                AttackSelectionStrategy.Random => SelectRandomAttack(availableAttacks),
                AttackSelectionStrategy.WeightedRandom => SelectWeightedRandomAttack(availableAttacks),
                AttackSelectionStrategy.Priority => SelectPriorityAttack(availableAttacks),
                AttackSelectionStrategy.Sequential => SelectSequentialAttack(availableAttacks),
                _ => SelectWeightedRandomAttack(availableAttacks)
            };
        }

        private AttackPattern SelectRandomAttack(List<AttackPattern> attacks)
        {
            if (attacks.Count == 0)
                return null;
            return attacks[Terraria.Main.rand.Next(attacks.Count)];
        }

        private AttackPattern SelectWeightedRandomAttack(List<AttackPattern> attacks)
        {
            if (attacks.Count == 0)
                return null;

            float totalWeight = attacks.Sum(a => a.Weight);
            if (totalWeight <= 0)
                return SelectRandomAttack(attacks);

            float randomValue = Terraria.Main.rand.NextFloat() * totalWeight;
            float currentWeight = 0f;

            foreach (var attack in attacks)
            {
                currentWeight += attack.Weight;
                if (randomValue <= currentWeight)
                    return attack;
            }

            return attacks.Last(); // 备用选择
        }

        private AttackPattern SelectPriorityAttack(List<AttackPattern> attacks)
        {
            if (attacks.Count == 0)
                return null;
            return attacks.OrderByDescending(a => a.Priority).First();
        }

        private AttackPattern SelectSequentialAttack(List<AttackPattern> attacks)
        {
            if (attacks.Count == 0)
                return null;

            // 简单的顺序选择逻辑
            int currentIndex = 0;
            if (CurrentAttack != null)
            {
                currentIndex = attacks.IndexOf(CurrentAttack);
                if (currentIndex >= 0)
                    currentIndex = (currentIndex + 1) % attacks.Count;
            }

            return attacks[currentIndex];
        }
        #endregion

        #region 阶段状态检查
        /// <summary>
        /// 检查是否满足最小持续时间
        /// </summary>
        /// <param name="currentTime">当前游戏时间</param>
        /// <returns>是否满足最小持续时间</returns>
        public bool MeetsMinDuration(float currentTime)
        {
            if (StartTime < 0)
                return true;
            return (currentTime - StartTime) >= MinDurationSeconds;
        }

        /// <summary>
        /// 检查是否超过最大持续时间
        /// </summary>
        /// <param name="currentTime">当前游戏时间</param>
        /// <returns>是否超过最大持续时间</returns>
        public bool ExceedsMaxDuration(float currentTime)
        {
            if (StartTime < 0)
                return false;
            return (currentTime - StartTime) > MaxDurationSeconds;
        }

        /// <summary>
        /// 检查阶段转换条件
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <param name="currentTime">当前游戏时间</param>
        /// <returns>下一个阶段ID，如果返回-1则保持当前阶段</returns>
        public int CheckTransition(NPC npc, float currentTime)
        {
            // 检查最小持续时间
            if (!MeetsMinDuration(currentTime))
                return -1;

            // 如果超过最大持续时间，强制检查转换条件
            if (ExceedsMaxDuration(currentTime) || TransitionCondition != null)
            {
                return TransitionCondition?.Invoke(npc) ?? -1;
            }

            return -1;
        }
        #endregion

        #region 阶段生命周期
        /// <summary>
        /// 进入阶段
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <param name="currentTime">当前游戏时间</param>
        public void EnterPhase(NPC npc, float currentTime)
        {
            StartTime = currentTime;
            CurrentAttack = null;
            LastAttackSelectionTime = -1f;

            // 重置所有攻击状态
            foreach (var attack in AttackPatterns)
            {
                attack.Reset();
            }

            OnEnterPhase?.Invoke(npc);
        }

        /// <summary>
        /// 退出阶段
        /// </summary>
        /// <param name="npc">NPC实例</param>
        public void ExitPhase(NPC npc)
        {
            // 结束当前攻击
            if (CurrentAttack != null)
            {
                CurrentAttack.EndExecution();
                CurrentAttack = null;
            }

            OnExitPhase?.Invoke(npc);
        }

        /// <summary>
        /// 重置阶段状态
        /// </summary>
        public void Reset()
        {
            StartTime = -1f;
            CurrentAttack = null;
            LastAttackSelectionTime = -1f;

            foreach (var attack in AttackPatterns)
            {
                attack.Reset();
            }
        }
        #endregion

        #region 重写方法
        public override string ToString()
        {
            return $"BossPhase[{PhaseId}]: {Name} ({AttackPatterns.Count} attacks)";
        }

        public override bool Equals(object obj)
        {
            return obj is BossPhase other && PhaseId == other.PhaseId;
        }

        public override int GetHashCode()
        {
            return PhaseId.GetHashCode();
        }
        #endregion
    }

    /// <summary>
    /// 攻击选择策略枚举
    /// </summary>
    public enum AttackSelectionStrategy
    {
        /// <summary>
        /// 随机选择
        /// </summary>
        Random,

        /// <summary>
        /// 基于权重的随机选择
        /// </summary>
        WeightedRandom,

        /// <summary>
        /// 基于优先级选择
        /// </summary>
        Priority,

        /// <summary>
        /// 顺序选择
        /// </summary>
        Sequential
    }
}

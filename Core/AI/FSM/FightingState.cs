using System;
using Luxcinder.Content.NPCs.Core.Components;
using Luxcinder.Core.Components;
using Luxcinder.Core.DataStructures;
using Terraria;

namespace Luxcinder.Core.AI.FSM
{
    /// <summary>
    /// 战斗状态 - 新的战斗逻辑核心，集成阶段管理和攻击选择
    /// </summary>
    public class FightingState : IState
    {
        #region 私有字段
        private PhaseManagerComponent _phaseManager;
        private BehaviorTreeComponent _behaviorTree;
        private float _lastAttackTime = -1f;
        private const float MinAttackInterval = 0.5f; // 最小攻击间隔（秒）
        #endregion

        #region IState 实现
        /// <summary>
        /// 进入战斗状态时的初始化
        /// </summary>
        /// <param name="npc">NPC实例</param>
        public void OnEnter(NPC npc)
        {
            // 获取组件引用
            var enemyBase = npc.ModNPC as EnemyBase;
            if (enemyBase == null)
            {
                throw new InvalidOperationException($"FightingState can only be used with NPCs that inherit from EnemyBase. Current NPC type: {npc.ModNPC?.GetType().Name ?? "null"}");
            }

            _phaseManager = enemyBase.GetComponent<PhaseManagerComponent>();
            _behaviorTree = enemyBase.GetComponent<BehaviorTreeComponent>();

            if (_phaseManager == null)
            {
                throw new InvalidOperationException("FightingState requires a PhaseManagerComponent to be present on the NPC.");
            }

            if (_behaviorTree == null)
            {
                throw new InvalidOperationException("FightingState requires a BehaviorTreeComponent to be present on the NPC.");
            }

            // 重置攻击时间
            _lastAttackTime = -1f;

            // 如果没有活动的行为树，尝试设置默认行为
            if (!_behaviorTree.HasActiveBehavior)
            {
                SetDefaultBehavior(npc);
            }
        }

        /// <summary>
        /// 退出战斗状态时的清理
        /// </summary>
        /// <param name="npc">NPC实例</param>
        public void OnExit(NPC npc)
        {
            // 清除当前行为树
            _behaviorTree?.ClearBehavior();
            
            // 清除组件引用
            _phaseManager = null;
            _behaviorTree = null;
        }

        /// <summary>
        /// 战斗状态的核心更新逻辑
        /// </summary>
        /// <param name="npc">NPC实例</param>
        /// <returns>建议的下一个状态类型，如果返回null则保持当前状态</returns>
        public Type Update(NPC npc)
        {
            if (_phaseManager == null || _behaviorTree == null)
                return null;

            var currentTime = _phaseManager.CurrentTime;
            var currentPhase = _phaseManager.GetCurrentPhase();

            if (currentPhase == null)
            {
                // 没有当前阶段，可能需要初始化
                return null;
            }

            // 1. 检查阶段转换条件
            int nextPhaseId = currentPhase.CheckTransition(npc, currentTime);
            if (nextPhaseId != -1 && nextPhaseId != _phaseManager.CurrentPhase)
            {
                // 需要切换阶段
                if (_phaseManager.ChangePhase(nextPhaseId))
                {
                    // 阶段切换成功，清除当前行为树并设置新的默认行为
                    _behaviorTree.ClearBehavior();
                    SetDefaultBehavior(npc);
                    return null; // 保持战斗状态，但在新阶段中
                }
            }

            // 2. 如果不需要切换阶段，检查是否需要选择新的攻击
            if (ShouldSelectNewAttack(currentTime))
            {
                var selectedAttack = currentPhase.SelectNextAttack(npc, currentTime);
                if (selectedAttack != null)
                {
                    // 选中了新的攻击，设置到行为树组件
                    var attackBehavior = selectedAttack.BehaviorFactory?.Invoke();
                    if (attackBehavior != null)
                    {
                        _behaviorTree.SetBehavior(attackBehavior);
                        selectedAttack.StartExecution(currentTime);
                        _lastAttackTime = currentTime;
                        
                        // 更新阶段的当前攻击
                        currentPhase.CurrentAttack = selectedAttack;
                    }
                }
                else
                {
                    // 没有可用的攻击，使用默认行为
                    SetDefaultBehavior(npc);
                }
            }

            return null; // 保持战斗状态
        }
        #endregion

        #region 私有辅助方法
        /// <summary>
        /// 设置默认行为
        /// </summary>
        /// <param name="npc">NPC实例</param>
        private void SetDefaultBehavior(NPC npc)
        {
            var currentPhase = _phaseManager.GetCurrentPhase();
            if (currentPhase?.DefaultBehavior != null)
            {
                var defaultBehavior = currentPhase.DefaultBehavior.Invoke();
                if (defaultBehavior != null)
                {
                    _behaviorTree.SetBehavior(defaultBehavior);
                }
            }
        }

        /// <summary>
        /// 检查是否应该选择新的攻击
        /// </summary>
        /// <param name="currentTime">当前时间</param>
        /// <returns>是否应该选择新攻击</returns>
        private bool ShouldSelectNewAttack(float currentTime)
        {
            // 如果没有活动的行为树，需要选择攻击
            if (!_behaviorTree.HasActiveBehavior)
                return true;

            // 检查最小攻击间隔
            if (_lastAttackTime >= 0 && (currentTime - _lastAttackTime) < MinAttackInterval)
                return false;

            var currentPhase = _phaseManager.GetCurrentPhase();
            if (currentPhase?.CurrentAttack != null)
            {
                // 检查当前攻击是否已超时
                if (currentPhase.CurrentAttack.IsTimedOut(currentTime))
                {
                    // 当前攻击超时，结束它并选择新攻击
                    currentPhase.CurrentAttack.EndExecution();
                    currentPhase.CurrentAttack = null;
                    return true;
                }

                // 检查当前攻击是否仍在执行
                if (currentPhase.CurrentAttack.IsExecuting)
                {
                    // 攻击仍在执行，不需要选择新攻击
                    return false;
                }
            }

            // 没有当前攻击或当前攻击已结束，可以选择新攻击
            return true;
        }
        #endregion
    }
}

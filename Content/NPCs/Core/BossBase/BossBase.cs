
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Core.BehaviorTree;
using Terraria;
using Terraria.DataStructures;

namespace Luxcinder.Content.NPCs.Core.BossBase
{
    public abstract class BossBase : Content.NPCs.EnemyBase
    {
        protected readonly List<BossPhase> Phases = new();
        protected BossPhase CurrentPhase;
        private IAttackPattern _currentAttack;
        private Node _currentBehavior;
        private int _phaseTimer;
        private int _attackTimer;

        protected float MinPhaseDuration = 2f; // 阶段最短持续时间（秒）

        public override void PostOnSpawn(IEntitySource source)
        {
            base.PostOnSpawn(source);
            InitializePhases();
            if (Phases.Any())
            {
                SwitchPhase(Phases.First().Id);
            }
        }

        protected abstract void InitializePhases();

        public sealed override void CustomAI()
        {
            _phaseTimer++;
            _attackTimer++;

            // 1. 阶段转换检查
            if (_phaseTimer / 60f > MinPhaseDuration)
            {
                int nextPhaseId = CurrentPhase?.TransitionCondition?.Invoke(NPC) ?? -1;
                if (nextPhaseId != -1 && Phases.Any(p => p.Id == nextPhaseId))
                {
                    SwitchPhase(nextPhaseId);
                    return; // 切换后，下一帧再执行AI
                }
            }

            // 2. 行为执行
            if (_currentBehavior != null)
            {
                var state = _currentBehavior.Evaluate();
                if (state != NodeState.Running)
                {
                    _currentAttack?.OnFinished();
                    _currentBehavior = null;
                    _attackTimer = (int)(_currentAttack?.Cooldown * 60 ?? 0);
                    _currentAttack = null;
                }
            }
            else
            {
                // 3. 选择新行为
                SelectNextBehavior();
            }
        }

        private void SelectNextBehavior()
        {
            _currentAttack = CurrentPhase.SelectAttack();
            if (_currentAttack != null)
            {
                _currentAttack.OnSelected();
                _currentBehavior = _currentAttack.GetBehavior(NPC);
            }
            else if (CurrentPhase.DefaultBehavior != null)
            {
                _currentBehavior = CurrentPhase.DefaultBehavior();
            }
            _currentBehavior?.Reset();
            _attackTimer = 0;
        }

        protected void SwitchPhase(int phaseId)
        {
            var newPhase = Phases.FirstOrDefault(p => p.Id == phaseId);
            if (newPhase == null)
                return;

            CurrentPhase?.OnExitPhase?.Invoke(NPC);

            CurrentPhase = newPhase;

            _currentAttack = null;
            _currentBehavior = null;
            _phaseTimer = 0;
            _attackTimer = 9999; // 确保立即选择新行为

            CurrentPhase.OnEnterPhase?.Invoke(NPC);
        }
    }
}
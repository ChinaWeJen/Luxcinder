using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Core.BehaviorTree;
using Terraria;

namespace Luxcinder.Content.NPCs.Core.BossBase
{
    public enum AttackSelectionStrategy
    {
        Sequential,
        WeightedRandom
    }

    public class BossPhase
    {
        public int Id { get; }
        public string Name { get; }
        public List<IAttackPattern> Attacks { get; } = new();
        public Func<NPC, int> TransitionCondition { get; set; }
        public Action<NPC> OnEnterPhase { get; set; }
        public Action<NPC> OnExitPhase { get; set; }
        public Func<Node> DefaultBehavior { get; set; }
        public AttackSelectionStrategy SelectionStrategy { get; set; } = AttackSelectionStrategy.Sequential;

        private int _sequentialIndex = 0;
        private Random _random = new();

        public BossPhase(int id, string name)
        {
            Id = id;
            Name = name;
        }

        public void AddAttack(IAttackPattern attack) => Attacks.Add(attack);
        public void AddAttacks(params IAttackPattern[] attacks) => Attacks.AddRange(attacks);

        public IAttackPattern SelectAttack()
        {
            if (Attacks.Count == 0) return null;

            if (SelectionStrategy == AttackSelectionStrategy.WeightedRandom)
            {
                float totalWeight = Attacks.Sum(a => a.Weight);
                double randomValue = _random.NextDouble() * totalWeight;
                foreach (var attack in Attacks)
                {
                    if (randomValue < attack.Weight) return attack;
                    randomValue -= attack.Weight;
                }
            }
            
            // Sequential or fallback
            var selected = Attacks[_sequentialIndex];
            _sequentialIndex = (_sequentialIndex + 1) % Attacks.Count;
            return selected;
        }
    }
}

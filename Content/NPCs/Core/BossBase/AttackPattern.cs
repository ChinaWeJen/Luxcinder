using Luxcinder.Core.BehaviorTree;
using Terraria;

namespace Luxcinder.Content.NPCs.Core.BossBase
{
    public abstract class AttackPattern : IAttackPattern
    {
        public string Name { get; }
        public float Cooldown { get; protected set; }
        public float Weight { get; protected set; }

        protected AttackPattern(string name, float cooldown, float weight)
        {
            Name = name;
            Cooldown = cooldown;
            Weight = weight;
        }

        public abstract Node GetBehavior(NPC npc);
        public virtual void OnSelected() { }
        public virtual void OnFinished() { }
    }
}

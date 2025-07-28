using Luxcinder.Core.BehaviorTree;
using Terraria;

namespace Luxcinder.Content.NPCs.Core.BossBase
{
    public interface IAttackPattern
    {
        string Name { get; }
        Node GetBehavior(NPC npc);
        float Cooldown { get; }
        float Weight { get; }
        void OnSelected();
        void OnFinished();
    }
}

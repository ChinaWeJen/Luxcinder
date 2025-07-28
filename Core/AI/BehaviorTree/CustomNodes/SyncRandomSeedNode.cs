using Terraria;
using Terraria.ID;

namespace Luxcinder.Core.BehaviorTree.CustomNodes
{
    public class SyncRandomSeedNode : Node
    {
        private readonly NPC _npc;
        private readonly int _aiIndex; // 0-3 for ai, 4-7 for localAI (as a convention)

        public SyncRandomSeedNode(NPC npc, int aiIndex)
        {
            _npc = npc;
            _aiIndex = aiIndex;
        }

        public override NodeState Evaluate()
        {
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                float seed = Main.rand.Next(10000);
                if (_aiIndex < 4)
                    _npc.ai[_aiIndex] = seed;
                else
                    _npc.localAI[_aiIndex - 4] = seed;
                
                _npc.netUpdate = true;
            }
            return NodeState.Success;
        }
    }
}

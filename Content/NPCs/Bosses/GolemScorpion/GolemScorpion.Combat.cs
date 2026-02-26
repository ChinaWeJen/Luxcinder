using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    public partial class GolemScorpion : ModNPC
    {
        public override void ModifyIncomingHit(ref NPC.HitModifiers modifiers)
        {
            if (_rageHealUsed)
                return;

            if (CurrentState == AIState.Spawning ||
                CurrentState == AIState.Dying ||
                CurrentState == AIState.RageHeal)
            {
                return;
            }

            if (NPC.life <= 0 || NPC.lifeMax <= 0)
                return;

            int threshold = (int)System.MathF.Ceiling(NPC.lifeMax * RageHealTriggerLifeRatio);
            threshold = System.Math.Max(1, threshold);

            int allowed = NPC.life - threshold;
            if (allowed <= 0)
            {
                modifiers.SetMaxDamage(0);
                return;
            }

            modifiers.SetMaxDamage(allowed);
        }
    }
}

#nullable enable
using Luxcinder.Functions.Defs;
using Microsoft.Xna.Framework;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang.LinkedEntities;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private int _bubblesCooldownTicks;
    private int _bubblesAliveLastTick;
    private bool _bubblesPhase2PlusModeLastTick;
    private readonly int[] _bubbleNpcIndices = new[] { -1, -1, -1 };

    private void UpdatePassiveBubbles()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        FleshSacrificedFangBubblesDef bubbles = _bossDef?.Bubbles ?? new FleshSacrificedFangBubblesDef();
        if (!bubbles.Enabled)
        {
            _bubblesCooldownTicks = 0;
            _bubblesAliveLastTick = 0;
            _bubblesPhase2PlusModeLastTick = false;
            DespawnCachedBubbles();
            return;
        }

        // "Bubbles phase 2": spawn N bubbles in a single "cast", then do not replace popped bubbles
        // until the next cast (cooldown). This prevents the old behavior of immediately maintaining the max.
        float hpPct = NPC.lifeMax <= 0 ? 0f : NPC.life / (float)NPC.lifeMax;
        int desiredMax = GetDesiredBubbleMax(bubbles);
        if (desiredMax < 0)
            desiredMax = 0;
        if (desiredMax > _bubbleNpcIndices.Length)
            desiredMax = _bubbleNpcIndices.Length;
        int alive = CleanupAndCountBubbles();

        // Phase 2+ (hp <= 50% and not in transition): do NOT maintain bubbles at max.
        // Only "cast" on cooldown; popped bubbles won't be replaced until the next cast.
        bool phase2PlusMode = !_phase2TransitionActive && hpPct <= 0.50f && desiredMax > 0;
        if (phase2PlusMode)
        {
            if (_bubblesCooldownTicks < 0)
                _bubblesCooldownTicks = 0;

            // If we just entered phase2+ while already having bubbles (e.g. phase1 previously maintained them),
            // start a cooldown cycle so popping one doesn't instantly trigger a refill.
            if (!_bubblesPhase2PlusModeLastTick && _bubblesCooldownTicks == 0 && alive > 0)
                _bubblesCooldownTicks = bubbles.CooldownTicks;

            if (_bubblesCooldownTicks > 0)
                _bubblesCooldownTicks--;

            // Cast on cooldown: refill up to desiredMax, then immediately restart the cooldown
            // (even if nothing spawned) to avoid "cooldown stays at 0 while full".
            if (_bubblesCooldownTicks <= 0)
            {
                int toSpawn = desiredMax - alive;
                for (int i = 0; i < toSpawn; i++)
                    TrySpawnBubble();

                _bubblesCooldownTicks = bubbles.CooldownTicks;
            }

            _bubblesAliveLastTick = CleanupAndCountBubbles();
            _bubblesPhase2PlusModeLastTick = true;
            return;
        }
        _bubblesPhase2PlusModeLastTick = false;

        if (_bubblesAliveLastTick > 0 && alive == 0)
            _bubblesCooldownTicks = bubbles.CooldownTicks;

        if (_bubblesCooldownTicks > 0)
            _bubblesCooldownTicks--;

        if (_bubblesCooldownTicks <= 0 && alive < desiredMax)
        {
            int toSpawn = desiredMax - alive;
            for (int i = 0; i < toSpawn; i++)
                TrySpawnBubble();
        }

        _bubblesAliveLastTick = CleanupAndCountBubbles();
    }

    private int GetDesiredBubbleMax(FleshSacrificedFangBubblesDef bubbles)
    {
        float hpPct = NPC.lifeMax <= 0 ? 0f : NPC.life / (float)NPC.lifeMax;
        if (hpPct <= 0.25f)
            return bubbles.MaxAt25Pct;
        if (hpPct <= 0.50f)
            return bubbles.MaxAt50Pct;
        return bubbles.MaxAt100Pct;
    }

    private int CleanupAndCountBubbles()
    {
        int count = 0;
        int bubbleType = ModContent.NPCType<FleshIchorBubble>();
        for (int i = 0; i < _bubbleNpcIndices.Length; i++)
        {
            int idx = _bubbleNpcIndices[i];
            if (idx < 0 || idx >= Main.maxNPCs)
            {
                _bubbleNpcIndices[i] = -1;
                continue;
            }

            NPC n = Main.npc[idx];
            if (!n.active || n.type != bubbleType)
            {
                _bubbleNpcIndices[i] = -1;
                continue;
            }

            count++;
        }
        return count;
    }

    private void ClearBubbleCache()
    {
        for (int i = 0; i < _bubbleNpcIndices.Length; i++)
            _bubbleNpcIndices[i] = -1;
    }

    private void DespawnCachedBubbles()
    {
        int bubbleType = ModContent.NPCType<FleshIchorBubble>();
        for (int i = 0; i < _bubbleNpcIndices.Length; i++)
        {
            int idx = _bubbleNpcIndices[i];
            _bubbleNpcIndices[i] = -1;
            if (idx < 0 || idx >= Main.maxNPCs)
                continue;

            NPC n = Main.npc[idx];
            if (!n.active || n.type != bubbleType)
                continue;

            n.active = false;
            n.netUpdate = true;
        }
    }

    private void TrySpawnBubble()
    {
        int slot = -1;
        for (int i = 0; i < _bubbleNpcIndices.Length; i++)
        {
            if (_bubbleNpcIndices[i] < 0)
            {
                slot = i;
                break;
            }
        }
        if (slot < 0)
            return;

        Vector2 spawnPos = NPC.Center + Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(140f, 220f);
        int idx = NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<FleshIchorBubble>());
        if (idx < 0 || idx >= Main.maxNPCs)
            return;

        NPC n = Main.npc[idx];
        n.ai[0] = NPC.whoAmI;
        n.netUpdate = true;

        _bubbleNpcIndices[slot] = idx;
    }
}

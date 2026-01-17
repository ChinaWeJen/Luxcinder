#nullable enable
using Luxcinder.Functions.Defs;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private int _bubblesCooldownTicks;
    private int _bubblesAliveLastTick;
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
            DespawnCachedBubbles();
            return;
        }

        int desiredMax = GetDesiredBubbleMax(bubbles);
        int alive = CleanupAndCountBubbles();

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

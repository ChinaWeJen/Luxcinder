using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.AquariusMirus;

public sealed partial class AquariusMirus
{
    internal const int PillarCount = 4;
    internal const int InnerPillarDelay = 12;
    internal const int OuterPillarDelay = 24;
    private const int HistoryLength = OuterPillarDelay + 1;

    private readonly Vector2[] _pillarFollowHistory = new Vector2[HistoryLength];
    private int _historyHead;
    private bool _historyInitialized;
    private int _pillarCheckCooldown;

    // ai[0] belongs to the authority skill; ai[1] is the synchronized hover clock.
    internal float PillarHoverTime => NPC.ai[1];

    internal Vector2 GetDelayedCenter(int delay)
    {
        if (!_historyInitialized)
            return NPC.Center;

        int index = (_historyHead - System.Math.Clamp(delay, 0, OuterPillarDelay) + HistoryLength) % HistoryLength;
        return _pillarFollowHistory[index];
    }

    private void UpdatePillarFormation()
    {
        NPC.ai[1]++;
        if (!_historyInitialized)
        {
            System.Array.Fill(_pillarFollowHistory, NPC.Center);
            _historyInitialized = true;
        }

        _historyHead = (_historyHead + 1) % HistoryLength;
        _pillarFollowHistory[_historyHead] = NPC.Center;

        if (Main.netMode == NetmodeID.MultiplayerClient || (!IsIntroducing && _pillarCheckCooldown-- > 0))
            return;

        _pillarCheckCooldown = 60;
        int occupiedSlots = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC pillar = Main.npc[i];
            if (IsOwnedPillar(pillar) && (uint)(int)pillar.ai[1] < PillarCount)
                occupiedSlots |= 1 << (int)pillar.ai[1];
        }

        for (int slot = 0; slot < PillarCount; slot++)
        {
            if (IsIntroducing && IntroTick < AquariusIntroTimeline.LaunchTick(slot))
                continue;
            if ((occupiedSlots & (1 << slot)) != 0)
                continue;

            Vector2 center = IsIntroducing
                ? AquariusIntroTimeline.PillarPosition(IntroTick - AquariusIntroTimeline.LaunchTick(slot),
                    slot, IntroOrigin, NPC.Center + FloatingStonePillar.GetFormationOffset(slot))
                : NPC.Center + FloatingStonePillar.GetFormationOffset(slot);
            int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)center.X, (int)center.Y,
                ModContent.NPCType<FloatingStonePillar>(), ai0: NPC.whoAmI + 1,
                ai1: slot, Target: NPC.target);
            if ((uint)index >= Main.maxNPCs)
                continue;

            NPC pillar = Main.npc[index];
            pillar.Center = center;
            pillar.netUpdate = true;
        }

        // Also synchronizes the hover clock for clients joining an ongoing fight.
        if (!IsIntroducing) NPC.netUpdate = true;
    }

    private bool IsOwnedPillar(NPC pillar) => pillar.active
        && pillar.type == ModContent.NPCType<FloatingStonePillar>()
        && pillar.ai[0] == NPC.whoAmI + 1;

    public override void OnKill()
    {
        ClearOwnedPillars();
        ClearOwnedTrident();
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (global::Luxcinder.Content.Tiles.Building.StoryRuins.RuinsEncounterStateSystem.Complete(NPC.whoAmI))
            return;
        LuxcinderWorld.downedAquariusMirus = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private void ClearOwnedPillars()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC pillar = Main.npc[i];
            if (IsOwnedPillar(pillar))
                FloatingStonePillar.Despawn(pillar);
        }
    }
}

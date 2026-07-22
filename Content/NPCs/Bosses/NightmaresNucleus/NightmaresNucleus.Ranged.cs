using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const int DevourerSpawnIntervalTicks = BreathIntervalTicks;
    private const int DevourerSpawnMinCount = 2;
    private const int DevourerSpawnMaxCount = 4;
    private const int DevourerMaxAlive = 7;
    private const int DevourerCastLockTicks = WormholePupilFrameCount * WormholePupilFrameTicks;

    private void TryShootRangedAttack()
    {
        if ((NucleusPhase)_combatPhase < NucleusPhase.Health80To60)
            return;

        if (_devourerLockTicks > 0)
            return;

        if (IsLaserVisualActive)
            return;

        NPCUtils.TargetIfRequired(this);
        if (!NPC.HasValidTarget)
            return;

        _breathTimer++;
        if (_breathTimer < BreathIntervalTicks)
            return;

        _breathTimer = 0;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        var target = NPCUtils.GetTargetPlayer(NPC.target);
        if (target == null)
            return;

        bool useDecayed = (NucleusPhase)_combatPhase >= NucleusPhase.Health40To20;
        _rangedAttackSyncId++;
        _rangedAttackWasDecayed = useDecayed;
        NPC.netUpdate = true;

        Vector2 spawnPos = NPC.Center + new Vector2(BreathSpawnOffsetX, BreathSpawnOffsetY);
        if (useDecayed)
        {
            StartPupilFullAnimation();
            SpawnDecayedStarfire(spawnPos);
        }
        else
        {
            StartPupilSnipeAnimation();
            Vector2 dir = (target.Center - spawnPos).SafeNormalize(Vector2.UnitY);
            Vector2 velocity = dir * BreathSpeed;
            var proj = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                spawnPos,
                velocity,
                ModContent.ProjectileType<NightmaresBreath>(),
                BreathDamage,
                0f);
            proj.netUpdate = true;
            _usedBreath = true;
        }
        TrySummonGrasp();
    }

    private void TrySpawnDevourers()
    {
        NucleusPhase phase = (NucleusPhase)_combatPhase;
        if (phase != NucleusPhase.Health60To40 && phase != NucleusPhase.Health80To60)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (_devourerLockTicks > 0)
            return;

        _devourerTimer++;
        if (_devourerTimer < DevourerSpawnIntervalTicks)
            return;

        _devourerTimer = 0;

        int type = NPCID.EaterofSouls;
        int alive = CountSummonedDevourers();
        if (alive >= DevourerMaxAlive)
            return;

        int count = Main.rand.Next(DevourerSpawnMinCount, DevourerSpawnMaxCount + 1);
        count = Math.Min(count, DevourerMaxAlive - alive);
        if (count <= 0)
            return;

        Vector2 spawnPos = NPC.Center + new Vector2(BreathSpawnOffsetX, BreathSpawnOffsetY);
        _rangedAttackSyncId++;
        _rangedAttackWasDecayed = true;
        NPC.netUpdate = true;
        StartPupilFullAnimation();
        _devourerLockTicks = DevourerCastLockTicks;

        for (int i = 0; i < count; i++)
        {
            Vector2 offset = Main.rand.NextVector2Circular(48f, 24f);
            var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), (int)(spawnPos.X + offset.X), (int)(spawnPos.Y + offset.Y), type);
            npc.GetGlobalNPC<EaterOfSoulsGrowGlobalNPC>().BeginSpawnAnimation(npc, NPC.whoAmI);
            npc.netUpdate = true;
        }
    }

    private int CountSummonedDevourers()
    {
        int count = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != NPCID.EaterofSouls)
                continue;

            if (candidate.GetGlobalNPC<EaterOfSoulsGrowGlobalNPC>().IsSummonedBy(NPC.whoAmI))
                count++;
        }

        return count;
    }

    private void ClearSummonedDevourers()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != NPCID.EaterofSouls)
                continue;

            if (!candidate.GetGlobalNPC<EaterOfSoulsGrowGlobalNPC>().IsSummonedBy(NPC.whoAmI))
                continue;

            candidate.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
        }
    }

    private void SpawnDecayedStarfire(Vector2 spawnPos)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int count = Main.rand.Next(DecayedStarfireMinCount, DecayedStarfireMaxCount + 1);
        for (int i = 0; i < count; i++)
        {
            float angle = Main.rand.NextFloat(0f, MathHelper.TwoPi);
            Vector2 velocity = angle.ToRotationVector2() * DecayedStarfireLaunchSpeed;
            var proj = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                spawnPos,
                velocity,
                ModContent.ProjectileType<DecayedProjectile1>(),
                DecayedStarfireDamage,
                0f);
            proj.ai[0] = Main.rand.Next(DecayedStarfireMinTravelTicks, DecayedStarfireMaxTravelTicks + 1);
            proj.ai[1] = DecayedStarfirePauseTicks;
            proj.netUpdate = true;
        }
    }
}

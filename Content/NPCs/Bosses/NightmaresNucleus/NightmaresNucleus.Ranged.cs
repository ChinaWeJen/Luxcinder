using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private void TryShootRangedAttack()
    {
        if ((NucleusPhase)_combatPhase < NucleusPhase.StaticMulti)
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

        bool useDecayed = (NucleusPhase)_combatPhase >= NucleusPhase.Coordination;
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

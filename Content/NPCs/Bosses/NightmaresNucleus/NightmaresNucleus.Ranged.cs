using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.Systems;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const int BreathVolleyCount = 3;
    private const int BreathVolleyIntervalTicks = 12;
    private const float BreathVolleySpreadDegrees = 20f;
    private const int DevourerSpawnMinCount = 1;
    private const int DevourerSpawnMaxCount = 1;
    private const int DevourerMaxAlive = 7;
    private const int DevourerCastLockTicks = WormholePupilFrameCount * WormholePupilFrameTicks;

    private float _breathVolleyBaseAngle;
    private int _breathVolleyShotsFired;

    private void BeginNightmareBreathVolley()
    {
        NPCUtils.TargetIfRequired(this);
        if (!NPC.HasValidTarget)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        var target = NPCUtils.GetTargetPlayer(NPC.target);
        if (target == null)
            return;

        Vector2 spawnPos = NPC.Center + new Vector2(BreathSpawnOffsetX, BreathSpawnOffsetY);
        _breathVolleyBaseAngle = (target.Center - spawnPos).SafeNormalize(Vector2.UnitY).ToRotation();
        _breathVolleyShotsFired = 0;
        _rangedAttackSyncId++;
        _rangedAttackWasDecayed = false;
        NPC.netUpdate = true;
        StartPupilSnipeAnimation();
        FireNextNightmareBreath();
    }

    private void UpdateNightmareBreathVolley()
    {
        if (_breathVolleyShotsFired >= BreathVolleyCount)
            return;

        if (_directorTimer >= _breathVolleyShotsFired * BreathVolleyIntervalTicks)
            FireNextNightmareBreath();
    }

    private void FireNextNightmareBreath()
    {
        float offsetDegrees = (_breathVolleyShotsFired - (BreathVolleyCount - 1) * 0.5f) * BreathVolleySpreadDegrees;
        Vector2 velocity = (_breathVolleyBaseAngle + MathHelper.ToRadians(offsetDegrees)).ToRotationVector2() * BreathSpeed;
        Vector2 spawnPos = NPC.Center + new Vector2(BreathSpawnOffsetX, BreathSpawnOffsetY);
        Projectile proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            spawnPos,
            velocity,
            ModContent.ProjectileType<NightmaresBreath>(),
            BreathDamage,
            0f);
        if (proj.ModProjectile is INightmaresNucleusOwnedProjectile owned)
            owned.BindToBoss(NPC.whoAmI);
        proj.netUpdate = true;
        _breathVolleyShotsFired++;
    }

    private void CastDecayedStarfire(int decayedTravelTicks = 0)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _rangedAttackSyncId++;
        _rangedAttackWasDecayed = true;
        NPC.netUpdate = true;
        StartPupilFullAnimation();
        Vector2 spawnPos = NPC.Center + new Vector2(BreathSpawnOffsetX, BreathSpawnOffsetY);
        SpawnDecayedStarfire(spawnPos, decayedTravelTicks);
    }

    private void CastDevourers()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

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
            // 原版噬魂者 22/44/66；直接覆盖成旧版 ×0.2 后的基准（4/9/13）。
            npc.damage = NPCUtils.DifficultyValue(4, 9, 13);
            npc.defDamage = npc.damage;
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

    private void SpawnDecayedStarfire(Vector2 spawnPos, int travelTicksOverride = 0)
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
            proj.ai[0] = travelTicksOverride > 0
                ? travelTicksOverride
                : Main.rand.Next(DecayedStarfireMinTravelTicks, DecayedStarfireMaxTravelTicks + 1);
            proj.ai[1] = DecayedStarfirePauseTicks;
            if (proj.ModProjectile is INightmaresNucleusOwnedProjectile owned)
                owned.BindToBoss(NPC.whoAmI);
            proj.netUpdate = true;
        }
    }
}

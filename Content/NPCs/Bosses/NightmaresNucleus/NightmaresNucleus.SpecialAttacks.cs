using Microsoft.Xna.Framework;
using System.Collections.Generic;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Content.Effects;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    private const int EvilJokeMinDecoys = 3;
    private const int EvilJokeMaxDecoys = 6;
    private const int EvilJokeDecoyIntervalTicks = 24;
    private const int EvilJokeTrackingTicks = 34;
    private const int EvilJokeBeamTicks = 180;
    private const int PainShroudMaxShots = 15;
    private const int PainShroudShotIntervalTicks = 27;
    private const int PainShroudTelegraphTicks = 44;
    private const int PainShroudTrackingTicks = 18;
    private const int PainShroudFinalHoldTicks = 45;
    private const int PainShroudRetireIntervalTicks = 12;
    private const int PainShroudBeamLifetimeTicks = 360;
    private const float PainShroudPreviousAngleGapDegrees = 28f;
    private const float PainShroudActiveAngleGapDegrees = 14f;
    private const int InfiniteNightmareDurationTicks = 180;
    private const int InfiniteNightmareSpawnTick = 90;
    private const int CorruptedStarJokeStartTick = 30;
    private const float EncounterPlayerRange = 3200f;
    private static int CorruptedStarJokeDamage => NPCUtils.CalculateProjectileDamage(30, 48, 66);
    private static int PainShroudDamage => NPCUtils.CalculateProjectileDamage(18, 32, 42);

    private readonly float[] _painShroudAngles = new float[PainShroudMaxShots];
    private readonly float[] _painShroudAngleBiases = new float[PainShroudMaxShots];
    private readonly byte[] _painShroudAimModes = new byte[PainShroudMaxShots];
    private readonly int[] _painShroudTelegraphIds = new int[PainShroudMaxShots];
    private readonly Queue<int> _painShroudActiveBeams = new();
    private float _evilJokeTrueAngle;
    private bool _specialLaserActive;
    private bool _infiniteGraspsSpawned;
    private bool _finalTransitionCompleted;
    private bool _finalTransitionVisualReceived;
    private int _finalTransitionVisualTicks;
    private int _evilJokeStartTick;
    private int _evilJokeDecoyCount;
    private int _evilJokeDecoysSpawned;
    private int _evilJokeTrueTelegraphId = -1;
    private int _painShroudShotCount;
    private int _painShroudTelegraphsSpawned;
    private int _painShroudShotsFired;
    private int _painShroudBeamsRetired;

    private void BeginCorruptedStarJoke()
    {
        _evilJokeDecoyCount = Main.rand.Next(EvilJokeMinDecoys, EvilJokeMaxDecoys + 1);
        int synchronizedFireTick = CorruptedStarJokeStartTick
            + _evilJokeDecoyCount * EvilJokeDecoyIntervalTicks
            + LaserTelegraphTicks;
        int synchronizedTravelTicks = synchronizedFireTick - DecayedStarfirePauseTicks;
        CastDecayedStarfire(synchronizedTravelTicks);
        _evilJokeStartTick = CorruptedStarJokeStartTick;
        _specialLaserActive = true;
    }

    private void StartEvilJokeSequence(int startTick)
    {
        _specialLaserActive = true;
        _evilJokeStartTick = startTick;
        _evilJokeTrueAngle = GetPredictiveTargetAngle();
        if (_evilJokeDecoyCount < EvilJokeMinDecoys || _evilJokeDecoyCount > EvilJokeMaxDecoys)
            _evilJokeDecoyCount = Main.rand.Next(EvilJokeMinDecoys, EvilJokeMaxDecoys + 1);
        _evilJokeDecoysSpawned = 0;
        _evilJokeTrueTelegraphId = -1;
        NPC.netUpdate = true;
    }

    private void UpdateEvilJoke()
    {
        int elapsed = _directorTimer - _evilJokeStartTick;
        if (elapsed < 0)
            return;

        int trueTelegraphTick = _evilJokeDecoyCount * EvilJokeDecoyIntervalTicks;
        int fireTick = trueTelegraphTick + LaserTelegraphTicks;

        if (_evilJokeDecoysSpawned < _evilJokeDecoyCount
            && elapsed >= _evilJokeDecoysSpawned * EvilJokeDecoyIntervalTicks)
        {
            SpawnDecoyTelegraph(fireTick - elapsed + 2);
            _evilJokeDecoysSpawned++;
        }

        if (elapsed == trueTelegraphTick)
        {
            _evilJokeTrueAngle = GetPredictiveTargetAngle();
            _evilJokeTrueTelegraphId = SpawnSpecialTelegraph(
                _evilJokeTrueAngle,
                isDecoy: false,
                LaserTelegraphTicks + 1,
                EvilJokeTrackingTicks);
        }
        else if (elapsed > trueTelegraphTick && elapsed < trueTelegraphTick + EvilJokeTrackingTicks)
        {
            UpdateEvilJokeTrueAim();
        }
        else if (elapsed == fireTick)
        {
            CaptureEvilJokeTelegraphAngle();
            ClearEvilJokeDecoys();
            SpawnFixedLaser(
                _evilJokeTrueAngle,
                EvilJokeBeamTicks,
                emitOriginRing: true,
                damage: CorruptedStarJokeDamage,
                empowered: true);
        }
        else if (elapsed >= fireTick + EvilJokeBeamTicks)
        {
            CompleteDirectorAttack();
        }
    }

    private void UpdateCorruptedStarJoke()
    {
        if (_directorTimer == _evilJokeStartTick)
            StartEvilJokeSequence(_evilJokeStartTick);

        UpdateEvilJoke();
    }

    private void SpawnDecoyTelegraph(int timeLeft)
    {
        float angle;
        do
        {
            angle = Main.rand.NextFloat(0f, MathHelper.TwoPi);
        }
        while (System.Math.Abs(MathHelper.WrapAngle(angle - _evilJokeTrueAngle)) < MathHelper.ToRadians(50f));

        SpawnSpecialTelegraph(angle, isDecoy: true, timeLeft);
    }

    private void UpdateEvilJokeTrueAim()
    {
        _evilJokeTrueAngle = GetPredictiveTargetAngle();
        if (_evilJokeTrueTelegraphId < 0 || _evilJokeTrueTelegraphId >= Main.maxProjectiles)
            return;

        Projectile telegraph = Main.projectile[_evilJokeTrueTelegraphId];
        if (!telegraph.active || telegraph.ModProjectile is not NightmareLaserTelegraph)
            return;

        telegraph.ai[0] = _evilJokeTrueAngle;
        int trackingAge = _directorTimer - _evilJokeStartTick - _evilJokeDecoyCount * EvilJokeDecoyIntervalTicks;
        if (trackingAge % 3 == 0 || trackingAge == EvilJokeTrackingTicks - 1)
            telegraph.netUpdate = true;
    }

    private void CaptureEvilJokeTelegraphAngle()
    {
        if (_evilJokeTrueTelegraphId < 0 || _evilJokeTrueTelegraphId >= Main.maxProjectiles)
            return;

        Projectile telegraph = Main.projectile[_evilJokeTrueTelegraphId];
        if (telegraph.active && telegraph.ModProjectile is NightmareLaserTelegraph)
            _evilJokeTrueAngle = telegraph.ai[0];
    }

    private void ClearEvilJokeDecoys()
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (!projectile.active
                || projectile.ModProjectile is not NightmareLaserTelegraph telegraph
                || !telegraph.IsOwnedBy(NPC.whoAmI)
                || !telegraph.IsDecoy)
                continue;

            projectile.Kill();
        }
    }

    private void BeginPainShroud()
    {
        _specialLaserActive = true;
        _painShroudShotCount = Main.masterMode
            ? Main.rand.Next(13, 16)
            : Main.expertMode
                ? Main.rand.Next(10, 13)
                : Main.rand.Next(7, 10);
        _painShroudTelegraphsSpawned = 0;
        _painShroudShotsFired = 0;
        _painShroudBeamsRetired = 0;
        _painShroudActiveBeams.Clear();
        for (int i = 0; i < _painShroudTelegraphIds.Length; i++)
            _painShroudTelegraphIds[i] = -1;

        SpawnPainShroudTelegraph(0);
        _painShroudTelegraphsSpawned = 1;

        NPC.netUpdate = true;
    }

    private void UpdatePainShroud()
    {
        while (_painShroudTelegraphsSpawned < _painShroudShotCount
            && _directorTimer >= _painShroudTelegraphsSpawned * PainShroudShotIntervalTicks)
        {
            SpawnPainShroudTelegraph(_painShroudTelegraphsSpawned);
            _painShroudTelegraphsSpawned++;
        }

        UpdatePainShroudTracking();

        while (_painShroudShotsFired < _painShroudShotCount
            && _directorTimer >= GetPainShroudFireTick(_painShroudShotsFired))
        {
            FirePainShroudBeam(_painShroudShotsFired);
            _painShroudShotsFired++;
        }

        int finalFireTick = GetPainShroudFireTick(_painShroudShotCount - 1);
        int retireStartTick = finalFireTick + PainShroudFinalHoldTicks;
        if (_directorTimer < retireStartTick)
            return;

        int expectedRetired = 1 + (_directorTimer - retireStartTick) / PainShroudRetireIntervalTicks;
        while (_painShroudBeamsRetired < expectedRetired && _painShroudActiveBeams.Count > 0)
        {
            ClearLaserById(_painShroudActiveBeams.Dequeue());
            _painShroudBeamsRetired++;
        }

        if (_painShroudActiveBeams.Count == 0)
            CompleteDirectorAttack();
    }

    private static int GetPainShroudFireTick(int shotIndex)
    {
        return shotIndex * PainShroudShotIntervalTicks + PainShroudTelegraphTicks;
    }

    private void SpawnPainShroudTelegraph(int shotIndex)
    {
        byte previousMode = shotIndex > 0 ? _painShroudAimModes[shotIndex - 1] : byte.MaxValue;
        byte mode;
        do
        {
            mode = (byte)Main.rand.Next(3);
        }
        while (mode == previousMode);

        _painShroudAimModes[shotIndex] = mode;
        _painShroudAngleBiases[shotIndex] = mode switch
        {
            1 => MathHelper.ToRadians(Main.rand.NextFloat(32f, 68f)),
            2 => MathHelper.ToRadians(Main.rand.NextFloat(-68f, -32f)),
            _ => MathHelper.ToRadians(Main.rand.NextFloat(-10f, 10f))
        };
        _painShroudAngles[shotIndex] = CalculatePainShroudAngle(shotIndex);
        _painShroudTelegraphIds[shotIndex] = SpawnSpecialTelegraph(
            _painShroudAngles[shotIndex],
            isDecoy: false,
            PainShroudTelegraphTicks + 1,
            PainShroudTrackingTicks);
    }

    private void UpdatePainShroudTracking()
    {
        for (int i = _painShroudShotsFired; i < _painShroudTelegraphsSpawned; i++)
        {
            int telegraphAge = _directorTimer - i * PainShroudShotIntervalTicks;
            if (telegraphAge < 0 || telegraphAge >= PainShroudTrackingTicks)
                continue;

            float angle = CalculatePainShroudAngle(i);
            _painShroudAngles[i] = angle;
            int id = _painShroudTelegraphIds[i];
            if (id < 0 || id >= Main.maxProjectiles)
                continue;

            Projectile telegraph = Main.projectile[id];
            if (!telegraph.active || telegraph.ModProjectile is not NightmareLaserTelegraph)
                continue;

            telegraph.ai[0] = angle;
            if (telegraphAge % 3 == 0 || telegraphAge == PainShroudTrackingTicks - 1)
                telegraph.netUpdate = true;
        }
    }

    private float CalculatePainShroudAngle(int shotIndex)
    {
        NPCUtils.TargetIfRequired(this);
        Player target = NPCUtils.GetTargetPlayer(NPC.target);
        float candidate;
        if (target == null)
        {
            candidate = shotIndex > 0
                ? _painShroudAngles[shotIndex - 1] + MathHelper.ToRadians(137.5f)
                : 0f;
        }
        else
        {
            Vector2 lead = target.velocity * 20f;
            if (lead.LengthSquared() > 240f * 240f)
                lead = lead.SafeNormalize(Vector2.Zero) * 240f;
            candidate = (target.Center + lead - GetLaserOrigin()).SafeNormalize(Vector2.UnitX).ToRotation()
                + _painShroudAngleBiases[shotIndex];
        }

        for (int pass = 0; pass < 4; pass++)
        {
            if (shotIndex > 0)
            {
                candidate = EnforcePainShroudAngleGap(
                    candidate,
                    _painShroudAngles[shotIndex - 1],
                    MathHelper.ToRadians(PainShroudPreviousAngleGapDegrees),
                    shotIndex + pass);
            }

            foreach (int beamId in _painShroudActiveBeams)
            {
                if (beamId < 0 || beamId >= Main.maxProjectiles)
                    continue;
                Projectile beam = Main.projectile[beamId];
                if (!beam.active || beam.ModProjectile is not NightmareLaserBeam)
                    continue;
                candidate = EnforcePainShroudAngleGap(
                    candidate,
                    beam.ai[0],
                    MathHelper.ToRadians(PainShroudActiveAngleGapDegrees),
                    shotIndex + pass);
            }
        }

        return MathHelper.WrapAngle(candidate);
    }

    private static float EnforcePainShroudAngleGap(float angle, float otherAngle, float minimumGap, int shotIndex)
    {
        float delta = MathHelper.WrapAngle(angle - otherAngle);
        if (System.Math.Abs(delta) >= minimumGap)
            return angle;

        float direction = System.Math.Abs(delta) > 0.001f
            ? System.Math.Sign(delta)
            : shotIndex % 2 == 0 ? 1f : -1f;
        return otherAngle + direction * minimumGap;
    }

    private void FirePainShroudBeam(int shotIndex)
    {
        int telegraphId = _painShroudTelegraphIds[shotIndex];
        if (telegraphId >= 0 && telegraphId < Main.maxProjectiles)
        {
            Projectile telegraph = Main.projectile[telegraphId];
            if (telegraph.active && telegraph.ModProjectile is NightmareLaserTelegraph)
                _painShroudAngles[shotIndex] = telegraph.ai[0];
        }

        int maxActiveBeams = Main.expertMode ? 4 : 3;
        while (_painShroudActiveBeams.Count >= maxActiveBeams)
            ClearLaserById(_painShroudActiveBeams.Dequeue());

        int beamId = SpawnFixedLaser(
            _painShroudAngles[shotIndex],
            PainShroudBeamLifetimeTicks,
            emitOriginRing: _painShroudActiveBeams.Count == 0,
            damage: PainShroudDamage,
            growTicksOverride: 16);
        _painShroudActiveBeams.Enqueue(beamId);
    }

    private void BeginInfiniteNightmare()
    {
        ClearAllLaserProjectiles();
        ClearSummonedDevourers();
        ClearDazedGrasps();
        _infiniteGraspsSpawned = false;
        NPC.dontTakeDamage = true;
        StartFinalTransitionVisual();
        NPC.netUpdate = true;
    }

    private void UpdateInfiniteNightmare()
    {
        if (!_infiniteGraspsSpawned && _directorTimer >= InfiniteNightmareSpawnTick)
        {
            SpawnInfiniteGrasps();
            _infiniteGraspsSpawned = true;
        }

        if (_directorTimer >= InfiniteNightmareDurationTicks)
        {
            _finalTransitionCompleted = true;
            CompleteDirectorAttack();
        }
    }

    private void SpawnInfiniteGrasps()
    {
        int type = ModContent.NPCType<NightmaresNucleusGrasp>();
        for (int i = 0; i < 3; i++)
        {
            NPC grasp = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center, type);
            grasp.ai[0] = NPC.whoAmI;
            float orbitScale = i == 2 ? 0.72f : 1f;
            grasp.ai[1] = NightmaresNucleusGrasp.GetPathLength(orbitScale) * i / 3f;
            grasp.ai[2] = i == 1 ? -2f : i + 1f;
            grasp.ai[3] = orbitScale;
            grasp.netUpdate = true;
        }
    }

    private void StartFinalTransitionVisual()
    {
        _finalTransitionVisualTicks = InfiniteNightmareDurationTicks;
        StartPupilFullAnimation();
        if (Main.netMode != NetmodeID.Server)
            SoundEngine.PlaySound(NightmaresNucleusSounds.Roar, NPC.Center);
    }

    private void UpdateFinalTransitionVisual()
    {
        if (_finalTransitionVisualTicks <= 0)
            return;

        UpdateInfiniteNightmareVisualEffects();

        int age = InfiniteNightmareVisualAge;
        _finalTransitionVisualTicks--;
        if (Main.netMode != NetmodeID.Server && VfxSystem.Settings.Intensity > 0f)
        {
            float chargeShake = age < InfiniteNightmareSpawnTick
                ? MathHelper.Lerp(0.15f, 1.15f, age / (float)InfiniteNightmareSpawnTick)
                : MathHelper.Lerp(1.1f, 0.25f, MathHelper.Clamp((age - InfiniteNightmareSpawnTick) / 70f, 0f, 1f));
            ScreenShakeSystem.ShakeAt(NPC.Center, chargeShake * VfxSystem.Settings.FlashGain, 1500f);
        }
    }

    private float GetTargetAngle()
    {
        NPCUtils.TargetIfRequired(this);
        Player target = NPCUtils.GetTargetPlayer(NPC.target);
        return target == null
            ? 0f
            : (target.Center - GetLaserOrigin()).SafeNormalize(Vector2.UnitX).ToRotation();
    }

    private float GetPredictiveTargetAngle()
    {
        NPCUtils.TargetIfRequired(this);
        Player target = NPCUtils.GetTargetPlayer(NPC.target);
        if (target == null)
            return _evilJokeTrueAngle;

        Vector2 lead = target.velocity * 24f;
        if (lead.LengthSquared() > 280f * 280f)
            lead = lead.SafeNormalize(Vector2.Zero) * 280f;
        return (target.Center + lead - GetLaserOrigin()).SafeNormalize(Vector2.UnitX).ToRotation();
    }

    private bool IsEncounterPlayer(Player player)
    {
        return player.active
            && !player.dead
            && Vector2.DistanceSquared(player.Center, NPC.Center) <= EncounterPlayerRange * EncounterPlayerRange;
    }

    private int SpawnSpecialTelegraph(float angle, bool isDecoy, int timeLeft, int trackingTicks = 0)
    {
        Projectile projectile = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            GetLaserOrigin(),
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserTelegraph>(),
            0,
            0f);
        projectile.ai[0] = angle;
        projectile.timeLeft = timeLeft;
        if (projectile.ModProjectile is NightmareLaserTelegraph telegraph)
            telegraph.BindToBoss(NPC.whoAmI, isDecoy, trackingTicks);
        return projectile.whoAmI;
    }

    private int SpawnFixedLaser(
        float angle,
        int timeLeft,
        bool emitOriginRing,
        int? damage = null,
        bool empowered = false,
        int growTicksOverride = 0)
    {
        Projectile projectile = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            GetLaserOrigin(),
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            damage ?? BeamDamage,
            0f);
        projectile.ai[0] = angle;
        projectile.ai[2] = NightmareLaserBeam.FixedStaticMode;
        projectile.timeLeft = timeLeft;
        if (projectile.ModProjectile is NightmareLaserBeam beam)
            beam.BindToBoss(NPC.whoAmI, emitOriginRing, empowered, growTicksOverride);
        return projectile.whoAmI;
    }

    private void StopSpecialLaserAttack()
    {
        if (!_specialLaserActive)
            return;

        _specialLaserActive = false;
        ClearAllLaserProjectiles();
    }
}

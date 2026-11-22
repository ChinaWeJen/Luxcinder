using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

public partial class NightmaresNucleus
{
    // ── 1-1 120° 加速扫射 + 花反击 ──────────────────────────────
    private const int SweepDurationTicks = 110;
    private const int SweepNeedleDelayTicks = 30;
    private const float SweepTotalDegrees = 120f;
    private const float SweepAimOffsetDegrees = 60f;
    private const float SweepHitHalfAngleDegrees = 3.0f;
    private const float SweepMaxLength = 3600f;

    private int _sweepAge;
    private float _sweepStartAngle;
    private readonly Dictionary<int, int> _pendingNeedleFlowers = new();
    private readonly List<int> _needleScratch = new();

    private void BeginSweepLaser()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        NPCUtils.TargetIfRequired(this);
        Player target = NPCUtils.GetTargetPlayer(NPC.target);
        Vector2 origin = GetLaserOrigin();
        float aim = target is not null
            ? (GetAdaptiveAimPosition(target) - origin).SafeNormalize(Vector2.UnitX).ToRotation()
            : 0f;

        // 单向扫：从玩家左侧 60° 顺时针扫到右侧 60°
        _sweepStartAngle = aim - MathHelper.ToRadians(SweepAimOffsetDegrees);
        _sweepAge = 0;
        _pendingNeedleFlowers.Clear();
        SpawnSweepLaser(_sweepStartAngle, SweepTotalDegrees, SweepDurationTicks);
    }

    private int SpawnSweepLaser(float startAngle, float totalDegrees, int duration)
    {
        var proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            GetLaserOrigin(),
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            LaserDamage,
            0f);
        if (proj.ModProjectile is NightmareLaserBeam beam)
        {
            beam.BindToBoss(NPC.whoAmI, emitOriginRing: true);
            beam.BindSweep(startAngle, totalDegrees, duration);
        }
        return proj.whoAmI;
    }

    private void UpdateSweepLaser()
    {
        _sweepAge++;
        float t = MathHelper.Clamp(_sweepAge / (float)SweepDurationTicks, 0f, 1f);
        float angle = _sweepStartAngle + MathHelper.ToRadians(SweepTotalDegrees) * t * t * t;

        if (_sweepAge <= SweepDurationTicks)
            MarkFlowersInSweep(angle);

        FirePendingNeedles();

        if (_sweepAge >= SweepDurationTicks + SweepNeedleDelayTicks + 10)
            CompleteDirectorAttack();
    }

    private void MarkFlowersInSweep(float angle)
    {
        Vector2 origin = GetLaserOrigin();
        float halfAngle = MathHelper.ToRadians(SweepHitHalfAngleDegrees);
        int flowerType = ModContent.NPCType<NightmareFlower>();

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!npc.active || npc.type != flowerType)
                continue;

            Vector2 delta = npc.Center - origin;
            if (delta.LengthSquared() > SweepMaxLength * SweepMaxLength)
                continue;

            if (Math.Abs(MathHelper.WrapAngle(delta.ToRotation() - angle)) > halfAngle)
                continue;

            if (!_pendingNeedleFlowers.ContainsKey(npc.whoAmI))
                _pendingNeedleFlowers[npc.whoAmI] = _sweepAge + SweepNeedleDelayTicks;
        }
    }

    private void FirePendingNeedles()
    {
        if (_pendingNeedleFlowers.Count == 0)
            return;

        _needleScratch.Clear();
        int flowerType = ModContent.NPCType<NightmareFlower>();

        foreach (KeyValuePair<int, int> pair in _pendingNeedleFlowers)
        {
            if (_sweepAge < pair.Value)
                continue;

            NPC flower = Main.npc[pair.Key];
            if (flower is { active: true } && flower.type == flowerType)
                SpawnFlowerNeedles(flower);

            _needleScratch.Add(pair.Key);
        }

        foreach (int id in _needleScratch)
            _pendingNeedleFlowers.Remove(id);
    }

    /// <summary>花被扫过后 30f：以玩家方向为轴，X 形散射 4 枚针形弹。</summary>
    private void SpawnFlowerNeedles(NPC flower)
    {
        NPCUtils.TargetIfRequired(this);
        Player target = NPCUtils.GetTargetPlayer(NPC.target);
        float aim = target is not null
            ? (target.Center - flower.Center).SafeNormalize(Vector2.UnitX).ToRotation()
            : 0f;

        int damage = NPCUtils.DifficultyValue(30, 45, 60);
        for (int i = 0; i < 4; i++)
        {
            float angle = aim + MathHelper.PiOver4 + MathHelper.PiOver2 * i;
            Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                flower.Center,
                angle.ToRotationVector2() * 6.5f,
                ModContent.ProjectileType<NightmareNeedle>(),
                damage,
                0f);
        }
    }

    // ── 2-3 花引导弹 → 曼陀罗弹幕 ─────────────────────────────
    private int _mandalaTimer;
    private readonly List<int> _mandalaCandidates = new();

    private void BeginMandalaFlower()
    {
        _mandalaTimer = 0;

        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int flowerType = ModContent.NPCType<NightmareFlower>();
        _mandalaCandidates.Clear();
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != flowerType)
                continue;
            if (npc.lifeMax <= 0 || npc.life / (float)npc.lifeMax < 0.30f)
                continue;
            _mandalaCandidates.Add(i);
        }

        if (_mandalaCandidates.Count == 0)
            return;

        int targetId = _mandalaCandidates[Main.rand.Next(_mandalaCandidates.Count)];
        Vector2 origin = GetLaserOrigin();
        var seed = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            (Main.npc[targetId].Center - origin).SafeNormalize(Vector2.UnitX) * 3.0f,
            ModContent.ProjectileType<MandalaSeed>(),
            0,
            0f);
        seed.ai[0] = targetId;
        seed.netUpdate = true;
    }

    private void UpdateMandalaFlower()
    {
        // 引导弹命中后由种子自行发射 5 发弧弹；这里只负责收尾
        if (++_mandalaTimer >= 280)
            CompleteDirectorAttack();
    }
}

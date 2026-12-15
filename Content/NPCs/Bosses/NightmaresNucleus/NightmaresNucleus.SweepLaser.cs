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
    private static readonly int SweepDurationTicks = NightmareLaserBeam.ScaleDurationTicks(110);
    private const int SweepNeedleDelayTicks = 30;
    private const float SweepTotalDegrees = 120f;
    private const float SweepAimOffsetDegrees = 60f;
    private const float SweepHitHalfAngleDegrees = 3.0f;
    private const float SweepMaxLength = 3600f;

    private int _sweepAge;
    private float _sweepStartAngle;
    private bool _sweepBeamSpawned;
    private readonly Dictionary<int, PendingFlowerNeedle> _pendingNeedleFlowers = new();
    private readonly List<int> _needleScratch = new();

    /// <summary>被扫到的花：30f 后朝锁定方向射 8 发（米字），方向在扫到那一刻锁定，预警线与弹幕一致。</summary>
    private readonly record struct PendingFlowerNeedle(int FireTick, float Aim);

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
        _sweepBeamSpawned = false;
        _pendingNeedleFlowers.Clear();

        // 先出「长条粒子蓄力」（无伤害），蓄满后才生成真正的扫射光束
        var telegraph = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            Vector2.Zero,
            ModContent.ProjectileType<SweepChargeTelegraph>(),
            0,
            0f);
        telegraph.ai[0] = _sweepStartAngle;
        telegraph.ai[1] = NPC.whoAmI;
        telegraph.timeLeft = SweepChargeTelegraph.TelegraphTicks;
        telegraph.netUpdate = true;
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

        // 蓄力结束：生成正式扫射光束（角度/时长与蓄力条完全对齐）
        if (!_sweepBeamSpawned && _sweepAge >= SweepChargeTelegraph.TelegraphTicks)
        {
            _sweepBeamSpawned = true;
            SpawnSweepLaser(_sweepStartAngle, SweepTotalDegrees, SweepDurationTicks);
        }

        if (!_sweepBeamSpawned)
            return;

        int sweepAge = _sweepAge - SweepChargeTelegraph.TelegraphTicks;
        float t = MathHelper.Clamp(sweepAge / (float)SweepDurationTicks, 0f, 1f);
        float angle = _sweepStartAngle + MathHelper.ToRadians(SweepTotalDegrees) * t * t * t;

        if (sweepAge <= SweepDurationTicks)
            MarkFlowersInSweep(angle);

        FirePendingNeedles();

        if (sweepAge >= SweepDurationTicks + SweepNeedleDelayTicks + 10)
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

            // 生命值低于 50% 的花不响应激光扫射，不发射米字散射弹
            if (!IsFlowerAboveHalfLife(npc))
                continue;

            Vector2 delta = npc.Center - origin;
            if (delta.LengthSquared() > SweepMaxLength * SweepMaxLength)
                continue;

            if (Math.Abs(MathHelper.WrapAngle(delta.ToRotation() - angle)) > halfAngle)
                continue;

            if (_pendingNeedleFlowers.ContainsKey(npc.whoAmI))
                continue;

            float aim = GetAimFrom(npc.Center);
            _pendingNeedleFlowers[npc.whoAmI] = new PendingFlowerNeedle(_sweepAge + SweepNeedleDelayTicks, aim);
            SpawnNeedleTelegraph(npc.Center, aim);
            if (npc.ModNPC is NightmareFlower flower)
            {
                flower.HealByRatio(0.2f);   // 被激光扫过：回复 20% 最大生命
                flower.NotifySwept();
            }
        }
    }

    /// <summary>从某个点朝玩家方向的瞄准角（找不到玩家就用向右）。</summary>
    private float GetAimFrom(Vector2 origin)
    {
        NPCUtils.TargetIfRequired(this);
        Player target = NPCUtils.GetTargetPlayer(NPC.target);
        return target is not null
            ? (target.Center - origin).SafeNormalize(Vector2.UnitX).ToRotation()
            : 0f;
    }

    /// <summary>0.5s 预警：8 条紫色射线（米字），与之后的弹幕方向完全一致。</summary>
    private void SpawnNeedleTelegraph(Vector2 center, float aim)
    {
        var telegraph = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            center,
            Vector2.Zero,
            ModContent.ProjectileType<FlowerNeedleTelegraph>(),
            0,
            0f);
        telegraph.ai[0] = aim;
        telegraph.timeLeft = FlowerNeedleTelegraph.TelegraphTicks;
        telegraph.netUpdate = true;
    }

    private void FirePendingNeedles()
    {
        if (_pendingNeedleFlowers.Count == 0)
            return;

        _needleScratch.Clear();
        int flowerType = ModContent.NPCType<NightmareFlower>();

        foreach (KeyValuePair<int, PendingFlowerNeedle> pair in _pendingNeedleFlowers)
        {
            if (_sweepAge < pair.Value.FireTick)
                continue;

            NPC flower = Main.npc[pair.Key];
            if (flower is { active: true } && flower.type == flowerType && IsFlowerAboveHalfLife(flower))
                SpawnFlowerNeedles(flower, pair.Value.Aim);

            _needleScratch.Add(pair.Key);
        }

        foreach (int id in _needleScratch)
            _pendingNeedleFlowers.Remove(id);
    }

    /// <summary>花被扫过后 30f：以锁定的方向为轴射 8 枚针形弹（米字），可穿物块。</summary>
    private void SpawnFlowerNeedles(NPC flower, float aim)
    {
        int damage = NPCUtils.DifficultyValue(6, 9, 12);
        for (int i = 0; i < 8; i++)
        {
            float angle = aim + MathHelper.PiOver4 * i;
            Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                flower.Center,
                angle.ToRotationVector2() * 30f,   // 场地 3200px 宽：30 ≈ 1800px/s
                ModContent.ProjectileType<NightmareNeedle>(),
                damage,
                0f);
        }
    }

    // ── 2-3 花引导弹 → 曼陀罗弹幕 ─────────────────────────────
    private const int MandalaWindupTicks = MandalaCharge.WindupTicks;   // 45f 聚能前摇
    private const int MandalaRecoilTicks = 16;                          // 发射后坐
    private const float MandalaRecoilPixels = 24f;

    private int _mandalaTimer;
    private int _mandalaTargetId = -1;
    private bool _mandalaSeedFired;
    private int _mandalaRecoilStart = -1;
    private sbyte _mandalaRecoilDir;
    private readonly List<int> _mandalaCandidates = new();

    private void BeginMandalaFlower()
    {
        _mandalaTimer = 0;
        _mandalaTargetId = -1;
        _mandalaSeedFired = false;
        _mandalaRecoilStart = -1;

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

        _mandalaTargetId = _mandalaCandidates[Main.rand.Next(_mandalaCandidates.Count)];

        // 前摇：本体聚能（纯表现弹幕，结束时本体才真正发射）
        var charge = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            GetLaserOrigin(),
            Vector2.Zero,
            ModContent.ProjectileType<MandalaCharge>(),
            0,
            0f);
        charge.ai[1] = NPC.whoAmI + 1;
        charge.timeLeft = MandalaWindupTicks;
        charge.netUpdate = true;
        NPC.netUpdate = true;
    }

    private void UpdateMandalaFlower()
    {
        _mandalaTimer++;

        if (!_mandalaSeedFired && _mandalaTimer >= MandalaWindupTicks)
        {
            _mandalaSeedFired = true;
            FireMandalaSeed();
        }

        // 引导弹命中后由种子自行发射 5 发弧弹；这里只负责收尾
        if (_mandalaTimer >= 280)
            CompleteDirectorAttack();
    }

    /// <summary>前摇结束：本体射出引导弹，并写入一次后坐（方向取发射朝向的反向）。</summary>
    private void FireMandalaSeed()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (_mandalaTargetId < 0 || _mandalaTargetId >= Main.maxNPCs)
            return;

        NPC flower = Main.npc[_mandalaTargetId];
        if (!flower.active || flower.type != ModContent.NPCType<NightmareFlower>())
            return;

        Vector2 origin = GetLaserOrigin();
        Vector2 toFlower = (flower.Center - origin).SafeNormalize(Vector2.UnitX);

        var seed = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            origin,
            toFlower * 9f,
            ModContent.ProjectileType<MandalaSeed>(),
            0,
            0f);
        seed.ai[0] = _mandalaTargetId;
        seed.netUpdate = true;

        // 后坐：往发射方向的反侧弹一下，再由 Render 平滑回位
        _mandalaRecoilStart = (int)Main.GameUpdateCount;
        _mandalaRecoilDir = toFlower.X >= 0f ? (sbyte)1 : (sbyte)-1;
        NPC.netUpdate = true;
    }
}

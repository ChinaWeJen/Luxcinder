using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// N5 四角接力激光（设计案 §2-二 / §3）：
/// 阶段 3/4 的连杆攻击。开场 4 只虚影飞向场地四角、本体 alpha→255 隐入黑暗且不可受击；
/// 随后按「左上 → 右上 → 右下 → 左下」顺序接力，每角先出 30° 夹角的预警线，
/// 再放一道沿该夹角扫过 30° 的激光（相邻两角扫描方向镜像）。
/// 全程结束后本体淡回、虚影归位，按 §9.1-10 照常开 5s 受击窗。
/// </summary>
public partial class NightmaresNucleus
{
    private static readonly int RelayChargeTicks = NightmareLaserBeam.ScaleDurationTicks(60);
    private const int RelayGatherTicks = 40;
    private const int RelayTelegraphTicks = 30;
    private static readonly int RelayFireTicks = NightmareLaserBeam.ScaleDurationTicks(57);
    /// <summary>相邻两角的间隔：预警 30 + 光束 57 + 间隔 80 = 167f ≈ 2.8 秒一拍。</summary>
    private const int RelayGapTicks = 80;
    private const float RelaySweepDegrees = 30f;

    /// <summary>让 30° 恰好在 <see cref="RelayFireTicks"/> 内扫完的速度乘子；0.45 = 比原 0.64 慢约 30%。</summary>
    private const float RelaySweepSpeedMultiplier = 0.45f;

    private const float RelayFallbackRadiusPx = 430f;
    private const float RelayCornerInsetTiles = 9f;   // 5 -> 9：离墙 144px，激光 44 宽判定盒扫射时也不会一出来就被墙挡
    private const int RelayHideFadeTicks = 24;

    private enum RelayPhase
    {
        None,
        Charge,
        Gather,
        Volley,
        Restore
    }

    private RelayPhase _relayPhase;
    private int _relayIndex;
    private int _relayStepTimer;
    private bool _relayBeamSpawned;
    private float _relayHideLevel;
    private bool _relayInverse;
    private readonly float[] _relayQuadrantOffsets = new float[4];

    /// <summary>预警时锁定的瞄准角：光束必须按这根线打，不能跟着玩家实时改。</summary>
    private readonly float[] _relayLockedAim = new float[4];

    /// <summary>接力激光进行中（本体不可受击，虚影守角）。</summary>
    internal bool IsRelayLaserActive => _relayPhase != RelayPhase.None;

    /// <summary>当前正在开火的虚影序号（-1 = 无）；虚影用它决定自己要不要高亮。</summary>
    internal int RelayFiringOrder => IsRelayLaserActive && _relayPhase == RelayPhase.Volley ? _relayIndex : -1;

    /// <summary>四角坐标（世界坐标）：0 左上 / 1 右上 / 2 右下 / 3 左下。</summary>
    internal static Vector2 GetRelayGuardCorner(NPC boss, int order)
    {
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds != Rectangle.Empty && bounds.Width > 8 && bounds.Height > 8)
        {
            float inset = RelayCornerInsetTiles * 16f;
            float left = bounds.Left * 16f + inset;
            float right = bounds.Right * 16f - inset;
            float top = bounds.Top * 16f + inset;
            float bottom = bounds.Bottom * 16f - inset;
            Vector2 corner = order switch
            {
                0 => new Vector2(left, top),
                1 => new Vector2(right, top),
                2 => new Vector2(right, bottom),
                _ => new Vector2(left, bottom)
            };

            // 新场地的腔室是圆角/有机形状，包围盒四角往往在实心岩体里：
            // 沿「角点 → 场心」方向找第一处足够空域、且朝场心 6 格无遮挡的位置。
            Vector2 center = new(bounds.Left * 16f + bounds.Width * 8f, bounds.Top * 16f + bounds.Height * 8f);
            Vector2 dir = (center - corner).SafeNormalize(Vector2.UnitX);
            float maxDist = Vector2.Distance(corner, center);
            for (float dist = 0f; dist <= maxDist; dist += 8f)
            {
                Vector2 candidate = corner + dir * dist;
                if (HasRelayClearance(candidate, center))
                    return candidate;
            }

            return corner;
        }

        Vector2 dirFallback = (MathHelper.PiOver4 + order * MathHelper.PiOver2).ToRotationVector2();
        return boss.Center + dirFallback * RelayFallbackRadiusPx;
    }

    /// <summary>虚影落点是否安全：周围 7×7 格无实心块，且朝场心 6 格无遮挡。</summary>
    private static bool HasRelayClearance(Vector2 worldPosition, Vector2 aimAt)
    {
        int cx = (int)(worldPosition.X / 16f);
        int cy = (int)(worldPosition.Y / 16f);
        const int radius = 3;

        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                if (BlocksLaser(cx + dx, cy + dy))
                    return false;
            }
        }

        Vector2 aimDir = (aimAt - worldPosition).SafeNormalize(Vector2.UnitX);
        return Collision.CanHitLine(worldPosition, 1, 1, worldPosition + aimDir * 96f, 1, 1);
    }

    private static bool BlocksLaser(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 2))
            return true;

        Tile tile = Main.tile[x, y];
        if (!tile.HasTile || tile.IsActuated)
            return false;

        return Main.tileSolid[tile.TileType] && !TileID.Sets.Platforms[tile.TileType];
    }

    private void BeginRelayLaser()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _relayInverse = false;
        StartRelayLaserCore(chargeFirst: false);
    }

    /// <summary>2-2：四角反向接力。每个象限随机 30° 区间，四个角按"对角象限"映射接力。</summary>
    private void BeginRelayInverse()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        _relayInverse = true;
        for (int i = 0; i < _relayQuadrantOffsets.Length; i++)
            _relayQuadrantOffsets[i] = MathHelper.ToRadians(Main.rand.NextFloat(-15f, 15f));

        StartRelayLaserCore(chargeFirst: true);
    }

    private void StartRelayLaserCore(bool chargeFirst)
    {
        StopRelayLaser();

        _relayPhase = chargeFirst ? RelayPhase.Charge : RelayPhase.Gather;
        _relayStepTimer = 0;
        _relayHideLevel = 0f;

        // 虚影守角（ai[3] = -1 为守角哨兵值，见 NightmarePhantom.AI）
        SetPhantomRelayAnchor(true);

        NPC.dontTakeDamage = true;
        NPC.netUpdate = true;

        if (!Main.dedServ)
        {
            SoundEngine.PlaySound(NightmaresNucleusSounds.Shriek, NPC.Center);
            ShowRelayLaserHint();
        }
    }

    private void UpdateRelayLaser()
    {
        if (_relayPhase == RelayPhase.None)
            return;

        _relayStepTimer++;

        switch (_relayPhase)
        {
            case RelayPhase.Charge:
                _relayStepTimer++;
                UpdateRelayHide(hide: false);
                if (_relayStepTimer == 1)
                    SpawnRelayChargeTelegraphs();
                if (_relayStepTimer >= RelayChargeTicks)
                {
                    _relayStepTimer = 0;
                    _relayPhase = RelayPhase.Gather;
                }
                break;

            case RelayPhase.Gather:
                UpdateRelayHide(hide: true);
                if (_relayStepTimer >= RelayGatherTicks)
                    StartRelayVolley();
                break;

            case RelayPhase.Volley:
                UpdateRelayHide(hide: true);
                UpdateRelayVolleyStep();
                break;

            case RelayPhase.Restore:
                UpdateRelayHide(hide: false);
                if (_relayStepTimer >= RelayHideFadeTicks)
                    FinishRelayLaser();
                break;
        }
    }

    private void StartRelayVolley()
    {
        _relayPhase = RelayPhase.Volley;
        _relayIndex = 0;
        _relayStepTimer = 0;
        BeginRelayStep();
    }

    private void BeginRelayStep()
    {
        _relayBeamSpawned = false;
        SpawnRelayTelegraph(_relayIndex);
    }

    private void UpdateRelayVolleyStep()
    {
        if (!_relayBeamSpawned && _relayStepTimer >= RelayTelegraphTicks)
        {
            SpawnRelayBeam(_relayIndex);
            _relayBeamSpawned = true;
        }

        if (_relayStepTimer < RelayTelegraphTicks + RelayFireTicks + RelayGapTicks)
            return;

        _relayIndex++;
        if (_relayIndex >= 4)
        {
            _relayPhase = RelayPhase.Restore;
            _relayStepTimer = 0;
            return;
        }

        _relayStepTimer = 0;
        BeginRelayStep();
    }

    private void SpawnRelayTelegraph(int order)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 corner = GetRelayGuardCorner(NPC, order);
        float aim = GetRelayAimAngle(corner);
        _relayLockedAim[order] = aim;   // 锁定预警方向，正式光束不再跟玩家改
        float half = MathHelper.ToRadians(RelaySweepDegrees * 0.5f);
        float sign = GetRelaySweepSign(order);
        float startAngle = aim - sign * half;

        // 先在扇面里铺一层紫色填充（比光束先生成 ⇒ 画在光束下面）
        Projectile sector = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            corner,
            Vector2.Zero,
            ModContent.ProjectileType<RelaySectorWarning>(),
            0,
            0f);
        if (sector.ModProjectile is RelaySectorWarning sectorWarning)
        {
            sectorWarning.Bind(startAngle, sign * RelaySweepDegrees,
                RelayTelegraphTicks, RelayFireTicks);
        }

        // 两条预警线分别标出扇形起点与终点，玩家能看出会被扫过哪一片
        for (int k = 0; k < 2; k++)
        {
            float angle = aim + sign * (k == 0 ? -half : half);
            Projectile proj = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                corner,
                Vector2.Zero,
                ModContent.ProjectileType<NightmareLaserTelegraph>(),
                0,
                0f);
            proj.ai[0] = angle;
            proj.timeLeft = RelayTelegraphTicks + RelayFireTicks + 4;
            if (proj.ModProjectile is NightmareLaserTelegraph telegraph)
            {
                // 30f 预警比默认 60f 短，用 decoy 曲线（18f 内到位）才亮得起来
                telegraph.BindToBoss(NPC.whoAmI, isDecoy: true);
            }
        }
    }

    private void SpawnRelayBeam(int order)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 corner = GetRelayGuardCorner(NPC, order);
        float aim = _relayLockedAim[order];   // 用预警时锁定的方向，不再实时追玩家
        float half = MathHelper.ToRadians(RelaySweepDegrees * 0.5f);
        float sign = GetRelaySweepSign(order);
        float startAngle = aim - sign * half;

        Projectile proj = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            corner,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareLaserBeam>(),
            LaserDamage,
            0f);
        proj.ai[0] = startAngle;
        proj.ai[1] = sign * RelaySweepDegrees;
        proj.ai[2] = RelaySweepSpeedMultiplier;
        proj.timeLeft = RelayFireTicks + 8;
        if (proj.ModProjectile is NightmareLaserBeam beam)
        {
            // 转角激光必须"瞬间拉满"：默认 45f 生长会让判定长度只到中途，
            // 而本项目 Colliding 用的就是 localAI[1]（生长长度）。
            beam.BindToBoss(NPC.whoAmI, emitOriginRing: true, growTicksOverride: 8);
        }
    }

    /// <summary>
    /// 四道光束统一**顺时针**起扫（屏幕空间正角 = 顺时针）。
    /// 原来是 order%2 交替（顺/逆/顺/逆），现在全部同一方向。
    /// </summary>
    private static float GetRelaySweepSign(int order) => 1f;

    /// <summary>本体当前目标（越界/死亡的 target 索引一律回退本机玩家）。</summary>
    private Player GetRelayTargetPlayer()
    {
        int index = NPC.target;
        if (index >= 0 && index < Main.maxPlayers)
        {
            Player candidate = Main.player[index];
            if (candidate is { active: true })
                return candidate;
        }

        return Main.LocalPlayer is { active: true } local ? local : null;
    }

    private float GetRelayAimAngle(Vector2 from)
    {
        Vector2 center = GetRelayArenaCenter();

        // 原来只朝场地中心 → 玩家站一侧时，对面那两条光束全在视野外（要 zoom 拉远才看得见）。
        // 现在主要朝玩家，留 20% 向中心收，±15° 扫射仍在。
        Vector2 aimAt = center;
        Player target = GetRelayTargetPlayer();
        if (target is { active: true })
            aimAt = Vector2.Lerp(center, target.Center, 0.8f);

        float aim = (aimAt - from).SafeNormalize(Vector2.UnitX).ToRotation();

        if (_relayInverse)
        {
            int cornerOrder = Math.Clamp(_relayIndex, 0, 3);
            int targetQuadrant = (RelayCornerQuadrant(cornerOrder) + 2) % 4;
            aim += _relayQuadrantOffsets[targetQuadrant];
        }

        return aim;
    }

    /// <summary>角落序号 → 所在象限（0=第一 / 1=第二 / 2=第三 / 3=第四，屏幕坐标）。</summary>
    private static int RelayCornerQuadrant(int order) => order switch
    {
        0 => 1, // 左上
        1 => 0, // 右上
        2 => 3, // 右下
        _ => 2  // 左下
    };

    /// <summary>2-2 蓄力：每个象限随机 30° 区间的无伤预警 + 4 道无伤加速扫射。</summary>
    private void SpawnRelayChargeTelegraphs()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        Vector2 center = GetRelayArenaCenter();
        float half = MathHelper.ToRadians(15f);

        for (int q = 0; q < 4; q++)
        {
            float angle = MathHelper.PiOver4 + q * MathHelper.PiOver2 + _relayQuadrantOffsets[q];

            // 预警线标出 30° 区间
            SpawnLaserTelegraph(center, angle - half, isDecoy: true);
            SpawnLaserTelegraph(center, angle, isDecoy: true);
            SpawnLaserTelegraph(center, angle + half, isDecoy: true);

            // 无伤扫射：每象限一道，方向交替
            float dir = q % 2 == 0 ? 1f : -1f;
            var sweep = Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                center,
                Vector2.Zero,
                ModContent.ProjectileType<NightmareLaserBeam>(),
                0,
                0f);
            if (sweep.ModProjectile is NightmareLaserBeam beam)
            {
                beam.BindToBoss(NPC.whoAmI, emitOriginRing: false);
                beam.BindSweep(angle - half * dir, 30f * dir, RelayChargeTicks);
            }
            sweep.hostile = false;   // 蓄力扫射不带伤害
            sweep.friendly = false;
            sweep.netUpdate = true;
        }
    }

    private Vector2 GetRelayArenaCenter()
    {
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds != Rectangle.Empty && bounds.Width > 8 && bounds.Height > 8)
        {
            return new Vector2(
                (bounds.Left + bounds.Width * 0.5f) * 16f,
                (bounds.Top + bounds.Height * 0.5f) * 16f);
        }

        return NPC.Center;
    }

    private void UpdateRelayHide(bool hide)
    {
        float step = 1f / RelayHideFadeTicks;
        float target = hide ? 1f : 0f;
        _relayHideLevel = target > _relayHideLevel
            ? MathF.Min(target, _relayHideLevel + step)
            : MathF.Max(target, _relayHideLevel - step);

        NPC.alpha = (int)MathF.Round(_relayHideLevel * 255f);
    }

    /// <summary>全部接力打完：清光束、虚影归位、本体淡回并解锁。</summary>
    private void FinishRelayLaser()
    {
        ClearAllLaserProjectiles();
        SetPhantomRelayAnchor(false);

        _relayPhase = RelayPhase.None;
        _relayIndex = 0;
        _relayStepTimer = 0;
        _relayBeamSpawned = false;
        _relayHideLevel = 0f;
        NPC.alpha = 0;
        NPC.dontTakeDamage = false;
        NPC.netUpdate = true;
    }

    /// <summary>中断/结束兜底：无论接力走到哪一步都把状态还原（幂等）。</summary>
    private void StopRelayLaser()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        bool wasActive = _relayPhase != RelayPhase.None;

        _relayPhase = RelayPhase.None;
        _relayIndex = 0;
        _relayStepTimer = 0;
        _relayBeamSpawned = false;
        _relayHideLevel = 0f;
        NPC.alpha = 0;

        if (!wasActive)
            return;

        ClearAllLaserProjectiles();
        SetPhantomRelayAnchor(false);
    }

    private void SetPhantomRelayAnchor(bool active)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int type = PhantomType;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC candidate = Main.npc[i];
            if (!candidate.active || candidate.type != type || (int)candidate.ai[0] != NPC.whoAmI)
                continue;

            candidate.ai[3] = active ? -1f : 0f;
            candidate.netUpdate = true;
        }
    }

    private void ShowRelayLaserHint()
    {
        if (Main.netMode == NetmodeID.Server)
            return;

        string text = Language.GetTextValue($"{TextKeyRoot}.RelayLaser.Start");
        CombatText.NewText(NPC.Hitbox, new Color(226, 176, 255), text, dramatic: true);
    }
}

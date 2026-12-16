using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// N3 腐影轰击（设计案 §2-一 / §9.2-14）：
/// 屏幕 60f 预警 → 3 轮，每轮 7 个点，r=3 格（48px）圆形判定；伤害沿用弹幕行基准，命中花圃里的花回 100 血。
/// 落点策略（2026-11-18 按实测反馈改）：2 发带预判压在玩家身上逼走位，剩下 5 发把场地按 X 分带铺开，
/// 不再「随机列 + 全部贴地板」——那种选法会挤成一排、且玩家离地时完全打不到。
/// 注：设计案里的「本体 + 4 虚影散开」依赖 N4 的虚影实体，虚影落地后挂在这里的 Begin 里即可。
/// </summary>
public partial class NightmaresNucleus
{
    private const int ShadowBombardRounds = 3;
    private const int ShadowBombardPointsPerRound = 7;
    private const int ShadowBombardAimedPointsPerRound = 2;

    /// <summary>每轮间隔 = 预警 60f + 尾焰 26f；保持 3 轮预警不互相叠在一起。</summary>
    private const int ShadowBombardRoundIntervalTicks = 86;
    private const int ShadowBombardTailTicks = 26;
    private const float ShadowBombardAimLeadTicks = 8f;
    private const float ShadowBombardAimJitterTiles = 1.25f;
    private const float ShadowBombardMinSpacingTiles = 5.5f;
    private const int ShadowBombardOpenSearchRadius = 8;

    private int _shadowBombardRoundsSpawned;

    private static int ShadowBombardStrikeType => ModContent.ProjectileType<ShadowBombardStrike>();

    /// <summary>腐影轰炸伤害：二阶段 3 轮 × 7 点圆形判定，60/100/140。</summary>
    private static int BombardDamage => NPCUtils.DifficultyValue(60, 100, 140);

    private void BeginShadowBombardment()
    {
        _shadowBombardRoundsSpawned = 0;
        StartPupilFullAnimation();

        // 设计案 §2-一 开场演出：本体 + 4 虚影散开
        ScatterPhantoms();

        if (!Main.dedServ)
            SoundEngine.PlaySound(NightmaresNucleusSounds.Shriek, NPC.Center);

        NPC.netUpdate = true;
    }

    private void UpdateShadowBombardment()
    {
        while (_shadowBombardRoundsSpawned < ShadowBombardRounds
            && _directorTimer >= _shadowBombardRoundsSpawned * ShadowBombardRoundIntervalTicks)
        {
            SpawnShadowBombardRound();
            _shadowBombardRoundsSpawned++;
        }

        int totalTicks = (ShadowBombardRounds - 1) * ShadowBombardRoundIntervalTicks
            + ShadowBombardStrike.TelegraphTicks
            + ShadowBombardTailTicks;
        if (_directorTimer >= totalTicks)
            CompleteDirectorAttack();
    }

    private void SpawnShadowBombardRound()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        int damage = BombardDamage;
        var points = new List<Vector2>(ShadowBombardPointsPerRound);

        bool hasArena = TryGetShadowBombardArena(out Rectangle arena);

        // 1) 逼走位：2 发带预判压在玩家身上；第二发顺着逃跑方向错开，避免两圈叠成一圈白扔
        int aimed = Math.Min(ShadowBombardAimedPointsPerRound, ShadowBombardPointsPerRound);
        Vector2 firstAim = Vector2.Zero;
        for (int i = 0; i < aimed; i++)
        {
            Vector2 aim = PickShadowBombardAimPoint(firstAim, i > 0);
            if (i == 0)
                firstAim = aim;
            else
                aim = EnsureAimSpacing(aim, firstAim, arena);

            points.Add(aim);
        }

        // 2) 铺场：剩下 5 发把场地按 X 分带，每带一发，不再挤成一坨
        int scattered = ShadowBombardPointsPerRound - points.Count;
        if (hasArena)
        {
            int bandWidth = Math.Max(1, arena.Width / scattered);
            for (int i = 0; i < scattered; i++)
            {
                int bandLeft = arena.Left + bandWidth * i;
                int bandRight = i == scattered - 1 ? arena.Right : bandLeft + bandWidth;
                points.Add(PickShadowBombardScatterPoint(arena, bandLeft, bandRight, points));
            }
        }
        else
        {
            // 没有建筑框（老存档/结构没落位）：退化成巢穴周围的有限散布
            for (int i = 0; i < scattered; i++)
                points.Add(NPC.Center + Main.rand.NextVector2Circular(420f, 260f));
        }

        for (int i = 0; i < points.Count; i++)
        {
            // 同一轮内每发爆炸随机花纹（同一轮也会混合）
            int pattern = Main.rand.Next(3);

            Projectile.NewProjectileDirect(
                NPC.GetSource_FromAI(),
                points[i],
                Vector2.Zero,
                ShadowBombardStrikeType,
                damage,
                0f,
                ai0: pattern,   // 爆炸花纹：0=环爆 1=星芒 2=涡旋
                ai2: NPC.whoAmI + 1);
        }

        NPC.netUpdate = true;
    }

    /// <summary>花圃内圈（梯子内缩 3 格），既是落点范围也是瞄准点的钳制范围。</summary>
    private static bool TryGetShadowBombardArena(out Rectangle arena)
    {
        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        arena = Rectangle.Empty;
        if (bounds == Rectangle.Empty || bounds.Width < 16 || bounds.Height < 16)
            return false;

        arena = new Rectangle(bounds.Left + 3, bounds.Top + 3, bounds.Width - 6, bounds.Height - 6);
        return arena.Width > 0 && arena.Height > 0;
    }

    /// <summary>
    /// 追玩家的落点：当前目标位置 + 少量预判 + 小抖动，再钳进场地、避开实心格。
    /// <paramref name="offsetFromAnchor"/> 为 true 时（第二发）改成沿玩家逃跑方向偏移一个间距，
    /// 而不是重新掷一次抖动——抖动半径比最小间距小得多，连掷两次必然叠在一起。
    /// </summary>
    private Vector2 PickShadowBombardAimPoint(Vector2 anchor, bool offsetFromAnchor)
    {
        Vector2 center = NPC.Center;
        Vector2 lead = Vector2.Zero;
        if (NPC.HasValidTarget && NPC.target >= 0 && NPC.target < Main.maxPlayers)
        {
            Player target = Main.player[NPC.target];
            if (target is not null && target.active && !target.dead)
            {
                center = target.Center;
                lead = target.velocity * ShadowBombardAimLeadTicks;
            }
        }

        if (!offsetFromAnchor)
        {
            center += lead + Main.rand.NextVector2Circular(
                ShadowBombardAimJitterTiles * 16f,
                ShadowBombardAimJitterTiles * 16f);
        }
        else
        {
            // 玩家几乎静止时没有逃跑方向，就横着摆开一边一个，逼他选左右
            Vector2 escape = lead.LengthSquared() > 4f
                ? Vector2.Normalize(lead)
                : new Vector2(Main.rand.NextBool() ? 1f : -1f, 0f);

            float minSpacing = ShadowBombardMinSpacingTiles * 16f;
            center = anchor + escape * minSpacing + lead * 0.5f + Main.rand.NextVector2Circular(8f, 8f);
        }

        if (TryGetShadowBombardArena(out Rectangle arena))
        {
            center.X = MathHelper.Clamp(center.X, arena.Left * 16f + 8f, arena.Right * 16f - 8f);
            center.Y = MathHelper.Clamp(center.Y, arena.Top * 16f + 8f, arena.Bottom * 16f - 8f);
        }

        TryNudgeToOpenTile(ref center, arena);
        return center;
    }

    /// <summary>
    /// 两发瞄点被墙钳回同一格时兜底：沿「远离第一发」的方向（含垂直）一圈圈找开放格，
    /// 至少推到最小间距外；实在找不到就保持原位（宁可叠，也别扔到墙里）。
    /// </summary>
    private static Vector2 EnsureAimSpacing(Vector2 point, Vector2 anchor, Rectangle arena = default)
    {
        float minSpacing = ShadowBombardMinSpacingTiles * 16f;
        float minSq = minSpacing * minSpacing;
        if (Vector2.DistanceSquared(point, anchor) >= minSq)
            return point;

        Vector2 dir = point - anchor;
        if (dir.LengthSquared() < 1f)
            dir = Vector2.UnitX;
        dir.Normalize();
        Vector2 perp = new(-dir.Y, dir.X);

        for (int ring = 1; ring <= 8; ring++)
        {
            float dist = minSpacing * ring / 4f;
            for (int side = 0; side < 4; side++)
            {
                Vector2 axis = side == 0 ? dir : side == 1 ? -dir : side == 2 ? perp : -perp;
                Vector2 probe = anchor + axis * dist;
                int tx = (int)(probe.X / 16f);
                int ty = (int)(probe.Y / 16f);
                if (!InsideArenaTile(tx, ty, arena) || !IsBombardOpen(tx, ty))
                    continue;

                return new Vector2(tx * 16f + 8f, ty * 16f + 8f);
            }
        }

        return point;
    }

    /// <summary>铺场落点：在一个竖带里随机取开放格；带内取不到就沿带中心竖扫兜底。</summary>
    private Vector2 PickShadowBombardScatterPoint(Rectangle arena, int bandLeft, int bandRight, List<Vector2> used)
    {
        bandLeft = Math.Clamp(bandLeft, arena.Left, arena.Right - 1);
        bandRight = Math.Clamp(bandRight, bandLeft + 1, arena.Right);
        if (bandRight <= bandLeft)
            bandRight = bandLeft + 1;

        // 花优先：腐影轰击命中花会回血，所以带内有活花就先砸花
        if (TryPickFlowerInBand(bandLeft, bandRight, out Vector2 flowerPoint))
            return flowerPoint;

        float minSpacing = ShadowBombardMinSpacingTiles * 16f;
        float minSpacingSq = minSpacing * minSpacing;

        for (int attempt = 0; attempt < 28; attempt++)
        {
            int x = Main.rand.Next(bandLeft, bandRight);
            int y = Main.rand.Next(arena.Top, arena.Bottom);
            if (!IsBombardOpen(x, y))
                continue;

            Vector2 point = new(x * 16f + 8f, y * 16f + 8f);
            if (IsTooCloseToAny(point, used, minSpacingSq))
                continue;

            return point;
        }

        int fallbackX = (bandLeft + bandRight) / 2;
        for (int step = 0; step < 16; step++)
        {
            int y = arena.Top + (int)(arena.Height * ((step + 0.5f) / 16f));
            int x = Math.Clamp(fallbackX + Main.rand.Next(-2, 3), bandLeft, bandRight - 1);
            if (IsBombardOpen(x, y))
                return new Vector2(x * 16f + 8f, y * 16f + 8f);
        }

        return new Vector2(fallbackX * 16f + 8f, (arena.Top + arena.Height / 2) * 16f + 8f);
    }

    /// <summary>
    /// 花优先：在这个竖带里挑一朵还活着的梦魇花，把落点压在它身上（命中回 100 血）。
    /// 带内没有活花就返回 false，走原来的随机铺场。
    /// </summary>
    private static bool TryPickFlowerInBand(int bandLeft, int bandRight, out Vector2 point)
    {
        point = Vector2.Zero;
        int flowerType = ModContent.NPCType<LinkedEntities.NightmareFlower>();
        int total = 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != flowerType || npc.life <= 0)
                continue;

            int tx = (int)(npc.Center.X / 16f);
            if (tx < bandLeft || tx >= bandRight)
                continue;

            total++;
        }

        if (total <= 0)
            return false;

        int pick = Main.rand.Next(total);
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (!npc.active || npc.type != flowerType || npc.life <= 0)
                continue;

            int tx = (int)(npc.Center.X / 16f);
            if (tx < bandLeft || tx >= bandRight)
                continue;

            if (pick-- == 0)
            {
                point = npc.Center;
                return true;
            }
        }

        return false;
    }

    private static bool IsTooCloseToAny(Vector2 point, List<Vector2> used, float minSpacingSq)
    {
        foreach (Vector2 other in used)
        {
            if (Vector2.DistanceSquared(other, point) < minSpacingSq)
                return true;
        }

        return false;
    }

    /// <summary>把瞄点从实心格里挪出来：按半径一圈圈找最近的开放格，优先往上（阴影砸下来更合理）。</summary>
    private static bool TryNudgeToOpenTile(ref Vector2 point, Rectangle arena)
    {
        int centerX = (int)(point.X / 16f);
        int centerY = (int)(point.Y / 16f);

        if (IsBombardOpen(centerX, centerY) && InsideArenaTile(centerX, centerY, arena))
        {
            point = new Vector2(centerX * 16f + 8f, centerY * 16f + 8f);
            return true;
        }

        for (int radius = 1; radius <= ShadowBombardOpenSearchRadius; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (Math.Abs(dx) != radius && Math.Abs(dy) != radius)
                        continue;

                    int x = centerX + dx;
                    int y = centerY + dy;
                    if (!InsideArenaTile(x, y, arena) || !IsBombardOpen(x, y))
                        continue;

                    point = new Vector2(x * 16f + 8f, y * 16f + 8f);
                    return true;
                }
            }
        }

        return false;
    }

    private static bool InsideArenaTile(int x, int y, Rectangle arena)
    {
        if (arena == Rectangle.Empty)
            return true;
        return x >= arena.Left && x < arena.Right && y >= arena.Top && y < arena.Bottom;
    }

    private static bool IsBombardOpen(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 6))
            return false;

        Tile tile = Main.tile[x, y];
        if (!tile.HasTile || tile.IsActuated)
            return true;
        return !Main.tileSolid[tile.TileType];
    }
}

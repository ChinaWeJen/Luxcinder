using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 梦魇核心 V2 · 花圃被动：
/// 1 阶段在上方生成花丛、2 阶段在下方生成花丛；占屏高度 ∝ 该半场存活花的总血量。
/// 玩家触碰不掉血但持续挂 0.5s 酸性毒液（直接复用 <see cref="BuffID.Venom"/>）。
/// 场地严格边界：玩家全部离开建筑黑框即脱战。
/// </summary>
public partial class NightmaresNucleus
{
    /// <summary>花丛最大厚度（格）：贴建筑黑框的顶沿/底沿，厚度随该半场花血占比缩放。</summary>
    internal const float FlowerbedMaxThicknessTiles = 12f;

    /// <summary>触碰花丛挂的酸性毒液时长（0.5s）。</summary>
    internal const int FlowerbedVenomTicks = 30;

    /// <summary>花藤伤害（30/45/60，与吐息同档）。</summary>
    internal static int FlowerVineDamage => NPCUtils.DifficultyValue(30, 45, 60);

    /// <summary>花藤判定间隔与首轮延迟（开战 10s 后每 10s 一次）。</summary>
    private const int FlowerVineIntervalTicks = 10 * 60;

    /// <summary>半区花血低于 1% 就不射藤。</summary>
    private const float FlowerVineMinLifeRatio = 0.01f;

    private int _flowerVineTimer;

    /// <summary>一阶段：上方花丛；阶段结束即枯萎。</summary>
    internal bool FlowerbedTopActive => !_deathSequenceStarted
        && (NucleusPhase)_combatPhase == NucleusPhase.FirstPhase;

    /// <summary>二阶段：下方花丛；本体死亡后随花一起枯萎。</summary>
    internal bool FlowerbedBottomActive => (NucleusPhase)_combatPhase == NucleusPhase.SecondPhase;

    /// <summary>建筑黑框的竖向中线（世界坐标 Y）；没有黑框就退回本体位置。</summary>
    private float ArenaMidY
    {
        get
        {
            Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
            return bounds == Rectangle.Empty ? NPC.Center.Y : (bounds.Top + bounds.Bottom) * 8f;
        }
    }

    /// <summary>某一半场（上/下）存活花的总血量占比，用于占屏高度与花藤门槛。</summary>
    internal bool TryGetFlowerbedRatio(bool top, out float ratio)
    {
        ratio = 0f;
        float midY = ArenaMidY;
        int flowerType = ModContent.NPCType<NightmareFlower>();
        float life = 0f;
        float lifeMax = 0f;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC flower = Main.npc[i];
            if (!flower.active || flower.type != flowerType)
                continue;

            if (!IsFlowerInHalf(flower, midY, top))
                continue;

            life += flower.life;
            lifeMax += flower.lifeMax;
        }

        if (lifeMax <= 0f)
            return false;

        ratio = MathHelper.Clamp(life / lifeMax, 0f, 1f);
        return true;
    }

    /// <summary>花是否落在指定半场（上/下）。</summary>
    private static bool IsFlowerInHalf(NPC flower, float midY, bool top)
        => top ? flower.Center.Y < midY : flower.Center.Y >= midY;

    /// <summary>
    /// 当前花丛的**世界矩形段列表**（贴建筑黑框内沿、只长在**空地**上，不跟屏幕走）：
    /// 一阶段吊在房间天花下、二阶段铺在房间地面上，厚度 = <see cref="FlowerbedMaxThicknessTiles"/> 格 × 该半场存活花总血占比。
    /// <para>
    /// 两层修正（DxP 2026-11-19 截图）：
    /// ① 黑框顶/底是建筑**外壳**，先 `FindRoomInteriorEdgeY` 找到真房间内沿；
    /// ② 逐行只取**连续空格**——实心墙/地形（截图黄圈）上不长花丛。
    /// </para>
    /// </summary>
    internal void GetFlowerbedSegments(List<Rectangle> segments)
    {
        segments.Clear();
        if (!NPC.active)
            return;

        bool top = FlowerbedTopActive;
        bool bottom = FlowerbedBottomActive;
        if (!top && !bottom)
            return;

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty)
            return;

        if (!TryGetFlowerbedRatio(top, out float ratio))
            return;

        int thickness = (int)(FlowerbedMaxThicknessTiles * 16f * ratio);
        if (thickness < 4)
            return;

        int bandTop = top
            ? FindRoomInteriorEdgeY(bounds, fromTop: true)
            : FindRoomInteriorEdgeY(bounds, fromTop: false) - thickness;
        int bandBottom = bandTop + thickness;

        int rowStart = bandTop / 16;
        int rowEnd = (bandBottom - 1) / 16;

        for (int y = rowStart; y <= rowEnd; y++)
        {
            int x = bounds.Left;
            while (x < bounds.Right)
            {
                if (!IsOpenTileForBand(x, y))
                {
                    x++;
                    continue;
                }

                int runStart = x;
                while (x < bounds.Right && IsOpenTileForBand(x, y))
                    x++;

                segments.Add(new Rectangle(runStart * 16, y * 16, (x - runStart) * 16, 16));
            }
        }
    }

    /// <summary>花丛只长在空地：无方块 / 制动器虚化 / 非实心贴图。</summary>
    private static bool IsOpenTileForBand(int x, int y)
    {
        if (!WorldGen.InWorld(x, y, 4))
            return false;

        Tile tile = Main.tile[x, y];
        return !tile.HasTile || tile.IsActuated || !Main.tileSolid[tile.TileType];
    }

    /// <summary>
    /// 从黑框顶/底往房间内扫，返回第一行「横向足够开阔」的世界 Y（16px/格）。
    /// 开阔阈值 60%：能跳过墙厚、天花板凹槽和贴墙的装饰实心块；找不到就退回框边。
    /// </summary>
    private static int FindRoomInteriorEdgeY(Rectangle bounds, bool fromTop)
    {
        int left = bounds.Left;
        int right = bounds.Right;
        int step = fromTop ? 1 : -1;
        int start = fromTop ? bounds.Top + 1 : bounds.Bottom - 2;
        int limit = fromTop ? bounds.Bottom - 1 : bounds.Top + 1;
        int samples = Math.Max(8, bounds.Width / 8);

        for (int y = start; fromTop ? y < limit : y > limit; y += step)
        {
            int open = 0;
            for (int s = 0; s < samples; s++)
            {
                int x = left + (int)((s + 0.5f) * (right - left) / samples);
                if (!WorldGen.InWorld(x, y, 4))
                    continue;

                Tile tile = Main.tile[x, y];
                if (!tile.HasTile || tile.IsActuated || !Main.tileSolid[tile.TileType])
                    open++;
            }

            if (open >= samples * 0.6f)
                return y * 16;
        }

        return (fromTop ? bounds.Top : bounds.Bottom) * 16;
    }

    /// <summary>
    /// 花藤被动：开战 10s 后每 10s 判定一次，半区花血 ≥1% 就随机挑一朵花，
    /// 由那朵花 40f 预警后朝玩家抽出花藤（<see cref="NightmareFlowerVine"/>）。
    /// </summary>
    private void UpdateFlowerVines()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        NucleusPhase phase = (NucleusPhase)_combatPhase;
        if (_deathSequenceStarted
            || phase == NucleusPhase.LairSeparation
            || !IsEyeAwake
            || _directorAttack == DirectorAttack.InfiniteNightmare)
        {
            _flowerVineTimer = 0;
            return;
        }

        _flowerVineTimer++;
        if (_flowerVineTimer < FlowerVineIntervalTicks)
            return;

        _flowerVineTimer = 0;

        bool top = phase == NucleusPhase.FirstPhase;
        if (!TryGetFlowerbedRatio(top, out float ratio) || ratio < FlowerVineMinLifeRatio)
            return;

        int index = PickFlowerInHalf(top);
        if (index < 0)
            return;

        NPC flower = Main.npc[index];
        var vine = Projectile.NewProjectileDirect(
            NPC.GetSource_FromAI(),
            flower.Center,
            Vector2.Zero,
            ModContent.ProjectileType<NightmareFlowerVine>(),
            0,
            0f,
            Main.myPlayer);

        if (vine.ModProjectile is NightmareFlowerVine flowerVine)
            flowerVine.BindToBoss(NPC.whoAmI);

        vine.netUpdate = true;
    }

    /// <summary>
    /// 指定半场的花丛枯萎：一阶段结束时烧掉上半区，下半区留给二阶段（本体死亡后由花自检清理）。
    /// </summary>
    private void WitherFlowerbedHalf(bool top)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        float midY = ArenaMidY;
        int flowerType = ModContent.NPCType<NightmareFlower>();

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC flower = Main.npc[i];
            if (!flower.active || flower.type != flowerType)
                continue;
            if (!IsFlowerInHalf(flower, midY, top))
                continue;

            flower.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, i);
        }
    }

    /// <summary>随机挑一朵指定半场里还活着的花；没有就返回 -1。</summary>
    private int PickFlowerInHalf(bool top)
    {
        float midY = ArenaMidY;
        int flowerType = ModContent.NPCType<NightmareFlower>();
        int total = 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC flower = Main.npc[i];
            if (!flower.active || flower.type != flowerType || flower.life <= 0)
                continue;
            if (!IsFlowerInHalf(flower, midY, top))
                continue;

            total++;
        }

        if (total <= 0)
            return -1;

        int pick = Main.rand.Next(total);
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC flower = Main.npc[i];
            if (!flower.active || flower.type != flowerType || flower.life <= 0)
                continue;
            if (!IsFlowerInHalf(flower, midY, top))
                continue;

            if (pick-- == 0)
                return i;
        }

        return -1;
    }

    /// <summary>
    /// 严格黑框：玩家全部跑到建筑外（哪怕还在 100 格检测圈内）就脱战。
    /// 返回 true 表示本帧已脱战，AI 应立刻返回。
    /// </summary>
    private bool EnforceArenaBounds()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _deathSequenceStarted)
            return false;

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty)
            return false;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player == null || !player.active || player.dead)
                continue;

            // 2 格容差：贴边/半只脚在外不算脱战，避免刚召唤就消失
            if (NightmarePlaceCorruptionGen.IsInsideArena(player.Center))
                return false;
        }

        // 脱战：本体直接消失（不算击杀），巢穴/花会在 HasAliveBoss 失效后自行清理
        NPC.active = false;
        NPC.netUpdate = true;
        return true;
    }
}

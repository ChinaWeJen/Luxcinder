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
/// 一阶段花丛压在场地**上半**、二阶段压在**下半**（另一侧不生成），
/// 厚度随时间从最小蔓延到「场地高度的一半」；该半场花血越少 → 带越薄。
/// 玩家触碰不掉血但持续挂 0.5s 酸性毒液（直接复用 <see cref="BuffID.Venom"/>）。
/// 场地严格边界：玩家全部离开建筑黑框即脱战。
/// </summary>
public partial class NightmaresNucleus
{
    /// <summary>花丛最大厚度 = 场地黑框高度 × 该比例（半屏）。</summary>
    internal const float FlowerbedMaxThicknessRatio = 0.5f;

    /// <summary>花丛最小厚度（格）：刚进阶段 / 该半场花全灭时也留一条细带。</summary>
    internal const float FlowerbedMinThicknessTiles = 4f;

    /// <summary>入口侧/对面竖直花丛的宽度（格）。</summary>
    internal const int SideFlowerbedWidthTiles = 14;

    /// <summary>触碰花丛挂的酸性毒液时长（0.5s）。</summary>
    internal const int FlowerbedVenomTicks = 30;

    /// <summary>花藤伤害（50/70/100）。</summary>
    internal static int FlowerVineDamage => NPCUtils.DifficultyValue(50, 70, 100);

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
    /// 当前花丛的**世界矩形段列表**：
    /// ① 水平带：**只生成当前阶段那一侧**（一阶段上半 / 二阶段下半），
    ///    厚度 = 最小厚度 → <see cref="FlowerbedMaxThicknessRatio"/> × 场地高度，
    ///    由 <paramref name="growth"/>（0~1 蔓延进度）与该半场花血占比共同决定；
    /// ② 竖直带（睁眼后常驻）：腔室入口侧 + 对面各一条，宽 <see cref="SideFlowerbedWidthTiles"/> 格、高 = 整个腔室高度。
    /// 两段都只铺在空地上（实心墙/地形不铺）。
    /// <paramref name="groups"/> 可选：输出每条带自己的包围盒，占位框按组描边，避免整个场地被一个红框套住。
    /// </summary>
    /// <param name="growth">该阶段花丛的蔓延进度（0 = 刚进阶段，1 = 已长满半屏）。</param>
    internal void GetFlowerbedSegments(List<Rectangle> segments, List<Rectangle> groups = null, float growth = 1f)
    {
        segments.Clear();
        groups?.Clear();
        if (!NPC.active || _deathSequenceStarted || !IsEyeAwake)
            return;

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty)
            return;

        // 分阶段：一阶段只长上半、二阶段只长下半（另一侧完全不生成）
        if (FlowerbedTopActive)
            AddFlowerbedBand(segments, groups, bounds, top: true, growth);
        if (FlowerbedBottomActive)
            AddFlowerbedBand(segments, groups, bounds, top: false, growth);

        Rectangle structure = NightmarePlaceCorruptionGen.StructureBounds;
        bool entranceLeft = structure == Rectangle.Empty
            || bounds.Left - structure.Left >= structure.Right - bounds.Right;
        int leftX = entranceLeft ? bounds.Left : bounds.Right - SideFlowerbedWidthTiles;
        int rightX = entranceLeft ? bounds.Right - SideFlowerbedWidthTiles : bounds.Left;
        AddSideStrip(segments, groups, bounds, leftX);
        AddSideStrip(segments, groups, bounds, rightX);
    }

    /// <summary>
    /// 一条水平花丛：厚度 = 最小厚度 → 半场高，按「蔓延进度 × 该半场花血占比」插值。
    /// 进度 1 + 花满血 = 半屏；花被打掉越多，带越薄；全灭时回到最小厚度。
    /// </summary>
    private void AddFlowerbedBand(List<Rectangle> segments, List<Rectangle> groups, Rectangle bounds, bool top, float growth)
    {
        float ratio = TryGetFlowerbedRatio(top, out float halfRatio) ? halfRatio : 0f;
        float maxThickness = bounds.Height * FlowerbedMaxThicknessRatio;
        float spread = MathHelper.Clamp(growth, 0f, 1f) * ratio;
        float thickness = MathHelper.Lerp(FlowerbedMinThicknessTiles, maxThickness, spread);
        float thicknessPixels = MathF.Max(FlowerbedMinThicknessTiles, thickness) * 16f;
        int thicknessTiles = Math.Max(1, (int)(thicknessPixels + 15f) / 16);
        int baseRow = FindRoomInteriorEdgeY(bounds, fromTop: top) / 16;

        int startIndex = segments.Count;
        AddHorizontalBand(segments, bounds, top, baseRow, thicknessTiles);
        AddGroupBounds(groups, segments, startIndex);
    }

    /// <summary>
    /// 水平带：核心带固定为「内沿行 + 厚度」的全局行区间（保证始终有），
    /// 再逐列向真实天花板/地面延伸（只补带外的空地），覆盖蓝线勾出的凹凸。
    /// </summary>
    private static void AddHorizontalBand(List<Rectangle> segments, Rectangle bounds, bool top, int baseRow, int thicknessTiles)
    {
        int bandStart = top ? baseRow : baseRow - thicknessTiles + 1;
        int bandEnd = top ? baseRow + thicknessTiles - 1 : baseRow;
        bandStart = Math.Max(bandStart, bounds.Top + 1);
        bandEnd = Math.Min(bandEnd, bounds.Bottom - 2);
        if (bandEnd < bandStart)
            return;

        // 1) 核心带：全局行区间内所有空地（这层保证花丛不会整条消失）
        AddOpenRuns(segments, bounds, bandStart, bandEnd, null, top);

        // 2) 向真实天花板/地面延伸（只补核心带之外的区域）
        int width = bounds.Width;
        var ext = new int[width];
        int extMin = bandStart;
        int extMax = bandEnd;

        for (int i = 0; i < width; i++)
        {
            int x = bounds.Left + i;
            if (top)
            {
                int surface = bandStart;
                for (int y = bandStart - 1; y >= bounds.Top + 1; y--)
                {
                    if (!IsOpenTileForBand(x, y))
                    {
                        surface = y + 1;
                        break;
                    }
                }

                ext[i] = surface;
                extMin = Math.Min(extMin, surface);
            }
            else
            {
                int surface = bandEnd;
                for (int y = bandEnd + 1; y <= bounds.Bottom - 2; y++)
                {
                    if (!IsOpenTileForBand(x, y))
                    {
                        surface = y - 1;
                        break;
                    }
                }

                ext[i] = surface;
                extMax = Math.Max(extMax, surface);
            }
        }

        if (top && extMin < bandStart)
            AddOpenRuns(segments, bounds, extMin, bandStart - 1, ext, top: true);
        else if (!top && extMax > bandEnd)
            AddOpenRuns(segments, bounds, bandEnd + 1, extMax, ext, top: false);
    }

    private static void AddOpenRuns(List<Rectangle> segments, Rectangle bounds, int rowFrom, int rowTo, int[] ext, bool top)
    {
        if (rowTo < rowFrom)
            return;

        for (int y = rowFrom; y <= rowTo; y++)
        {
            int x = bounds.Left;
            while (x < bounds.Right)
            {
                if (!IsBandOpen(x, y, ext, bounds, top))
                {
                    x++;
                    continue;
                }

                int runStart = x;
                while (x < bounds.Right && IsBandOpen(x, y, ext, bounds, top))
                    x++;

                segments.Add(new Rectangle(runStart * 16, y * 16, (x - runStart) * 16, 16));
            }
        }
    }

    private static bool IsBandOpen(int x, int y, int[] ext, Rectangle bounds, bool top)
    {
        if (!IsOpenTileForBand(x, y))
            return false;

        if (ext is null)
            return true;

        int i = x - bounds.Left;
        if (i < 0 || i >= ext.Length)
            return false;

        return top ? y >= ext[i] : y <= ext[i];
    }

    /// <summary>一条竖直花丛：在 [startX, startX+14) 内逐行取连续空地，高度覆盖整个腔室。</summary>
    private static void AddSideStrip(List<Rectangle> segments, List<Rectangle> groups, Rectangle bounds, int startX)
    {
        int x0 = Math.Max(bounds.Left + 1, startX);
        int x1 = Math.Min(bounds.Right - 1, startX + SideFlowerbedWidthTiles);
        if (x1 <= x0)
            return;

        int startIndex = segments.Count;
        for (int y = bounds.Top + 1; y <= bounds.Bottom - 2; y++)
        {
            int x = x0;
            while (x < x1)
            {
                if (!IsOpenTileForBand(x, y))
                {
                    x++;
                    continue;
                }

                int runStart = x;
                while (x < x1 && IsOpenTileForBand(x, y))
                    x++;

                segments.Add(new Rectangle(runStart * 16, y * 16, (x - runStart) * 16, 16));
            }
        }

        AddGroupBounds(groups, segments, startIndex);
    }

    private static void AddGroupBounds(List<Rectangle> groups, List<Rectangle> segments, int startIndex)
    {
        if (groups is null || segments.Count <= startIndex)
            return;

        Rectangle union = segments[startIndex];
        for (int i = startIndex + 1; i < segments.Count; i++)
            union = Rectangle.Union(union, segments[i]);
        groups.Add(union);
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
    /// <summary>花生命值低于 50% 时不再参与发射花藤，也不响应激光扫射/米字散射弹。</summary>
    private static bool IsFlowerAboveHalfLife(NPC flower)
        => flower.lifeMax > 0 && flower.life * 2 >= flower.lifeMax;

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
            if (!IsFlowerAboveHalfLife(flower))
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
            if (!IsFlowerAboveHalfLife(flower))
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

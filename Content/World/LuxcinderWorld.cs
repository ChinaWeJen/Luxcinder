using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;
using Terraria.WorldBuilding;
using Luxcinder.Content.Tiles.Building;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.DimLightSanctuary;

namespace Luxcinder
{
    public class LuxcinderWorld : ModSystem
    {
        private static int AshPortalRuinsWidth => AncientDeepLightPortalShared.Width;
        private static int AshPortalRuinsHeight => AncientDeepLightPortalShared.Height;

        // World age (ticks since world created; persisted & world-shared). 1 in-game day = 86400 ticks (24 minutes).
        public static long luxWorldTicks = 0;
        private const int TicksPerDay = 86400;

        public static int GetWorldGameDays()
            => luxWorldTicks <= 0 ? 1 : (int)(luxWorldTicks / TicksPerDay) + 1;

        public static bool downedFrostBitingWorm = false;
        public static bool downedEndDemon = false;
        public static bool downedFleshSacrificedFang = false;
        public static bool downedGoddessDimLight = false;
        public static bool downedLightEclipseEye = false;
        public static bool downedNightmareCore = false;
        public static bool downedSolarChariot = false;
        public static bool deepLightTowerPlaced = false;
        public static bool dimLightSanctuaryPlaced = false;
        public static bool dimLightSanctuaryHasAnchor = false;
        public static int dimLightSanctuaryAnchorTileX = 0;
        public static int dimLightSanctuaryAnchorTileY = 0;

        // Siay - Phase1: three books turn-in (world-shared)
        public static bool siayHelpBookEncyclopediaTurnedIn = false;
        public static bool siayHelpBookScienceTechTurnedIn = false;
        public static bool siayHelpBookSurvivalGuideTurnedIn = false;
        public static bool siaySummonDebugActivated = false; // 希娅召唤调试：传送门是否已切换到召唤状态（使用 Portal2 贴图）
        public static bool portalRepaired = false; // 传送门修复是否完毕
        public static bool strangeStoneDefeated = false; // 是否已在世界中首次击败 StrangeStoneNPC

        public override void OnWorldLoad()
        {
            luxWorldTicks = 0;
            downedFrostBitingWorm = false;
            downedEndDemon = false;
            downedFleshSacrificedFang = false;
            downedGoddessDimLight = false;
            downedLightEclipseEye = false;
            downedNightmareCore = false;
            downedSolarChariot = false;
            deepLightTowerPlaced = false;
            dimLightSanctuaryPlaced = false;
            dimLightSanctuaryHasAnchor = false;
            dimLightSanctuaryAnchorTileX = 0;
            dimLightSanctuaryAnchorTileY = 0;
            portalRepaired = false;
            strangeStoneDefeated = false;
            siayHelpBookEncyclopediaTurnedIn = false;
            siayHelpBookScienceTechTurnedIn = false;
            siayHelpBookSurvivalGuideTurnedIn = false;
            siaySummonDebugActivated = false;
            _scannedDimLightSanctuary = false;
        }

        private static bool _scannedDimLightSanctuary;

        public override void PostUpdateWorld()
        {
            // Only singleplayer/server should advance the authoritative world age.
            if (Main.netMode != NetmodeID.MultiplayerClient)
                luxWorldTicks++;

            // 兼容旧世界：第一次加载时可能已经放置了“幽光庇护所”，但 flag 还未写入存档。
            if (!_scannedDimLightSanctuary && Main.netMode != NetmodeID.MultiplayerClient)
            {
                _scannedDimLightSanctuary = true;
                dimLightSanctuaryPlaced = ScanWorldForTile(ModContent.TileType<DimLightSanctuary>());
                if (dimLightSanctuaryPlaced)
                {
                    RebuildDimLightSanctuaryAnchor();
                }
                else
                {
                    dimLightSanctuaryHasAnchor = false;
                    dimLightSanctuaryAnchorTileX = 0;
                    dimLightSanctuaryAnchorTileY = 0;
                }
            }
        }

        public override void SaveWorldData(TagCompound tag)
        {
            tag["luxWorldTicks"] = luxWorldTicks;

            if (downedFrostBitingWorm)
                tag["downedFrostBitingWorm"] = true;
            if (downedEndDemon)
                tag["downedEndDemon"] = true;
            if (downedFleshSacrificedFang)
                tag["downedFleshSacrificedFang"] = true;
            if (downedGoddessDimLight)
                tag["downedGoddessDimLight"] = true;
            if (downedLightEclipseEye)
                tag["downedLightEclipseEye"] = true;
            if (downedNightmareCore)
                tag["downedNightmareCore"] = true;
            if (downedSolarChariot)
                tag["downedSolarChariot"] = true;
            if (deepLightTowerPlaced)
                tag["deepLightTowerPlaced"] = true;
            if (dimLightSanctuaryPlaced)
                tag["dimLightSanctuaryPlaced"] = true;
            if (dimLightSanctuaryHasAnchor)
            {
                tag["dimLightSanctuaryAnchorTileX"] = dimLightSanctuaryAnchorTileX;
                tag["dimLightSanctuaryAnchorTileY"] = dimLightSanctuaryAnchorTileY;
            }
            if (portalRepaired)
                tag["portalRepaired"] = true;
            if (strangeStoneDefeated)
                tag["strangeStoneDefeated"] = true;
            if (siaySummonDebugActivated)
                tag["siaySummonDebugActivated"] = true;
            if (siayHelpBookEncyclopediaTurnedIn)
                tag["siayHelpBookEncyclopediaTurnedIn"] = true;
            if (siayHelpBookScienceTechTurnedIn)
                tag["siayHelpBookScienceTechTurnedIn"] = true;
            if (siayHelpBookSurvivalGuideTurnedIn)
                tag["siayHelpBookSurvivalGuideTurnedIn"] = true;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            luxWorldTicks = tag.ContainsKey("luxWorldTicks") ? tag.Get<long>("luxWorldTicks") : 0L;
            downedFrostBitingWorm = tag.ContainsKey("downedFrostBitingWorm");
            downedEndDemon = tag.ContainsKey("downedEndDemon");
            downedFleshSacrificedFang = tag.ContainsKey("downedFleshSacrificedFang");
            downedGoddessDimLight = tag.ContainsKey("downedGoddessDimLight");
            downedLightEclipseEye = tag.ContainsKey("downedLightEclipseEye");
            downedNightmareCore = tag.ContainsKey("downedNightmareCore");
            downedSolarChariot = tag.ContainsKey("downedSolarChariot");
            deepLightTowerPlaced = tag.ContainsKey("deepLightTowerPlaced");
            dimLightSanctuaryPlaced = tag.ContainsKey("dimLightSanctuaryPlaced");
            dimLightSanctuaryHasAnchor =
                dimLightSanctuaryPlaced &&
                tag.ContainsKey("dimLightSanctuaryAnchorTileX") &&
                tag.ContainsKey("dimLightSanctuaryAnchorTileY");
            dimLightSanctuaryAnchorTileX = dimLightSanctuaryHasAnchor ? tag.GetInt("dimLightSanctuaryAnchorTileX") : 0;
            dimLightSanctuaryAnchorTileY = dimLightSanctuaryHasAnchor ? tag.GetInt("dimLightSanctuaryAnchorTileY") : 0;
            portalRepaired = tag.ContainsKey("portalRepaired");
            strangeStoneDefeated = tag.ContainsKey("strangeStoneDefeated");
            siaySummonDebugActivated = tag.ContainsKey("siaySummonDebugActivated");
            siayHelpBookEncyclopediaTurnedIn = tag.ContainsKey("siayHelpBookEncyclopediaTurnedIn");
            siayHelpBookScienceTechTurnedIn = tag.ContainsKey("siayHelpBookScienceTechTurnedIn");
            siayHelpBookSurvivalGuideTurnedIn = tag.ContainsKey("siayHelpBookSurvivalGuideTurnedIn");
        }

        public override void NetSend(BinaryWriter writer)
        {
            BitsByte flags = new BitsByte();
            flags[0] = downedFrostBitingWorm;
            flags[1] = downedEndDemon;
            flags[2] = downedFleshSacrificedFang;
            flags[3] = downedGoddessDimLight;
            flags[4] = downedLightEclipseEye;
            flags[5] = downedNightmareCore;
            flags[6] = downedSolarChariot;
            flags[7] = deepLightTowerPlaced;
            writer.Write(flags);

            BitsByte flags2 = new BitsByte();
            flags2[0] = portalRepaired;
            flags2[1] = strangeStoneDefeated;
            flags2[2] = siayHelpBookEncyclopediaTurnedIn;
            flags2[3] = siayHelpBookScienceTechTurnedIn;
            flags2[4] = siayHelpBookSurvivalGuideTurnedIn;
            flags2[5] = dimLightSanctuaryPlaced;
            flags2[6] = siaySummonDebugActivated;
            writer.Write(flags2);

            writer.Write(luxWorldTicks);

            writer.Write(dimLightSanctuaryHasAnchor);
            writer.Write(dimLightSanctuaryAnchorTileX);
            writer.Write(dimLightSanctuaryAnchorTileY);
        }

        public override void NetReceive(BinaryReader reader)
        {
            BitsByte flags = reader.ReadByte();
            downedFrostBitingWorm = flags[0];
            downedEndDemon = flags[1];
            downedFleshSacrificedFang = flags[2];
            downedGoddessDimLight = flags[3];
            downedLightEclipseEye = flags[4];
            downedNightmareCore = flags[5];
            downedSolarChariot = flags[6];
            deepLightTowerPlaced = flags[7];

            BitsByte flags2 = reader.ReadByte();
            portalRepaired = flags2[0];
            strangeStoneDefeated = flags2[1];
            siayHelpBookEncyclopediaTurnedIn = flags2[2];
            siayHelpBookScienceTechTurnedIn = flags2[3];
            siayHelpBookSurvivalGuideTurnedIn = flags2[4];
            dimLightSanctuaryPlaced = flags2[5];
            siaySummonDebugActivated = flags2[6];

            luxWorldTicks = reader.ReadInt64();

            if (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                dimLightSanctuaryHasAnchor = reader.ReadBoolean();
                dimLightSanctuaryAnchorTileX = reader.ReadInt32();
                dimLightSanctuaryAnchorTileY = reader.ReadInt32();
            }
            else
            {
                dimLightSanctuaryHasAnchor = false;
                dimLightSanctuaryAnchorTileX = 0;
                dimLightSanctuaryAnchorTileY = 0;
            }
        }

        public static bool TryGetDimLightSanctuaryAnchorTile(out int tileX, out int tileY)
        {
            tileX = 0;
            tileY = 0;

            if (!dimLightSanctuaryPlaced || !dimLightSanctuaryHasAnchor)
                return false;

            if (!IsTileCoordinateSane(dimLightSanctuaryAnchorTileX, dimLightSanctuaryAnchorTileY))
                return false;

            tileX = dimLightSanctuaryAnchorTileX;
            tileY = dimLightSanctuaryAnchorTileY;
            return true;
        }

        internal static void NotifyDimLightSanctuaryPlacedAt(int i, int j)
        {
            if (i < 0 || j < 0 || i >= Main.maxTilesX || j >= Main.maxTilesY)
                return;

            Tile t = Main.tile[i, j];
            if (t == null || !t.HasTile)
                return;

            int sanctuaryType = ModContent.TileType<DimLightSanctuary>();
            if (sanctuaryType <= 0 || t.TileType != sanctuaryType)
                return;

            if (!TryGetDimLightSanctuaryTopLeftFromAnyTile(i, j, t, out int topLeftX, out int topLeftY))
                return;

            dimLightSanctuaryPlaced = true;
            ConsiderDimLightSanctuaryAnchorTopLeft(topLeftX, topLeftY);
        }

        internal static void RebuildDimLightSanctuaryAnchor()
        {
            dimLightSanctuaryHasAnchor = false;
            dimLightSanctuaryAnchorTileX = 0;
            dimLightSanctuaryAnchorTileY = 0;

            if (!dimLightSanctuaryPlaced)
                return;

            int sanctuaryType = ModContent.TileType<DimLightSanctuary>();
            if (sanctuaryType <= 0)
                return;

            try
            {
                for (int x = 0; x < Main.maxTilesX; x++)
                {
                    for (int y = 0; y < Main.maxTilesY; y++)
                    {
                        Tile t = Main.tile[x, y];
                        if (t == null || !t.HasTile || t.TileType != sanctuaryType)
                            continue;

                        if (!TryGetDimLightSanctuaryLocalCoords(t, out int localX, out int localY))
                            continue;

                        if (localX != 0 || localY != 0)
                            continue;

                        ConsiderDimLightSanctuaryAnchorTopLeft(x, y);
                    }
                }
            }
            catch
            {
                // ignored
            }
        }

        private static void ConsiderDimLightSanctuaryAnchorTopLeft(int topLeftX, int topLeftY)
        {
            const int TileWidth = 34;
            const int TileHeight = 26;

            int anchorX = topLeftX + (TileWidth / 2);
            int anchorY = topLeftY + (TileHeight - 1);
            if (!IsTileCoordinateSane(anchorX, anchorY))
                return;

            if (!dimLightSanctuaryHasAnchor)
            {
                dimLightSanctuaryHasAnchor = true;
                dimLightSanctuaryAnchorTileX = anchorX;
                dimLightSanctuaryAnchorTileY = anchorY;
                return;
            }

            long cand = Dist2(anchorX, anchorY, Main.spawnTileX, Main.spawnTileY);
            long cur = Dist2(dimLightSanctuaryAnchorTileX, dimLightSanctuaryAnchorTileY, Main.spawnTileX, Main.spawnTileY);
            if (cand < cur)
            {
                dimLightSanctuaryAnchorTileX = anchorX;
                dimLightSanctuaryAnchorTileY = anchorY;
            }
        }

        private static bool TryGetDimLightSanctuaryTopLeftFromAnyTile(int i, int j, Tile tile, out int topLeftX, out int topLeftY)
        {
            topLeftX = 0;
            topLeftY = 0;

            if (!TryGetDimLightSanctuaryLocalCoords(tile, out int localX, out int localY))
                return false;

            topLeftX = i - localX;
            topLeftY = j - localY;
            return true;
        }

        private static bool TryGetDimLightSanctuaryLocalCoords(Tile tile, out int localX, out int localY)
        {
            const int TileWidth = 34;
            const int TileHeight = 26;
            const int TileFrameStridePixels = 18; // 16px tile + 2px padding
            const int AnimationFrameHeightPixels = TileHeight * TileFrameStridePixels; // 468

            localX = tile.TileFrameX / TileFrameStridePixels;

            int frameY = tile.TileFrameY;
            if (AnimationFrameHeightPixels > 0)
                frameY %= AnimationFrameHeightPixels;

            localY = frameY / TileFrameStridePixels;

            if (localX < 0 || localX >= TileWidth || localY < 0 || localY >= TileHeight)
                return false;

            return true;
        }

        private static long Dist2(int ax, int ay, int bx, int by)
        {
            long dx = ax - bx;
            long dy = ay - by;
            return dx * dx + dy * dy;
        }

        private static bool IsTileCoordinateSane(int tileX, int tileY)
        {
            if (tileX <= 10 || tileX >= Main.maxTilesX - 10)
                return false;
            if (tileY <= 10 || tileY >= Main.maxTilesY - 10)
                return false;
            return true;
        }

        /// <summary>
        /// 添加传送门遗迹的世界生成任务
        /// </summary>
        public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
        {
            // 在 "Sunflowers" 步骤之后插入生成任务（确保地表已生成完毕）
            int sunflowersIndex = tasks.FindIndex(genpass => genpass.Name.Equals("Sunflowers"));
            if (sunflowersIndex != -1)
            {
                tasks.Insert(sunflowersIndex + 1, new PassLegacy("AncientDeepLightPortal_Broken", GenerateAshPortalRuins));
            }
        }

        /// <summary>
        /// 在出生点附近生成“古代暗光传送门遗迹”。
        /// 生成目标：平原/缓坡（不在高山顶），且不落入洞穴/地下开口。
        /// </summary>
        private void GenerateAshPortalRuins(GenerationProgress progress, GameConfiguration configuration)
        {
            progress.Message = "Generating AncientDeepLightPortal_Broken...";

            int spawnX = Main.spawnTileX;
            int spawnY = Main.spawnTileY;

            // 与出生点的水平距离范围（格）
            const int MinDistance = 100;
            const int MaxDistance = 300;

            // 尝试生成次数
            const int MaxAttempts = 400;

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                // 随机选择左边或右边
                int direction = WorldGen.genRand.NextBool() ? 1 : -1;
                int distance = WorldGen.genRand.Next(MinDistance, MaxDistance + 1);
                int targetX = spawnX + (distance * direction);

                // 边界检查（预留一定缓冲，避免靠近世界边缘）
                if (targetX < AshPortalRuinsWidth + 40 || targetX > Main.maxTilesX - AshPortalRuinsWidth - 40)
                    continue;

                // 找到“真实地表”（第一块实心地面，且其上方是空气）
                if (!TryFindSurfaceY(targetX, out int surfaceY))
                    continue;

                // 平原/高度/洞穴规避：
                // - 不生成在高山（相对出生点太高）
                // - 不生成在深沟（相对出生点太低）
                // - 不跨越大坡度（建筑太大，跨坡会很怪）
                // - 不生成在洞穴/深坑入口（表层下方大量为空气）
                if (!IsSuitablePlainsSurface(targetX, surfaceY, spawnY))
                    continue;

                // 检查是否有足够空间（上方区域应以空气为主，避免树/土包挡住结构）
                if (!CanPlaceRuins(targetX, surfaceY))
                    continue;

                // 放置传送门遗迹
                PlaceAshPortalRuins(targetX, surfaceY);
                return; // 成功生成后退出
            }
        }

        private static bool ScanWorldForTile(int tileType)
        {
            if (tileType <= 0)
                return false;

            try
            {
                for (int x = 0; x < Main.maxTilesX; x++)
                {
                    for (int y = 0; y < Main.maxTilesY; y++)
                    {
                        Tile t = Main.tile[x, y];
                        if (t != null && t.HasTile && t.TileType == tileType)
                            return true;
                    }
                }
            }
            catch
            {
                // 扫描失败就保持 false，避免加载期崩溃
            }

            return false;
        }

        /// <summary>
        /// 查找指定 X 坐标的“真实地表”Y 坐标：第一块实心地面，且其上方是空气。
        /// </summary>
        private bool TryFindSurfaceY(int x, out int surfaceY)
        {
            surfaceY = -1;

            // 从较高处向下扫描即可。y=50 能覆盖多数地形，避免 0~49 的天空无意义扫描。
            const int StartScanY = 50;
            int endY = (int)Main.worldSurface;

            // 防御：确保 endY 合法
            if (endY <= StartScanY + 5)
                endY = StartScanY + 5;

            for (int y = StartScanY; y < endY; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile != null && tile.HasTile && Main.tileSolid[tile.TileType])
                {
                    // 其上一格必须是空气（或非实心），否则可能是洞穴顶/树干等。
                    if (y - 1 <= 0)
                        continue;

                    Tile above = Main.tile[x, y - 1];
                    bool aboveIsSolid = above != null && above.HasTile && Main.tileSolid[above.TileType];
                    if (!aboveIsSolid)
                    {
                        surfaceY = y;
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// 是否适合在地表生成：偏平原，避开高山/深坑/洞穴入口。
        /// </summary>
        private bool IsSuitablePlainsSurface(int centerX, int centerSurfaceY, int spawnSurfaceY)
        {
            // ===== 规则参数（可按体感微调） =====
            const int HeightRangeFromSpawn = 22;       // 相对出生点的“允许上下浮动”（越小越不出现在山顶/深坑）
            const int FlatnessMaxDelta = 8;            // 在结构宽度范围内，地表最高/最低的最大差值
            const int SampleStep = 4;                  // 采样步长（格）
            const int Margin = 10;                     // 结构左右额外采样边距（格）

            // 洞穴/深坑规避：在地表下方 depth 这段范围内，必须大部分是实心
            const int CaveCheckDepth = 14;
            const int CaveMinSolidCount = 10;          // depth=14 时要求至少 10 格是实心（约 70%）

            // 高度范围：限制“别太高/别太低”
            if (centerSurfaceY < spawnSurfaceY - HeightRangeFromSpawn)
                return false;
            if (centerSurfaceY > spawnSurfaceY + HeightRangeFromSpawn)
                return false;

            int halfW = AshPortalRuinsWidth / 2;
            int left = centerX - halfW - Margin;
            int right = centerX + halfW + Margin;

            if (left < 10 || right >= Main.maxTilesX - 10)
                return false;

            int minY = int.MaxValue;
            int maxY = int.MinValue;

            for (int x = left; x <= right; x += SampleStep)
            {
                if (!TryFindSurfaceY(x, out int sy))
                    return false;

                minY = sy < minY ? sy : minY;
                maxY = sy > maxY ? sy : maxY;

                // 洞穴/深坑：地表下方不能大面积为空气
                int solid = 0;
                for (int y = sy + 1; y <= sy + CaveCheckDepth && y < Main.maxTilesY; y++)
                {
                    Tile t = Main.tile[x, y];
                    if (t != null && t.HasTile && Main.tileSolid[t.TileType])
                        solid++;
                }

                if (solid < CaveMinSolidCount)
                    return false;
            }

            // 平坦度：结构跨越的地表高度差不能太大
            if (maxY - minY > FlatnessMaxDelta)
                return false;

            return true;
        }

        /// <summary>
        /// 检查指定位置是否可以放置遗迹
        /// </summary>
        private bool CanPlaceRuins(int x, int y)
        {
            int left = x - AshPortalRuinsWidth / 2;
            int top = y - AshPortalRuinsHeight;

            // 检查区域内是否有足够空间（上方应该大部分是空气）
            int solidCount = 0;
            for (int i = left; i < left + AshPortalRuinsWidth; i++)
            {
                for (int j = top; j < y; j++)
                {
                    if (i < 0 || i >= Main.maxTilesX || j < 0 || j >= Main.maxTilesY)
                        return false;

                    Tile tile = Main.tile[i, j];
                    if (tile.HasTile && Main.tileSolid[tile.TileType])
                        solidCount++;
                }
            }

            // 如果上方区域固体方块过多，则不适合放置
            int totalTiles = AshPortalRuinsWidth * AshPortalRuinsHeight;
            return solidCount < totalTiles / 4;
        }

        /// <summary>
        /// 在指定位置放置传送门遗迹
        /// </summary>
        private void PlaceAshPortalRuins(int x, int y)
        {
            // 清除放置区域
            int left = x - AshPortalRuinsWidth / 2;
            int top = y - AshPortalRuinsHeight;

            for (int i = left; i < left + AshPortalRuinsWidth; i++)
            {
                for (int j = top; j < y; j++)
                {
                    if (i >= 0 && i < Main.maxTilesX && j >= 0 && j < Main.maxTilesY)
                    {
                        WorldGen.KillTile(i, j, false, false, true);
                    }
                }
            }

            // 底部填充石板（先填充，建筑会覆盖在上面）
            // 石板填充在地表 y 和 y+1 位置（2格高）
            FillSlabs(left - 5, y, AshPortalRuinsWidth + 10, 2);

            // 放置多格砖块
            // Origin is (24, 24) [Bottom Center].
            // We want bottom row (24) to be at y-1 (just above the slab at y).
            // PlaceY corresponds to Origin.Y.
            // So PlaceY = y - 1.
            int placeY = y - 1;
            int tileType = ModContent.TileType<AncientDeepLightPortal_Broken>();

            // 使用 PlaceObject 以确保多格结构正确通过 Origin 放置
            // 尝试多次以防因为环境物体失败（虽然已经清理了区域）
            WorldGen.PlaceObject(x, placeY, tileType);
        }

        /// <summary>
        /// 填充石板
        /// </summary>
        private void FillSlabs(int startX, int startY, int width, int height)
        {
            for (int i = startX; i < startX + width; i++)
            {
                for (int j = startY; j < startY + height; j++)
                {
                    if (i >= 0 && i < Main.maxTilesX && j >= 0 && j < Main.maxTilesY)
                    {
                        var tile = Main.tile[i, j];
                        tile.TileType = TileID.StoneSlab;
                        tile.HasTile = true;
                        tile.Slope = SlopeType.Solid;
                        tile.IsHalfBlock = false;
                    }
                }
            }
        }
    }
}

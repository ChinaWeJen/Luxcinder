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

namespace Luxcinder
{
    public class LuxcinderWorld : ModSystem
    {
        // 传送门遗迹尺寸常量（必须与 AncientDeepLightPortal_Broken.cs 中的 TileWidth/TileHeight 保持一致）
        private const int AshPortalRuinsWidth = 48;
        private const int AshPortalRuinsHeight = 25;

        public static bool downedFrostBitingWorm = false;
        public static bool downedEndDemon = false;
        public static bool downedFleshSacrificedFang = false;
        public static bool downedGoddessDimLight = false;
        public static bool downedLightEclipseEye = false;
        public static bool downedNightmareCore = false;
        public static bool downedSolarChariot = false;
        public static bool deepLightTowerPlaced = false;
        public static bool portalRepaired = false; // 传送门修复是否完毕
        public static bool strangeStoneDefeated = false; // 是否已在世界中首次击败 StrangeStoneNPC

        public override void OnWorldLoad()
        {
            downedFrostBitingWorm = false;
            downedEndDemon = false;
            downedFleshSacrificedFang = false;
            downedGoddessDimLight = false;
            downedLightEclipseEye = false;
            downedNightmareCore = false;
            downedSolarChariot = false;
            deepLightTowerPlaced = false;
            portalRepaired = false;
            strangeStoneDefeated = false;
        }

        public override void SaveWorldData(TagCompound tag)
        {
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
            if (portalRepaired)
                tag["portalRepaired"] = true;
            if (strangeStoneDefeated)
                tag["strangeStoneDefeated"] = true;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            downedFrostBitingWorm = tag.ContainsKey("downedFrostBitingWorm");
            downedEndDemon = tag.ContainsKey("downedEndDemon");
            downedFleshSacrificedFang = tag.ContainsKey("downedFleshSacrificedFang");
            downedGoddessDimLight = tag.ContainsKey("downedGoddessDimLight");
            downedLightEclipseEye = tag.ContainsKey("downedLightEclipseEye");
            downedNightmareCore = tag.ContainsKey("downedNightmareCore");
            downedSolarChariot = tag.ContainsKey("downedSolarChariot");
            deepLightTowerPlaced = tag.ContainsKey("deepLightTowerPlaced");
            portalRepaired = tag.ContainsKey("portalRepaired");
            strangeStoneDefeated = tag.ContainsKey("strangeStoneDefeated");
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
            writer.Write(flags2);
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
        /// 在出生点周围 50-150 砖块范围内生成传送门遗迹
        /// </summary>
        private void GenerateAshPortalRuins(GenerationProgress progress, GameConfiguration configuration)
        {
            progress.Message = "Generating AncientDeepLightPortal_Broken...";

            int spawnX = Main.spawnTileX;
            int spawnY = Main.spawnTileY;

            // 生成距离范围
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

                // 边界检查
                if (targetX < AshPortalRuinsWidth + 20 || targetX > Main.maxTilesX - AshPortalRuinsWidth - 20)
                    continue;

                // 找到地表位置
                int targetY = FindSurfaceY(targetX);
                if (targetY <= 0)
                    continue;

                // 检查是否有足够空间
                if (!CanPlaceRuins(targetX, targetY))
                    continue;

                // 放置传送门遗迹
                PlaceAshPortalRuins(targetX, targetY);
                return; // 成功生成后退出
            }
        }

        /// <summary>
        /// 查找指定 X 坐标的地表 Y 坐标
        /// </summary>
        private int FindSurfaceY(int x)
        {
            // 从天空向下搜索第一个固体方块
            for (int y = 100; y < Main.worldSurface; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile && Main.tileSolid[tile.TileType])
                {
                    return y;
                }
            }
            return -1;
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
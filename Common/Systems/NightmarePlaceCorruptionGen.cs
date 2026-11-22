using Microsoft.Xna.Framework;
using System.Collections.Generic;
using System.Linq;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Terraria.GameContent.Generation;
using Terraria.DataStructures;
using Terraria.ModLoader.IO;
using StructureHelper;
using StructureHelper.API;
using ApiGenerator = StructureHelper.API.Generator;

namespace Luxcinder.Common.Systems;

public class NightmarePlaceCorruptionGen : ModSystem
{
    private const string StructurePath = "Assets/Structures/nightmare.shstruct";
    private const int DoorCenterOffsetX = 45;
    private const int DoorCenterOffsetY = 56;
    public static List<Point> PendingAnchors = new List<Point>();
    public static Dictionary<Point, ushort> MarkerMap = new Dictionary<Point, ushort>();
    public static Point BuildingCenter = Point.Zero;
    public static Rectangle BuildingBounds = Rectangle.Empty;
    private static int HasPaintCache = -1;

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        var pass = new PassLegacy("Nightmare Place Corruption", (progress, config) =>
        {
            progress.Message = "Placing nightmare place";
            TryGenerate();
        });
        int idx = tasks.FindIndex(p => p.Name == "Final Cleanup");
        if (idx != -1)
            tasks.Insert(idx + 1, pass);
        else
            tasks.Add(pass);
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (PendingAnchors.Count > 0)
        {
            tag["NightmareAnchors"] = PendingAnchors.Select(p => new Point16(p.X, p.Y)).ToList();
        }
        if (BuildingCenter != Point.Zero)
        {
            tag["NightmareBuildingCenter"] = new Point16(BuildingCenter.X, BuildingCenter.Y);
            tag["NightmareBuildingBounds"] = new int[] { BuildingBounds.X, BuildingBounds.Y, BuildingBounds.Width, BuildingBounds.Height };
        }
        if (MarkerMap.Count > 0 && BuildingBounds != Rectangle.Empty)
        {
            var filtered = MarkerMap.Where(kv => BuildingBounds.Contains(kv.Key)).ToList();
            if (filtered.Count > 0)
            {
                var keys = filtered.Select(kv => new Point16(kv.Key.X, kv.Key.Y)).ToList();
                var vals = filtered.Select(kv => (int)kv.Value).ToList();
                tag["NightmareMarkerKeys"] = keys;
                tag["NightmareMarkerVals"] = vals;
            }
        }
    }

    public override void LoadWorldData(TagCompound tag)
    {
        PendingAnchors.Clear();
        if (tag.ContainsKey("NightmareAnchors"))
        {
            var list = tag.Get<List<Point16>>("NightmareAnchors");
            foreach (var p16 in list)
                PendingAnchors.Add(new Point(p16.X, p16.Y));
        }
        BuildingCenter = Point.Zero;
        BuildingBounds = Rectangle.Empty;
        HasPaintCache = -1;
        if (tag.ContainsKey("NightmareBuildingCenter"))
        {
            var p16 = tag.Get<Point16>("NightmareBuildingCenter");
            BuildingCenter = new Point(p16.X, p16.Y);
        }
        if (tag.ContainsKey("NightmareBuildingBounds"))
        {
            var arr = tag.Get<int[]>("NightmareBuildingBounds");
            if (arr != null && arr.Length == 4)
                BuildingBounds = new Rectangle(arr[0], arr[1], arr[2], arr[3]);
        }
        MarkerMap.Clear();
        if (tag.ContainsKey("NightmareMarkerKeys") && tag.ContainsKey("NightmareMarkerVals"))
        {
            var keys = tag.Get<List<Point16>>("NightmareMarkerKeys");
            var vals = tag.Get<List<int>>("NightmareMarkerVals");
            for (int i = 0; i < keys.Count && i < vals.Count; i++)
                MarkerMap[new Point(keys[i].X, keys[i].Y)] = (ushort)vals[i];
        }
    }

    public override void OnWorldLoad()
    {
        if (PendingAnchors.Count > 0)
        {
            foreach (var p in PendingAnchors.ToList())
            {
                if (WorldGen.InWorld(p.X, p.Y, 1))
                {
                    Tile t = Main.tile[p.X, p.Y];
                    // 只清理标记块与会自然蔓延的晶体；DiamondGemspark / CrystalBlock 等是设计里的装饰块，杀了就是凭空少东西
                    if (t.HasTile && t.TileType != 249 && (t.TileType == TileID.Granite || t.TileType == TileID.SmallPiles1x1Echo || t.TileType == TileID.Crystals))
                    {
                        WorldGen.KillTile(p.X, p.Y, false, false, true);
                        WorldGen.TileFrame(p.X, p.Y, true);
                    }
                }
            }
            PendingAnchors.Clear();
        }
        EnsureMarkersPersist();
        if (BuildingBounds != Rectangle.Empty)
        {
            int diag249 = 0;
            for (int x = BuildingBounds.X; x < BuildingBounds.X + BuildingBounds.Width; x++)
                for (int y = BuildingBounds.Y; y < BuildingBounds.Y + BuildingBounds.Height; y++)
                {
                    if (!WorldGen.InWorld(x, y, 1))
                        continue;
                    Tile t = Main.tile[x, y];
                    if (t.HasTile && t.TileType == 249)
                        diag249++;
                }
            if (diag249 != MarkerMap.Count)
                Mod.Logger.Info($"NightmarePlace: WARN final 249={diag249} MarkerMap={MarkerMap.Count}");
        }
    }

    private void TryGenerate()
    {
        MarkerMap.Clear();
        BuildingBounds = Rectangle.Empty;
        PendingAnchors.Clear();
        HasPaintCache = -1;
        try
        {
            Mod.Logger.Info("NightmarePlace: TryGenerate BEGIN");
            if (!Mod.FileExists(StructurePath))
            {
                Main.statusText = "NightmarePlace: shstruct file missing";
                Mod.Logger.Info($"NightmarePlace: FileExists FAILED path={StructurePath}");
                return;
            }

            Point16 dims = GetDimensions();
            Mod.Logger.Info($"NightmarePlace: file ok, dims={dims.X}x{dims.Y}");
            if (dims.X <= 0 || dims.Y <= 0)
            {
                Mod.Logger.Info("NightmarePlace: dims <= 0, abort");
                return;
            }

            byte[] tileTable = GetStructureTileTable();
            if (tileTable != null)
                Mod.Logger.Info($"NightmarePlace: tileTable len={tileTable.Length} expected={dims.X * dims.Y * 2}");
            else
                Mod.Logger.Info("NightmarePlace: tileTable is NULL");
            bool hasGraniteAnchor = FindGraniteAnchor(
                tileTable,
                dims.X,
                dims.Y,
                out int anchorX,
                out int anchorY);
            Mod.Logger.Info($"NightmarePlace: graniteAnchor={hasGraniteAnchor} anchor=({anchorX},{anchorY}) tile=368 Granite only");
            if (!hasGraniteAnchor)
                LogTileDistribution(tileTable, dims.X, dims.Y);

        var candidates = FindTopCorruptionChasms(3);
        Mod.Logger.Info($"NightmarePlace: candidates found={candidates.Count}");
        foreach (var c in candidates)
            Mod.Logger.Info($"NightmarePlace:   cand chasm=({c.chasm.X},{c.chasm.Y}) groundY={c.groundY} depth={c.depth} airHeight={c.airHeight}");
        if (candidates.Count == 0)
        {
            Mod.Logger.Info("NightmarePlace: no corruption chasm candidates, abort");
            return;
        }

        int effectiveAnchorX = hasGraniteAnchor ? anchorX : DoorCenterOffsetX;
        int effectiveAnchorY = hasGraniteAnchor ? anchorY : DoorCenterOffsetY;
        if (!hasGraniteAnchor)
            Mod.Logger.Info($"NightmarePlace: no anchor368 Granite in structure, fallback to DoorCenter ({effectiveAnchorX},{effectiveAnchorY})");

        foreach (var cand in candidates)
        {
            if (!TryFindDeepestShadowOrbNear(cand.chasm, 80, 120, out Point orbPos))
            {
                Mod.Logger.Info($"NightmarePlace: cand({cand.chasm.X}) skip no orb found");
                continue;
            }

            // +74 → +40：建筑整体左移 34 格（DxP 实测偏右约 34 格）
            int posX = orbPos.X - effectiveAnchorX + 40;
            int posY = orbPos.Y - effectiveAnchorY - 10;
            posX = Math.Clamp(posX, 30, Main.maxTilesX - dims.X - 30);
            posY = Math.Clamp(posY, (int)Main.worldSurface + 10, Main.UnderworldLayer - dims.Y - 20);

            if (posX < 0 || posY < 0 || posX + dims.X >= Main.maxTilesX || posY + dims.Y >= Main.maxTilesY)
            {
                Mod.Logger.Info($"NightmarePlace: cand({cand.chasm.X}) [graniteOnOrb anchor({effectiveAnchorX},{effectiveAnchorY})] out of bounds pos=({posX},{posY}) orb=({orbPos.X},{orbPos.Y})");
                continue;
            }

            string anchorTag = hasGraniteAnchor ? $"graniteOnOrb anchor({effectiveAnchorX},{effectiveAnchorY})+80" : $"fallback DoorCenter anchor({effectiveAnchorX},{effectiveAnchorY})";
            Mod.Logger.Info($"NightmarePlace: PLACING primary [{anchorTag}] at ({posX},{posY}) dims={dims.X}x{dims.Y} orb=({orbPos.X},{orbPos.Y}) groundY={cand.groundY}");
            GenerateStructure(new Point16(posX, posY));
            BuildingCenter = new Point(posX + DoorCenterOffsetX, posY + DoorCenterOffsetY);
            BuildingBounds = new Rectangle(posX, posY, dims.X, dims.Y);
            HasPaintCache = -1;
            int strayPaintFixed = 0;
            for (int x = 0; x < dims.X; x++)
            {
                for (int y = 0; y < dims.Y; y++)
                {
                    int wx = posX + x;
                    int wy = posY + y;
                    if (!WorldGen.InWorld(wx, wy, 1))
                        continue;
                    Tile t = Main.tile[wx, wy];
                    if (t.WallType == 172)
                    {
                        t.WallColor = 29;
                        WorldGen.SquareWallFrame(wx, wy, true);
                    }
                    else if (t.WallColor == PaintID.YellowPaint)
                    {
                        // 结构导出时残留的黄色标记漆：在深紫/阴影漆氛围里会露出黄点，统一并入深紫
                        t.WallColor = PaintID.DeepPurplePaint;
                        WorldGen.SquareWallFrame(wx, wy, true);
                        strayPaintFixed++;
                    }
                }
            }
            if (strayPaintFixed > 0)
                Mod.Logger.Info($"NightmarePlace: normalized {strayPaintFixed} stray yellow wall paints at ({posX},{posY})");
            // 门洞已按 DxP 要求全封：建筑底部保持结构文件原样，任何入口由设计本身负责
            // （原来这里会调 ClearDoorAir 在 (45,56) 硬挖 3x3，会啃穿最底层地板）
            PadGap(posX, posY, cand.groundY);
            CoverOrbDirect(orbPos);
            MarkerMap.Clear();
            ReinforceMarkers(tileTable, dims.X, dims.Y, posX, posY);
            ClearBuildingLiquid(posX, posY, dims.X, dims.Y);
            Point buildingAnchor = new Point(posX + effectiveAnchorX, posY + effectiveAnchorY);
            PendingAnchors.Add(buildingAnchor);
            if (WorldGen.InWorld(buildingAnchor.X, buildingAnchor.Y))
            {
                Tile t = Main.tile[buildingAnchor.X, buildingAnchor.Y];
                if (t.HasTile && t.TileType != 249 && (t.TileType == TileID.Granite || t.TileType == TileID.SmallPiles1x1Echo))
                {
                    WorldGen.KillTile(buildingAnchor.X, buildingAnchor.Y, false, false, true);
                    WorldGen.TileFrame(buildingAnchor.X, buildingAnchor.Y, true);
                }
            }
            int crystalAnchors = 0;
            for (int x = 0; x < dims.X; x++)
            {
                for (int y = 0; y < dims.Y; y++)
                {
                    int wx = posX + x;
                    int wy = posY + y;
                    if (!WorldGen.InWorld(wx, wy, 1))
                        continue;
                    Tile t = Main.tile[wx, wy];
                    if (t.HasTile && t.TileType == TileID.Crystals)
                    {
                        PendingAnchors.Add(new Point(wx, wy));
                        crystalAnchors++;
                    }
                }
            }
            if (crystalAnchors > 0)
                Mod.Logger.Info($"NightmarePlace: {crystalAnchors} crystal growth tiles queued for cleanup at ({posX},{posY})");
            Mod.Logger.Info("NightmarePlace: primary placement done");
            return;
        }

        Mod.Logger.Info("NightmarePlace: ALL candidates rejected");
        Main.statusText = "NightmarePlace: ALL candidates rejected";
        }
        catch (Exception ex)
        {
            Mod.Logger.Error($"NightmarePlace: EXCEPTION {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            Main.statusText = $"NightmarePlace: EXCEPTION {ex.Message}";
        }
    }

    private bool TryFindDeepestShadowOrbNear(Point chasm, int radiusX, int radiusY, out Point orbPos)
    {
        orbPos = default;
        int bestY = -1;
        bool found = false;
        int left = Math.Clamp(chasm.X - radiusX, 10, Main.maxTilesX - 10);
        int right = Math.Clamp(chasm.X + radiusX, 10, Main.maxTilesX - 10);
        int top = Math.Clamp(chasm.Y - 120, (int)Main.worldSurface, Main.maxTilesY - 10);
        int bottom = Math.Clamp(Main.UnderworldLayer - 20, top + 1, Main.maxTilesY - 20);
        for (int x = left; x <= right; x++)
        {
            for (int y = top; y <= bottom; y++)
            {
                if (!WorldGen.InWorld(x, y, 1))
                    continue;
                Tile t = Main.tile[x, y];
                if (!t.HasTile || t.TileType != TileID.ShadowOrbs)
                    continue;
                if (y > bestY)
                {
                    bestY = y;
                    orbPos = new Point(x, y);
                    found = true;
                }
            }
        }
        if (found)
            Mod.Logger.Info($"NightmarePlace: deepest orb near chasm({chasm.X},{chasm.Y}) -> ({orbPos.X},{orbPos.Y}) r=({radiusX},{radiusY})");
        else
            Mod.Logger.Info($"NightmarePlace: no orb near chasm({chasm.X},{chasm.Y}) r=({radiusX},{radiusY}) top={top} bottom={bottom}");
        return found;
    }

    // 目前不调用（建筑底部全封，见 TryGenerate 里的说明）。要恢复开门就把调用加回去，
    // 或者把这里改成按结构数据/指定坐标开洞。
    private void ClearDoorAir(int posX, int posY, int groundY)
    {
        int cx = posX + DoorCenterOffsetX;
        int cy = posY + DoorCenterOffsetY;
        for (int x = cx - 1; x <= cx + 1; x++)
            for (int y = cy - 1; y <= cy + 1; y++)
                if (WorldGen.InWorld(x, y, 1))
                {
                    Tile t = Main.tile[x, y];
                    if (t.HasTile && t.TileType == 249)
                        continue;
                    t.HasTile = false;
                    t.TileType = 0;
                    t.TileFrameX = 0;
                    t.TileFrameY = 0;
                    t.LiquidAmount = 0;
                    WorldGen.TileFrame(x, y);
                }
    }

    private void ClearBuildingLiquid(int posX, int posY, int w, int h)
    {
        // 结构自带液体（比如设计里的水池）必须留着，只清掉世界原本那些会灌进来的液体
        byte[] liquidTable = GetStructureLiquidTable();
        int cleared = 0;
        int kept = 0;
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                int wx = posX + x;
                int wy = posY + y;
                if (!WorldGen.InWorld(wx, wy, 1))
                    continue;
                Tile t = Main.tile[wx, wy];
                if (t.LiquidAmount <= 0)
                    continue;
                if (ReadStructureLiquidAmount(liquidTable, w, h, x, y) > 0)
                {
                    kept++;
                    continue;
                }
                t.LiquidAmount = 0;
                t.LiquidType = 0;
                cleared++;
            }
        }
        if (cleared > 0 || kept > 0)
            Mod.Logger.Info($"NightmarePlace: ClearBuildingLiquid cleared {cleared}, kept {kept} (structure liquid) at ({posX},{posY}) {w}x{h}");
    }

    private void PadGap(int posX, int posY, int groundY)
    {
    }

    private Point16 GetDimensions()
    {
        return ApiGenerator.GetStructureDimensions(StructurePath, Mod, false);
    }

    private byte[] GetStructureTileTable()
    {
        var data = ApiGenerator.GetStructureData(StructurePath, Mod, false);
        if (data == null)
        {
            Mod.Logger.Info("NightmarePlace: GetStructureData returned null");
            return null;
        }
        if (!data.dataEntries.ContainsKey("Terraria/TileTypeData"))
        {
            Mod.Logger.Info("NightmarePlace: TileTypeData entry missing");
            return null;
        }
        return data.dataEntries["Terraria/TileTypeData"].GetData();
    }

    private byte[] GetStructureLiquidTable()
    {
        var data = ApiGenerator.GetStructureData(StructurePath, Mod, false);
        if (data == null)
            return null;
        if (!data.dataEntries.ContainsKey("Terraria/LiquidData"))
            return null;
        return data.dataEntries["Terraria/LiquidData"].GetData();
    }

    /// <summary>
    /// 结构数据列是 x 优先排布的（li = x * height + y），Terraria.LiquidData 为 { byte Amount; byte typeAndFlags; }。
    /// </summary>
    private static byte ReadStructureLiquidAmount(byte[] table, int width, int height, int x, int y)
    {
        if (table == null || width <= 0 || height <= 0 || x < 0 || y < 0)
            return 0;
        int idx = (x * height + y) * 2;
        if (idx < 0 || idx + 1 >= table.Length)
            return 0;
        return table[idx];
    }

    // 注意：这里是行优先索引（y * width + x），而结构数据列是 x 优先（x * height + y）。
    // 也就是说本函数目前返回的是转置坐标——FindGraniteAnchor / ReinforceMarkers 都依赖这个现状，
    // 改动会直接让建筑落位整体偏移，必须先重新校准 TryGenerate 里的 +74 / -10 再动。
    private static ushort ReadTileId(byte[] table, int width, int x, int y)
    {
        if (table == null || width <= 0 || x < 0 || y < 0)
            return 0;
        int idx = (y * width + x) * 2;
        if (idx < 0 || idx + 1 >= table.Length)
            return 0;
        return (ushort)(table[idx] | (table[idx + 1] << 8));
    }

    private bool FindGraniteAnchor(
        byte[] table,
        int w,
        int h,
        out int anchorX,
        out int anchorY)
    {
        var list = new List<Point>();
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                if (ReadTileId(table, w, x, y) == TileID.Granite)
                    list.Add(new Point(x, y));
        if (list.Count == 0)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (ReadTileId(table, w, x, y) == TileID.SmallPiles1x1Echo)
                        list.Add(new Point(x, y));
        }
        list.Sort((a, b) =>
        {
            int da = (a.X - DoorCenterOffsetX) * (a.X - DoorCenterOffsetX) + (a.Y - DoorCenterOffsetY) * (a.Y - DoorCenterOffsetY);
            int db = (b.X - DoorCenterOffsetX) * (b.X - DoorCenterOffsetX) + (b.Y - DoorCenterOffsetY) * (b.Y - DoorCenterOffsetY);
            int cmp = da.CompareTo(db);
            if (cmp != 0) return cmp;
            cmp = b.Y.CompareTo(a.Y);
            if (cmp != 0) return cmp;
            return a.X.CompareTo(b.X);
        });
        if (list.Count >= 3)
        {
            anchorX = list[2].X;
            anchorY = list[2].Y;
            return true;
        }
        if (list.Count >= 1)
        {
            anchorX = list[0].X;
            anchorY = list[0].Y;
            return true;
        }
        anchorX = -1;
        anchorY = -1;
        return false;
    }

    private void LogTileDistribution(byte[] table, int w, int h)
    {
        if (table == null || w <= 0 || h <= 0)
        {
            Mod.Logger.Info("NightmarePlace: LogTileDistribution skipped null table");
            return;
        }
        var counts = new Dictionary<ushort, int>();
        int total = w * h;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                ushort tid = ReadTileId(table, w, x, y);
                if (!counts.TryGetValue(tid, out int c))
                    counts[tid] = 1;
                else
                    counts[tid] = c + 1;
            }
        }
        var sorted = new List<KeyValuePair<ushort, int>>(counts);
        sorted.Sort((a, b) => b.Value.CompareTo(a.Value));
        int show = Math.Min(15, sorted.Count);
        var sb = new System.Text.StringBuilder();
        sb.Append($"NightmarePlace: tile dist total={total} distinct={counts.Count} top{show}: ");
        for (int i = 0; i < show; i++)
            sb.Append($"[{sorted[i].Key}:{sorted[i].Value}] ");
        if (counts.TryGetValue(TileID.Granite, out int gCnt))
            sb.Append($"anchor368_Granite={gCnt} ");
        else
            sb.Append("anchor368_Granite=0 ");
        if (counts.TryGetValue(TileID.SmallPiles1x1Echo, out int gbCnt))
            sb.Append($"old650={gbCnt} ");
        else
            sb.Append("old650=0 ");
        Mod.Logger.Info(sb.ToString());
    }

    private bool TryFindGraniteAnchorInWorld(int posX, int posY, int w, int h, out int relX, out int relY)
    {
        relX = -1;
        relY = -1;
        bool found = false;
        int bestDistSq = int.MaxValue;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int wx = posX + x;
                int wy = posY + y;
                if (!WorldGen.InWorld(wx, wy, 1))
                    continue;
                Tile t = Main.tile[wx, wy];
                if (!t.HasTile || (t.TileType != TileID.Granite && t.TileType != TileID.SmallPiles1x1Echo))
                    continue;
                int dx = x - DoorCenterOffsetX;
                int dy = y - DoorCenterOffsetY;
                int distSq = dx * dx + dy * dy;
                if (!found || distSq < bestDistSq || (distSq == bestDistSq && (y > relY || (y == relY && x < relX))))
                {
                    relX = x;
                    relY = y;
                    bestDistSq = distSq;
                    found = true;
                }
            }
        }
        return found;
    }

    private void ReplaceGraniteOnDeepestOrb(int posX, int posY, int anchorX, int anchorY, Point orbPos)
    {
        int wx = posX + anchorX;
        int wy = posY + anchorY;
        if (!WorldGen.InWorld(wx, wy, 1))
        {
            Mod.Logger.Info($"NightmarePlace: granite anchor out of bounds ({wx},{wy})");
            return;
        }

        if (wx != orbPos.X || wy != orbPos.Y)
            Mod.Logger.Info($"NightmarePlace: anchor ({wx},{wy}) != orb ({orbPos.X},{orbPos.Y}) after clamp shift");

        Tile tile = Main.tile[wx, wy];
        if (tile.HasTile && tile.TileType == TileID.ShadowOrbs)
            WorldGen.KillTile(wx, wy, false, false, true);

        tile.HasTile = true;
        tile.TileType = TileID.Granite;
        tile.TileColor = 0;
        tile.LiquidAmount = 0;
        tile.Slope = SlopeType.Solid;
        tile.IsHalfBlock = false;
        if (WorldGen.InWorld(wx, wy - 1, 1))
        {
            Tile above = Main.tile[wx, wy - 1];
            if (!above.HasTile || above.TileType != 249)
            {
                above.HasTile = false;
                above.LiquidAmount = 0;
            }
        }
        WorldGen.TileFrame(wx, wy, true);
        Mod.Logger.Info($"NightmarePlace: anchor 368 Granite placed on deepest orb at ({wx},{wy}) orb was ({orbPos.X},{orbPos.Y})");
    }

    private void CoverOrbDirect(Point orbPos)
    {
        if (!WorldGen.InWorld(orbPos.X, orbPos.Y, 1))
        {
            Mod.Logger.Info($"NightmarePlace: orbPos out of bounds {orbPos}");
            return;
        }
        Tile tile = Main.tile[orbPos.X, orbPos.Y];
        if (tile.HasTile && tile.TileType == TileID.ShadowOrbs)
            WorldGen.KillTile(orbPos.X, orbPos.Y, false, false, true);
        tile.HasTile = true;
        tile.TileType = TileID.Granite;
        tile.TileColor = 0;
        tile.LiquidAmount = 0;
        tile.Slope = SlopeType.Solid;
        tile.IsHalfBlock = false;
        if (WorldGen.InWorld(orbPos.X, orbPos.Y - 1, 1))
        {
            Tile above = Main.tile[orbPos.X, orbPos.Y - 1];
            if (!above.HasTile || above.TileType != 249)
            {
                above.HasTile = false;
                above.LiquidAmount = 0;
            }
        }
        WorldGen.TileFrame(orbPos.X, orbPos.Y, true);
        PendingAnchors.Add(orbPos);
        Mod.Logger.Info($"NightmarePlace: directly covered orb at ({orbPos.X},{orbPos.Y}) with 368 Granite (fallback)");
    }

    private List<(Point chasm, int groundY, int depth, int airHeight)> FindTopCorruptionChasms(int take)
    {
        var list = new List<(Point chasm, int groundY, int depth, int airHeight)>();
        int startY = (int)Main.worldSurface + 20;
        int endY = Main.UnderworldLayer - 40;
        for (int x = 200; x < Main.maxTilesX - 200; x++)
        {
            int bottomY = -1;
            for (int y = startY; y < endY; y++)
            {
                Tile t = Main.tile[x, y];
                if (t.HasTile && (t.TileType == TileID.Ebonstone || t.TileType == TileID.CorruptGrass || t.TileType == TileID.Ebonsand || t.TileType == TileID.CorruptIce))
                    bottomY = y;
            }
            if (bottomY < 0) continue;
            bool hasCorruptNearby = false;
            for (int dx = -3; dx <= 3; dx++)
            {
                if (x + dx < 0 || x + dx >= Main.maxTilesX) continue;
                Tile nt = Main.tile[x + dx, bottomY];
                if (nt.HasTile && (nt.TileType == TileID.Ebonstone || nt.TileType == TileID.CorruptGrass)) { hasCorruptNearby = true; break; }
            }
            if (!hasCorruptNearby) continue;
            int ground = FindGroundBelow(x, bottomY);
            list.Add((new Point(x, bottomY), ground, bottomY, 0));
        }
        list.Sort((a, b) => b.depth != a.depth ? b.depth.CompareTo(a.depth) : b.airHeight.CompareTo(a.airHeight));
        if (list.Count > take) list.RemoveRange(take, list.Count - take);
        return list;
    }

    private bool TryFindCorruptionChasmDeepest(out Point bestPos, out int groundY)
    {
        var top = FindTopCorruptionChasms(1);
        if (top.Count > 0) { bestPos = top[0].chasm; groundY = top[0].groundY; return true; }
        bestPos = default; groundY = 0; return false;
    }

    private int FindGroundBelow(int x, int startY)
    {
        for (int y = startY; y < Main.UnderworldLayer; y++)
        {
            if (y < 0 || y >= Main.maxTilesY) break;
            Tile t = Main.tile[x, y];
            if (t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])
                return y - 1;
        }
        return startY;
    }

    private void ReinforceMarkers(byte[] table, int w, int h, int posX, int posY)
    {
        if (table == null || w <= 0 || h <= 0)
            return;

        int bottomCut = (h * 3 + 3) / 4;
        int removed = 0;
        int kept = 0;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                ushort id = ReadTileId(table, w, x, y);
                if (id != 249)
                    continue;
                int wx = posX + x;
                int wy = posY + y;
                if (!WorldGen.InWorld(wx, wy, 1))
                    continue;
                Tile tile = Main.tile[wx, wy];
                if (y < bottomCut)
                {
                    tile.HasTile = false;
                    tile.TileType = 0;
                    tile.TileFrameX = 0;
                    tile.TileFrameY = 0;
                    tile.LiquidAmount = 0;
                    tile.LiquidType = 0;
                    WorldGen.TileFrame(wx, wy, false, false);
                    removed++;
                    MarkerMap.Remove(new Point(wx, wy));
                }
                else
                {
                    tile.HasTile = true;
                    tile.TileType = id;
                    tile.LiquidAmount = 0;
                    tile.LiquidType = 0;
                    tile.Slope = SlopeType.Solid;
                    tile.IsHalfBlock = false;
                    WorldGen.TileFrame(wx, wy, false, false);
                    kept++;
                    MarkerMap[new Point(wx, wy)] = id;
                }
            }
        }
        if (removed > 0)
            Mod.Logger.Info($"NightmarePlace: bottom25 rule: removed {removed} above cut, kept {kept} in bottom 25%");
    }

    private void EnsureMarkersPersist()
    {
        if (MarkerMap.Count == 0 || BuildingBounds == Rectangle.Empty)
            return;
        int skipped = 0;
        foreach (var kv in MarkerMap)
        {
            Point p = kv.Key;
            if (!BuildingBounds.Contains(p))
            {
                skipped++;
                continue;
            }
            ushort id = kv.Value;
            if (!WorldGen.InWorld(p.X, p.Y, 1))
                continue;
            Tile tile = Main.tile[p.X, p.Y];
            tile.HasTile = true;
            tile.TileType = id;
            tile.TileColor = 0;
            tile.LiquidAmount = 0;
            tile.LiquidType = 0;
            tile.Slope = SlopeType.Solid;
            tile.IsHalfBlock = false;
            WorldGen.TileFrame(p.X, p.Y, false, false);
        }
        if (skipped > 0)
            Mod.Logger.Info($"NightmarePlace: EnsureMarkersPersist skipped {skipped} stale outside BuildingBounds");
    }

    public static List<Point> ScanSporePositions()
    {
        var list = new List<Point>();
        if (BuildingBounds == Rectangle.Empty)
            return list;
        Rectangle b = BuildingBounds;
        for (int x = b.X; x < b.X + b.Width; x++)
        {
            for (int y = b.Y; y < b.Y + b.Height; y++)
            {
                if (!WorldGen.InWorld(x, y, 1))
                    continue;
                Tile t = Main.tile[x, y];
                if (t.HasTile && t.TileType == 250)
                    list.Add(new Point(x, y));
            }
        }
        return list;
    }

    /// <summary>
    /// 建筑是否已经生成。原来靠扫 tile 249（泡泡糖块）当"门闸标记"，
    /// 但那个标记现在结构里已经没有了，且本来就脆弱（设计里删掉一块就整段玩法失效）。
    /// 改为只看建筑坐标是否已写进存档——这才是"这世界有梦魇建筑"的真实判据。
    /// </summary>
    public static bool HasGate()
    {
        return BuildingBounds != Rectangle.Empty;
    }

    private void GenerateStructure(Point16 pos)
    {
        int w = ApiGenerator.GetStructureDimensions(StructurePath, Mod, false).X;
        int h = ApiGenerator.GetStructureDimensions(StructurePath, Mod, false).Y;
        ApiGenerator.GenerateStructure(StructurePath, pos, Mod, false, false, GenFlags.None);
        for (int x = 0; x < w; x++)
        {
            for (int y = 0; y < h; y++)
            {
                WorldGen.TileFrame(pos.X + x, pos.Y + y, true);
                WorldGen.SquareWallFrame(pos.X + x, pos.Y + y);
            }
        }
        if (Main.netMode != NetmodeID.SinglePlayer)
            NetMessage.SendTileSquare(-1, pos.X, pos.Y, w, h);
    }
}

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using Luxcinder.Content.World.NightmareCorruption;

namespace Luxcinder.Common.Systems;

/// <summary>Versioned encounter anchors. Legacy worlds keep their terrain; only new worlds use the cavern generator.</summary>
public sealed class NightmarePlaceCorruptionGen : ModSystem
{
    internal const int CurrentTerrainVersion = 3;
    public static Point BuildingCenter = Point.Zero;
    // Existing protection and scene hooks cover the chamber, not the long approach.
    public static Rectangle BuildingBounds = Rectangle.Empty;
    internal static Rectangle StructureBounds { get; private set; }
    internal static Rectangle ActivationBounds { get; private set; }
    internal static int TerrainVersion { get; private set; }
    internal static bool HasNewArena => TerrainVersion >= 2 && HasGate();
    internal static bool HasNebulaArena => TerrainVersion >= 3 && HasGate();
    private static bool _entranceCleanupDone;
    private static readonly List<Point> SporePositions = new();
    private static readonly List<Point> LegacyPendingAnchors = new();
    private static readonly Dictionary<Point, ushort> LegacyMarkers = new();

    public override void ClearWorld() => ResetState();
    public override void OnWorldUnload() => ResetState();
    private static void ResetState()
    {
        BuildingCenter = Point.Zero;
        BuildingBounds = Rectangle.Empty;
        StructureBounds = Rectangle.Empty;
        ActivationBounds = Rectangle.Empty;
        TerrainVersion = 0;
        _entranceCleanupDone = false;
        SporePositions.Clear();
        LegacyPendingAnchors.Clear();
        LegacyMarkers.Clear();
    }

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        NightmareArenaLayout generatedLayout = null;
        NightmareArenaPlacement generatedPlacement = default;
        var excavation = new PassLegacy("Luxcinder_NightmareCorruptionCavern", (progress, _) =>
        {
            progress.Message = Language.GetTextValue("Mods.Luxcinder.WorldGen.NightmareArena.Progress");
            ResetState();
            if (!NightmareArenaWorldGen.TryGenerate(out var layout, out var placement))
            {
                if (!WorldGen.crimson)
                    Mod.Logger.Warn($"Nightmare cavern: no safe corruption cave connection; existing structures and shadow orbs were preserved. {NightmareArenaWorldGen.LastFailureSummary}");
                return;
            }
            TerrainVersion = CurrentTerrainVersion;
            BuildingBounds = placement.World(layout.ChamberBounds);
            StructureBounds = placement.World(layout.ChangedBounds);
            ActivationBounds = placement.World(layout.TriggerBounds);
            BuildingCenter = placement.World(layout.CoreAnchor);
            foreach (Point point in layout.SporeAnchors)
                SporePositions.Add(placement.World(point));
            generatedLayout = layout;
            generatedPlacement = placement;
            Mod.Logger.Info($"Nightmare cavern v{TerrainVersion}: arena={BuildingBounds}, structure={StructureBounds}, core={BuildingCenter}, mirrored={placement.Mirrored}, descentExtension={layout.DepthOffset}, seed={layout.Seed}, spores={SporePositions.Count}");
        });
        int lastTerrain = tasks.FindLastIndex(pass => pass.Name == "Corruption" || pass.Name == "Dungeon" || pass.Name == "Altars");
        int index = lastTerrain >= 0 ? lastTerrain + 1 : tasks.FindIndex(pass => pass.Name == "Micro Biomes");
        if (index < 0)
            index = tasks.FindIndex(pass => pass.Name == "Final Cleanup");
        tasks.Insert(index < 0 ? tasks.Count : index, excavation);
        tasks.Add(new PassLegacy("Luxcinder_NightmareCorruptionCavern_Finish", (progress, _) =>
        {
            if (generatedLayout == null)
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
                Mod.Logger.Warn($"Nightmare cavern: a later generator changed the reserved site; final repair was skipped. {NightmareArenaWorldGen.LastFailureSummary}");
                ResetState();
            }
            else
                _entranceCleanupDone = true;
        }));
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!HasGate())
            return;
        tag["NightmareTerrainVersion"] = TerrainVersion;
        tag["NightmareEntrancePlatformsRemoved"] = _entranceCleanupDone;
        tag["NightmareBuildingCenter"] = new Point16(BuildingCenter.X, BuildingCenter.Y);
        tag["NightmareBuildingBounds"] = Pack(BuildingBounds);
        tag["NightmareStructureBounds"] = Pack(StructureBounds);
        tag["NightmareActivationBounds"] = Pack(ActivationBounds);
        if (SporePositions.Count == 4)
            tag["NightmareSporePositions"] = SporePositions.Select(p => new Point16(p.X, p.Y)).ToList();
        if (LegacyMarkers.Count > 0)
        {
            tag["NightmareMarkerKeys"] = LegacyMarkers.Keys.Select(p => new Point16(p.X, p.Y)).ToList();
            tag["NightmareMarkerVals"] = LegacyMarkers.Values.Select(id => (int)id).ToList();
        }
    }

    public override void LoadWorldData(TagCompound tag)
    {
        ResetState();
        TerrainVersion = tag.GetInt("NightmareTerrainVersion");
        _entranceCleanupDone = tag.ContainsKey("NightmareEntrancePlatformsRemoved") && tag.Get<bool>("NightmareEntrancePlatformsRemoved");
        if (tag.ContainsKey("NightmareBuildingCenter"))
        {
            Point16 center = tag.Get<Point16>("NightmareBuildingCenter");
            BuildingCenter = new Point(center.X, center.Y);
        }
        BuildingBounds = Unpack(tag, "NightmareBuildingBounds");
        StructureBounds = Unpack(tag, "NightmareStructureBounds");
        ActivationBounds = Unpack(tag, "NightmareActivationBounds");
        if (StructureBounds.IsEmpty)
            StructureBounds = BuildingBounds;
        if (tag.ContainsKey("NightmareSporePositions"))
            foreach (Point16 point in tag.Get<List<Point16>>("NightmareSporePositions"))
                if (BuildingBounds.Contains(point.X, point.Y) && !SporePositions.Contains(new Point(point.X, point.Y)))
                    SporePositions.Add(new Point(point.X, point.Y));
        if (HasNewArena && SporePositions.Count != 4)
        {
            // Repair metadata only; never re-carve player terrain on load.
            SporePositions.Clear();
            foreach (int offset in new[] { -30, -18, 18, 30 })
                SporePositions.Add(new Point(BuildingCenter.X + offset, BuildingCenter.Y - 1));
        }
        if (!HasNewArena && tag.ContainsKey("NightmareAnchors"))
            foreach (Point16 point in tag.Get<List<Point16>>("NightmareAnchors"))
                LegacyPendingAnchors.Add(new Point(point.X, point.Y));
        if (!HasNewArena && tag.ContainsKey("NightmareMarkerKeys") && tag.ContainsKey("NightmareMarkerVals"))
        {
            var keys = tag.Get<List<Point16>>("NightmareMarkerKeys");
            var values = tag.Get<List<int>>("NightmareMarkerVals");
            for (int i = 0; i < System.Math.Min(keys.Count, values.Count); i++)
            {
                Point point = new(keys[i].X, keys[i].Y);
                if (BuildingBounds.Contains(point) && values[i] == 249)
                    LegacyMarkers[point] = 249;
            }
        }
        if (!ValidBounds(BuildingBounds) || !BuildingBounds.Contains(BuildingCenter))
            ResetState();
    }

    public override void PostWorldLoad()
    {
        if (HasNebulaArena && !_entranceCleanupDone && Main.netMode != NetmodeID.MultiplayerClient)
        {
            NightmareArenaMaintenance.RemoveGeneratedEntrancePlatforms(BuildingBounds, StructureBounds,
                BuildingCenter.X - BuildingBounds.X == 99);
            _entranceCleanupDone = true;
        }
    }

    public override void OnWorldLoad()
    {
        if (HasNewArena || Main.netMode == NetmodeID.MultiplayerClient)
            return;
        foreach (Point point in LegacyPendingAnchors)
        {
            if (!WorldGen.InWorld(point.X, point.Y, 1))
                continue;
            Tile tile = Main.tile[point.X, point.Y];
            if (tile.HasTile && (tile.TileType == TileID.Granite || tile.TileType == TileID.SmallPiles1x1Echo || tile.TileType == TileID.Crystals))
                WorldGen.KillTile(point.X, point.Y, false, false, true);
        }
        LegacyPendingAnchors.Clear();
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(TerrainVersion);
        WriteBounds(writer, BuildingBounds);
        WriteBounds(writer, StructureBounds);
        WriteBounds(writer, ActivationBounds);
        writer.Write(BuildingCenter.X);
        writer.Write(BuildingCenter.Y);
        int count = SporePositions.Count == 4 ? 4 : 0;
        writer.Write((byte)count);
        for (int i = 0; i < count; i++)
        { writer.Write(SporePositions[i].X); writer.Write(SporePositions[i].Y); }
    }

    public override void NetReceive(BinaryReader reader)
    {
        ResetState();
        TerrainVersion = reader.ReadInt32();
        BuildingBounds = ReadBounds(reader);
        StructureBounds = ReadBounds(reader);
        ActivationBounds = ReadBounds(reader);
        BuildingCenter = new Point(reader.ReadInt32(), reader.ReadInt32());
        int count = reader.ReadByte();
        for (int i = 0; i < count; i++)
        {
            Point p = new(reader.ReadInt32(), reader.ReadInt32());
            if (i < 4 && BuildingBounds.Contains(p))
                SporePositions.Add(p);
        }
        if (!ValidBounds(BuildingBounds) || !BuildingBounds.Contains(BuildingCenter))
            ResetState();
    }

    internal static bool IsPlayerInChamber(Player player, int margin = 0)
    {
        Rectangle bounds = BuildingBounds;
        if (bounds.IsEmpty)
            return false;
        bounds.Inflate(margin, margin);
        return bounds.Contains((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f));
    }
    internal static bool CanActivateAt(Player player)
        => HasNewArena ? ActivationBounds.Contains((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f))
            : Vector2.DistanceSquared(player.Center, BuildingCenter.ToVector2() * 16f + new Vector2(8f)) <= 80f * 16f * 80f * 16f;
    internal static Vector2 CoreSpawnPosition => (BuildingCenter.ToVector2() + new Vector2(HasNewArena ? 0f : 4f, 0f)) * 16f + new Vector2(8f);
    public static bool HasGate() => BuildingBounds != Rectangle.Empty;

    public static List<Point> ScanSporePositions()
    {
        if (HasNewArena)
            return new List<Point>(SporePositions);
        List<Point> positions = new();
        for (int x = BuildingBounds.Left; x < BuildingBounds.Right; x++)
            for (int y = BuildingBounds.Top; y < BuildingBounds.Bottom; y++)
                if (WorldGen.InWorld(x, y, 1) && Main.tile[x, y].HasTile && Main.tile[x, y].TileType == 250)
                    positions.Add(new Point(x, y));
        return positions.OrderBy(p => Vector2.DistanceSquared(p.ToVector2(), BuildingCenter.ToVector2())).Take(4).OrderBy(p => p.X).ToList();
    }

    private static int[] Pack(Rectangle r) => new[] { r.X, r.Y, r.Width, r.Height };
    private static Rectangle Unpack(TagCompound tag, string key)
    {
        if (!tag.ContainsKey(key))
            return Rectangle.Empty;
        int[] values = tag.GetIntArray(key);
        if (values.Length != 4)
            return Rectangle.Empty;
        Rectangle r = new(values[0], values[1], values[2], values[3]);
        return ValidBounds(r) ? r : Rectangle.Empty;
    }
    private static bool ValidBounds(Rectangle r) => r.Width > 0 && r.Height > 0 && r.X >= 0 && r.Y >= 0 &&
        (long)r.X + r.Width < Main.maxTilesX && (long)r.Y + r.Height < Main.maxTilesY;
    private static void WriteBounds(BinaryWriter w, Rectangle r) { w.Write(r.X); w.Write(r.Y); w.Write(r.Width); w.Write(r.Height); }
    private static Rectangle ReadBounds(BinaryReader r) => new(r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
}
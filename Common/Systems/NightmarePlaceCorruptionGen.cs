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
[LegacyName("Dc")]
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
    // 逐格记录"生成时就在场地的物块/墙"，只有这些不可破坏；之后玩家或怪物放上去的不在掩码里。
    private static byte[] _protectedTileBits;
    private static byte[] _protectedWallBits;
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
        _protectedTileBits = null;
        _protectedWallBits = null;
        SporePositions.Clear();
        LegacyPendingAnchors.Clear();
        LegacyMarkers.Clear();
    }

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        if (SubworldLibrary.SubworldSystem.Current != null)
            return;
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
            progress.Message = Language.GetTextValue("Mods.Luxcinder.WorldGen.NightmareArena.Progress");
            if (!NightmareArenaWorldGen.Finish(generatedLayout, generatedPlacement))
            {
                Mod.Logger.Warn($"Nightmare cavern: a later generator changed the reserved site; final repair was skipped. {NightmareArenaWorldGen.LastFailureSummary}");
                ResetState();
            }
            else
            {
                _entranceCleanupDone = true;
                // 这一趟是整条世界生成流程的最后一步，此时蓝图和装饰都已落位，掩码就是"场地本体"。
                CaptureProtectionMask(skipForeignTiles: false);
            }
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
        if (_protectedTileBits != null)
            tag["NightmareProtectedTiles"] = _protectedTileBits;
        if (_protectedWallBits != null)
            tag["NightmareProtectedWalls"] = _protectedWallBits;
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
        int maskBytes = ValidBounds(BuildingBounds) ? MaskBytes(BuildingBounds) : 0;
        _protectedTileBits = UnpackMask(tag, "NightmareProtectedTiles", maskBytes);
        _protectedWallBits = UnpackMask(tag, "NightmareProtectedWalls", maskBytes);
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
        // 旧存档没有掩码：清理完旧自动平台后再补一份，把现有场地格子锁住，之后新放的物块照样能挖。
        EnsureProtectionMask();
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
        WriteMask(writer, _protectedTileBits);
        WriteMask(writer, _protectedWallBits);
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
        int maskBytes = ValidBounds(BuildingBounds) ? MaskBytes(BuildingBounds) : 0;
        _protectedTileBits = ReadMask(reader, maskBytes);
        _protectedWallBits = ReadMask(reader, maskBytes);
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

    /// <summary>腐化梦魇核心（召唤水晶）的生成半径（格）：以建筑矩形最外缘为准，建筑本身天然算在内。</summary>
    public const float CoreSpawnRadiusTiles = 250f;

    /// <summary>
    /// 世界坐标是否在建筑矩形外扩 <paramref name="tileRadius"/> 格之内。
    /// 用于「玩家靠近建筑就生成腐化梦魇核心」，取代原来只认腔室/触发框的硬边判定。
    /// </summary>
    public static bool IsWithinCoreSpawnRadius(Vector2 worldPosition, float tileRadius = CoreSpawnRadiusTiles)
    {
        Rectangle b = BuildingBounds;
        if (b == Rectangle.Empty)
            return false;

        float tx = worldPosition.X / 16f;
        float ty = worldPosition.Y / 16f;
        float dx = Math.Max(Math.Max(b.Left - tx, tx - b.Right), 0f);
        float dy = Math.Max(Math.Max(b.Top - ty, ty - b.Bottom), 0f);
        return dx * dx + dy * dy <= tileRadius * tileRadius;
    }

    internal static Vector2 CoreSpawnPosition => (BuildingCenter.ToVector2() + new Vector2(HasNewArena ? 0f : 4f, 0f)) * 16f + new Vector2(8f);
    public static bool HasGate() => BuildingBounds != Rectangle.Empty;

    internal static bool UsesSurfaceFallback =>
        !WorldGen.crimson && !HasGate() && SubworldLibrary.SubworldSystem.Current == null;

    /// <summary>召唤提示光晕半径（格）：框外但这个范围内才显示"不能在此召唤"。</summary>
    private const float ArenaHaloTiles = 100f;

    /// <summary>是否在建筑中心的召唤提示光晕内（用于提示文案，不作为召唤判据）。</summary>
    public static bool IsWithinArenaHalo(Vector2 worldPosition)
    {
        if (BuildingBounds == Rectangle.Empty || BuildingCenter == Point.Zero)
            return false;

        Vector2 center = new(BuildingCenter.X * 16f + 8f, BuildingCenter.Y * 16f + 8f);
        float radius = ArenaHaloTiles * 16f;
        return Vector2.DistanceSquared(worldPosition, center) <= radius * radius;
    }

    /// <summary>
    /// V2 兼容接口：玩家是否在建筑黑框内（含 tileMargin 格容差）。
    /// 新场地仍以 <see cref="BuildingBounds"/> 为准，旧召唤/花圃逻辑直接复用这个判定。
    /// </summary>
    public static bool IsInsideArena(Vector2 worldPosition, float tileMargin = 2f)
    {
        Rectangle b = BuildingBounds;
        if (b == Rectangle.Empty)
            return false;

        float tx = worldPosition.X / 16f;
        float ty = worldPosition.Y / 16f;
        return tx >= b.Left - tileMargin && tx <= b.Right + tileMargin
            && ty >= b.Top - tileMargin && ty <= b.Bottom + tileMargin;
    }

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

    /// <summary>生成时就存在的场地物块；之后玩家或怪物放上去的格子不在掩码里，可以正常挖。</summary>
    internal static bool IsProtectedTile(int i, int j) => IsProtected(_protectedTileBits, i, j);

    /// <summary>同上，用于场地背景墙。</summary>
    internal static bool IsProtectedWall(int i, int j) => IsProtected(_protectedWallBits, i, j);

    private static bool IsProtected(byte[] bits, int i, int j)
    {
        Rectangle bounds = BuildingBounds;
        if (bounds.IsEmpty || !bounds.Contains(i, j))
            return false;
        if (bits == null || bits.Length != MaskBytes(bounds))
            return false; // 掩码尚未建立（旧存档 PostWorldLoad 前 / 客户端收到同步前）：先放行，免得连入口整理都被挡住
        int index = (j - bounds.Top) * bounds.Width + (i - bounds.Left);
        return (bits[index >> 3] & (1 << (index & 7))) != 0;
    }

    /// <summary>记录生成时的场地格子。skipForeignTiles 只用于旧存档迁移：墓碑、藤蔓、家具不算场地本体。</summary>
    private static void CaptureProtectionMask(bool skipForeignTiles)
    {
        Rectangle bounds = BuildingBounds;
        if (!ValidBounds(bounds))
        {
            _protectedTileBits = null;
            _protectedWallBits = null;
            return;
        }
        var tiles = new byte[MaskBytes(bounds)];
        var walls = new byte[MaskBytes(bounds)];
        for (int y = bounds.Top; y < bounds.Bottom; y++)
            for (int x = bounds.Left; x < bounds.Right; x++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile && (!skipForeignTiles || !IsForeignTile(tile.TileType)))
                    SetBit(tiles, bounds, x, y);
                if (tile.WallType != 0)
                    SetBit(walls, bounds, x, y);
            }
        _protectedTileBits = tiles;
        _protectedWallBits = walls;
    }

    /// <summary>旧存档第一次进世界时补建掩码：现有格子锁住，掩码之外以后怎么放都能挖。</summary>
    private static void EnsureProtectionMask()
    {
        Rectangle bounds = BuildingBounds;
        if (!ValidBounds(bounds))
            return;
        if (_protectedTileBits != null && _protectedTileBits.Length == MaskBytes(bounds))
            return;
        CaptureProtectionMask(skipForeignTiles: true);
    }

    private static bool IsForeignTile(int type) =>
        type == TileID.Tombstones || Main.tileCut[type] ||
        (Main.tileFrameImportant[type] && type != TileID.Platforms && type != TileID.Rope);

    private static int MaskBytes(Rectangle bounds) => (bounds.Width * bounds.Height + 7) / 8;

    private static void SetBit(byte[] mask, Rectangle bounds, int x, int y)
    {
        int index = (y - bounds.Top) * bounds.Width + (x - bounds.Left);
        mask[index >> 3] |= (byte)(1 << (index & 7));
    }

    private static void WriteMask(BinaryWriter writer, byte[] mask)
    {
        writer.Write(mask?.Length ?? 0);
        if (mask != null)
            writer.Write(mask);
    }

    private static byte[] ReadMask(BinaryReader reader, int expectedBytes)
    {
        int length = reader.ReadInt32();
        if (length <= 0)
            return null;
        byte[] mask = reader.ReadBytes(length);
        return length == expectedBytes && mask.Length == length ? mask : null;
    }

    private static byte[] UnpackMask(TagCompound tag, string key, int expectedBytes)
    {
        if (expectedBytes <= 0 || !tag.ContainsKey(key))
            return null;
        byte[] mask = tag.GetByteArray(key);
        return mask.Length == expectedBytes ? mask : null;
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

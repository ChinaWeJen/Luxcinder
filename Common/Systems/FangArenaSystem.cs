using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.WorldBuilding;
using Luxcinder.Content.NPCs.Bosses;
using Luxcinder.Content.World.FangCrimson;

namespace Luxcinder.Common.Systems;

/// <summary>Versioned crimson nest anchors; loading an existing world never excavates tiles.</summary>
[LegacyName("cZ")]
public sealed partial class FangArenaSystem : ModSystem
{
    internal const int CurrentVersion = 1;
    public static Rectangle ArenaBounds { get; private set; }
    internal static Rectangle StructureBounds { get; private set; }
    internal static Point EntryAnchor { get; private set; }
    internal static Point BossAnchor { get; private set; }
    internal static bool Mirrored { get; private set; }
    internal static int Seed { get; private set; }
    internal static int DepthOffset { get; private set; }
    internal static int LateralOffset { get; private set; }
    internal static int TerrainVersion { get; private set; }
    public static bool HasArena => TerrainVersion == CurrentVersion && !ArenaBounds.IsEmpty;

    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;

    public override void ClearWorld() => Reset();
    public override void OnWorldUnload() => Reset();
    private static void Reset()
    {
        ArenaBounds = StructureBounds = Rectangle.Empty;
        EntryAnchor = BossAnchor = Point.Zero;
        Mirrored = false;
        Seed = DepthOffset = LateralOffset = TerrainVersion = 0;
    }

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        if (SubworldLibrary.SubworldSystem.Current != null)
            return;
        var generator = new FangArenaWorldGen();
        FangArenaLayout pending = null;
        FangArenaPlacement site = default;
        var reserve = new PassLegacy("Luxcinder_FangCrimsonNest", (progress, _) =>
        {
            Reset();
            if (!WorldGen.crimson) return;
            progress.Message = Language.GetTextValue("Mods.Luxcinder.WorldGen.FangArena.Progress");
            if (!generator.TryReserve(out pending, out site))
                Mod.Logger.Warn($"Fang crimson nest: no safe site; existing terrain was preserved. {generator.LastFailureSummary}");
        });
        int lastTerrain = tasks.FindLastIndex(p => p.Name == "Corruption" || p.Name == "Dungeon" || p.Name == "Altars");
        tasks.Insert(lastTerrain < 0 ? tasks.Count : lastTerrain + 1, reserve);
        tasks.Add(new PassLegacy("Luxcinder_FangCrimsonNest_Finish", (progress, _) =>
        {
            if (!WorldGen.crimson) return;
            progress.Message = Language.GetTextValue("Mods.Luxcinder.WorldGen.FangArena.Progress");
            if (pending == null || !generator.Finish(pending, site))
            {
                string initialFailure = generator.LastFailureSummary;
                if (!generator.TryBuildLate(out pending, out site))
                {
                    Mod.Logger.Warn($"Fang crimson nest: no safe final site. Initial attempt: {initialFailure} Late attempt: {generator.LastFailureSummary}");
                    return;
                }
                Mod.Logger.Info($"Fang crimson nest: built at a new site after the initial placement failed. {initialFailure}");
            }
            TerrainVersion = CurrentVersion;
            ArenaBounds = site.World(pending.ChamberBounds);
            StructureBounds = site.World(pending.ChangedBounds);
            EntryAnchor = site.World(pending.EntryAnchor);
            BossAnchor = site.World(pending.BossAnchor);
            Mirrored = site.Mirrored;
            Seed = pending.Seed;
            DepthOffset = pending.DepthOffset;
            LateralOffset = pending.LateralOffset;
            Mod.Logger.Info($"Fang crimson nest v{TerrainVersion}: arena={ArenaBounds}, entry={EntryAnchor}, boss={BossAnchor}, mirrored={Mirrored}, descentExtension={DepthOffset}, lateralExtension={LateralOffset}, seed={Seed}");
        }));
    }

    public override void SaveWorldData(TagCompound tag)
    {
        if (!HasArena) return;
        tag["FangArenaVersion"] = TerrainVersion;
        tag["FangArenaBounds"] = Pack(ArenaBounds);
        tag["FangArenaStructure"] = Pack(StructureBounds);
        tag["FangArenaEntry"] = new[] { EntryAnchor.X, EntryAnchor.Y };
        tag["FangArenaBoss"] = new[] { BossAnchor.X, BossAnchor.Y };
        tag["FangArenaMirrored"] = Mirrored ? 1 : 0;
        tag["FangArenaSeed"] = Seed;
        tag["FangArenaDepth"] = DepthOffset;
        tag["FangArenaLateral"] = LateralOffset;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        Reset();
        if (tag.GetInt("FangArenaVersion") != CurrentVersion) return;
        TerrainVersion = CurrentVersion;
        ArenaBounds = Bounds(tag, "FangArenaBounds");
        StructureBounds = Bounds(tag, "FangArenaStructure");
        EntryAnchor = Anchor(tag, "FangArenaEntry");
        BossAnchor = Anchor(tag, "FangArenaBoss");
        Mirrored = tag.GetInt("FangArenaMirrored") != 0;
        Seed = tag.GetInt("FangArenaSeed");
        DepthOffset = tag.GetInt("FangArenaDepth");
        LateralOffset = tag.GetInt("FangArenaLateral");
        Validate();
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(TerrainVersion);
        foreach (int value in Pack(ArenaBounds)) writer.Write(value);
        foreach (int value in Pack(StructureBounds)) writer.Write(value);
        writer.Write(EntryAnchor.X); writer.Write(EntryAnchor.Y);
        writer.Write(BossAnchor.X); writer.Write(BossAnchor.Y);
        writer.Write(Mirrored); writer.Write(Seed); writer.Write(DepthOffset); writer.Write(LateralOffset);
    }

    public override void NetReceive(BinaryReader reader)
    {
        Reset();
        TerrainVersion = reader.ReadInt32();
        ArenaBounds = new Rectangle(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        StructureBounds = new Rectangle(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
        EntryAnchor = new Point(reader.ReadInt32(), reader.ReadInt32());
        BossAnchor = new Point(reader.ReadInt32(), reader.ReadInt32());
        Mirrored = reader.ReadBoolean(); Seed = reader.ReadInt32(); DepthOffset = reader.ReadInt32(); LateralOffset = reader.ReadInt32();
        Validate();
    }

    internal static bool Contains(Player player, int margin = 0)
    {
        if (!HasArena) return false;
        Rectangle bounds = ArenaBounds;
        bounds.Inflate(margin, margin);
        return bounds.Contains((int)(player.Center.X / 16f), (int)(player.Center.Y / 16f));
    }

    private static void Validate()
    {
        bool valid = TerrainVersion == CurrentVersion && ValidBounds(ArenaBounds) && ValidBounds(StructureBounds) &&
            ArenaBounds.Width == FangArenaLayout.Arena.Width && ArenaBounds.Height == FangArenaLayout.Arena.Height &&
            StructureBounds.Width <= FangArenaLayout.Width && StructureBounds.Height <= FangArenaLayout.Height &&
            StructureBounds.Contains(ArenaBounds) && ArenaBounds.Contains(EntryAnchor) && ArenaBounds.Contains(BossAnchor) &&
            DepthOffset >= 0 && DepthOffset <= 72 && LateralOffset >= 0 && LateralOffset <= 64;
        if (!valid) Reset();
    }
    private static bool ValidBounds(Rectangle r) => r.X >= 0 && r.Y >= 0 && r.Width > 0 && r.Height > 0 &&
        (long)r.X + r.Width < Main.maxTilesX && (long)r.Y + r.Height < Main.maxTilesY;
    private static int[] Pack(Rectangle r) => new[] { r.X, r.Y, r.Width, r.Height };
    private static Rectangle Bounds(TagCompound tag, string key)
    {
        if (!tag.ContainsKey(key)) return Rectangle.Empty;
        int[] a = tag.GetIntArray(key);
        return a.Length == 4 ? new Rectangle(a[0], a[1], a[2], a[3]) : Rectangle.Empty;
    }
    private static Point Anchor(TagCompound tag, string key)
    {
        if (!tag.ContainsKey(key)) return Point.Zero;
        int[] a = tag.GetIntArray(key);
        return a.Length == 2 ? new Point(a[0], a[1]) : Point.Zero;
    }
}

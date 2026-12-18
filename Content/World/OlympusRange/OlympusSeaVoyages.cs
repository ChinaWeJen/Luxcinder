using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using Luxcinder.Content.World.WholeBuildings;
using Terraria.DataStructures;
using Terraria.IO;
using Terraria.Map;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusSeaVoyages : ModSystem
{
    private const int TileSectionWidth = 200;
    private const int TileSectionHeight = 150;
    private const int FirstColumn = TileSectionWidth;
    private const int SafeDistance = 150;
    private const int BlendColumns = 112;
    private const string NumberKey = "OlympusVoyageNumber";
    private const string PendingKey = "OlympusVoyagePending";
    private const string ArchiveKey = "OlympusVoyageArchive";
    private static readonly object SaveLock = typeof(WorldFile).GetField("IOLock", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
    private Task<OlympusDarkSeaSeafloor.Column[]> _draft;
    private (int Seed, int Voyage, int Width, int Height, int Water) _draftKey;
    private WorldFileData _voyageWorld;
    private int _number = 1;
    private bool _sailed;
    private bool _pending;
    private long _failedAt;
    private string _archiveStamp;
    private (OlympusDarkSeaSeafloor.Column[] Columns, int Water, int Seed, int NextColumn,
        long Started, string Archive)? _installation;
    private bool _serverInstalling;

    internal static bool Rebuilding
    {
        get
        {
            var voyages = GetInstance<OlympusSeaVoyages>();
            return voyages._installation.HasValue || voyages._serverInstalling;
        }
    }
    internal static float HoldLine => (LastColumn + SafeDistance / 2) * 16f;
    internal static float WestHoldLine => (FirstColumn - 8) * 16f;
    private static int LastColumn => RechartEnd(OlympusDarkSea.CurrentSeaWidth);
    private static int RechartEnd(int width) => (width - 2 * SafeDistance) / TileSectionWidth * TileSectionWidth;


    internal int RouteSeed(int worldSeed) => SeaSeed(worldSeed, _number);

    public override void ClearWorld()
    {
        _voyageWorld = null;
        _number = 1;
        _sailed = _pending = false;
        _failedAt = 0;
        _archiveStamp = null;
        _installation = null;
        _serverInstalling = false;
    }

    public override void SaveWorldData(TagCompound tag)
    {
        // SubworldLibrary selects the destination before it saves the departing world.
        if (_voyageWorld == null || !ReferenceEquals(_voyageWorld, Main.ActiveWorldFileData)) return;
        tag[NumberKey] = _number;
        if (_pending || _sailed || _installation.HasValue) tag[PendingKey] = true;
        if (_archiveStamp != null) tag[ArchiveKey] = _archiveStamp;
    }

    public override void LoadWorldData(TagCompound tag)
    {
        _number = Math.Max(1, tag.GetInt(NumberKey));
        _pending = tag.GetBool(PendingKey);
    }

    internal void PrepareFirst(int seed, int width, int height) => Prepare(seed, 1, width, height, OlympusIsland.CoastalSeaLevel);

    internal OlympusDarkSeaSeafloor.Column[] GenerateFirst(int seed, int width, int height, int water)
    {
        _voyageWorld = Main.ActiveWorldFileData;
        Prepare(seed, 1, width, height, water);
        return _draft.GetAwaiter().GetResult();
    }

    internal bool ReadyToDepartWest(Player player)
    {
        if (_installation.HasValue) return false;
        if (OlympusIsland.Connected && (_sailed || _pending)) AdvanceWhenEmpty(player.whoAmI);
        return !_installation.HasValue;
    }

    internal void ResumePending()
    {
        _voyageWorld = Main.ActiveWorldFileData;
        if (_pending && Main.netMode != NetmodeID.MultiplayerClient)
            AdvanceWhenEmpty(beforeSpawn: true);
    }

    public override void PostUpdateWorld()
    {
        if (!OlympusDarkSea.VoyageActive || Main.netMode == NetmodeID.MultiplayerClient) return;
#if !LUXCINDER_PRODUCTION
        if (DevelopmentBridge.DarkSeaWorkbench.Previewing) return;
#endif
        if (_installation.HasValue)
        {
            AdvanceInstallation();
            return;
        }
        if (!_sailed)
        {
            foreach (Player player in Main.ActivePlayers)
            {
                if (player.dead || player.Center.X < OlympusConnectedIsland.ArrivalTileX * 16f ||
                    player.Center.X >= LastColumn * 16f || !player.GetModPlayer<OlympusVoyagePlayer>().AtHelm) continue;
                _sailed = true;
                Prepare(Main.ActiveWorldFileData.Seed, _number + 1, OlympusDarkSea.CurrentSeaWidth, Main.maxTilesY, OlympusDarkSea.WaterY);
                break;
            }
        }
        if (_sailed || _pending) AdvanceWhenEmpty();
    }

    private void AdvanceWhenEmpty(int leaving = -1, bool beforeSpawn = false)
    {
        if (!beforeSpawn)
            foreach (Player player in Main.ActivePlayers)
                if (player.whoAmI != leaving && (OlympusVoyageSea.Active || player.Center.X / 16f < LastColumn + SafeDistance))
                    return;

        if (_failedAt != 0 && Stopwatch.GetElapsedTime(_failedAt).TotalSeconds < 15d) return;
        _pending = true;
        int seed = Main.ActiveWorldFileData.Seed;
        int water = OlympusDarkSea.WaterY;
        Prepare(seed, _number + 1, OlympusDarkSea.CurrentSeaWidth, Main.maxTilesY, water);
        if (!beforeSpawn && !_draft.IsCompleted) return;
        if (TouchesBoundary()) return;

        // Match WorldFile.SaveWorld's monitor across the archived save and the replacement.
        if (SaveLock == null) return;
        lock (SaveLock)
        {
            long started = Stopwatch.GetTimestamp();
            string archive;
            OlympusDarkSeaSeafloor.Column[] columns;
            try
            {
                columns = _draft.GetAwaiter().GetResult();
                archive = ArchiveCurrentSea();
            }
            catch (Exception error)
            {
                _failedAt = Stopwatch.GetTimestamp();
                if (_draft.IsFaulted) _draft = null;
                Mod.Logger.Warn($"[Olympus voyage] Could not archive voyage {_number}. The current sea can still be used.", error);
                return;
            }

            PrepareInstallation(columns, water, SeaSeed(seed, _number + 1), started, archive);
            if (beforeSpawn)
                while (_installation.HasValue) AdvanceInstallation();
        }
    }

    public override void Load() => On_WorldFile.SaveWorld_bool_bool += SaveWhenComplete;
    public override void Unload()
    {
        On_WorldFile.SaveWorld_bool_bool -= SaveWhenComplete;
        _draft = null;
    }

    private static void SaveWhenComplete(On_WorldFile.orig_SaveWorld_bool_bool orig, bool cloud, bool resetTime)
    {
        var voyages = GetInstance<OlympusSeaVoyages>();
        if (voyages._installation.HasValue)
        {
            if (!Main.gameMenu) return;
            while (voyages._installation.HasValue) voyages.AdvanceInstallation();
            return;
        }
        orig(cloud, resetTime);
    }

    private void Prepare(int seed, int voyage, int width, int height, int water)
    {
        var key = (seed, voyage, width, height, water);
        if (_draft != null && _draftKey == key) return;
        _draftKey = key;
        _draft = Task.Run(() => BuildSea(seed, voyage, width, height, water));
    }

    private static int SeaSeed(int seed, int voyage) => unchecked(seed ^ (voyage * (int)0x9e3779b9u));

    private static OlympusDarkSeaSeafloor.Column[] BuildSea(int worldSeed, int voyage, int width, int height, int water)
    {
        int seed = SeaSeed(worldSeed, voyage);
        var columns = OlympusDarkSeaSeafloor.CreateProfile(seed, width, water, height, OlympusDarkSea.SeepSitesForWidth(width));
        int lastColumn = RechartEnd(width);
        int previousBasinEnd = RechartEnd(OlympusDarkSea.PreviousVoyageWidth);
        int addedWidth = width - OlympusDarkSea.PreviousVoyageWidth;
        int basinEnd = previousBasinEnd + addedWidth;
        var random = new UnifiedRandom(seed);
        float shelf = random.NextFloat(2f, 5f);
        float phase = random.NextFloat(0f, MathHelper.TwoPi);
        float basin = random.Next(FirstColumn + 300, lastColumn - 280);
        float basinWidth = random.NextFloat(118f, 240f);
        float basinDepth = random.Next(65, 135);
        for (int x = 0; x < columns.Length; x++)
        {
            float blend = MathHelper.SmoothStep(0f, 1f, Math.Min(x - FirstColumn, lastColumn - 1 - x) / (float)BlendColumns);
            float trough = MathF.Exp(-MathF.Pow((x - basin) / basinWidth, 2f));
            float relief = MathF.Sin(x * shelf / 420f + phase) * 32f + trough * basinDepth;
            int baseFloor = CoastFloor(x);
            int floor = Math.Clamp(baseFloor + (int)MathF.Round(relief * blend), water + 4, height - 24);
            int depth = floor - water;
            bool rock = depth > 85 && Math.Abs(baseFloor - CoastFloor(x + 3)) > 4f;
            columns[x] = columns[x] with
            {
                FloorY = floor,
                Sediment = rock ? TileID.Stone : depth >= 240 ? TileID.Silt : TileID.Sand,
                SedimentThickness = rock ? 0 : Math.Max(3, columns[x].SedimentThickness),
                UndercutTop = 0,
                UndercutBottom = 0
            };
        }
        return columns;

        int CoastFloor(int x)
        {
            // Stretch the basin between the approaches so the sea still meets the mountain at the same shelf.
            if (addedWidth == 0 || x <= FirstColumn) return OlympusIsland.WestSeaFloor(x, worldSeed);
            if (x >= basinEnd) return OlympusIsland.WestSeaFloor(x - addedWidth, worldSeed);
            float progress = (x - FirstColumn) / (float)(basinEnd - FirstColumn);
            return OlympusIsland.WestSeaFloor(MathHelper.Lerp(FirstColumn, previousBasinEnd, progress), worldSeed);
        }
    }

    private static bool TouchesBoundary()
    {
        var buildings = GetInstance<WholeBuildingSystem>();
        if (buildings.StraddlesSeaRegion(FirstColumn, LastColumn)) return true;
        // A wired or placed object that spans the join stays on the existing chart until both sides are clear.
        for (int y = 1; y < Main.maxTilesY - 1; y++)
        {
            if (Obstructed(FirstColumn, y) || Obstructed(LastColumn, y)) return true;
        }
        return false;

        static bool Obstructed(int x, int y)
        {
            Tile left = Main.tile[x - 1, y];
            Tile right = Main.tile[x, y];
            return left.RedWire && right.RedWire || left.BlueWire && right.BlueWire || left.GreenWire && right.GreenWire || left.YellowWire && right.YellowWire ||
                left.HasTile && right.HasTile && (Main.tileFrameImportant[left.TileType] || Main.tileFrameImportant[right.TileType]);
        }
    }

    private string ArchiveCurrentSea()
    {
        var world = Main.ActiveWorldFileData;
        bool cloud = world.IsCloudSave;
        string path = world.Path;
        string modPath = Path.ChangeExtension(path, ".twld");
        _archiveStamp = Guid.NewGuid().ToString("N");
        byte[] modSave;
        try
        {
            WorldFile.SaveWorld(cloud, resetTime: false);
            modSave = FileUtilities.ReadAllBytes(modPath, cloud);
            using var copy = new MemoryStream(modSave, writable: false);
            if (!TagIO.FromStream(copy).GetList<TagCompound>("modData").Any(system =>
                system.GetString("name") == Name && system.GetCompound("data").GetString(ArchiveKey) == _archiveStamp))
                throw new IOException("The matching voyage metadata was not saved.");
        }
        finally { _archiveStamp = null; }

        string folder = Path.Combine(Main.SavePath, "OlympusVoyages", world.UniqueId.ToString("N"));
        string name = string.Create(CultureInfo.InvariantCulture, $"{_number:D4}-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        string staging = Path.Combine(folder, name + ".pending");
        string archive = Path.Combine(folder, name);
        Directory.CreateDirectory(staging);
        File.WriteAllBytes(Path.Combine(staging, "Olympus.wld"), FileUtilities.ReadAllBytes(path, cloud));
        File.WriteAllBytes(Path.Combine(staging, "Olympus.twld"), modSave);
        Directory.Move(staging, archive);
        return archive;
    }

    private void PrepareInstallation(OlympusDarkSeaSeafloor.Column[] columns, int water, int seed, long started, string archive)
    {
        var seafloor = GetInstance<OlympusDarkSeaSeafloor>();
        int lastColumn = LastColumn;
        for (int x = 0; x < columns.Length; x++)
        {
            if (seafloor.FloorYAt(x) is not int oldFloor) continue;
            float blend = MathHelper.SmoothStep(0f, 1f, Math.Min(x - FirstColumn, lastColumn - 1 - x) / (float)BlendColumns);
            columns[x] = columns[x] with { FloorY = (int)MathF.Round(MathHelper.Lerp(oldFloor, columns[x].FloorY, blend)) };
        }

        ClearSeaObjects();
        _installation = (columns, water, seed, FirstColumn, started, archive);
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
    }

    private void AdvanceInstallation()
    {
        var (columns, water, seed, nextColumn, started, archive) = _installation.Value;
        int height = Main.maxTilesY;
        int lastColumn = LastColumn;
        int end = Math.Min(nextColumn + 48, lastColumn);
        for (int x = nextColumn; x < end; x++)
        {
            for (int y = 0; y < height; y++)
                Main.tile[x, y].ClearEverything();
            OlympusDarkSea.WriteSeafloorColumn(x, water, height, columns[x]);
        }
        if (end < lastColumn)
        {
            _installation = (columns, water, seed, end, started, archive);
            return;
        }

        OlympusDarkSea.FrameSeafloor(seed, columns, water, height, FirstColumn, lastColumn);
        GetInstance<OlympusDarkSeaEncounters>().ClearWorld();
        var seaBuildings = GetInstance<OlympusDarkSeaBuildingEncounters>();
        seaBuildings.ClearWorld();
        seaBuildings.PlacePreparedRoute(seed);
        GetInstance<OlympusDarkSeaIncidents>().ClearWorld();

        if (!Main.dedServ) ClearChart();
        _number++;
        _sailed = _pending = false;
        _draft = null;
        _installation = null;
        WorldFile.SaveWorld(Main.ActiveWorldFileData.IsCloudSave, resetTime: false);
        Mod.Logger.Info($"[Olympus voyage] Prepared voyage {_number} in {Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms. Previous voyage archived at {archive}.");
        if (Main.netMode != NetmodeID.Server) return;
        foreach (Player player in Main.ActivePlayers)
        {
            bool[,] sections = Netplay.Clients[player.whoAmI].TileSections;
            for (int x = FirstColumn / TileSectionWidth; x < lastColumn / TileSectionWidth; x++)
                for (int y = 0; y * TileSectionHeight < height; y++)
                    if (sections[x, y])
                    {
                        sections[x, y] = false;
                        NetMessage.SendSection(player.whoAmI, x, y);
                    }
        }
        NetMessage.SendData(MessageID.WorldData);
    }

    public override void NetSend(BinaryWriter writer)
    {
        writer.Write(_number);
        writer.Write(_installation.HasValue);
    }

    public override void NetReceive(BinaryReader reader)
    {
        int number = reader.ReadInt32();
        if (OlympusDarkSea.VoyageActive && number != _number) ClearChart();
        _number = number;
        _serverInstalling = reader.ReadBoolean();
    }

    private static void ClearChart()
    {
        if (Main.Map == null) return;
        var empty = default(MapTile);
        int right = Math.Min(LastColumn, Main.Map.MaxWidth);
        int bottom = Math.Min(Main.maxTilesY, Main.Map.MaxHeight);
        for (int x = FirstColumn; x < right; x++)
            for (int y = 0; y < bottom; y++)
                Main.Map.SetTile(x, y, ref empty);
        Main.refreshMap = true;
    }

    private static void ClearSeaObjects()
    {
        int lastColumn = LastColumn;
        GetInstance<WholeBuildingSystem>().RemoveArchivedSeaBuildings(FirstColumn, lastColumn);
        foreach (var (position, entity) in TileEntity.ByPosition.Where(pair => Inside(pair.Key.X)).ToArray())
        {
            TileEntity.ByPosition.Remove(position);
            TileEntity.ByID.Remove(entity.ID);
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.TileEntitySharing, number: entity.ID);
        }
        for (int i = 0; i < Main.chest.Length; i++)
            if (Main.chest[i] is { } chest && Inside(chest.x))
                Main.chest[i] = null;
        for (int i = 0; i < Main.sign.Length; i++)
            if (Main.sign[i] is { } sign && Inside(sign.x))
                Main.sign[i] = null;
        foreach (NPC npc in Main.ActiveNPCs)
            if (Inside((int)(npc.Center.X / 16f)) && !npc.townNPC)
            {
                npc.active = false;
                if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
            }

        bool Inside(int x) => x >= FirstColumn && x < lastColumn;
    }
}

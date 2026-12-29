using System;
using System.Reflection;
using Luxcinder.Configs;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

// Keep the normal mainland width throughout vanilla generation. Only the final
// island passes see the extra columns. Saved worlds never run these passes.
internal sealed class OlympusMainWorld : ModSystem
{
    private const int SeaY = OlympusIsland.CoastalSeaLevel;
    private static bool _generating;
    private static bool _loggedLoadQuickWaterSkip;
    internal static bool HasDimensions => Main.maxTilesY == OlympusIsland.IslandHeight &&
        Main.maxTilesX - OlympusConnectedIsland.ExpandedWidth is 4200 or 6400 or 8400;
    internal static bool Active => HasDimensions && SubworldSystem.Current == null;
    internal static int SeaStart => Active ? Main.maxTilesX - OlympusConnectedIsland.ExpandedWidth : 0;

    public override void Load()
    {
        MethodInfo? quickWater = typeof(Liquid).GetMethod("QuickWater",
            BindingFlags.Static | BindingFlags.Public, null,
            new[] { typeof(int), typeof(int), typeof(int) }, null);
        if (quickWater is not null)
            MonoModHooks.Add(quickWater, (Action<Action<int, int, int>, int, int, int>)HookQuickWater);
    }

    private static void HookQuickWater(Action<int, int, int> orig, int verbose, int minY, int maxY)
    {
        // WorldFile.LoadWorld calls QuickWater(2) once to normalize the whole map.
        // On the connected Olympus coast (~3159 wide, up to ~1000 deep pre-filled sea)
        // vanilla SettleWaterAt scans horizontally to the right shore for every full
        // water tile, turning load-time "Settling liquids" into ~50s. Our generated coast
        // is already settled, and the vanilla WaterCheck + UpdateLiquid loop that follows
        // still settles any player-changed or unstable liquid. Only skip that one load call.
        bool connectedCoast = OlympusMainWorld.Active || SubworldSystem.Current is OlympusIsland;
        if (connectedCoast && verbose == 2 && WorldGen.gen && GenVars.waterLine == Main.maxTilesY)
        {
            // Keep QuickWater's non-loop side effects identical to vanilla.
            if (WorldGen.gen)
            {
                WorldGen.ShimmerRemoveWater();
                if (WorldGen.noTrapsWorldGen)
                    Main.tileSolid[138] = false;
            }
            Main.tileSolid[379] = true;
            if (WorldGen.gen)
            {
                WorldGen.ShimmerRemoveWater();
                if (WorldGen.noTrapsWorldGen)
                    Main.tileSolid[138] = true;
            }
            if (!_loggedLoadQuickWaterSkip)
            {
                _loggedLoadQuickWaterSkip = true;
                GetInstance<OlympusMainWorld>().Mod.Logger.Info(
                    $"[Olympus] load QuickWater fast-skip on pre-settled coast ({Main.maxTilesX}x{Main.maxTilesY}); vanilla WaterCheck + UpdateLiquid still run.");
            }
            return;
        }
        orig(verbose, minY, maxY);
    }

    internal static bool BeginGeneration()
    {
        var config = LuxcinderWorldGenConfig.Instance;
        if (!config.EnableOlympusRange || config.UseConnectedOlympusWithLegacySaves ||
            (Main.maxTilesX, Main.maxTilesY) is not ((4200, 1200) or (6400, 1800) or (8400, 2400)))
            return false;

        // clearWorld initializes vanilla's cached height used by placement and
        // dungeon generation. This must happen while the map is still empty.
        Main.maxTilesY = OlympusIsland.IslandHeight;
        WorldGen.clearWorld();
        GetInstance<OlympusIslandCapacity>().ReserveMainWorld(Main.maxTilesX + OlympusConnectedIsland.ExpandedWidth);
        return _generating = true;
    }

    internal static void EndGeneration() => _generating = false;

    public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
    {
        if (!_generating) return;
        int terrain = tasks.FindIndex(pass => pass.Name == "Terrain" && pass.Enabled);
        if (terrain < 0)
            throw new InvalidOperationException("The continuous Olympus coast requires the Terrain generation pass.");
        var align = new PassLegacy("Luxcinder: Olympus sea level", (_, _) => AlignTerrain());
        tasks.Insert(terrain + 1, align);
        totalWeight += align.Weight;
    }

    // At this point only dirt and stone exist. Translate the geology before
    // caves, chests, spawn, the dungeon and modded structures get coordinates.
    private static void AlignTerrain()
    {
        int xProbe = Main.maxTilesX - 200;
        int beach = 0;
        while (beach < Main.maxTilesY && !Main.tile[xProbe, beach].HasTile) beach++;
        int shift = SeaY - 3 - beach;
        if (shift <= 0 || Main.rockLayer + shift >= Main.UnderworldLayer - 180)
            throw new InvalidOperationException($"Invalid Olympus terrain profile: beach={beach}, rock={Main.rockLayer}.");

        for (int x = 0; x < Main.maxTilesX; x++)
        {
            for (int y = Main.maxTilesY - 1; y >= shift; y--)
                Main.tile[x, y].CopyFrom(Main.tile[x, y - shift]);
            for (int y = 0; y < shift; y++)
                Main.tile[x, y].ClearEverything();
        }

        // The ice pass widens westward on every row, including the extra sky.
        // Keep its starting edges clear of the map boundaries on small worlds.
        int snowWidth = GenVars.snowOriginRight - GenVars.snowOriginLeft;
        GenVars.snowOriginLeft = Math.Clamp(GenVars.snowOriginLeft, 1710, Main.maxTilesX - 680 - snowWidth);
        GenVars.snowOriginRight = GenVars.snowOriginLeft + snowWidth;
        Main.worldSurface += shift;
        Main.rockLayer += shift;
        GenVars.worldSurface += shift;
        GenVars.worldSurfaceLow += shift;
        GenVars.worldSurfaceHigh += shift;
        GenVars.rockLayer += shift;
        GenVars.rockLayerLow += shift;
        GenVars.rockLayerHigh += shift;
        GenVars.waterLine += shift / 2;
        GenVars.lavaLine += WorldGen.remixWorldGen ? shift : shift / 2;
    }

    internal static void JoinOcean()
    {
        // The vanilla beach pass randomizes the last few rows and leaves a
        // partial liquid layer. Settle this before either harbor is placed.
        for (int x = Main.maxTilesX - 1; x >= Main.maxTilesX - 360; x--)
        {
            int floor = SeaY;
            while (floor < SeaY + 12 && !WorldGen.SolidTile(x, floor)) floor++;
            if (floor == SeaY && x < Main.maxTilesX - 100) break;
            for (int y = SeaY - 16; y < floor; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile || tile.LiquidAmount > 0 && tile.LiquidType != LiquidID.Water) continue;
                tile.LiquidType = LiquidID.Water;
                tile.LiquidAmount = y >= SeaY ? byte.MaxValue : (byte)0;
            }
        }
    }

    internal static void AppendIsland(GenerationProgress progress)
    {
        Main.maxTilesX += OlympusConnectedIsland.ExpandedWidth;
        Main.ActiveWorldFileData.SetWorldSize(Main.maxTilesX, Main.maxTilesY);
        WorldGen.setWorldSize();
        if (!Main.dedServ) Main.sectionManager = new WorldSections(Main.maxSectionsX, Main.maxSectionsY);

        var surface = (Main.worldSurface, Main.rockLayer, GenVars.worldSurfaceLow, GenVars.worldSurfaceHigh);
        var beaches = (GenVars.leftBeachEnd, GenVars.rightBeachStart);
        try
        {
            progress ??= new GenerationProgress();
            foreach (var pass in GetInstance<OlympusConnectedIsland>().Tasks)
                pass.Apply(progress, null);
        }
        finally
        {
            (Main.worldSurface, Main.rockLayer, GenVars.worldSurfaceLow, GenVars.worldSurfaceHigh) = surface;
            (GenVars.leftBeachEnd, GenVars.rightBeachStart) = beaches;
        }
        GetInstance<OlympusMainWorld>().Mod.Logger.Info($"[Olympus] Continuous coast {SeaStart}..{SeaStart + OlympusDarkSea.SeaWidth}, sea level {SeaY}, world {Main.maxTilesX}x{Main.maxTilesY}.");
    }

    internal static void ShapeShelf(OlympusDarkSeaSeafloor.Column[] columns, int seed)
    {
        int coast = SeaY + 8;
        while (coast < SeaY + 180 && !WorldGen.SolidTile(SeaStart - 1, coast)) coast++;
        for (int i = 0; i < columns.Length; i++)
        {
            float west = MathHelper.SmoothStep(0f, 1f, i / 370f);
            float east = MathHelper.SmoothStep(0f, 1f, (i - (columns.Length - 540f)) / 540f);
            float floor = MathHelper.Lerp(coast, columns[i].FloorY, west);
            if (east > 0f)
            {
                int profileX = OlympusDarkSea.PreviousVoyageWidth - columns.Length + i;
                floor = MathHelper.Lerp(floor, OlympusIsland.WestSeaFloor(profileX, seed), east);
            }
            columns[i] = columns[i] with { FloorY = (int)MathF.Round(floor) };
        }
    }
}

using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.Utilities;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusMarineEcology : ModSystem
{
    internal const int ReefDepth = 105;
    internal const int SlopeDepth = 230;

    public override void Load() => On_WorldGen.GrowCheckSeaweed += KeepCrossingBedsSparse;

    public override void Unload() => On_WorldGen.GrowCheckSeaweed -= KeepCrossingBedsSparse;

    private static void KeepCrossingBedsSparse(On_WorldGen.orig_GrowCheckSeaweed orig, int x, int y)
    {
        // The crossing seeds its own beds. Established stalks still grow and react to draining water.
        if (OlympusDarkSea.At(x * 16f) && y >= OlympusDarkSea.WaterY &&
            !OlympusIsland.IsMarineCoast(x, out _) && Main.tile[x, y].TileType == TileID.Sand)
            return;

        orig(x, y);
    }

    internal static void DecorateCrossing(int seed, int waterY, OlympusDarkSeaSeafloor.Column[] columns,
        int firstColumn, int stop)
    {
        var random = new UnifiedRandom(seed ^ 0x4F4C5953);
        for (int x = 8; x < Math.Min(stop, columns.Length - 8); x++)
        {
            int floor = columns[x].FloorY;
            int depth = floor - waterY;
            ushort sediment = columns[x].Sediment;
            float chance = random.NextFloat();
            int height = random.Next(1, 4);
            int worldX = x + OlympusMainWorld.SeaStart;
            if (x < firstColumn || OlympusIsland.IsMarineCoast(worldX, out _) || depth < 12 ||
                Math.Abs(floor - columns[x - 1].FloorY) > 1 || Math.Abs(floor - columns[x + 1].FloorY) > 1)
                continue;

            if (depth < 220 && sediment == TileID.Sand && chance < .14f &&
                InPatch(x, seed, 112, 12))
                PlaceSeaweed(worldX, floor, height);
            else if (depth >= 390 && sediment == TileID.Silt && chance < .022f)
                PlaceShell(worldX, floor);
        }
    }

    internal static void DecorateCoast(int seed, int x, int floor, int waterY, bool east, UnifiedRandom random)
    {
        int depth = floor - waterY;
        if (depth < 5 || depth >= SlopeDepth || !WorldGen.InWorld(x, floor, 6) ||
            !GenVars.structures.CanPlace(new Rectangle(x - 1, floor - 6, 3, 7)) ||
            OlympusIslandExplorationWorld.NearRuin(x, floor, 6))
            return;

        Tile ground = Main.tile[x, floor];
        if (!ground.HasUnactuatedTile || !WorldGen.SolidTile(x, floor)) return;
        bool sand = TileID.Sets.Conversion.Sand[ground.TileType];
        bool rocky = ground.TileType is TileID.Stone or TileID.Granite or TileID.Coralstone;
        bool patch = InPatch(x, seed, east ? 29 : 39, east ? 16 : 19);

        if (sand && depth < ReefDepth)
        {
            if (patch && depth >= 10 && random.NextBool(east ? 5 : 4))
                PlaceSeaweed(x, floor, random.Next(2, east ? 5 : 6));
            else if (random.NextBool(patch ? 10 : 24))
                PlaceShell(x, floor, random.Next(6));
        }
        else if (rocky && depth >= 12 && depth < (east ? ReefDepth + 12 : ReefDepth) &&
            random.NextBool(patch ? 4 : 23) && HasClearWater(x, floor, 2))
        {
            WorldGen.PlaceTile(x, floor - 1, TileID.Coral, mute: true, style: random.Next(6));
        }
    }

    internal static bool IsWater(Tile tile) => tile.LiquidType == LiquidID.Water && tile.LiquidAmount >= 192;

    // Terraria's spawn candidate refers to the footing, with water in the cells above it.
    internal static bool IsWaterSpawn(int x, int floor) =>
        WorldGen.InWorld(x, floor, 3) && IsWater(Main.tile[x, floor - 1]) && IsWater(Main.tile[x, floor - 2]) &&
        Main.tile[x, floor - 1].WallType == WallID.None && !WorldGen.SolidTile(x, floor - 1);

    internal static bool IsPopulated(int x, int y, int limit, int type = NPCID.None,
        int horizontalRange = 85, int verticalRange = 48)
    {
        int count = 0;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (type != NPCID.None ? npc.type != type :
                npc.type is not (NPCID.Dolphin or NPCID.SeaTurtle or NPCID.Seahorse or NPCID.SeaSnail or NPCID.Crab or
                    NPCID.Goldfish or NPCID.Pupfish or NPCID.PinkJellyfish or NPCID.BlueJellyfish or NPCID.GreenJellyfish or
                    NPCID.Squid or NPCID.AnglerFish))
                continue;

            Point tile = npc.Center.ToTileCoordinates();
            if (Math.Abs(tile.X - x) <= horizontalRange && Math.Abs(tile.Y - y) <= verticalRange && ++count >= limit)
                return true;
        }
        return false;
    }

    private static bool InPatch(int x, int seed, int spacing, int width) =>
        (x + (int)((uint)seed % (uint)spacing) + (int)(5f * MathF.Sin(x * .076f))) % spacing < width;

    private static bool HasClearWater(int x, int floor, int height)
    {
        for (int y = floor - 1; y >= floor - height; y--)
        {
            Tile tile = Main.tile[x, y];
            if (tile.HasTile || tile.WallType != WallID.None || !IsWater(tile)) return false;
        }
        return WorldGen.SolidTile(x, floor);
    }

    private static void PlaceSeaweed(int x, int floor, int height)
    {
        if (!HasClearWater(x, floor, height + 2)) return;
        for (int y = floor - 1; y >= floor - height; y--)
            if (!WorldGen.PlaceTile(x, y, TileID.Seaweed, mute: true)) break;
    }

    private static void PlaceShell(int x, int floor, int style = 0)
    {
        if (HasClearWater(x, floor, 2))
            WorldGen.PlaceTile(x, floor - 1, TileID.ShellPile, mute: true, style: style);
    }
}

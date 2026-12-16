using System.Reflection;
using System.Runtime.CompilerServices;
using SubworldLibrary;
using Terraria.Map;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusIslandCapacity : ModSystem
{
    private const ushort VanillaTileWidth = 8401;
    private const ushort VanillaTileHeight = 2401;
    private bool _ownsTileCapacity;
    private bool _ownsWorldMap;

    public override void Load()
    {
        Type library = typeof(SubworldSystem).Assembly.GetType("SubworldLibrary.SubworldLibrary", throwOnError: true);
        MethodInfo resize = library.GetMethod("ResizeSubworld", BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingMethodException(library.FullName, "ResizeSubworld");
        MonoModHooks.Add(resize, (Action<Action<int, int>, int, int>)ResizeSubworld);
    }

    private void ResizeSubworld(Action<int, int> original, int lastWidth, int lastHeight)
    {
        bool tall = OlympusIsland.RequiresExpandedCapacity;
        // Replace the library's allocation for these dimensions, since its
        // ordinary allocation cannot cover a partial section at the bottom.
        if (!tall) original(lastWidth, lastHeight);

        // Tile synchronization sends full 200 × 150 sections at the world edge.
        int sectionWidth = (Main.maxTilesX + 199) / 200 * 200;
        int sectionHeight = (Main.maxTilesY + 149) / 150 * 150;
        if (tall && (Main.tile.Width <= sectionWidth || Main.tile.Height <= sectionHeight))
        {
            // Tile handles index storage using the current height as their stride.
            // Replace storage only when the engine is about to clear every tile.
            Main.tile = CreateTilemap((ushort)(sectionWidth + 1), (ushort)(sectionHeight + 1));
            _ownsTileCapacity = true;
        }
        else if (!tall && _ownsTileCapacity && Main.maxTilesX < VanillaTileWidth && Main.maxTilesY < VanillaTileHeight)
        {
            Main.tile = CreateTilemap(VanillaTileWidth, VanillaTileHeight);
            _ownsTileCapacity = false;
        }

        if (tall && !Main.dedServ)
        {
            if (Main.Map == null || Main.Map.MaxWidth < sectionWidth || Main.Map.MaxHeight < sectionHeight)
            {
                Main.Map = new WorldMap(sectionWidth, sectionHeight);
                _ownsWorldMap = true;
            }
            ExpandMapTargets();
        }
        else if (!tall && !Main.dedServ && _ownsWorldMap &&
            Main.maxTilesX < VanillaTileWidth && Main.maxTilesY < VanillaTileHeight)
        {
            Main.Map = new WorldMap(VanillaTileWidth, VanillaTileHeight);
            _ownsWorldMap = false;
        }
    }

    private static void ExpandMapTargets()
    {
        int columns = Main.mapTargetX;
        int rows = Main.maxTilesY / Main.textureMaxHeight + 1;
        // Main.checkMap gives the last strip only 600 pixels. A taller
        // remainder needs the regular strip, followed by an unused last slot.
        if (Main.maxTilesY % Main.textureMaxHeight > 600) rows++;
        int previousRows = Main.mapTargetY;
        if (rows <= previousRows) return;

        var oldTargets = Main.instance.mapTarget;
        var targets = new RenderTarget2D[columns, rows];
        var initialized = new bool[columns, rows];
        var lost = new bool[columns, rows];
        for (int x = 0; x < columns; x++)
            for (int y = 0; y < previousRows; y++)
            {
                // Vanilla gives the final strip a reduced height. The old final
                // strip is now interior, so let Main.checkMap recreate it.
                if (y == previousRows - 1 && oldTargets[x, y]?.Height != Main.textureMaxHeight) continue;
                targets[x, y] = oldTargets[x, y];
                initialized[x, y] = Main.initMap[x, y];
                lost[x, y] = Main.mapWasContentLost[x, y];
            }
        Main.instance.mapTarget = targets;
        Main.initMap = initialized;
        Main.mapWasContentLost = lost;
        Main.mapTargetY = rows;
        Main.QueueMainThreadAction(() =>
        {
            for (int x = 0; x < columns; x++)
                if (oldTargets[x, previousRows - 1] is { } strip && strip.Height != Main.textureMaxHeight)
                    strip.Dispose();
        });
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern Tilemap CreateTilemap(ushort width, ushort height);
}

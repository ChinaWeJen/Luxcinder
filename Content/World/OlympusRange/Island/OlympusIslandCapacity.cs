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
        bool tall = OlympusIsland.RequiresExpandedCapacity || OlympusMainWorld.HasDimensions;
        // Replace the library's allocation for these dimensions, since its
        // ordinary allocation cannot cover a partial section at the bottom.
        if (!tall) original(lastWidth, lastHeight);

        ResizeStorage(tall, Main.maxTilesX, Main.maxTilesY);
    }

    internal void ReserveMainWorld(int width) => ResizeStorage(true, width, OlympusIsland.IslandHeight);

    private void ResizeStorage(bool tall, int width, int height)
    {
        // Tile synchronization sends full 200 × 150 sections at the world edge.
        int sectionWidth = (width + 199) / 200 * 200;
        int sectionHeight = (height + 149) / 150 * 150;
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

        if (tall && Main.dedServ && Netplay.Clients != null)
        {
            foreach (RemoteClient client in Netplay.Clients)
                if (client != null && (client.TileSections.GetLength(0) <= sectionWidth / 200 ||
                    client.TileSections.GetLength(1) <= sectionHeight / 150))
                    client.TileSections = new bool[sectionWidth / 200 + 1, sectionHeight / 150 + 1];
        }

        if (tall && !Main.dedServ)
        {
            if (Main.Map == null || Main.Map.MaxWidth < sectionWidth || Main.Map.MaxHeight < sectionHeight)
            {
                Main.Map = new WorldMap(sectionWidth, sectionHeight);
                _ownsWorldMap = true;
            }
            ExpandMapTargets(width, height);
        }
        else if (!tall && !Main.dedServ && _ownsWorldMap &&
            Main.maxTilesX < VanillaTileWidth && Main.maxTilesY < VanillaTileHeight)
        {
            Main.Map = new WorldMap(VanillaTileWidth, VanillaTileHeight);
            _ownsWorldMap = false;
        }
    }

    private static void ExpandMapTargets(int width, int height)
    {
        int columns = width / Main.textureMaxWidth + 1;
        int rows = height / Main.textureMaxHeight + 1;
        // Main.checkMap makes the last strip smaller in each direction.
        if (width % Main.textureMaxWidth > 400) columns++;
        if (height % Main.textureMaxHeight > 600) rows++;
        int previousColumns = Main.mapTargetX;
        int previousRows = Main.mapTargetY;
        columns = Math.Max(columns, previousColumns);
        rows = Math.Max(rows, previousRows);
        if (columns == previousColumns && rows == previousRows) return;

        var oldTargets = Main.instance.mapTarget;
        var targets = new RenderTarget2D[columns, rows];
        var initialized = new bool[columns, rows];
        var lost = new bool[columns, rows];
        List<RenderTarget2D> replaced = [];
        for (int x = 0; x < previousColumns; x++)
            for (int y = 0; y < previousRows; y++)
            {
                var target = oldTargets[x, y];
                if (target != null && (x < columns - 1 && target.Width != Main.textureMaxWidth ||
                    y < rows - 1 && target.Height != Main.textureMaxHeight))
                {
                    replaced.Add(target);
                    continue;
                }
                targets[x, y] = target;
                initialized[x, y] = Main.initMap[x, y];
                lost[x, y] = Main.mapWasContentLost[x, y];
            }

        Main.instance.mapTarget = targets;
        Main.initMap = initialized;
        Main.mapWasContentLost = lost;
        Main.mapTargetX = columns;
        Main.mapTargetY = rows;
        Main.QueueMainThreadAction(() =>
        {
            foreach (var target in replaced) target.Dispose();
        });
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern Tilemap CreateTilemap(ushort width, ushort height);
}

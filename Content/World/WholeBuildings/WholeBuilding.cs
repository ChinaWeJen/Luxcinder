using System.IO;
using Luxcinder.Common.Systems;
using Luxcinder.Content.World.OlympusRange;
using Luxcinder.Core;
using Terraria.DataStructures;
using Terraria.Enums;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.WholeBuildings;

internal sealed class WholeBuilding(Rectangle bounds, string key = null, int? waterlineRow = null, Point? chestOffset = null)
{
    internal const int MaxSelectionSize = 32;
    private const int MaxSize = 64;
    internal const int WorldMargin = 8;
    private const int TileSize = 16;
    private const int FloatAboveWater = 160;
    private const int FloatOnWater = 48;

    private readonly Cell[] _cells = new Cell[bounds.Width * bounds.Height];
    private readonly OlympusDarkSeaBuildings.Plan _seaPlan = OlympusDarkSeaBuildings.ByKey(key);
    private int _massRevision = -1;
    private float _seaMass;
    internal Rectangle Bounds { get; private set; } = bounds;
    internal string Key { get; } = key;
    internal bool IsDebris { get; } = OlympusDarkSeaRuinDebris.IsKey(key);
    internal bool IsHeavySeaBuilding => _seaPlan?.IsHeavy == true;
    internal bool IsLighthouse { get; } = key == OlympusDarkSeaAncientRuins.BrokenCrownLighthouseKey;
    internal int ShapeRevision { get; private set; }
    internal Vector2 WavePivot => new((Bounds.Left + Bounds.Width * .5f) * TileSize, (Bounds.Top + (waterlineRow ?? Bounds.Height)) * TileSize);
    internal bool IsDebrisCrate => IsDebris && Bounds.Width == 2 && Bounds.Height == 3;
    internal Vector2 DebrisHalfSize => new(Bounds.Width * 8f, (waterlineRow ?? Bounds.Height) * 8f);
    internal BlockType DebrisShape => Bounds.Width == 1 ? Main.tile[Bounds.Left, Bounds.Top].BlockType : BlockType.Solid;
    internal Vector2 MotionPivot => IsDebris
        ? WavePivot - new Vector2(0f, DebrisHalfSize.Y) + OlympusDebrisBuoyancy.MassOffset(IsDebrisCrate, DebrisShape)
        : WavePivot;
    internal float SeaMass
    {
        get
        {
            if (_massRevision == ShapeRevision) return _seaMass;

            float mass = 0f;
            foreach (Cell cell in _cells)
            {
                if (cell.Block is ushort type)
                    mass += type == TileID.WoodBlock || type == TileID.RichMahogany ||
                        type == ModContent.TileType<OlympusFloatingWoodenCrate>() ? .55f : 1.35f;
                if (cell.Wall != 0) mass += .12f;
            }
            _massRevision = ShapeRevision;
            return _seaMass = Math.Max(.4f, mass);
        }
    }

    private readonly record struct Cell(ushort? Block, ushort Wall)
    {
        internal bool IsSolid => Block is ushort type && Main.tileSolid[type] && !Main.tileSolidTop[type];
    }
    private readonly record struct DisplacedLiquid(Point From, Point To, byte Amount, int Type);

    internal static bool FitsWorld(Rectangle area) =>
        WorldGen.InWorld(area.Left, area.Top, WorldMargin) &&
        WorldGen.InWorld(area.Right - 1, area.Bottom - 1, WorldMargin);

    internal static bool FitsSize(Rectangle area, string key = null)
    {
        var plan = OlympusDarkSeaBuildings.ByKey(key);
        int widthLimit = Math.Max(MaxSize, plan?.Width ?? 0);
        int heightLimit = Math.Max(MaxSize, plan?.Height ?? 0);
        return area.Width > 0 && area.Width <= widthLimit && area.Height > 0 && area.Height <= heightLimit;
    }

    internal bool TryCapture(out Point unsupported, Func<Point, ushort, bool> ownsBlock = null,
        Func<Point, ushort, bool> ownsWall = null)
    {
        unsupported = default;
        for (int y = 0; y < Bounds.Height; y++)
        for (int x = 0; x < Bounds.Width; x++)
        {
            Point local = new(x, y);
            Point p = Bounds.Location + local;
            Tile tile = Main.tile[p.X, p.Y];
            bool block = tile.HasTile && (ownsBlock?.Invoke(local, tile.TileType) ?? true);
            bool wall = tile.WallType != 0 && (ownsWall?.Invoke(local, tile.WallType) ?? true);
            if ((Key == null && HasMechanism(tile)) || (block && (!CanMoveBlock(p, tile, Key != null, IsDebris, IsLighthouse) ||
                TileEntity.ByPosition.ContainsKey(new Point16(p.X, p.Y)))) ||
                (wall && NightmarePlaceCorruptionGen.IsProtectedWall(p.X, p.Y)))
            {
                unsupported = p;
                return false;
            }

            _cells[Index(x, y)] = new Cell(block ? tile.TileType : null, wall ? tile.WallType : (ushort)0);
        }

        return true;
    }

    internal bool HasBlocks => IsDebris
        ? Array.Exists(_cells, static cell => cell.Block.HasValue)
        : Array.Exists(_cells, static cell => cell.IsSolid);

    internal bool OwnsBlock(int x, int y, Tile tile) => MatchesBlock(AtWorld(x, y).Block, tile);

    private bool MatchesBlock(ushort? material, Tile tile) => tile.HasTile &&
        (material == tile.TileType || _seaPlan?.HasIslandFoundation == true && (material is TileID.Dirt or TileID.Grass) &&
            (tile.TileType is TileID.Dirt or TileID.Grass));

    internal bool OwnsWall(int x, int y, Tile tile) => tile.WallType != WallID.None && AtWorld(x, y).Wall == tile.WallType;

    internal void WriteShape(BinaryWriter writer)
    {
        writer.Write((short)Bounds.X);
        writer.Write((short)Bounds.Y);
        writer.Write((byte)Bounds.Width);
        writer.Write((byte)Bounds.Height);
        writer.Write((byte)(waterlineRow ?? 0));
        if (OlympusDarkSeaBuildings.IsKey(Key))
        {
            // Catalogue ruins share a small vanilla material palette. Pack both layers into one byte per cell.
            ushort[] blocks = Palette(_cells.Select(BlockId));
            ushort[] walls = Palette(_cells.Select(cell => cell.Wall));
            bool wideBlocks = blocks.Length > 16;
            int blockBits = wideBlocks ? 5 : 4;
            if (blocks.Length > (1 << blockBits) || walls.Length > (1 << (8 - blockBits)))
                throw new InvalidDataException("Too many floating structure materials.");

            // The high bit flags a 5-bit block layer while retaining one byte per cell.
            WritePalette(writer, blocks, wideBlocks);
            WritePalette(writer, walls);
            foreach (Cell cell in _cells)
            {
                int block = Array.IndexOf(blocks, BlockId(cell));
                int wall = Array.IndexOf(walls, cell.Wall);
                writer.Write((byte)(block | wall << blockBits));
            }
            return;
        }

        foreach (Cell cell in _cells)
        {
            writer.Write(BlockId(cell));
            writer.Write(cell.Wall);
        }

        static ushort BlockId(Cell cell) => cell.Block is ushort type ? (ushort)(type + 1) : (ushort)0;
    }

    internal static WholeBuilding ReadShape(string key, BinaryReader reader)
    {
        Rectangle area = new(reader.ReadInt16(), reader.ReadInt16(), reader.ReadByte(), reader.ReadByte());
        int row = reader.ReadByte();
        if (!FitsSize(area, key) || row < 1 || row >= area.Height)
            throw new InvalidDataException("Invalid floating structure bounds.");

        WholeBuilding body = new(area, key, row);
        if (OlympusDarkSeaBuildings.IsKey(key))
        {
            int blockHeader = reader.ReadByte();
            int blockBits = (blockHeader & 128) != 0 ? 5 : 4;
            int blockMask = (1 << blockBits) - 1;
            ushort[] blocks = ReadPalette(reader, blockHeader & 127, blockMask + 1);
            ushort[] walls = ReadPalette(reader, reader.ReadByte(), 1 << (8 - blockBits));
            for (int i = 0; i < body._cells.Length; i++)
            {
                int layers = reader.ReadByte();
                int block = layers & blockMask;
                int wall = layers >> blockBits;
                if (block >= blocks.Length || wall >= walls.Length)
                    throw new InvalidDataException("Invalid floating structure material index.");
                body._cells[i] = new Cell(block == 0 ? null : (ushort)(blocks[block] - 1), walls[wall]);
            }
            return body;
        }

        for (int i = 0; i < body._cells.Length; i++)
        {
            ushort block = reader.ReadUInt16();
            body._cells[i] = new Cell(block == 0 ? null : (ushort)(block - 1), reader.ReadUInt16());
        }
        return body;
    }

    private static ushort[] Palette(IEnumerable<ushort> materials) => materials.Prepend((ushort)0).Distinct().ToArray();

    private static void WritePalette(BinaryWriter writer, ushort[] palette, bool wideBlocks = false)
    {
        writer.Write((byte)(palette.Length | (wideBlocks ? 128 : 0)));
        foreach (ushort material in palette)
            writer.Write(material);
    }

    private static ushort[] ReadPalette(BinaryReader reader, int count, int limit)
    {
        if (count < 1 || count > limit)
            throw new InvalidDataException("Invalid floating structure material count.");
        ushort[] palette = new ushort[count];
        for (int i = 0; i < count; i++)
        {
            ushort material = reader.ReadUInt16();
            if ((i == 0) != (material == 0))
                throw new InvalidDataException("Invalid floating structure material.");
            palette[i] = material;
        }
        return palette;
    }

    internal void SetRemoteOrigin(Point origin) => Bounds = new Rectangle(origin.X, origin.Y, Bounds.Width, Bounds.Height);

    internal bool SharesMembers(WholeBuilding other)
    {
        Rectangle overlap = Rectangle.Intersect(Bounds, other.Bounds);
        for (int y = overlap.Top; y < overlap.Bottom; y++)
        for (int x = overlap.Left; x < overlap.Right; x++)
        {
            Cell ours = AtWorld(x, y);
            Cell theirs = other.AtWorld(x, y);
            if ((ours.Block.HasValue && theirs.Block.HasValue) || (ours.Wall != 0 && theirs.Wall != 0))
                return true;
        }

        return false;
    }

    // The live world owns the materials. Membership can shrink but never recreate a mined layer.
    internal void PruneMinedLayers()
    {
        for (int y = 0; y < Bounds.Height; y++)
        for (int x = 0; x < Bounds.Width; x++)
        {
            int index = Index(x, y);
            Cell cell = _cells[index];
            if (cell == default)
                continue;

            Tile tile = Main.tile[Bounds.X + x, Bounds.Y + y];
            Cell remaining = new(MatchesBlock(cell.Block, tile) ? tile.TileType : null,
                cell.Wall == tile.WallType ? cell.Wall : (ushort)0);
            if (remaining != cell)
            {
                _cells[index] = remaining;
                ShapeRevision++;
            }
        }
    }

    internal int GetVerticalStep()
    {
        if (IsHeavySeaBuilding && WavePivot.Y >= OlympusDarkSeaWaterDepth.SurfaceWorldY - 18f)
            return 0;

        if (waterlineRow is int row)
        {
            // Authored hulls can extend below their walkable deck as walls and rigging.
            int surface = Bounds.Y + row;
            bool onWater = false;
            int side = IsDebris ? 1 : 0;
            for (int x = Bounds.Left - side; x < Bounds.Right + side; x++)
            {
                if (WaterAt(x, surface - 1) >= FloatAboveWater)
                    return -1;
                onWater |= WaterAt(x, surface) >= FloatOnWater;
            }

            return onWater ? 0 : 1;
        }

        bool supported = false;
        for (int x = Bounds.Left; x < Bounds.Right; x++)
        {
            for (int y = Bounds.Bottom - 1; y >= Bounds.Top; y--)
            {
                if (!AtWorld(x, y).IsSolid)
                    continue;

                // Following the open row lets a stepped hull rise while water refills its previous footprint.
                int sideWater = Math.Max(WaterBeside(x, y, -1), WaterBeside(x, y, 1));
                if (sideWater >= FloatAboveWater)
                    return -1;

                supported |= sideWater >= FloatOnWater || WaterAt(x, y + 1) >= FloatOnWater ||
                    (IsOpenWaterCell(Main.tile[x, y + 1]) && Math.Max(WaterBeside(x, y + 1, -1),
                        WaterBeside(x, y + 1, 1)) >= FloatOnWater);
                break;
            }
        }

        return supported ? 0 : 1;
    }

    internal bool TryMove(int step, int playerCount, out Rectangle changed, List<Player> riders, out int movedChest,
        BuildingPose? wavePose = null) =>
        TryMove(new Point(0, step), playerCount, out changed, riders, out movedChest, wavePose);

    internal bool TryDrift(int direction, out Rectangle changed) =>
        TryMove(new Point(direction, 0), 0, out changed, null, out _);

    private bool TryMove(Point step, int playerCount, out Rectangle changed, List<Player> riders, out int movedChest,
        BuildingPose? wavePose = null)
    {
        changed = Bounds;
        movedChest = -1;
        if (wavePose is BuildingPose start)
        {
            BuildingPose destinationPose = new(start.Pivot, start.Offset + step.ToVector2() * TileSize, start.Angle);
            if (!OlympusDarkSeaRuinPlayerCollision.CanAdvance(this, start, destinationPose, playerCount))
                return false;
        }
        Rectangle destination = Bounds;
        destination.Offset(step);
        if (!FitsWorld(destination))
            return false;

        List<DisplacedLiquid> liquids = new();
        HashSet<Point> cutRopes = null;
        for (int y = Bounds.Top; y < Bounds.Bottom; y++)
        for (int x = Bounds.Left; x < Bounds.Right; x++)
        {
            Cell cell = AtWorld(x, y);
            if (cell == default)
                continue;

            Tile source = Main.tile[x, y];
            Point leading = new(x + step.X, y + step.Y);
            Tile target = Main.tile[leading.X, leading.Y];
            Cell overlap = AtWorld(leading.X, leading.Y);
            if (cell.Wall != 0 && ((target.WallType != 0 && overlap.Wall == 0) ||
                NightmarePlaceCorruptionGen.IsProtectedWall(x, y) || NightmarePlaceCorruptionGen.IsProtectedWall(leading.X, leading.Y)))
                return false;

            if (!cell.Block.HasValue)
                continue;

            if (HasMechanism(source) || HasMechanism(target) ||
                NightmarePlaceCorruptionGen.IsProtectedTile(x, y) ||
                NightmarePlaceCorruptionGen.IsProtectedTile(leading.X, leading.Y))
                return false;

            if (!AtWorld(x - step.X, y - step.Y).Block.HasValue &&
                (IsAttachedObject(x - 1, y) || IsAttachedObject(x + 1, y) ||
                IsAttachedObject(x, y - 1) || IsAttachedObject(x, y + 1)))
                return false;

            if (target.HasTile && !overlap.Block.HasValue)
            {
                if (step.Y != 1 || cell.Block != TileID.Rope || IsOpenWaterCell(target))
                    return false;

                // Hanging rope gives way below the hull when it meets the seabed.
                (cutRopes ??= new()).Add(new Point(x, y));
            }

            if (!cell.IsSolid || overlap.IsSolid || target.LiquidAmount == 0)
                continue;

            // Each run of solids advances into one new tile and frees one on the opposite end.
            Point trailingPoint = new(x, y);
            while (AtWorld(trailingPoint.X - step.X, trailingPoint.Y - step.Y).IsSolid)
                trailingPoint -= step;

            Tile trailing = Main.tile[trailingPoint.X, trailingPoint.Y];
            int amount = target.LiquidAmount + trailing.LiquidAmount;
            if (amount > byte.MaxValue || (trailing.LiquidAmount > 0 && trailing.LiquidType != target.LiquidType))
                return false;

            liquids.Add(new(leading, trailingPoint, (byte)amount, target.LiquidType));
        }

        int chest = GetChestIndex();
        for (int i = 0; i < playerCount; i++)
        {
            Player player = Main.player[i];
            if (!player.active || player.dead)
                continue;
            if (chest >= 0 && player.chest == chest)
                return false;
            if (wavePose.HasValue)
                continue;
            Vector2 feet = player.Bottom;
            if (!IsNear(player, feet))
                continue;

            bool rides = (player.gravDir == 1f && player.velocity.Y >= 0f && TrySupport(feet, player.width, false, out _)) ||
                IsOnOwnedRope(player);
            float top = feet.Y - player.height + (rides ? step.Y * TileSize : 0);
            if (WouldCollide(feet.X - player.width * .5f, player.width, player.height, top, step.Y, rides))
                return false;

            if (rides)
                riders.Add(player);
        }

        // Walk in movement order after validating everything, so every overlapping destination is free first.
        int startX = step.X > 0 ? Bounds.Right - 1 : Bounds.Left;
        int startY = step.Y > 0 ? Bounds.Bottom - 1 : Bounds.Top;
        for (int y = startY; y >= Bounds.Top && y < Bounds.Bottom; y += step.Y > 0 ? -1 : 1)
        for (int x = startX; x >= Bounds.Left && x < Bounds.Right; x += step.X > 0 ? -1 : 1)
        {
            Cell cell = AtWorld(x, y);
            Tile source = Main.tile[x, y];
            Tile target = Main.tile[x + step.X, y + step.Y];
            if (cutRopes?.Contains(new Point(x, y)) == true)
            {
                source.Clear(BlockData);
                _cells[Index(x - Bounds.X, y - Bounds.Y)] = cell with { Block = null };
                ShapeRevision++;
                Item.NewItem(new EntitySource_TileBreak(x, y), new Rectangle(x * TileSize, y * TileSize, TileSize, TileSize), ItemID.Rope);
            }
            else if (cell.Block.HasValue)
                MoveBlock(source, target);
            if (cell.Wall != 0)
                MoveWall(source, target);
        }

        foreach (DisplacedLiquid liquid in liquids)
        {
            Main.tile[liquid.From.X, liquid.From.Y].LiquidAmount = 0;
            Tile target = Main.tile[liquid.To.X, liquid.To.Y];
            target.LiquidAmount = liquid.Amount;
            target.LiquidType = liquid.Type;
        }

        changed = Rectangle.Union(Bounds, destination);
        Bounds = destination;
        if (chest >= 0)
        {
            Main.chest[chest].y += step.Y;
            movedChest = chest;
        }
        Refresh(changed);
        return true;
    }

    internal TagCompound Save()
    {
        byte[] layers = new byte[_cells.Length];
        for (int i = 0; i < _cells.Length; i++)
            layers[i] = (byte)((_cells[i].Block.HasValue ? 1 : 0) | (_cells[i].Wall != 0 ? 2 : 0));

        TagCompound tag = new()
        {
            ["x"] = Bounds.X, ["y"] = Bounds.Y, ["width"] = Bounds.Width, ["height"] = Bounds.Height,
            ["layers"] = layers
        };
        if (Key != null) tag["key"] = Key;
        if (waterlineRow is int row) tag["waterlineRow"] = row;
        if (chestOffset is Point offset) tag["chestOffset"] = offset;
        return tag;
    }

    internal static WholeBuilding Restore(TagCompound tag)
    {
        Rectangle area = new(tag.GetInt("x"), tag.GetInt("y"), tag.GetInt("width"), tag.GetInt("height"));
        byte[] layers = tag.GetByteArray("layers");
        string key = tag.ContainsKey("key") ? tag.GetString("key") : null;
        if (!FitsSize(area, key) || !FitsWorld(area) || layers.Length != area.Width * area.Height)
            return null;
        int? row = tag.ContainsKey("waterlineRow") ? tag.GetInt("waterlineRow") : null;
        if (row is int indexRow && (indexRow < 1 || indexRow >= area.Height))
            return null;
        Point? chest = tag.ContainsKey("chestOffset") ? tag.Get<Point>("chestOffset") : null;
        WholeBuilding building = new(area, key, row, chest);
        for (int y = 0; y < area.Height; y++)
        for (int x = 0; x < area.Width; x++)
        {
            Point p = area.Location + new Point(x, y);
            Tile tile = Main.tile[p.X, p.Y];
            int index = building.Index(x, y);
            building._cells[index] = new Cell((layers[index] & 1) != 0 && tile.HasTile &&
                CanMoveBlock(p, tile, key != null, building.IsDebris, building.IsLighthouse) ? tile.TileType : null,
                (layers[index] & 2) != 0 ? tile.WallType : (ushort)0);
        }

        return building.HasBlocks ? building : null;
    }

    private static bool CanMoveBlock(Point p, Tile tile, bool authored, bool debris, bool lighthouse)
    {
        ushort type = tile.TileType;
        return !LuxTileSets.UnbreakableBuilding[type] && !NightmarePlaceCorruptionGen.IsProtectedTile(p.X, p.Y) &&
            ((Main.tileSolid[type] && !Main.tileSolidTop[type] && !Main.tileFrameImportant[type] && !TileID.Sets.Falling[type]) ||
            (authored && type is TileID.Platforms or TileID.Rope or TileID.WoodenBeam or TileID.Chain or
                TileID.Containers or TileID.Pots or TileID.HangingLanterns or TileID.Plants or TileID.Plants2) ||
            (lighthouse && OlympusDarkSeaAncientRuins.IsLighthouseVegetation(type)) ||
            (debris && type == ModContent.TileType<OlympusFloatingWoodenCrate>()));
    }

    private static bool HasMechanism(Tile tile) =>
        tile.IsActuated || tile.HasActuator || tile.RedWire || tile.BlueWire || tile.GreenWire || tile.YellowWire;

    private bool IsAttachedObject(int x, int y)
    {
        Tile tile = Main.tile[x, y];
        return tile.HasTile && Main.tileFrameImportant[tile.TileType] && !AtWorld(x, y).Block.HasValue &&
            tile.TileType != ModContent.TileType<OlympusFloatingWoodenCrate>();
    }

    private int GetChestIndex()
    {
        if (chestOffset is not Point offset)
            return -1;

        Point p = Bounds.Location + offset;
        return AtWorld(p.X, p.Y).Block == TileID.Containers ? Chest.FindChest(p.X, p.Y) : -1;
    }

    private static int WaterAt(int x, int y)
    {
        Tile tile = Main.tile[x, y];
        return tile.LiquidType == LiquidID.Water && IsOpenWaterCell(tile) ? tile.LiquidAmount : 0;
    }

    private static bool IsOpenWaterCell(Tile tile) =>
        !tile.HasUnactuatedTile || !Main.tileSolid[tile.TileType] || Main.tileSolidTop[tile.TileType];

    private int WaterBeside(int x, int y, int direction)
    {
        int amount = 0;
        for (int i = x + direction; i >= Bounds.Left - 1 && i <= Bounds.Right; i += direction)
        {
            Tile tile = Main.tile[i, y];
            if (!IsOpenWaterCell(tile) || (tile.LiquidAmount != 0 && tile.LiquidType != LiquidID.Water))
                break;

            amount = Math.Max(amount, tile.LiquidAmount);
            if (amount >= FloatAboveWater)
                break;
        }

        return amount;
    }

    private bool IsNear(Player player, Vector2 feet) =>
        feet.X + player.width * .5f > Bounds.Left * TileSize && feet.X - player.width * .5f < Bounds.Right * TileSize &&
        feet.Y >= (Bounds.Top - 1) * TileSize && feet.Y - player.height < (Bounds.Bottom + 1) * TileSize;

    internal bool TrySupport(Vector2 feet, int width, bool ignorePlatforms, out float floor)
    {
        floor = float.MaxValue;
        int footRow = (int)(feet.Y / TileSize);
        float leftEdge = feet.X - width * .5f;
        float rightEdge = feet.X + width * .5f;
        int left = Math.Max(Bounds.Left, (int)(leftEdge / TileSize));
        int right = Math.Min(Bounds.Right - 1, (int)((rightEdge - .01f) / TileSize));
        for (int y = footRow - 1; y <= footRow + 1; y++)
        for (int x = left; x <= right; x++)
        {
            if (!Bounds.Contains(x, y))
                continue;
            Tile tile = Main.tile[x, y];
            if (!tile.HasUnactuatedTile || !OwnsBlock(x, y, tile) ||
                !(AtWorld(x, y).IsSolid || (!ignorePlatforms && TileID.Sets.Platforms[tile.TileType])))
                continue;
            float surface = FloorAt(tile, x, y, leftEdge, rightEdge);
            if (Math.Abs(feet.Y - surface) <= 2f)
                floor = Math.Min(floor, surface);
        }

        return floor != float.MaxValue;
    }

    private bool IsOnOwnedRope(Player player)
    {
        if (!player.pulley)
            return false;

        Point center = player.Center.ToTileCoordinates();
        for (int x = center.X - 1; x <= center.X + 1; x++)
        for (int y = (int)(player.Top.Y / TileSize); y <= (int)(player.Bottom.Y / TileSize); y++)
        {
            if (AtWorld(x, y).Block is TileID.Rope or TileID.Chain)
                return true;
        }

        return false;
    }

    private bool WouldCollide(float left, int width, int height, float top, int step, bool rider)
    {
        float right = left + width;
        float bottom = top + height;
        for (int y = (int)(top / TileSize); y <= (int)((bottom - .01f) / TileSize); y++)
        for (int x = (int)(left / TileSize); x <= (int)((right - .01f) / TileSize); x++)
        {
            if (AtWorld(x, y - step).IsSolid)
            {
                if (bottom > FloorAt(Main.tile[x, y - step], x, y, left, right) + .01f)
                    return true;
            }
            else if (rider && !AtWorld(x, y).Block.HasValue)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasUnactuatedTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] &&
                    bottom > FloorAt(tile, x, y, left, right) + .01f)
                    return true;
            }
        }

        return false;
    }

    private static float FloorAt(Tile tile, int x, int y, float left, float right) => y * TileSize + (tile.BlockType switch
    {
        BlockType.HalfBlock => 8f,
        BlockType.SlopeDownRight => Math.Clamp(left - x * TileSize, 0f, TileSize),
        BlockType.SlopeDownLeft => TileSize - Math.Clamp(right - x * TileSize, 0f, TileSize),
        _ => 0f
    });

    private const TileDataType BlockData = TileDataType.Tile | TileDataType.TilePaint | TileDataType.Slope;

    private static void MoveBlock(Tile source, Tile target)
    {
        target.HasTile = true;
        target.TileType = source.TileType;
        target.TileFrameX = source.TileFrameX;
        target.TileFrameY = source.TileFrameY;
        target.TileFrameNumber = source.TileFrameNumber;
        target.BlockType = source.BlockType;
        target.TileColor = source.TileColor;
        target.IsTileInvisible = source.IsTileInvisible;
        target.IsTileFullbright = source.IsTileFullbright;
        source.Clear(BlockData);
    }

    private static void MoveWall(Tile source, Tile target)
    {
        target.WallType = source.WallType;
        target.WallFrameNumber = source.WallFrameNumber;
        target.WallColor = source.WallColor;
        target.IsWallFullbright = source.IsWallFullbright;
        target.IsWallInvisible = source.IsWallInvisible;
        source.Clear(TileDataType.Wall | TileDataType.WallPaint);
    }

    private static void Refresh(Rectangle changed)
    {
        for (int y = changed.Top - 1; y <= changed.Bottom; y++)
        for (int x = changed.Left - 1; x <= changed.Right; x++)
        {
            WorldGen.TileFrame(x, y, noBreak: true);
            Framing.WallFrame(x, y);
            Liquid.AddWater(x, y);
        }
    }

    private int Index(int x, int y) => y * Bounds.Width + x;

    private Cell AtWorld(int x, int y) => Bounds.Contains(x, y) ? _cells[Index(x - Bounds.X, y - Bounds.Y)] : default;
}

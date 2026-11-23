using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.WorldBuilding;
using Luxcinder.Content.Tiles.Building.StoryRuins;

namespace Luxcinder.Content.World.OlympusRange
{
    public static partial class OlympusRangeWorldGen
    {
        private readonly record struct CaveRoom(Point Floor, int HalfWidth, int Height)
        {
            public int Left => Floor.X - HalfWidth;
            public int Right => Floor.X + HalfWidth;
        }

        private sealed class RootCaveLayout
        {
            public readonly HashSet<Point> Air = new();
            public readonly HashSet<Point> Floor = new();
            public readonly HashSet<Point> Ropes = new();
            public readonly HashSet<Point> Water = new();

            public void AddPassage(int height, params Point[] knots)
            {
                for (int i = 1; i < knots.Length; i++)
                {
                    Point start = knots[i - 1];
                    Point end = knots[i];
                    int span = Math.Abs(end.X - start.X);
                    int direction = Math.Sign(end.X - start.X);
                    for (int step = 0; step <= span; step++)
                    {
                        int x = start.X + direction * step;
                        int floor = GetPassageFloor(start, end, step, span);
                        float distance = Math.Min(step, span - step);
                        float texture = SmoothStep(distance / 7f);
                        float roofRelief = 2.5f * MathF.Sin(x * 0.095f + start.Y * 0.031f) +
                            1.5f * MathF.Sin(x * 0.25f - start.Y * 0.044f) +
                            0.9f * MathF.Sin(x * 0.69f);
                        int ceiling = floor - height - (int)MathF.Round(roofRelief * texture);
                        int neighboringFloor = Math.Min(GetPassageFloor(start, end, Math.Max(0, step - 2), span),
                            GetPassageFloor(start, end, Math.Min(span, step + 2), span));
                        ceiling = Math.Min(ceiling, neighboringFloor - 6);
                        AddColumn(x, ceiling, floor);
                        if (step == 0)
                            continue;

                        int previousFloor = GetPassageFloor(start, end, step - 1, span);
                        int rise = Math.Abs(floor - previousFloor);
                        if (rise < 5)
                            continue;

                        int landing = Math.Min(floor, previousFloor);
                        int lowerFloor = Math.Max(floor, previousFloor);
                        int ladderX = floor > previousFloor ? x : x - direction;
                        AddColumn(ladderX, landing - 5, lowerFloor);
                        for (int y = landing - 3; y < lowerFloor; y++)
                            Ropes.Add(new Point(ladderX, y));
                    }
                }
            }

            private static int GetPassageFloor(Point start, Point end, int step, int span)
            {
                float t = step / (float)Math.Max(1, span);
                if (span < 20)
                    return LerpInt(start.Y, end.Y, t);

                float endFade = MathF.Sin(t * MathHelper.Pi);
                int x = start.X + Math.Sign(end.X - start.X) * step;
                float amplitude = Math.Min(5.5f, span * 0.085f);
                float relief = amplitude * (MathF.Sin(x * 0.113f + start.Y * 0.046f) +
                    0.28f * MathF.Sin(x * 0.34f + end.Y * 0.023f));
                return (int)MathF.Round(MathHelper.Lerp(start.Y, end.Y,
                    MathHelper.Lerp(t, SmoothStep(t), 0.48f)) + relief * endFade);
            }

            public void AddRoom(CaveRoom room, int edgeHeight)
            {
                for (int x = room.Left; x <= room.Right; x++)
                {
                    float across = (x - room.Floor.X) / (float)room.HalfWidth;
                    float crown = MathF.Pow(MathF.Max(0f, 1f - across * across), 0.74f);
                    int height = edgeHeight + (int)MathF.Round((room.Height - edgeHeight) * crown +
                        MathF.Sin(x * 0.61f) + MathF.Sin(x * 0.24f));
                    AddColumn(x, room.Floor.Y - height, room.Floor.Y);
                }
            }

            public void AddColumn(int x, int ceiling, int floor)
            {
                for (int y = ceiling; y < floor; y++)
                    Air.Add(new Point(x, y));
                Floor.Add(new Point(x, floor));
            }
        }

        private static bool TryGenerateRootCaveLayout(OlympusRangeContext context, out RootCaveLandmarks landmarks)
        {
            return TryGenerateRootCaveLayout(context, 0, out landmarks) ||
                TryGenerateRootCaveLayout(context, 12, out landmarks) ||
                TryGenerateRootCaveLayout(context, 24, out landmarks);
        }

        private static bool TryGenerateRootCaveLayout(OlympusRangeContext context, int depthOffset, out RootCaveLandmarks landmarks)
        {
            SacredValleyProfile valley = context.ValleyProfile;
            int center = valley.CenterX;
            int halfRange = context.Region.Width / 2;
            int side = valley.PlainHalfWidth;
            float depthScale = MathHelper.Clamp(halfRange / 357f, 0.70f, 1f);
            Point leftMouth = FindRootCaveMouth(valley.Bounds.Left + 4, valley.TopY);
            Point rightMouth = FindRootCaveMouth(valley.Bounds.Right - 4, valley.TopY);
            int statueX = center - Math.Max(side + 49, halfRange * 48 / 100);
            int foldX = center + Math.Max(side + 65, halfRange * 67 / 100);
            int gateX = center + Math.Max(side + 31, halfRange * 46 / 100);
            int leftRoof = GetCaveRoofLimit(context, statueX - 22, statueX + 22, valley.TopY + 12);
            int rightRoof = GetCaveRoofLimit(context, rightMouth.X + 1, foldX + 4, valley.TopY);
            int statueFloor = Math.Max(valley.TopY + 31, leftRoof + 37) + depthOffset;
            int foldFloor = Math.Max(valley.TopY + 19, rightRoof + 16) + depthOffset;
            int hallFloor = Math.Max(Math.Max(statueFloor + (int)MathF.Round(64 * depthScale),
                foldFloor + (int)MathF.Round(69 * depthScale)), valley.TopY + (int)MathF.Round(101 * depthScale));
            var statue = new CaveRoom(new Point(statueX, statueFloor), 22, 26);
            var basin = new CaveRoom(new Point(statueX + 32, hallFloor + (int)MathF.Round(26 * depthScale)), 12, 13);
            var crossing = new CaveRoom(new Point(center, hallFloor), 11, 11);
            var gate = new CaveRoom(new Point(gateX, hallFloor + (int)MathF.Round(63 * depthScale)), 25, 27);
            int lowFloor = gate.Floor.Y + (int)MathF.Round(51 * depthScale);
            var lowTurn = new Point(center - 34, lowFloor);
            var rightTurn = new Point(foldX, foldFloor);
            landmarks = new RootCaveLandmarks(leftMouth, rightMouth, statue.Floor, gate.Floor);

            var layout = new RootCaveLayout();
            layout.AddPassage(8, leftMouth, new Point(leftMouth.X - 13, valley.TopY + 14),
                new Point(statue.Right, statue.Floor.Y));
            layout.AddRoom(statue, 9);
            layout.AddPassage(9, new Point(statue.Left, statue.Floor.Y),
                new Point(statue.Left - 12, LerpInt(statue.Floor.Y, basin.Floor.Y, 0.18f)),
                new Point(statue.Left - 25, LerpInt(statue.Floor.Y, basin.Floor.Y, 0.50f)),
                new Point(statue.Left - 13, LerpInt(statue.Floor.Y, basin.Floor.Y, 0.71f)),
                new Point(basin.Left, basin.Floor.Y));
            layout.AddPassage(9, new Point(basin.Right, basin.Floor.Y),
                new Point(LerpInt(basin.Right, crossing.Left, 0.47f), hallFloor - 1),
                new Point(crossing.Left, hallFloor));

            layout.AddPassage(8, rightMouth, new Point(rightMouth.X + 12, valley.TopY + 14),
                new Point(LerpInt(rightMouth.X, foldX, 0.43f), foldFloor - 4),
                new Point(foldX - 21, foldFloor + 3), rightTurn);
            layout.AddPassage(9, rightTurn, new Point(foldX + 13, foldFloor + 23),
                new Point(foldX + 2, foldFloor + 40),
                new Point(LerpInt(crossing.Right, foldX, 0.53f), hallFloor - 26),
                new Point(crossing.Right, hallFloor));
            layout.AddPassage(9, new Point(crossing.Right + 1, hallFloor),
                new Point(center + 41, hallFloor + 23), new Point(gate.Left - 17, gate.Floor.Y - 4),
                new Point(gate.Left, gate.Floor.Y));
            layout.AddRoom(gate, 10);
            layout.AddPassage(8, new Point(gate.Right, gate.Floor.Y),
                new Point(gate.Right + 16, gate.Floor.Y + 17), new Point(gate.Right + 6, lowFloor - 11),
                new Point(center + 88, lowFloor + 7), new Point(center + 47, lowFloor - 5),
                new Point(center + 10, lowFloor + 1), lowTurn);
            layout.AddPassage(8, lowTurn, new Point(center - 56, LerpInt(hallFloor, lowFloor, 0.78f)),
                new Point(center - 77, LerpInt(hallFloor, lowFloor, 0.59f)),
                new Point(center - 68, LerpInt(hallFloor, lowFloor, 0.36f)),
                new Point(crossing.Left - 13, hallFloor + 10), new Point(crossing.Left - 4, hallFloor + 1),
                new Point(crossing.Left, hallFloor));
            int cacheFloor = lowFloor + (int)MathF.Round(53 * depthScale);
            var cache = new CaveRoom(new Point(center - 101, cacheFloor), 9, 10);
            layout.AddPassage(7, lowTurn, new Point(center - 64, LerpInt(lowFloor, cacheFloor, 0.55f)),
                new Point(cache.Right, cacheFloor));
            layout.AddRoom(cache, 6);

            AddRootCavePool(layout, basin, deep: true);
            AddRootCavePool(layout, crossing, deep: false);

            if (!SealRootCavePools(layout) || !CanWriteRootCaveLayout(context, layout, statue, gate, leftMouth, rightMouth))
                return false;

            ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Info(
                $"[OlympusRange] Root cave layout: mouths={leftMouth}/{rightMouth}, statue={statue.Floor}, hall={crossing.Floor}, fold={rightTurn}, gate={gate.Floor}, loop={lowTurn}.");
            WriteRootCaveLayout(layout);
            OpenRootCaveEntrance(leftMouth.X, leftMouth.Y);
            OpenRootCaveEntrance(rightMouth.X, rightMouth.Y);
            UpdateRootCaveBounds();

            PlaceRootCaveHall(statue, RuinsSiteId.FateEntrustedStatue);
            PlaceRootCaveHall(gate, RuinsSiteId.AncientRomanGate);
            LightRootCaveFloor(leftMouth.X - 15, valley.TopY + 15);
            LightRootCaveFloor(rightMouth.X + 15, valley.TopY + 15);
            LightRootCaveFloor(basin.Left + 2, basin.Floor.Y);
            LightRootCaveFloor(crossing.Left - 2, crossing.Floor.Y);
            LightRootCaveFloor(crossing.Right + 2, crossing.Floor.Y);
            LightRootCaveFloor(foldX + 10, foldFloor + 20);
            LightRootCaveFloor(lowTurn.X, lowTurn.Y);
            TryPlaceRootCaveChest(new Point(basin.Right - 4, basin.Floor.Y), notNearOtherChests: false);
            TryPlaceRootCaveChest(new Point(cache.Floor.X, cache.Floor.Y), notNearOtherChests: false);
            DressWetRootCave(layout, basin, crossing, statue, gate, rightTurn, cache);
            return true;
        }

        private static Point FindRootCaveMouth(int x, int valleyY)
        {
            for (int y = valleyY - 8; y <= valleyY + 10; y++)
            {
                if (IsRootRuinRock(Main.tile[x, y]))
                    return new Point(x, y);
            }
            return new Point(x, valleyY);
        }

        private static int GetCaveRoofLimit(OlympusRangeContext context, int left, int right, int minimumY)
        {
            int roof = minimumY;
            for (int x = left; x <= right; x++)
            {
                int target = context.MountainSurfaceTargets[x - context.Region.StartX];
                if (target > 0)
                    roof = Math.Max(roof, target);
            }
            return roof;
        }

        private static bool CanWriteRootCaveLayout(OlympusRangeContext context, RootCaveLayout layout,
            CaveRoom statue, CaveRoom gate, Point leftMouth, Point rightMouth)
        {
            foreach (Point cell in layout.Air.Concat(layout.Floor))
            {
                if (!WorldGen.InWorld(cell.X, cell.Y, 14) || cell.X < context.Region.StartX + 6 ||
                    cell.X > context.Region.EndX - 6)
                    return RejectRootCaveLayout("world bounds", cell);

                Tile tile = Main.tile[cell.X, cell.Y];
                if (tile.HasTile && IsProtectedRootCaveTile(tile.TileType) && !CanClearRootCaveObstacle(tile.TileType))
                    return RejectRootCaveLayout($"protected tile {tile.TileType}", cell);

                int target = context.MountainSurfaceTargets[cell.X - context.Region.StartX];
                bool besideMouth = Math.Abs(cell.X - leftMouth.X) <= 20 || Math.Abs(cell.X - rightMouth.X) <= 20;
                if (!besideMouth && target > 0 && cell.Y < target + 6)
                    return RejectRootCaveLayout($"mountain shell {target}", cell);
            }

            return HasRootRoomRoof(layout, statue) && HasRootRoomRoof(layout, gate);
        }

        private static bool CanClearRootCaveObstacle(ushort tileType)
            => IsVanillaEcologyDecoration(tileType) || tileType is TileID.PlantDetritus or TileID.LilyPad or
                TileID.Cattail or TileID.FallenLog or TileID.ImmatureHerbs or TileID.MatureHerbs or TileID.BloomingHerbs or
                TileID.WaterDrip or TileID.LavaDrip or TileID.HoneyDrip or TileID.SandDrip or
                TileID.PressurePlates or TileID.Traps or TileID.Boulder or TileID.BeeHive;

        private static bool HasRootRoomRoof(RootCaveLayout layout, CaveRoom room)
        {
            for (int x = room.Floor.X - 11; x <= room.Floor.X + 11; x++)
            {
                int y = room.Floor.Y - 1;
                while (layout.Air.Contains(new Point(x, y)))
                    y--;
                for (int layer = 0; layer < 3; layer++)
                {
                    if (!IsRootRuinRock(Main.tile[x, y - layer]))
                        return RejectRootCaveLayout("room roof", new Point(x, y - layer));
                }
            }
            return true;
        }

        private static bool RejectRootCaveLayout(string reason, Point cell)
        {
            ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Warn(
                $"[OlympusRange] Root cave layout rejected at {cell}: {reason}.");
            return false;
        }

        private static void WriteRootCaveLayout(RootCaveLayout layout)
        {
            int left = layout.Air.Min(cell => cell.X);
            int right = layout.Air.Max(cell => cell.X);
            int top = layout.Air.Min(cell => cell.Y);
            int bottom = layout.Floor.Max(cell => cell.Y);
            foreach (Point cell in layout.Air)
            {
                ClearTile(cell.X, cell.Y);
                Tile tile = Main.tile[cell.X, cell.Y];
                ClearRootCaveWiring(tile);
                tile.WallType = SelectRootCaveWall(cell.X, cell.Y);
                tile.WallColor = 0;
                RootCaveCells.Add(cell);
            }
            foreach (Point cell in layout.Floor)
            {
                if (!layout.Air.Contains(cell))
                {
                    ClearRootCaveWiring(Main.tile[cell.X, cell.Y]);
                    SetTile(cell.X, cell.Y, TileID.Stone);
                }
            }
            foreach (Point cell in layout.Ropes)
                SetTile(cell.X, cell.Y, TileID.Rope);
            foreach (Point cell in layout.Water)
            {
                Tile tile = Main.tile[cell.X, cell.Y];
                tile.LiquidType = LiquidID.Water;
                tile.LiquidAmount = byte.MaxValue;
            }
            WorldGen.RangeFrame(left - 2, top - 2, right + 2, bottom + 2);
        }

        private static void ClearRootCaveWiring(Tile tile)
        {
            tile.RedWire = false;
            tile.BlueWire = false;
            tile.GreenWire = false;
            tile.YellowWire = false;
            tile.HasActuator = false;
            tile.IsActuated = false;
        }

        private static void PlaceRootCaveHall(CaveRoom room, RuinsSiteId siteId)
        {
            RuinsSiteInfo info = RuinsBuildingShared.GetInfo(siteId);
            bool statue = siteId == RuinsSiteId.FateEntrustedStatue;
            int floor = room.Floor.Y;
            int center = room.Floor.X;
            int halfRuin = info.Width / 2;
            for (int x = room.Left + 2; x <= room.Right - 2; x++)
            {
                int distance = Math.Abs(x - center);
                for (int y = floor - room.Height - 2; y < floor; y++)
                {
                    var cell = new Point(x, y);
                    if (!RootCaveCells.Contains(cell) || Main.tile[x, y].HasTile)
                        continue;

                    int masonryHeight = info.Height + 4 + (int)MathF.Round(MathF.Sin(x * 0.53f) * 2f);
                    if (distance <= halfRuin + (statue ? 3 : 8) && y >= floor - masonryHeight)
                        Main.tile[x, y].WallType = statue ? WallID.StoneSlab : WallID.GrayBrick;
                    else if (statue && distance >= halfRuin - 1 && y < floor - 5 - distance / 3)
                        Main.tile[x, y].WallType = WallID.LivingWood;
                }
                if (distance <= halfRuin + 1)
                    SetTile(x, floor, TileID.StoneSlab);
            }
            Point topLeft = new(center - halfRuin, floor - info.Height);
            if (RuinsBuildingPlacement.TryPlacePreparedSite(siteId, topLeft))
            {
                GenVars.structures.AddProtectedStructure(new Rectangle(room.Left, floor - room.Height - 2,
                    room.HalfWidth * 2 + 1, room.Height + 4));
            }
            else
            {
                ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger.Warn($"[OlympusRange] Could not place {siteId} at {topLeft}.");
            }
            LightRootCaveFloor(center - halfRuin - 5, floor);
            LightRootCaveFloor(center + halfRuin + 5, floor);
        }

        private static void LightRootCaveFloor(int x, int nearFloor)
        {
            for (int y = nearFloor - 4; y <= nearFloor + 5; y++)
            {
                if (!RootCaveCells.Contains(new Point(x, y - 1)) || Main.tile[x, y - 1].HasTile ||
                    !IsRootRuinRock(Main.tile[x, y]))
                    continue;

                WorldGen.PlaceTile(x, y - 1, TileID.Torches, mute: true);
                return;
            }
        }
    }
}

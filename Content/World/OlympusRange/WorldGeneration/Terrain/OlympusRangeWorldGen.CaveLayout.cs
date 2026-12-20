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

        private sealed record CavePlan(RootCaveLayout Layout, RootCaveLandmarks Mouths, CaveRoom WestHall,
            CaveRoom Basin, CaveRoom Crossing, CaveRoom Gate, CaveRoom Cache, Point RightTurn, Point LowTurn);

        private static CavePlan PlanRootCave(OlympusRangeContext context, int depthOffset, int horizontalOffset,
            bool followPeaks, bool easternReturn, bool compact = false, int westExtension = 0)
        {
            SacredValleyProfile valley = context.ValleyProfile;
            // The entrances stay in the valley. The rooms and connecting switchbacks
            // can shift together to pass beside an existing underground structure.
            int center = valley.CenterX + horizontalOffset;
            // Shortening the outer slopes must not scale the rooms or their offsets from the valley.
            int halfRange = context.Settings.CoreWidth / 2;
            int side = valley.PlainHalfWidth;
            float depthScale = compact ? 0.48f : MathHelper.Clamp(halfRange / 357f, 0.70f, 1f);
            Point leftMouth = new(valley.Bounds.Left + 4, context.MountainSurfaceTargets[valley.Bounds.Left + 4 - context.Region.StartX]);
            Point rightMouth = new(valley.Bounds.Right - 4, context.MountainSurfaceTargets[valley.Bounds.Right - 4 - context.Region.StartX]);
            int statueX = center - Math.Max(side + 49, halfRange * 48 / 100);
            int foldX = center + Math.Max(side + 65, halfRange * 67 / 100);
            int gateX = center + Math.Max(side + 31, halfRange * 46 / 100);
            if (followPeaks)
            {
                // Turn back under the two ridges instead of descending through the outer foothills.
                statueX = Math.Clamp(context.LeftPeak + horizontalOffset, statueX, center - side - 49);
                foldX = Math.Clamp(context.RightPeak + horizontalOffset + 16, center + side + 65, foldX);
                gateX = Math.Clamp(foldX - 55, center + side + 31, gateX);
            }
            if (statueX - 22 < context.Region.StartX || foldX + 4 > context.Region.EndX ||
                statueX + 22 >= leftMouth.X - 13 || foldX - 21 <= rightMouth.X + 12) return null;
            int leftRoof = GetCaveRoofLimit(context, statueX - 22, statueX + 22, valley.TopY + 12);
            int rightRoof = GetCaveRoofLimit(context, rightMouth.X + 1, foldX + 4, valley.TopY);
            int leftBendY = valley.TopY + 14, rightBendY = valley.TopY + 14;
            if (context.Settings.JungleRange)
            {
                // The reshaped inner slopes can dip below the valley's original profile.
                // Step the passages down while still within reach of their valley mouths.
                leftBendY = GetCaveRoofLimit(context, leftMouth.X - 36, leftMouth.X - 16, valley.TopY) + 18;
                rightBendY = GetCaveRoofLimit(context, rightMouth.X + 16, rightMouth.X + 36, valley.TopY) + 18;
                leftRoof = Math.Max(leftRoof, leftBendY - 15);
                rightRoof = Math.Max(rightRoof, rightBendY - 15);
            }
            int statueFloor = Math.Max(valley.TopY + 31, leftRoof + 37) + depthOffset;
            int foldFloor = Math.Max(valley.TopY + 19, rightRoof + 16) + depthOffset;
            int hallFloor = Math.Max(Math.Max(statueFloor + (int)MathF.Round(64 * depthScale),
                foldFloor + (int)MathF.Round(69 * depthScale)), valley.TopY + (int)MathF.Round(101 * depthScale));
            int basinFloor = hallFloor + (int)MathF.Round(26 * depthScale);
            int bend = compact ? 8 : easternReturn ? 11 : 25;
            bool extendWest = westExtension > 0;
            int westTurnCover = int.MinValue;
            if (extendWest)
            {
                // Keep the crossing, eastern branch and lower return at their original elevations.
                // The new westward path descends as needed under the outside slope.
                statueX -= westExtension;
                int westTurnX = statueX - 22 - bend;
                if (westTurnX - 2 < context.Region.StartX) return null;
                leftRoof = GetCaveRoofLimit(context, statueX - 22, statueX + 22,
                    Math.Max(valley.TopY + 12, leftBendY - 15));
                statueFloor = Math.Max(valley.TopY + 31, leftRoof + 37) + depthOffset;
                westTurnCover = GetCaveRoofLimit(context, westTurnX, statueX - 22, 0) + 20;
                int basinCover = GetCaveRoofLimit(context, statueX + 20, statueX + 44, 0) + 22;
                int minimumBasinFloor = Math.Max(westTurnCover + 12, statueFloor + (int)MathF.Round(56 * depthScale));
                basinFloor = Math.Max(basinFloor, Math.Max(basinCover, minimumBasinFloor));
            }
            var statue = new CaveRoom(new Point(statueX, statueFloor), 22, 26);
            var basin = new CaveRoom(new Point(statueX + 32, basinFloor), 12, 13);
            var crossing = new CaveRoom(new Point(center, hallFloor), 11, 11);
            var gate = new CaveRoom(new Point(gateX, hallFloor + (int)MathF.Round(63 * depthScale)), 25, 27);
            int lowFloor = gate.Floor.Y + (int)MathF.Round(51 * depthScale);
            var lowTurn = new Point(compact ? gate.Right + 3 : easternReturn ? (center + gateX) / 2 + 12 : center - 34, lowFloor);
            var rightTurn = new Point(foldX, foldFloor);
            var landmarks = new RootCaveLandmarks(leftMouth, rightMouth, statue.Floor, gate.Floor);

            var layout = new RootCaveLayout();
            var western = extendWest ? new RootCaveLayout() : layout;
            western.AddPassage(8, leftMouth, new Point(leftMouth.X - 13, leftBendY),
                new Point(statue.Right, statue.Floor.Y));
            western.AddRoom(statue, 9);
            int turnY = Math.Max(westTurnCover, LerpInt(statue.Floor.Y, basin.Floor.Y, 0.50f));
            int beforeTurn = extendWest ? LerpInt(statue.Floor.Y, turnY, 0.36f) :
                LerpInt(statue.Floor.Y, basin.Floor.Y, 0.18f);
            int afterTurn = extendWest ? LerpInt(turnY, basin.Floor.Y, 0.42f) :
                LerpInt(statue.Floor.Y, basin.Floor.Y, 0.71f);
            western.AddPassage(9, new Point(statue.Left, statue.Floor.Y),
                new Point(statue.Left - bend / 2, beforeTurn),
                new Point(statue.Left - bend, turnY),
                new Point(statue.Left - (bend + 1) / 2, afterTurn),
                new Point(basin.Left, basin.Floor.Y));
            western.AddPassage(9, new Point(basin.Right, basin.Floor.Y),
                new Point(LerpInt(basin.Right, crossing.Left, 0.47f), hallFloor - 1),
                new Point(crossing.Left, hallFloor));

            layout.AddPassage(8, rightMouth, new Point(rightMouth.X + 12, rightBendY),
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
            int cacheFloor = lowFloor + (int)MathF.Round(53 * depthScale);
            var cache = new CaveRoom(new Point(easternReturn || compact ? gateX : center - 101, cacheFloor), 9, 10);
            if (compact)
            {
                layout.AddPassage(8, new Point(gate.Right - 2, gate.Floor.Y),
                    lowTurn, new Point(cache.Right, cacheFloor));
            }
            else if (easternReturn)
            {
                // Keep the two landmark rooms and both mouths in place. Fold the scenic return
                // and treasure alcove under the gate when the western run crosses a structure.
                layout.AddPassage(8, new Point(gate.Right, gate.Floor.Y),
                    new Point(gate.Right + 16, gate.Floor.Y + 17), new Point(gate.Right + 6, lowFloor - 11),
                    new Point(gateX - 18, lowFloor + 4), lowTurn);
                layout.AddPassage(8, lowTurn, new Point(lowTurn.X - 9, LerpInt(hallFloor, lowFloor, 0.72f)),
                    new Point(lowTurn.X - 18, LerpInt(hallFloor, lowFloor, 0.46f)),
                    new Point(crossing.Right + 19, hallFloor + 12), new Point(crossing.Right, hallFloor));
                layout.AddPassage(7, lowTurn, new Point(lowTurn.X + 23, LerpInt(lowFloor, cacheFloor, 0.55f)),
                    new Point(cache.Left, cacheFloor));
            }
            else
            {
                layout.AddPassage(8, new Point(gate.Right, gate.Floor.Y),
                    new Point(gate.Right + 16, gate.Floor.Y + 17), new Point(gate.Right + 6, lowFloor - 11),
                    new Point(center + 88, lowFloor + 7), new Point(center + 47, lowFloor - 5),
                    new Point(center + 10, lowFloor + 1), lowTurn);
                layout.AddPassage(8, lowTurn, new Point(center - 56, LerpInt(hallFloor, lowFloor, 0.78f)),
                    new Point(center - 77, LerpInt(hallFloor, lowFloor, 0.59f)),
                    new Point(center - 68, LerpInt(hallFloor, lowFloor, 0.36f)),
                    new Point(crossing.Left - 13, hallFloor + 10), new Point(crossing.Left - 4, hallFloor + 1),
                    new Point(crossing.Left, hallFloor));
                layout.AddPassage(7, lowTurn, new Point(center - 64, LerpInt(lowFloor, cacheFloor, 0.55f)),
                    new Point(cache.Right, cacheFloor));
            }
            layout.AddRoom(cache, 6);

            AddRootCavePool(western, basin, deep: true);
            AddRootCavePool(layout, crossing, deep: false);

            if (extendWest)
            {
                if (!HasWestBranchSeparation(western, layout, crossing)) return null;
                layout.Air.UnionWith(western.Air);
                layout.Floor.UnionWith(western.Floor);
                layout.Ropes.UnionWith(western.Ropes);
                layout.Water.UnionWith(western.Water);
            }
            if (!SealRootCavePools(layout)) return null;
            return new CavePlan(layout, landmarks, statue, basin, crossing, gate, cache, rightTurn, lowTurn);
        }

        private static bool HasWestBranchSeparation(RootCaveLayout western, RootCaveLayout eastern, CaveRoom crossing)
        {
            const int RockGap = 3;
            int westLimit = eastern.Air.Min(p => p.X) - RockGap;
            foreach (Point cell in western.Air)
            {
                if (cell.X < westLimit || cell.X >= crossing.Left - 16 && Math.Abs(cell.Y - crossing.Floor.Y) <= 14)
                    continue;
                for (int dx = -RockGap; dx <= RockGap; dx++)
                    for (int dy = Math.Abs(dx) - RockGap; dy <= RockGap - Math.Abs(dx); dy++)
                        if (eastern.Air.Contains(new Point(cell.X + dx, cell.Y + dy))) return false;
            }
            return true;
        }

        private static void BuildRootCave(OlympusRangeContext context, CavePlan plan)
        {
            var (layout, mouths, westHall, basin, crossing, gate, cache, rightTurn, lowTurn) = plan;
            Point leftMouth = mouths.LeftMouth, rightMouth = mouths.RightMouth;
            var valley = context.ValleyProfile;
            WriteRootCaveLayout(layout);
            OpenRootCaveEntrance(leftMouth.X, leftMouth.Y);
            OpenRootCaveEntrance(rightMouth.X, rightMouth.Y);


            if (!context.Settings.IslandRange)
                PlaceRootCaveHall(westHall, RuinsSiteId.FateEntrustedStatue);
            PlaceRootCaveHall(gate, RuinsSiteId.AncientRomanGate);
            LightRootCaveFloor(leftMouth.X - 15, valley.TopY + 15);
            LightRootCaveFloor(rightMouth.X + 15, valley.TopY + 15);
            LightRootCaveFloor(basin.Left + 2, basin.Floor.Y);
            LightRootCaveFloor(crossing.Left - 2, crossing.Floor.Y);
            LightRootCaveFloor(crossing.Right + 2, crossing.Floor.Y);
            LightRootCaveFloor(rightTurn.X + 10, rightTurn.Y + 20);
            LightRootCaveFloor(lowTurn.X, lowTurn.Y);
            TryPlaceRootCaveChest(new Point(basin.Right - 4, basin.Floor.Y), notNearOtherChests: false);
            TryPlaceRootCaveChest(new Point(cache.Floor.X, cache.Floor.Y), notNearOtherChests: false);
            DressWetRootCave(layout, basin, crossing, westHall, gate, rightTurn, cache);
            DressRootCaveMouth(leftMouth, -1);
            DressRootCaveMouth(rightMouth, 1);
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

        private static void WriteRootCaveLayout(RootCaveLayout layout)
        {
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
            RuinsBuildingPlacement.TryPlacePreparedSite(siteId, topLeft, register: false);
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
        private static bool IsRootRuinRock(Tile tile)
            => tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] &&
                !IsProtectedRootCaveTile(tile.TileType);
    }
}

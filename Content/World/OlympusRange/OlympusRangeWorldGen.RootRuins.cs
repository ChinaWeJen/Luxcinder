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
        private const int MinimumRuinHallLength = 12;
        private const int RuinHallHeight = 5;
        private const int RuinRoomSidePadding = 7;

        private readonly record struct RootRuinChamber(RuinsSiteInfo Ruin, Point Entrance, int Direction, int Drop)
        {
            public int HallLength => Math.Max(MinimumRuinHallLength, Drop + 1);
            public int Reach => HallLength + Ruin.Width + 2 * RuinRoomSidePadding - 1;
            public int EndX => Entrance.X + Reach * Direction;
            public int CenterX => Entrance.X + (HallLength + RuinRoomSidePadding + Ruin.Width / 2) * Direction;
            public int FloorY => Entrance.Y + Drop;
            public Point RuinTopLeft => new(CenterX - Ruin.Width / 2, FloorY - Ruin.Height);

            public int GetFloorY(int step)
                => LerpInt(Entrance.Y, FloorY, Math.Min(1f, step / (float)(HallLength - 1)));

            public int GetCeilingY(int step, int x)
            {
                if (step < HallLength)
                    return GetFloorY(step) - RuinHallHeight;

                int taper = Math.Max(0, Math.Abs(x - CenterX) - Ruin.Width / 2 - 1);
                int variation = (int)MathF.Round(MathF.Sin(x * 0.58f));
                return FloorY - Ruin.Height - 4 + taper + variation;
            }
        }

        private static void PlaceRootCaveRuins(OlympusRangeRegion region, RootCaveLandmarks landmarks)
        {
            PlaceRootCaveRuin(region, landmarks.LeftTurn, -1, RuinsSiteId.FateEntrustedStatue);
            PlaceRootCaveRuin(region, landmarks.RightTurn, 1, RuinsSiteId.AncientRomanGate);
        }

        private static void PlaceRootCaveRuin(OlympusRangeRegion region, Point turn, int direction, RuinsSiteId siteId)
        {
            RuinsSiteInfo info = RuinsBuildingShared.GetInfo(siteId);
            var logger = ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger;

            if (!TryPlaceRootCaveRuin(region, turn, direction, info, -12, 16) &&
                !TryPlaceRootCaveRuin(region, turn, direction, info, 17, 42))
                logger.Warn($"[OlympusRange] No enclosed root chamber site for {siteId} near ({turn.X},{turn.Y}).");
        }

        private static bool TryPlaceRootCaveRuin(
            OlympusRangeRegion region, Point turn, int direction, RuinsSiteInfo info, int minFloorOffset, int maxFloorOffset)
        {
            // The outer bend stays fixed relative to the cave even when the mountain changes scale.
            for (int inward = 0; inward <= 72; inward += 2)
            {
                int joinX = turn.X - inward * direction;
                if (joinX < region.StartX + 4 || joinX > region.EndX - 4)
                    continue;

                for (int joinFloorY = turn.Y + minFloorOffset; joinFloorY <= turn.Y + maxFloorOffset; joinFloorY++)
                {
                    if (!HasRootRuinEntrance(joinX, joinFloorY))
                        continue;

                    for (int drop = 0; drop <= 28; drop += 4)
                    {
                        var chamber = new RootRuinChamber(info, new Point(joinX, joinFloorY), direction, drop);
                        if (chamber.EndX < region.StartX + 4 || chamber.EndX > region.EndX - 4 || !CanCarveRootRuin(chamber))
                            continue;

                        CarveRootRuin(chamber);
                        Point topLeft = chamber.RuinTopLeft;
                        var logger = ModContent.GetInstance<global::Luxcinder.Luxcinder>().Logger;
                        if (!RuinsBuildingPlacement.TryPlacePreparedSite(info.Id, topLeft))
                        {
                            logger.Warn($"[OlympusRange] Could not place {info.Id} in its prepared root chamber at {topLeft}.");
                            return false;
                        }

                        int left = Math.Min(joinX, chamber.EndX);
                        int right = Math.Max(joinX, chamber.EndX);
                        int top = Math.Min(topLeft.Y - 5, joinFloorY - RuinHallHeight);
                        int floorY = chamber.FloorY;
                        GenVars.structures.AddProtectedStructure(new Rectangle(left, top, right - left + 1, floorY - top + 2));
                        WorldGen.RangeFrame(left - 1, top - 2, right + 1, floorY + 2);
                        logger.Info($"[OlympusRange] Root ruin {info.Id}: topLeft=({topLeft.X},{topLeft.Y}), entrance=({joinX},{joinFloorY - 1}), floorY={floorY}.");
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool HasRootRuinEntrance(int x, int floorY)
        {
            if (!WorldGen.InWorld(x, floorY, 12) || !IsRootRuinRock(Main.tile[x, floorY]))
                return false;

            for (int y = floorY - 4; y < floorY; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.LiquidAmount != 0 || (tile.HasTile && Main.tileSolid[tile.TileType]) ||
                    !OlympusRangeCaveEcology.IsRootCaveWall(tile.WallType))
                    return false;
            }

            return true;
        }

        private static bool CanCarveRootRuin(RootRuinChamber chamber)
        {
            for (int step = 1; step <= chamber.Reach; step++)
            {
                int x = chamber.Entrance.X + step * chamber.Direction;
                bool insideRoom = step >= chamber.HallLength;
                int bottom = chamber.GetFloorY(step);
                int top = chamber.GetCeilingY(step, x);
                if (!WorldGen.InWorld(x, top - 2, 12) || !WorldGen.InWorld(x, bottom + 1, 12))
                    return false;

                if (insideRoom && (!IsRootRuinRock(Main.tile[x, top - 2]) ||
                    !IsRootRuinRock(Main.tile[x, top - 1]) || !IsRootRuinRock(Main.tile[x, bottom + 1])))
                    return false;

                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (tile.LiquidAmount != 0 ||
                        (tile.HasTile && IsProtectedRootCaveTile(tile.TileType) && !IsVanillaEcologyDecoration(tile.TileType)))
                        return false;

                    if (insideRoom && !IsRootRuinRock(tile))
                        return false;

                    if (step == chamber.Reach && !IsRootRuinRock(Main.tile[x + chamber.Direction, y]))
                        return false;
                }
            }

            return true;
        }

        private static void CarveRootRuin(RootRuinChamber chamber)
        {
            int centerX = chamber.CenterX;
            int halfWidth = chamber.Ruin.Width / 2;
            for (int step = 1; step <= chamber.Reach; step++)
            {
                int x = chamber.Entrance.X + step * chamber.Direction;
                bool insideRoom = step >= chamber.HallLength;
                int bottom = chamber.GetFloorY(step);
                int top = chamber.GetCeilingY(step, x);
                for (int y = top; y < bottom; y++)
                {
                    ClearTile(x, y);
                    Tile tile = Main.tile[x, y];
                    int offset = Math.Abs(x - centerX);
                    bool masonry = insideRoom && offset <= halfWidth + 3 &&
                        y >= top + 2 + (int)MathF.Abs(MathF.Sin(x * 0.54f) * 3f);
                    if (masonry)
                        tile.WallType = chamber.Direction < 0 ? WallID.StoneSlab : WallID.GrayBrick;
                    else if (insideRoom && chamber.Direction < 0 && offset >= halfWidth - 1 &&
                        y < top + 6 + (int)MathF.Round(MathF.Sin(x * 0.57f) * 2f))
                        tile.WallType = WallID.LivingWood;
                    else
                        tile.WallType = SelectRootCaveWall(x, y);
                    tile.WallColor = 0;
                    RootCaveCells.Add(new Point(x, y));
                }

                bool paved = insideRoom && Math.Abs(x - centerX) <= halfWidth + 1;
                SetTile(x, bottom, paved ? TileID.StoneSlab : TileID.Stone);
            }

            int torchOffset = halfWidth + 4;
            WorldGen.PlaceTile(centerX - torchOffset, chamber.FloorY - 1, TileID.Torches, mute: true);
            WorldGen.PlaceTile(centerX + torchOffset, chamber.FloorY - 1, TileID.Torches, mute: true);
        }

        private static bool IsRootRuinRock(Tile tile)
            => tile.HasTile && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType] &&
                !IsProtectedRootCaveTile(tile.TileType);
    }
}

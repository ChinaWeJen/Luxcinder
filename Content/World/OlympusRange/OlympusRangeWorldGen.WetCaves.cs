using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange
{
    public static partial class OlympusRangeWorldGen
    {
        private static readonly Point[] PoolEdges = { new(-1, 0), new(1, 0), new(0, 1) };

        private static void AddRootCavePool(RootCaveLayout layout, CaveRoom chamber, bool deep)
        {
            int shore = chamber.Floor.Y;
            int waterline = shore + 1;
            for (int x = chamber.Left; x <= chamber.Right; x++)
            {
                int offset = x - chamber.Floor.X;
                float across = offset / (float)chamber.HalfWidth;
                float crown = SmoothStep(1f - Math.Abs(across + 0.12f));
                int ceiling = shore - 7 - (int)MathF.Round((chamber.Height - 7) * crown +
                    1.6f * MathF.Sin(offset * 0.46f + (deep ? 0.8f : 2.1f)));

                // Keep the dry approaches as rock shelves, then deepen the bed toward one wall.
                int poolLeft = deep ? -9 : -5;
                int poolRight = deep ? 5 : 4;
                int bed = shore;
                if (offset >= poolLeft && offset <= poolRight)
                {
                    float bank = (offset - poolLeft + 1) / (float)(poolRight - poolLeft + 2);
                    float bowl = MathF.Sin(bank * MathHelper.Pi);
                    float dip = bowl * (deep ? 5.8f : 3.2f) + bowl * MathF.Sin(offset * 0.69f) * 0.85f;
                    bed += 1 + (int)MathF.Round(dip);
                }
                layout.AddColumn(x, ceiling, bed);
                for (int y = waterline; y < bed; y++)
                    layout.Water.Add(new Point(x, y));
            }
        }

        private static bool SealRootCavePools(RootCaveLayout layout)
        {
            foreach (Point water in layout.Water)
            {
                foreach (Point edge in PoolEdges)
                {
                    Point neighbor = water + edge;
                    if (layout.Water.Contains(neighbor))
                        continue;
                    if (layout.Air.Contains(neighbor))
                        return false;

                    // A neighbouring vanilla cave can leave the bank empty before the layout is written.
                    layout.Floor.Add(neighbor);
                }
            }
            return true;
        }

        private static void DressWetRootCave(RootCaveLayout layout, CaveRoom basin, CaveRoom crossing,
            CaveRoom statue, CaveRoom gate, Point eastTurn, CaveRoom cache)
        {
            GrowRootCaveCurtain(layout, basin.Floor + new Point(5, 0), -1, 12);
            GrowRootCaveCurtain(layout, basin.Floor + new Point(9, 0), -1, 8);
            GrowRootCaveCurtain(layout, crossing.Floor - new Point(8, 0), 1, 8);
            GrowRootCaveCurtain(layout, statue.Floor + new Point(statue.HalfWidth - 3, 0), 1, 9);
            GrowRootCaveCurtain(layout, eastTurn - new Point(7, 0), 1, 7);

            foreach (Point cell in layout.Air.OrderBy(cell => cell.X).ThenBy(cell => cell.Y))
            {
                Tile tile = Main.tile[cell.X, cell.Y];
                if (tile.HasTile || tile.LiquidAmount > 0 ||
                    (!OlympusRangeCaveEcology.IsRootCaveWall(tile.WallType) && tile.WallType != WallID.LivingWood))
                    continue;

                float basinMoisture = GetRootCaveMoisture(cell, basin.Floor, 34, 27);
                float crossingMoisture = GetRootCaveMoisture(cell, crossing.Floor, 22, 19);
                float eastMoisture = 0.52f * GetRootCaveMoisture(cell, eastTurn, 29, 20);
                float bank = 1.18f * Math.Max(basinMoisture, Math.Max(crossingMoisture, eastMoisture));
                float growth = MathF.Sin(cell.X * 0.22f + cell.Y * 0.089f) +
                    MathF.Sin(cell.X * 0.49f - cell.Y * 0.13f) * 0.43f + bank;
                bool nearRuin = InRootCaveHall(cell, statue) || InRootCaveHall(cell, gate);
                bool nearLandmark = nearRuin || InRootCaveHall(cell, cache);
                if (growth < 0.04f || (nearLandmark && growth < 0.66f))
                    continue;

                Point ground = new(cell.X, cell.Y + 1);
                if (!layout.Air.Contains(ground) && CanGreenRootCaveRock(Main.tile[ground.X, ground.Y]))
                {
                    bool canGrowPlants = !nearLandmark && growth > (basinMoisture > 0.34f ? 0.44f : 0.71f);
                    ushort moss = crossingMoisture > 0.36f ? TileID.BlueMoss : nearLandmark ? TileID.BrownMoss : TileID.GreenMoss;
                    SetTile(ground.X, ground.Y, canGrowPlants ? TileID.JungleGrass : moss);
                    if (canGrowPlants)
                        WorldGen.PlaceTile(cell.X, cell.Y, cell.X % 4 == 0 ? TileID.JunglePlants2 : TileID.JunglePlants,
                            mute: true);
                    continue;
                }

                if (nearLandmark || growth < 0.52f)
                    continue;

                Point roof = new(cell.X, cell.Y - 1);
                if (layout.Air.Contains(roof) || !CanGreenRootCaveRock(Main.tile[roof.X, roof.Y]))
                {
                    if (bank > 0.28f)
                    {
                        PaintRootCaveRockface(layout, new Point(cell.X - 1, cell.Y), crossingMoisture);
                        PaintRootCaveRockface(layout, new Point(cell.X + 1, cell.Y), crossingMoisture);
                    }
                    continue;
                }

                int reach = 0;
                bool thickCurtain = basinMoisture > 0.44f || tile.WallType == WallID.LivingWood;
                int limit = thickCurtain ? 14 : 8;
                for (int y = cell.Y; y < cell.Y + limit; y++)
                {
                    var tip = new Point(cell.X, y);
                    if (!layout.Air.Contains(tip) || Main.tile[cell.X, y].HasTile || Main.tile[cell.X, y].LiquidAmount > 0)
                        break;
                    reach++;
                }
                if (reach < 4 || (crossingMoisture > 0.44f && cell.X >= crossing.Floor.X - 1))
                    continue;

                SetTile(roof.X, roof.Y, TileID.JungleGrass);
                float tassel = 0.62f + 0.38f * MathF.Sin(cell.X * 0.93f);
                int vineLength = Math.Min(reach - 2, 2 + (int)MathF.Round(growth * (thickCurtain ? 3.9f : 2f) * tassel));
                for (int length = 0; length < vineLength; length++)
                {
                    int y = cell.Y + length;
                    WorldGen.PlaceTile(cell.X, y, TileID.JungleVines, mute: true);
                }
            }

            PlacePoolRootLedge(layout, basin, -10, -4, -1);
            PlacePoolRootLedge(layout, crossing, -6, -2, 0);
            PlantRootCaveWaterline(layout, basin, -7, reeds: true);
            PlantRootCaveWaterline(layout, basin, 2, reeds: false);
            PlantRootCaveWaterline(layout, crossing, 2, reeds: false);
            WorldGen.RangeFrame(layout.Air.Min(cell => cell.X) - 2, layout.Air.Min(cell => cell.Y) - 2,
                layout.Air.Max(cell => cell.X) + 2, layout.Floor.Max(cell => cell.Y) + 2);
        }

        private static void GrowRootCaveCurtain(RootCaveLayout layout, Point nearFloor, int lean, int length)
        {
            int x = nearFloor.X;
            int ceiling = nearFloor.Y - 2;
            while (ceiling > nearFloor.Y - 31 && layout.Air.Contains(new Point(x, ceiling - 1)))
                ceiling--;
            if (!layout.Air.Contains(new Point(x, ceiling)) ||
                !CanGreenRootCaveRock(Main.tile[x, ceiling - 1]))
                return;

            for (int step = 0; step < length; step++)
            {
                int drift = (int)MathF.Round(lean * MathF.Pow(step / (float)length, 1.45f) * 5f);
                int y = ceiling + step;
                if (!TrySetRootCaveRootWall(layout, new Point(x + drift, y)))
                    break;

                if (step < length / 2)
                    TrySetRootCaveRootWall(layout, new Point(x + drift - lean, y));
                if (step >= 3 && step < length - 2)
                    TrySetRootCaveRootWall(layout, new Point(x + drift + lean * (1 + (step - 3) / 2), y));
            }
        }

        private static bool TrySetRootCaveRootWall(RootCaveLayout layout, Point cell)
        {
            if (!layout.Air.Contains(cell))
                return false;

            Tile tile = Main.tile[cell.X, cell.Y];
            if (!OlympusRangeCaveEcology.IsRootCaveWall(tile.WallType) && tile.WallType != WallID.LivingWood)
                return false;
            tile.WallType = WallID.LivingWood;
            return true;
        }

        private static void PaintRootCaveRockface(RootCaveLayout layout, Point cell, float crossingMoisture)
        {
            if (!layout.Air.Contains(cell) && CanGreenRootCaveRock(Main.tile[cell.X, cell.Y]))
                SetTile(cell.X, cell.Y, crossingMoisture > 0.33f ? TileID.BlueMoss : TileID.GreenMoss);
        }

        private static void PlantRootCaveWaterline(RootCaveLayout layout, CaveRoom pool, int offset, bool reeds)
        {
            int x = pool.Floor.X + offset;
            int surface = pool.Floor.Y + 1;
            int bed = surface;
            while (layout.Water.Contains(new Point(x, bed)))
                bed++;

            if (bed - surface < 3 || !CanGreenRootCaveRock(Main.tile[x, bed]) ||
                Main.tile[x, surface].HasTile || Main.tile[x, surface - 1].HasTile)
                return;

            // Terraria anchors cattails to grass and accepts jungle grass for floating leaves.
            SetTile(x, bed, reeds ? TileID.Grass : TileID.JungleGrass);
            Tile water = Main.tile[x, surface];
            water.WallType = WallID.GrassUnsafe;
            if (!reeds)
            {
                WorldGen.PlaceLilyPad(x, surface);
                return;
            }

            Point baseSegment = WorldGen.PlaceCatTail(x, surface);
            if (baseSegment.Y < 0)
                return;

            for (int attempt = 0; attempt < bed - surface + 7; attempt++)
            {
                Tile exposedTip = Main.tile[x, surface - 2];
                if (exposedTip.HasTile)
                    break;

                WorldGen.GrowCatTail(x, baseSegment.Y);
            }
        }

        private static void PlacePoolRootLedge(RootCaveLayout layout, CaveRoom chamber, int bank, int first, int last)
        {
            int y = chamber.Floor.Y - 1;
            int center = chamber.Floor.X;
            for (int offset = bank; offset <= last; offset++)
            {
                float arch = SmoothStep(Utils.GetLerpValue(bank, first, offset, clamped: true));
                int rootY = y + (int)MathF.Round((1f - arch) * 3f) + (offset == last ? 0 : 1);
                int x = center + offset;
                for (int thickness = 0; thickness < (offset <= first ? 2 : 1); thickness++)
                {
                    if (!layout.Air.Contains(new Point(x, rootY + thickness)))
                        continue;

                    Tile root = Main.tile[x, rootY + thickness];
                    root.WallType = WallID.LivingWood;
                }
            }

            for (int x = chamber.Floor.X + first; x <= chamber.Floor.X + last; x++)
            {
                if (!layout.Air.Contains(new Point(x, y)) || Main.tile[x, y].HasTile)
                    continue;

                WorldGen.PlaceTile(x, y, TileID.Platforms, mute: true, style: 3);
                Tile tile = Main.tile[x, y];
                if (tile.HasTile && tile.TileType == TileID.Platforms)
                    tile.TileColor = PaintID.BrownPaint;
            }
        }

        private static bool InRootCaveHall(Point cell, CaveRoom room)
            => cell.X >= room.Left && cell.X <= room.Right &&
                cell.Y >= room.Floor.Y - room.Height - 2 && cell.Y < room.Floor.Y;

        private static bool CanGreenRootCaveRock(Tile tile)
            => tile.HasTile && !tile.IsActuated && tile.TileType is TileID.Stone or TileID.Dirt or
                TileID.Grass or TileID.ClayBlock or TileID.Mud or TileID.JungleGrass;

        private static float GetRootCaveMoisture(Point cell, Point source, int width, int height)
            => Math.Max(0f, 1f - Math.Abs(cell.X - source.X) / (float)width - Math.Abs(cell.Y - source.Y) / (float)height);
    }
}

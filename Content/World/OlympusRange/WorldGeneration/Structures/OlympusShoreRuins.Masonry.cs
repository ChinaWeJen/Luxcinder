using Terraria.Enums;
using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

internal static partial class OlympusShoreRuins
{
    private sealed partial class HarborPlan
    {
        internal void EastTerrace(int left, int[] ground, int reference)
        {
            int hall = reference - 17, quay = reference - 3;
            int start = ground[0] == 0 ? hall : Math.Clamp(ground[0], hall - 7, hall + 7);
            int end = ground[^1] == 0 ? quay : Math.Clamp(ground[^1], quay - 4, Math.Min(quay + 4, water - 1));
            int[] road = LevelRoad(EastWidth, [
                new(0, start), new(7, hall), new(43, hall), new(52, reference - 14),
                new(84, reference - 14), new(109, reference - 9), new(129, reference - 5),
                new(139, quay), new(145, quay), new(149, end)]);

            for (int i = 0; i < road.Length; i++)
            {
                int x = left + i, y = road[i], natural = ground[i];
                floor.Add(x, y);
                int clearance = i is >= 7 and <= 140 ? 39 : Headroom;
                int top = Math.Max(6, natural == 0 ? y - clearance : Math.Min(natural - Headroom, y - clearance));
                gradedShore.Add(new(x, top, 1, y - top));

                Stone(x, y, TileID.StoneSlab, RoadSlope(road, i));
                int bottom = natural == 0 ? y + 8 : Math.Max(y + 3, natural + 1);
                for (int yy = y + 1; yy <= bottom; yy++)
                    Stone(x, yy, yy == y + 3 ? TileID.StoneSlab : Brick(x, yy));
            }
        }

        internal bool Terrace(int left, int[] ground, int[] road, bool breakwater = false)
        {
            if (!breakwater && (road[0] != ground[0] || road[^1] > water - 1)) return false;
            for (int i = 0; i < road.Length; i++)
            {
                int x = left + i, y = road[i];
                if ((!breakwater && ground[i] > y + 18) || ground[i] < y - 16) return false;
                floor.Add(x, y);
                // Clear the road corridor and the cut above it where it climbs into the native shelf.
                for (int yy = Math.Min(y, ground[i]) - Headroom; yy < y; yy++)
                    excavation.Add(new(x, yy));

                Stone(x, y, TileID.StoneSlab, RoadSlope(road, i));
                int bottom = Math.Max(y + 3, Math.Min(y + 16, ground[i] + 2));
                for (int yy = y + 1; yy <= bottom; yy++)
                    Stone(x, yy, yy == y + 3 ? TileID.StoneSlab : Brick(x, yy));
            }
            return true;
        }

        private static SlopeType RoadSlope(int[] road, int i)
        {
            if (i > 0 && road[i - 1] > road[i]) return SlopeType.SlopeDownLeft;
            if (i < road.Length - 1 && road[i + 1] > road[i]) return SlopeType.SlopeDownRight;
            return SlopeType.Solid;
        }

        internal void Hall(int left, int right, int rise, bool broken)
        {
            int baseY = LowestFloor(left, right);
            int top = HighestFloor(left, right) - rise;
            int half = (right - left) / 2;
            for (int x = left; x <= right; x++)
            {
                int dx = x - left;
                int fall = broken && dx > half ? (dx - half) / 3 + 3 : 0;
                int roof = top + fall + Math.Min(4, Math.Abs(dx - half) / 4);
                int opening = (dx - 2) % 10;
                for (int y = roof; y < floor[x]; y++)
                {
                    if (opening is >= 2 and <= 6 && y >= top + 7 && y < floor[x] - 3) continue;
                    if (y < roof + 3 && (dx < 2 || broken && dx >= half && dx % 9 < 3)) continue;
                    Wall(x, y, y % 4 == 0 ? WallID.GrayBrick : WallID.StoneSlab);
                }
                if (!broken || dx < half - 2 || dx % 7 >= 4)
                    Stone(x, roof + 2, TileID.StoneSlab, dx % 9 == 1 ? SlopeType.SlopeDownRight : SlopeType.Solid);
            }
            for (int x = left + 2; x <= right - 3; x += 10)
                Column(x, 3, top + 4 + (broken ? (x - left) % 8 : 3), broken);
            for (int x = left + 2; x < right - 2; x++)
                if ((x - left) % 13 >= 4 && baseY - 7 < floor[x] - Headroom)
                    Stone(x, baseY - 7, TileID.StoneSlab, half: x % 4 == 0);
        }

        internal void Colonnade(int left, int right, int rise)
        {
            int top = HighestFloor(left, right) - rise;
            for (int x = left; x <= right - 2; x += 7)
            {
                int crown = top + (x - left) % 5;
                Column(x, 3, crown, true);
                for (int xx = x; xx < Math.Min(x + 6, right); xx++)
                {
                    int length = 3 + (xx - x) % 3;
                    for (int yy = crown - 2; yy < crown + length; yy++)
                        Wall(xx, yy, WallID.GrayBrick);
                    if (xx - x < 4) Stone(xx, crown - 2, TileID.StoneSlab, half: xx % 7 == 0);
                }
            }
        }

        internal void Gate(int left, int right, int rise, int breach, int shift)
        {
            int center = (left + right) / 2;
            int spring = HighestFloor(left, right) - 12;
            int radius = (right - left) / 2 - 6;
            int lift = rise - 12;
            int top = spring - lift - 4;
            for (int x = left; x <= right; x++)
            {
                int dx = x - center;
                int wornTop = top + Math.Abs(dx) / 6 + (dx > shift ? 2 : 0);
                if (Math.Abs(dx - shift) < breach) wornTop += 10 - Math.Abs(dx - shift);
                for (int y = wornTop; y < floor[x]; y++)
                {
                    float u = dx / (float)radius;
                    float v = Math.Max(0, spring - y) / (float)lift;
                    float distance = u * u + v * v;
                    if (distance < 1f) continue;
                    bool facing = distance < 1.42f && y <= spring + 1;
                    if (facing)
                    {
                        SlopeType slope = y < spring && distance > 1.26f && Grain(x, y) < 44
                            ? dx > 0 ? SlopeType.SlopeDownRight : SlopeType.SlopeDownLeft : SlopeType.Solid;
                        Stone(x, y, (Math.Abs(dx) + y) % 7 == 0 ? TileID.MarbleBlock : TileID.StoneSlab, slope);
                    }
                    else if (y == wornTop && y < spring - 3 && Grain(x, y) >= 60)
                        Stone(x, y, TileID.GrayBrick, half: Grain(x, y) < 125);
                    else
                        Wall(x, y, y % 5 == 0 || y >= spring ? WallID.GrayBrick : WallID.StoneSlab);
                }
            }
            Column(left + 1, 4, spring - 4, true);
            Column(right - 4, 4, spring - 6, true);
            for (int x = left; x < left + 6; x++) Stone(x, spring, TileID.StoneSlab);
            for (int x = right - 5; x <= right; x++) Stone(x, spring, TileID.StoneSlab);
        }

        internal void ThreePeaks(int left, int right)
        {
            string[] relief = [
                "..........M............",
                ".........MMM...........",
                "...M....MM.MM....M.....",
                "..MMM..MM...MM..MMM....",
                ".MM.MM.MM...MM.MM.MM...",
                "MM...MMM.....MMM...MM..",
                ".......................",
                "B..BB..BB..BB..BB..BB..",
                ".BB..BB..BB..BB..BB...."
            ];
            int top = HighestFloor(left, right) - 13;
            for (int x = left; x <= right; x++)
            {
                int index = (x - left) * (relief[0].Length - 1) / (right - left);
                for (int y = top; y < floor[x]; y++)
                {
                    int row = y - top - 2;
                    char glyph = row >= 0 && row < relief.Length ? relief[row][index] : '.';
                    if (glyph == '.' && (x == left || x == right) && y < top + 4) continue;
                    Wall(x, y, glyph == 'M' ? WallID.MarbleBlock : glyph == 'B' || y >= top + 11
                        ? WallID.GrayBrick : WallID.StoneSlab);
                }
                if (x != left && x != right && index is not (5 or 6 or 19))
                    Stone(x, top, TileID.StoneSlab, half: index is 4 or 7 or 18 or 20);
            }
        }

        internal void BrokenColumn(int x, int height) => Column(x, 2, floor[x] - height, true);

        private void Column(int x, int width, int top, bool broken)
        {
            for (int i = 0; i < width; i++)
            {
                int xx = x + i;
                int bottom = floor[xx];
                int start = top + (broken ? i % 3 : 0);
                for (int y = start; y < bottom; y++)
                {
                    if (y >= bottom - Headroom)
                    {
                        Wall(xx, y, i % 2 == 0 ? WallID.GrayBrick : WallID.StoneSlab);
                        continue;
                    }
                    ushort rock = y == start || (y - top) % 6 == 4 ? TileID.StoneSlab
                        : i == 1 ? TileID.MarbleBlock : Brick(xx, y);
                    Stone(xx, y, rock, half: broken && i == 1 && y == start);
                }
                for (int y = bottom - 2; y < bottom; y++) Wall(xx, y, WallID.StoneSlab);
            }
        }

        internal void Quay(int left, int right)
        {
            for (int x = left; x <= right; x++)
            {
                int footing = FindGround(x, water, water + 90);
                int surface = floor[x];
                int bottom = footing == 0 ? water + 22 : Math.Min(footing + 2, water + 25);
                for (int y = surface + 1; y <= bottom; y++)
                {
                    int archX = (x - left) % 12 - 6;
                    int archRoof = water + 5 + Math.Abs(archX) / 2;
                    if (y >= archRoof && Math.Abs(archX) <= 4 && y < footing)
                    {
                        blocks.Remove(new(x, y));
                        Wall(x, y, WallID.StoneSlab);
                    }
                    else Stone(x, y, y == archRoof - 1 || y == surface + 3 ? TileID.StoneSlab : Brick(x, y));
                }
            }
        }

        internal void Beacon(int left, int right)
        {
            int top = HighestFloor(left, right) - 31;
            int rung = top + 13;
            for (int x = left; x <= right; x++)
            {
                int offset = x - left;
                int crown = top + (offset < 3 ? 7 : offset > 14 ? 4 : offset % 3);
                for (int y = crown; y < floor[x]; y++)
                {
                    bool window = offset is > 4 and < 15 && (y >= rung - 8 && y < rung || y >= rung + 3);
                    if (window) continue;
                    Wall(x, y, y % 4 == 0 ? WallID.GrayBrick : WallID.StoneSlab);
                    if (y < floor[x] - Headroom && (offset <= 2 || offset >= 17 || y == rung || y == rung + 8 || y == crown + 1))
                        Stone(x, y, y == rung || y == crown + 1 ? TileID.StoneSlab : Brick(x, y), half: y == crown + 1 && x % 3 == 1);
                }
            }
            Column(left + 1, 2, top + 7, true);
            Column(right - 2, 2, top + 9, true);
            lamps.Add(new(left + 10, rung - 1));
            lamps.Add(new(left + 12, floor[left + 12] - 1));
        }

        internal void CollapsedBridge(int landing, int last, int deck)
        {
            // Ships approach over these collapsed spans. Even the highest wreckage stays below the keel.
            BridgePier(landing - 73, 9, water + 16);
            BridgePier(landing - 50, 8, water + 6);
            BridgePier(landing - 25, 10, water + 11);
            BridgePier(landing - 7, 8, water + 7);
            SunkenArch(landing - 46, landing - 21, water + 8, 5);
            SunkenArch(landing - 22, landing - 4, water + 9, 4, breach: 7);
            BridgeRubble(landing - 63, 11, 6);
            BridgeRubble(landing - 34, 14, 8);
            BridgeRubble(landing - 16, 12, 5);

            for (int x = landing; x <= last; x++)
            {
                floor.Add(x, deck);
                for (int y = deck - Headroom; y < deck; y++) excavation.Add(new(x, y));
                Stone(x, deck, TileID.StoneSlab);
                int bed = FindGround(x, water - 4, water + 80);
                int bottom = bed == 0 ? water + 35 : bed + 1;
                int arch = (x - landing + 1) % 15 - 7;
                bool opening = Math.Abs(arch) <= 5 && x > landing + 3 && x < last - 2;
                int crown = deck + 4 + arch * arch / 7;
                for (int y = deck + 1; y <= bottom; y++)
                {
                    if (opening && y >= crown && y < bed) continue;
                    bool edging = y == deck + 2 || opening && y == crown - 1;
                    Stone(x, y, edging ? TileID.StoneSlab : Brick(x, y));
                }
                if ((x - landing) % 11 is 2 or 3)
                    Wall(x, deck - 1, WallID.GrayBrick);
            }
            lamps.Add(new(landing + 3, deck - 1));
        }

        private void BridgePier(int center, int width, int crown)
        {
            for (int dx = -width / 2; dx <= width / 2; dx++)
            {
                int x = center + dx;
                int edge = Math.Abs(dx);
                int top = crown + edge / 2 + Grain(x, crown) % 4;
                int bed = FindGround(x, top, water + 116);
                if (bed == 0) continue;
                for (int y = top; y <= bed; y++)
                {
                    if (edge == width / 2 && y > top + 2 && y < bed - 3) continue;
                    ushort rock = y == top || y == top + 4 || y == bed - 2 ? TileID.StoneSlab : Brick(x, y);
                    Stone(x, y, rock, half: y == top && dx % 2 == 0);
                }
            }
        }

        private void SunkenArch(int left, int right, int crown, int rise, int breach = 0)
        {
            int span = right - left, center = (left + right) / 2;
            for (int x = left; x <= right; x++)
            {
                float u = (2 * (x - left) - span) / (float)span;
                int arch = crown + (int)MathF.Round(rise * (1 - MathF.Sqrt(1 - u * u)));
                if (breach > 0 && Math.Abs(x - center) < breach / 2 + Grain(x, crown) % 2) continue;
                int thickness = 2 + (Math.Abs(x - center) > span / 3 ? 2 : 0);
                for (int y = arch; y < arch + thickness; y++)
                    Stone(x, y, y == arch + thickness - 1 ? TileID.StoneSlab : Brick(x, y),
                        half: y == arch && Grain(x, y) < 44);
            }
        }

        private void BridgeRubble(int left, int width, int height)
        {
            for (int dx = 0; dx < width; dx++)
            {
                int x = left + dx;
                int bed = FindGround(x, water + 7, water + 116);
                if (bed == 0) continue;
                int top = Math.Max(water + 6, bed - Math.Min(dx, width - 1 - dx) * height / (width / 2) + Grain(x, bed) % 3);
                for (int y = top; y <= bed; y++)
                    Stone(x, y, y == top ? TileID.StoneSlab : Brick(x, y), half: y == top && dx % 3 == 0);
            }
        }

        internal void SubmergedFootings(int from, int to)
        {
            for (int x = from; x <= to; x++)
            {
                int y = FindGround(x, water + 4, water + 25);
                if (y == 0 || y < water + 5 || !Wet(x, y - 1)) continue;
                int fragment = (x - from) % 11;
                if (fragment >= 7) continue;
                Stone(x, y, Brick(x, y));
                if (fragment is 0 or 1 or 5 or 6)
                    Stone(x, y - 1, TileID.StoneSlab, half: fragment % 2 == 0);
            }
        }

        internal void Sign(int x, string key)
        {
            x = Enumerable.Range(x - 4, 9)
                .Where(left => floor.TryGetValue(left, out int row) && floor.TryGetValue(left + 1, out int next) && row == next)
                .OrderBy(left => Math.Abs(x - left)).FirstOrDefault(x);
            int y = floor[x];
            Stone(x, y, TileID.StoneSlab);
            Stone(x + 1, y, TileID.StoneSlab);
            signs.Add((new(x, y), key));
        }

        private ushort Brick(int x, int y) => Grain(x / 2, y) < (y >= water - 3 ? 42 : 17)
            ? TileID.BrownMossBrick : TileID.GrayBrick;

        private int HighestFloor(int left, int right) => Enumerable.Range(left, right - left + 1).Min(x => floor[x]);

        private int LowestFloor(int left, int right) => Enumerable.Range(left, right - left + 1).Max(x => floor[x]);
    }
}

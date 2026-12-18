using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Luxcinder.Content.Tiles.Building.StoryRuins;

namespace Luxcinder.Content.World.OlympusRange
{
    public static partial class OlympusRangeWorldGen
    {
        private readonly record struct RootCaveLandmarks(Point LeftMouth, Point RightMouth, Point LeftTurn, Point RightTurn);

        private static float GetEastRidgeShoulder(float ascent)
        {
            if (ascent <= 0.37f)
                return 0.28f * SmoothStep(ascent / 0.37f);
            if (ascent <= 0.64f)
                return MathHelper.Lerp(0.28f, 0.39f, (ascent - 0.37f) / 0.27f);

            return MathHelper.Lerp(0.39f, 1f, SmoothStep((ascent - 0.64f) / 0.36f));
        }

        private static void GetSanctuaryIslandColumn(TempleProfile profile, int x, out int top, out int bottom)
        {
            int offset = x - profile.CenterX;
            float t = offset / (float)profile.IslandHalfWidth;
            int courtHalfWidth = SpeechlessSeaRuins.TileWidth / 2 + (profile.SnowCovered ? 14 : 5);
            float shoulder = Utils.GetLerpValue(courtHalfWidth, profile.IslandHalfWidth - 2, Math.Abs(offset), true);
            float slope = offset > 0 ? 8f : 3f;
            top = profile.PlateauTopY + (int)MathF.Round(slope * SmoothStep(shoulder) +
                MathF.Sin(offset * 0.29f) * shoulder * (offset > 0 ? 0.7f : 1.6f));

            float ledge = Math.Max(0f, 1f - Math.Abs(t + 0.19f) / 0.83f);
            float spur = Math.Max(0f, 1f - Math.Abs(t - 0.36f) / 0.46f);
            float rib = 0.94f + 0.12f * MathF.Sin(offset * 0.20f) + 0.06f * MathF.Sin(offset * 0.66f);
            float thickness = Math.Max(MathF.Pow(ledge, 0.68f), MathF.Pow(spur, 0.76f) * 0.69f);
            bottom = Math.Min(profile.Bounds.Bottom, top + 2 + (int)MathF.Round(profile.IslandHeight * 1.7f * thickness * rib));
        }

        private static ushort GetSanctuaryIslandTile(TempleProfile profile, int x, int y, int top, int bottom)
        {
            int depth = y - top;
            if (profile.SnowCovered)
            {
                int offset = x - profile.CenterX;
                float drift = MathF.Sin(offset * 0.105f) + 0.6f * MathF.Sin(offset * 0.23f);
                int snowDepth = Math.Clamp(4 + (int)MathF.Round(drift * 1.5f), 2, 6);
                if (depth == 0 || depth < snowDepth && bottom - y >= 2)
                    return TileID.SnowBlock;
                if (depth <= snowDepth + 3 && bottom - y >= 2 && drift > 0.15f)
                    return TileID.IceBlock;
            }
            else
            {
                if (depth == 0 && bottom - top > 3)
                    return TileID.Grass;
                if (depth <= 2 && bottom - top > 5)
                    return TileID.Dirt;
            }

            float seam = MathF.Sin((x - profile.CenterX) * 0.17f + y * 0.39f);
            float eroded = MathF.Sin(x * 0.092f - y * 0.11f);
            return depth >= 4 && seam > 0.74f && eroded > 0.2f ? TileID.GrayBrick : TileID.Stone;
        }

        private static void DressRootCaveMouth(Point mouth, int direction)
        {
            for (int offset = -10; offset <= 10; offset++)
            {
                int x = mouth.X + offset;
                for (int y = mouth.Y - 6; y <= mouth.Y + 6; y++)
                {
                    if (!WorldGen.InWorld(x, y, 12))
                        continue;

                    Tile tile = Main.tile[x, y];
                    if (tile.HasTile || tile.LiquidAmount != 0 || tile.WallType != WallID.None)
                        continue;

                    bool leftRoot = direction < 0 && offset * offset + (y - mouth.Y + 1) * (y - mouth.Y + 1) <= 70 &&
                        Math.Abs(offset) >= 3 && y >= mouth.Y - 3 + (int)(MathF.Sin(offset * 0.8f) * 2f);
                    bool rightMasonry = direction > 0 && Math.Abs(offset) is >= 5 and <= 8 &&
                        y >= mouth.Y - 6 + Math.Abs(offset - 2) / 3;
                    if (leftRoot)
                        tile.WallType = WallID.LivingWood;
                    if (rightMasonry)
                        tile.WallType = WallID.StoneSlab;
                }
            }

            int approachX = mouth.X - direction * 10;
            if (TryFindSurfaceY(approachX, mouth.Y - 8, mouth.Y + 9, out int ground) &&
                !Main.tile[approachX, ground - 1].HasTile)
            {
                WorldGen.PlaceTile(approachX, ground - 1, TileID.Torches, mute: true);
            }

            WorldGen.RangeFrame(mouth.X - 11, mouth.Y - 8, mouth.X + 11, mouth.Y + 8);
        }
    }
}

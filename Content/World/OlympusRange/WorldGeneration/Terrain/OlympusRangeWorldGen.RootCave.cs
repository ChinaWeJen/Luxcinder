using System;
using System.Collections.Generic;
using Luxcinder;
using Luxcinder.Configs;
using Luxcinder.Content.Items.Mission.One;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.StoryRuins;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.Utilities;
using Terraria.WorldBuilding;
namespace Luxcinder.Content.World.OlympusRange
{
    public static partial class OlympusRangeWorldGen
    {
        private static void OpenRootCaveEntrance(int centerX, int surfaceY)
        {
            const int HalfWidth = 9;
            const int ClearHeight = 12;
            const int MaximumClearDepth = 4;
            int left = ClampInt(centerX - HalfWidth, 10, Main.maxTilesX - 10);
            int right = ClampInt(centerX + HalfWidth, 10, Main.maxTilesX - 10);
            int top = ClampInt(surfaceY - ClearHeight, 10, Main.maxTilesY - 10);

            for (int x = left; x <= right; x++)
            {
                float horizontalT = Math.Abs(x - centerX) / (float)HalfWidth;
                float arch = 1f - MathF.Pow(horizontalT, 1.55f);
                float irregularity = MathF.Sin(x * 1.37f + surfaceY * 0.19f) * 0.42f;
                int clearDepth = Math.Max(
                    0,
                    (int)MathF.Round(arch * MaximumClearDepth + irregularity));
                int bottom = ClampInt(surfaceY + clearDepth, top, Main.maxTilesY - 10);

                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    tile.WallType = WallID.None;
                    tile.WallColor = 0;
                }
            }

            WorldGen.RangeFrame(left - 1, top - 1, right + 1, surfaceY + MaximumClearDepth + 1);
        }

        private static void UpdateRootCaveBounds()
        {
            if (RootCaveCells.Count == 0)
                return;

            int left = Main.maxTilesX;
            int right = 0;
            int top = Main.maxTilesY;
            int bottom = 0;
            foreach (Point point in RootCaveCells)
            {
                left = Math.Min(left, point.X);
                right = Math.Max(right, point.X);
                top = Math.Min(top, point.Y);
                bottom = Math.Max(bottom, point.Y);
            }

            OlympusRangeWorldSystem.SetRootCaveBounds(left, right, top, bottom);
        }

        private static ushort SelectRootCaveWall(int x, int y)
        {
            float patchNoise = MathF.Sin(x * 0.091f + y * 0.037f) +
                MathF.Sin(x * 0.029f - y * 0.083f) * 0.72f;
            bool upperCave = y < Main.worldSurface + 95f;
            if (upperCave)
            {
                if (patchNoise > 0.78f)
                    return WallID.GrassUnsafe;
                if (patchNoise > -0.62f)
                    return WallID.DirtUnsafe;

                return WallID.CaveUnsafe;
            }

            if (patchNoise > 1.18f)
                return WallID.DirtUnsafe;
            if (patchNoise > 0.08f)
                return WallID.Cave2Unsafe;

            return WallID.CaveUnsafe;
        }

        private static bool TryPlaceRootCaveChest(Point candidate, bool notNearOtherChests)
        {
            int chestIndex = WorldGen.PlaceChest(
                candidate.X,
                candidate.Y - 1,
                TileID.Containers,
                notNearOtherChests,
                style: 0);
            if (chestIndex < 0 || chestIndex >= Main.maxChests || Main.chest[chestIndex] == null)
                return false;

            FillRootCaveChest(Main.chest[chestIndex]);
            return true;
        }

        private static void FillRootCaveChest(Chest chest)
        {
            OlympusRootCaveDepthBand depthBand = OlympusRangeCaveEcology.ClassifyDepth(chest.y,
                _context.CaveTop, _context.CaveBottom);

            int slot = 0;
            AddChestItem(chest, ref slot, ItemID.Rope, WorldGen.genRand.Next(28, 61));
            AddChestItem(chest, ref slot, ItemID.Torch, WorldGen.genRand.Next(14, 33));
            AddChestItem(chest, ref slot, ItemID.LesserHealingPotion, WorldGen.genRand.Next(2, 6));

            if (depthBand != OlympusRootCaveDepthBand.Upper)
                AddChestItem(chest, ref slot, ItemID.Glowstick, WorldGen.genRand.Next(12, 29));

            if (WorldGen.genRand.NextFloat() < 0.78f)
                AddChestItem(chest, ref slot, ItemID.RecallPotion, WorldGen.genRand.Next(1, 4));
            float utilityPotionChance = depthBand switch
            {
                OlympusRootCaveDepthBand.Upper => 0.52f,
                OlympusRootCaveDepthBand.Middle => 0.68f,
                _ => 0.82f
            };
            if (WorldGen.genRand.NextFloat() < utilityPotionChance)
            {
                int[] utilityPotions =
                {
                    ItemID.ShinePotion,
                    ItemID.MiningPotion,
                    ItemID.SpelunkerPotion,
                    ItemID.HunterPotion
                };
                AddChestItem(
                    chest,
                    ref slot,
                    utilityPotions[WorldGen.genRand.Next(utilityPotions.Length)],
                    WorldGen.genRand.Next(1, 3));
            }
            if (WorldGen.genRand.NextFloat() < 0.42f)
                AddChestItem(chest, ref slot, ItemID.Bomb, WorldGen.genRand.Next(2, 6));

            int silverCoins = depthBand switch
            {
                OlympusRootCaveDepthBand.Upper => WorldGen.genRand.Next(9, 31),
                OlympusRootCaveDepthBand.Middle => WorldGen.genRand.Next(18, 46),
                _ => WorldGen.genRand.Next(28, 61)
            };
            AddChestItem(chest, ref slot, ItemID.SilverCoin, silverCoins);

            if (depthBand == OlympusRootCaveDepthBand.Deep)
            {
                AddChestItem(chest, ref slot, ItemID.GoldCoin, WorldGen.genRand.Next(1, 3));
                if (WorldGen.genRand.NextFloat() < 0.28f)
                    AddChestItem(chest, ref slot, ItemID.Dynamite, 1);
            }

            float accessoryChance = depthBand switch
            {
                OlympusRootCaveDepthBand.Upper => 0.24f,
                OlympusRootCaveDepthBand.Middle => 0.34f,
                _ => 0.44f
            };
            if (WorldGen.genRand.NextFloat() < accessoryChance)
            {
                int[] accessories =
                {
                    ItemID.Aglet,
                    ItemID.Radar,
                    ItemID.ClimbingClaws,
                    ItemID.ShoeSpikes,
                    ItemID.BandofRegeneration
                };
                AddChestItem(
                    chest,
                    ref slot,
                    accessories[WorldGen.genRand.Next(accessories.Length)],
                    1);
            }
        }

        private static void AddChestItem(Chest chest, ref int slot, int itemType, int stack)
        {
            if (chest == null || slot < 0 || slot >= Chest.maxItems || itemType <= ItemID.None || stack <= 0)
                return;

            chest.item[slot].SetDefaults(itemType);
            chest.item[slot].stack = stack;
            slot++;
        }

        private static bool IsProtectedRootCaveTile(ushort tileType)
        {
            return IsFrameImportant(tileType) ||
                IsDungeonTile(tileType);
        }
    }
}

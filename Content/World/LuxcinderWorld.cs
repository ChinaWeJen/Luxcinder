using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent.Generation;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;
using Terraria.WorldBuilding;
using Luxcinder.Content.Tiles.Building;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Tiles.Building.DimLightSanctuary;
using Luxcinder.Content.World.OlympusRange;

namespace Luxcinder
{
    public class LuxcinderWorld : ModSystem
    {
        private const string JungleChestsPassName = "Jungle Chests";
        private const int MinimumJungleChestBufferCapacity = 100;
        private const int JungleChestBufferMargin = 32;
        private const int VanillaLargeWorldWidth = 8_400;

        private static int AshPortalRuinsWidth => AncientDeepLightPortalShared.Width;
        private static int AshPortalRuinsHeight => AncientDeepLightPortalShared.Height;

        public static long luxWorldTicks = 0;
        private const int TicksPerDay = 86400;

        public static int GetWorldGameDays()
            => luxWorldTicks <= 0 ? 1 : (int)(luxWorldTicks / TicksPerDay) + 1;

        public static bool downedFrostBitingWorm = false;
        public static bool downedEndDemon = false;
        public static bool downedFleshSacrificedFang = false;
        public static bool downedGoddessDimLight = false;
        public static bool downedLightEclipseEye = false;
        public static bool downedNightmareCore = false;
        public static bool downedNightmaresNucleus = false;
        public static bool downedSolarChariot = false;
        public static bool downedAquariusMirus = false;
        public static bool deepLightTowerPlaced = false;
        public static bool dimLightSanctuaryPlaced = false;
        public static bool dimLightSanctuaryHasAnchor = false;
        public static int dimLightSanctuaryAnchorTileX = 0;
        public static int dimLightSanctuaryAnchorTileY = 0;

        public static bool raniaHelpBookEncyclopediaTurnedIn = false;
        public static bool raniaHelpBookScienceTechTurnedIn = false;
        public static bool raniaHelpBookSurvivalGuideTurnedIn = false;
        public static bool raniaPhase1FollowupSeen = false;
        public static bool raniyaGuideHandbookIssued = false;
        public static bool raniaSummonDebugActivated = false;
        public static bool ancientDeepLightPortalActivated = false;
        public static bool raniaArrived = false;
        public static bool ancientDeepLightPortalFirstContactSeen = false;
        public static bool ancientDeepLightPortalHasTopLeft = false;
        public static int ancientDeepLightPortalTopLeftX = 0;
        public static int ancientDeepLightPortalTopLeftY = 0;
        public static bool portalRepaired = false;
        public static bool strangeStoneDefeated = false;
        public static bool raniaArrivalPending = false;

        public override void ClearWorld()
        {
            // World generation saves these flags before LoadWorldData runs.
            luxWorldTicks = 0;
            downedFrostBitingWorm = false;
            downedEndDemon = false;
            downedFleshSacrificedFang = false;
            downedGoddessDimLight = false;
            downedLightEclipseEye = false;
            downedNightmareCore = false;
            downedNightmaresNucleus = false;
            downedSolarChariot = false;
            downedAquariusMirus = false;
            deepLightTowerPlaced = false;
            dimLightSanctuaryPlaced = false;
            dimLightSanctuaryHasAnchor = false;
            dimLightSanctuaryAnchorTileX = 0;
            dimLightSanctuaryAnchorTileY = 0;
            raniaHelpBookEncyclopediaTurnedIn = false;
            raniaHelpBookScienceTechTurnedIn = false;
            raniaHelpBookSurvivalGuideTurnedIn = false;
            raniaPhase1FollowupSeen = false;
            raniyaGuideHandbookIssued = false;
            raniaSummonDebugActivated = false;
            ancientDeepLightPortalActivated = false;
            raniaArrived = false;
            raniaArrivalPending = false;
            ancientDeepLightPortalFirstContactSeen = false;
            ancientDeepLightPortalHasTopLeft = false;
            ancientDeepLightPortalTopLeftX = 0;
            ancientDeepLightPortalTopLeftY = 0;
            portalRepaired = false;
            strangeStoneDefeated = false;
            OlympusRangeWorldGen.Reset();
            _scannedAncientDeepLightPortal = false;
            _scannedDimLightSanctuary = false;
            global::Luxcinder.Content.NPCs.TownNPCs.Rania.RaniaShimmerPurificationCondition.ClearShimmerTicks();
        }

        public override void OnWorldUnload() => ClearWorld();

        private static bool _scannedDimLightSanctuary;
        private static bool _scannedAncientDeepLightPortal;

        public override void PostUpdateWorld()
        {

            if (Main.netMode != NetmodeID.MultiplayerClient)
                luxWorldTicks++;

            if (!_scannedDimLightSanctuary && Main.netMode != NetmodeID.MultiplayerClient)
            {
                _scannedDimLightSanctuary = true;
                dimLightSanctuaryPlaced = ScanWorldForTile(ModContent.TileType<DimLightSanctuary>());
                if (dimLightSanctuaryPlaced)
                {
                    RebuildDimLightSanctuaryAnchor();
                }
                else
                {
                    dimLightSanctuaryHasAnchor = false;
                    dimLightSanctuaryAnchorTileX = 0;
                    dimLightSanctuaryAnchorTileY = 0;
                }
            }
            if (!_scannedAncientDeepLightPortal && Main.netMode != NetmodeID.MultiplayerClient)
            {
                _scannedAncientDeepLightPortal = true;
                RecoverAncientDeepLightPortalAnchor();
            }
        }

        public override void SaveWorldData(TagCompound tag)
        {
            tag["luxWorldTicks"] = luxWorldTicks;

            if (downedFrostBitingWorm)
                tag["downedFrostBitingWorm"] = true;
            if (downedEndDemon)
                tag["downedEndDemon"] = true;
            if (downedFleshSacrificedFang)
                tag["downedFleshSacrificedFang"] = true;
            if (downedGoddessDimLight)
                tag["downedGoddessDimLight"] = true;
            if (downedLightEclipseEye)
                tag["downedLightEclipseEye"] = true;
            if (downedNightmareCore)
                tag["downedNightmareCore"] = true;
            if (downedNightmaresNucleus)
                tag["downedNightmaresNucleus"] = true;
            if (downedSolarChariot)
                tag["downedSolarChariot"] = true;
            if (downedAquariusMirus)
                tag["downedAquariusMirus"] = true;
            if (deepLightTowerPlaced)
                tag["deepLightTowerPlaced"] = true;
            if (dimLightSanctuaryPlaced)
                tag["dimLightSanctuaryPlaced"] = true;
            if (dimLightSanctuaryHasAnchor)
            {
                tag["dimLightSanctuaryAnchorTileX"] = dimLightSanctuaryAnchorTileX;
                tag["dimLightSanctuaryAnchorTileY"] = dimLightSanctuaryAnchorTileY;
            }
            if (portalRepaired)
                tag["portalRepaired"] = true;
            if (strangeStoneDefeated)
                tag["strangeStoneDefeated"] = true;
            if (ancientDeepLightPortalFirstContactSeen)
                tag["ancientDeepLightPortalFirstContactSeen"] = true;
            if (raniaSummonDebugActivated)
                tag["raniaSummonDebugActivated"] = true;
            if (ancientDeepLightPortalActivated)
                tag["ancientDeepLightPortalActivated"] = true;
            if (raniaArrived)
                tag["raniaArrived"] = true;
            if (raniaArrivalPending)
                tag["raniaArrivalPending"] = true;
            if (ancientDeepLightPortalHasTopLeft)
            {
                tag["ancientDeepLightPortalTopLeftX"] = ancientDeepLightPortalTopLeftX;
                tag["ancientDeepLightPortalTopLeftY"] = ancientDeepLightPortalTopLeftY;
            }
            if (raniaHelpBookEncyclopediaTurnedIn)
                tag["raniaHelpBookEncyclopediaTurnedIn"] = true;
            if (raniaHelpBookScienceTechTurnedIn)
                tag["raniaHelpBookScienceTechTurnedIn"] = true;
            if (raniaHelpBookSurvivalGuideTurnedIn)
                tag["raniaHelpBookSurvivalGuideTurnedIn"] = true;
            if (raniaPhase1FollowupSeen)
                tag["raniaPhase1FollowupSeen"] = true;
            if (raniyaGuideHandbookIssued)
                tag["raniyaGuideHandbookIssued"] = true;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            luxWorldTicks = tag.ContainsKey("luxWorldTicks") ? tag.Get<long>("luxWorldTicks") : 0L;
            downedFrostBitingWorm = tag.ContainsKey("downedFrostBitingWorm");
            downedEndDemon = tag.ContainsKey("downedEndDemon");
            downedFleshSacrificedFang = tag.ContainsKey("downedFleshSacrificedFang");
            downedGoddessDimLight = tag.ContainsKey("downedGoddessDimLight");
            downedLightEclipseEye = tag.ContainsKey("downedLightEclipseEye");
            downedNightmareCore = tag.ContainsKey("downedNightmareCore");
            downedNightmaresNucleus = tag.ContainsKey("downedNightmaresNucleus");
            downedSolarChariot = tag.ContainsKey("downedSolarChariot");
            downedAquariusMirus = tag.ContainsKey("downedAquariusMirus");
            deepLightTowerPlaced = tag.ContainsKey("deepLightTowerPlaced");
            dimLightSanctuaryPlaced = tag.ContainsKey("dimLightSanctuaryPlaced");
            dimLightSanctuaryHasAnchor =
                dimLightSanctuaryPlaced &&
                tag.ContainsKey("dimLightSanctuaryAnchorTileX") &&
                tag.ContainsKey("dimLightSanctuaryAnchorTileY");
            dimLightSanctuaryAnchorTileX = dimLightSanctuaryHasAnchor ? tag.GetInt("dimLightSanctuaryAnchorTileX") : 0;
            dimLightSanctuaryAnchorTileY = dimLightSanctuaryHasAnchor ? tag.GetInt("dimLightSanctuaryAnchorTileY") : 0;
            portalRepaired = tag.ContainsKey("portalRepaired");
            strangeStoneDefeated = tag.ContainsKey("strangeStoneDefeated");
            raniaSummonDebugActivated = tag.ContainsKey("raniaSummonDebugActivated");
            ancientDeepLightPortalActivated = tag.ContainsKey("ancientDeepLightPortalActivated");
            raniaArrived = tag.ContainsKey("raniaArrived") || raniaSummonDebugActivated || ancientDeepLightPortalActivated;
            raniaArrivalPending = !raniaArrived && tag.ContainsKey("raniaArrivalPending");
            ancientDeepLightPortalFirstContactSeen = tag.ContainsKey("ancientDeepLightPortalFirstContactSeen") || strangeStoneDefeated;
            ancientDeepLightPortalHasTopLeft =
                tag.ContainsKey("ancientDeepLightPortalTopLeftX") &&
                tag.ContainsKey("ancientDeepLightPortalTopLeftY");
            ancientDeepLightPortalTopLeftX = ancientDeepLightPortalHasTopLeft ? tag.GetInt("ancientDeepLightPortalTopLeftX") : 0;
            ancientDeepLightPortalTopLeftY = ancientDeepLightPortalHasTopLeft ? tag.GetInt("ancientDeepLightPortalTopLeftY") : 0;
            raniaHelpBookEncyclopediaTurnedIn = tag.ContainsKey("raniaHelpBookEncyclopediaTurnedIn");
            raniaHelpBookScienceTechTurnedIn = tag.ContainsKey("raniaHelpBookScienceTechTurnedIn");
            raniaHelpBookSurvivalGuideTurnedIn = tag.ContainsKey("raniaHelpBookSurvivalGuideTurnedIn");
            raniaPhase1FollowupSeen = tag.ContainsKey("raniaPhase1FollowupSeen");
            raniyaGuideHandbookIssued = tag.ContainsKey("raniyaGuideHandbookIssued");
            NormalizeAncientPortalStoryState();
        }

        public override void NetSend(BinaryWriter writer)
        {
            BitsByte flags = new BitsByte();
            flags[0] = downedFrostBitingWorm;
            flags[1] = downedEndDemon;
            flags[2] = downedFleshSacrificedFang;
            flags[3] = downedGoddessDimLight;
            flags[4] = downedLightEclipseEye;
            flags[5] = downedNightmareCore;
            flags[6] = downedSolarChariot;
            flags[7] = deepLightTowerPlaced;
            writer.Write(flags);

            BitsByte flags2 = new BitsByte();
            flags2[0] = portalRepaired;
            flags2[1] = strangeStoneDefeated;
            flags2[2] = raniaHelpBookEncyclopediaTurnedIn;
            flags2[3] = raniaHelpBookScienceTechTurnedIn;
            flags2[4] = raniaHelpBookSurvivalGuideTurnedIn;
            flags2[5] = dimLightSanctuaryPlaced;
            flags2[6] = raniaSummonDebugActivated;
            flags2[7] = ancientDeepLightPortalActivated;
            writer.Write(flags2);

            writer.Write(luxWorldTicks);

            writer.Write(dimLightSanctuaryHasAnchor);
            writer.Write(dimLightSanctuaryAnchorTileX);
            writer.Write(dimLightSanctuaryAnchorTileY);

            writer.Write(ancientDeepLightPortalHasTopLeft);
            if (ancientDeepLightPortalHasTopLeft)
            {
                writer.Write(ancientDeepLightPortalTopLeftX);
                writer.Write(ancientDeepLightPortalTopLeftY);
            }

            BitsByte flags3 = new BitsByte();
            flags3[0] = downedNightmaresNucleus;
            flags3[1] = raniaArrived;
            flags3[2] = ancientDeepLightPortalFirstContactSeen;
            flags3[3] = raniaPhase1FollowupSeen;
            flags3[4] = raniyaGuideHandbookIssued;
            flags3[5] = raniaArrivalPending;
            flags3[6] = downedAquariusMirus;
            writer.Write(flags3);

            Mod.Logger.Debug(
                $"[WorldSync] Sent LuxcinderWorld snapshot " +
                $"(portal={ancientDeepLightPortalActivated}, repaired={portalRepaired}, " +
                $"scorpion={strangeStoneDefeated}, portalAnchor={ancientDeepLightPortalHasTopLeft}).");
        }

        public override void NetReceive(BinaryReader reader)
        {
            BitsByte flags = reader.ReadByte();
            downedFrostBitingWorm = flags[0];
            downedEndDemon = flags[1];
            downedFleshSacrificedFang = flags[2];
            downedGoddessDimLight = flags[3];
            downedLightEclipseEye = flags[4];
            downedNightmareCore = flags[5];
            downedSolarChariot = flags[6];
            deepLightTowerPlaced = flags[7];

            BitsByte flags2 = reader.ReadByte();
            portalRepaired = flags2[0];
            strangeStoneDefeated = flags2[1];
            raniaHelpBookEncyclopediaTurnedIn = flags2[2];
            raniaHelpBookScienceTechTurnedIn = flags2[3];
            raniaHelpBookSurvivalGuideTurnedIn = flags2[4];
            dimLightSanctuaryPlaced = flags2[5];
            raniaSummonDebugActivated = flags2[6];
            ancientDeepLightPortalActivated = flags2[7];

            luxWorldTicks = reader.ReadInt64();

            if (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                dimLightSanctuaryHasAnchor = reader.ReadBoolean();
                dimLightSanctuaryAnchorTileX = reader.ReadInt32();
                dimLightSanctuaryAnchorTileY = reader.ReadInt32();
            }
            else
            {
                dimLightSanctuaryHasAnchor = false;
                dimLightSanctuaryAnchorTileX = 0;
                dimLightSanctuaryAnchorTileY = 0;
            }

            if (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                ancientDeepLightPortalHasTopLeft = reader.ReadBoolean();
                if (ancientDeepLightPortalHasTopLeft)
                {
                    ancientDeepLightPortalTopLeftX = reader.ReadInt32();
                    ancientDeepLightPortalTopLeftY = reader.ReadInt32();
                }
                else
                {
                    ancientDeepLightPortalTopLeftX = 0;
                    ancientDeepLightPortalTopLeftY = 0;
                }
            }
            else
            {
                ancientDeepLightPortalHasTopLeft = false;
                ancientDeepLightPortalTopLeftX = 0;
                ancientDeepLightPortalTopLeftY = 0;
            }

            if (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                BitsByte flags3 = reader.ReadByte();
                downedNightmaresNucleus = flags3[0];
                raniaArrived = flags3[1];
                ancientDeepLightPortalFirstContactSeen = flags3[2];
                raniaPhase1FollowupSeen = flags3[3];
                raniyaGuideHandbookIssued = flags3[4];
                raniaArrivalPending = flags3[5];
                downedAquariusMirus = flags3[6];
            }
            else
            {
                downedNightmaresNucleus = false;
                raniaArrived = raniaSummonDebugActivated;
                ancientDeepLightPortalFirstContactSeen = strangeStoneDefeated;
                raniaPhase1FollowupSeen = false;
                raniyaGuideHandbookIssued = false;
                raniaArrivalPending = false;
                downedAquariusMirus = false;
            }

            NormalizeAncientPortalStoryState();

            Mod.Logger.Debug(
                $"[WorldSync] Received LuxcinderWorld snapshot " +
                $"(portal={ancientDeepLightPortalActivated}, repaired={portalRepaired}, " +
                $"scorpion={strangeStoneDefeated}, portalAnchor={ancientDeepLightPortalHasTopLeft}).");
        }

        private static void NormalizeAncientPortalStoryState()
        {

            if (strangeStoneDefeated || portalRepaired)
                ancientDeepLightPortalFirstContactSeen = true;

            if (raniaSummonDebugActivated || ancientDeepLightPortalActivated || raniaArrived)
            {
                ancientDeepLightPortalFirstContactSeen = true;
                portalRepaired = true;
                ancientDeepLightPortalActivated = true;
                raniaArrived = true;
            }
        }

        public static bool TryGetDimLightSanctuaryAnchorTile(out int tileX, out int tileY)
        {
            tileX = 0;
            tileY = 0;

            if (!dimLightSanctuaryPlaced || !dimLightSanctuaryHasAnchor)
                return false;

            if (!IsTileCoordinateSane(dimLightSanctuaryAnchorTileX, dimLightSanctuaryAnchorTileY))
                return false;

            tileX = dimLightSanctuaryAnchorTileX;
            tileY = dimLightSanctuaryAnchorTileY;
            return true;
        }

        internal static void NotifyDimLightSanctuaryPlacedAt(int i, int j)
        {
            if (i < 0 || j < 0 || i >= Main.maxTilesX || j >= Main.maxTilesY)
                return;

            Tile t = Main.tile[i, j];
            if (t == null || !t.HasTile)
                return;

            int sanctuaryType = ModContent.TileType<DimLightSanctuary>();
            if (sanctuaryType <= 0 || t.TileType != sanctuaryType)
                return;

            if (!TryGetDimLightSanctuaryTopLeftFromAnyTile(i, j, t, out int topLeftX, out int topLeftY))
                return;

            dimLightSanctuaryPlaced = true;
            ConsiderDimLightSanctuaryAnchorTopLeft(topLeftX, topLeftY);

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        internal static void RebuildDimLightSanctuaryAnchor()
        {
            dimLightSanctuaryHasAnchor = false;
            dimLightSanctuaryAnchorTileX = 0;
            dimLightSanctuaryAnchorTileY = 0;

            if (!dimLightSanctuaryPlaced)
                return;

            int sanctuaryType = ModContent.TileType<DimLightSanctuary>();
            if (sanctuaryType <= 0)
                return;

            try
            {
                for (int x = 0; x < Main.maxTilesX; x++)
                {
                    for (int y = 0; y < Main.maxTilesY; y++)
                    {
                        Tile t = Main.tile[x, y];
                        if (t == null || !t.HasTile || t.TileType != sanctuaryType)
                            continue;

                        if (!TryGetDimLightSanctuaryLocalCoords(t, out int localX, out int localY))
                            continue;

                        if (localX != 0 || localY != 0)
                            continue;

                        ConsiderDimLightSanctuaryAnchorTopLeft(x, y);
                    }
                }
            }
            catch
            {

            }
        }

        private static void ConsiderDimLightSanctuaryAnchorTopLeft(int topLeftX, int topLeftY)
        {
            const int TileWidth = 34;
            const int TileHeight = 26;

            int anchorX = topLeftX + (TileWidth / 2);
            int anchorY = topLeftY + (TileHeight - 1);
            if (!IsTileCoordinateSane(anchorX, anchorY))
                return;

            if (!dimLightSanctuaryHasAnchor)
            {
                dimLightSanctuaryHasAnchor = true;
                dimLightSanctuaryAnchorTileX = anchorX;
                dimLightSanctuaryAnchorTileY = anchorY;
                return;
            }

            long cand = Dist2(anchorX, anchorY, Main.spawnTileX, Main.spawnTileY);
            long cur = Dist2(dimLightSanctuaryAnchorTileX, dimLightSanctuaryAnchorTileY, Main.spawnTileX, Main.spawnTileY);
            if (cand < cur)
            {
                dimLightSanctuaryAnchorTileX = anchorX;
                dimLightSanctuaryAnchorTileY = anchorY;
            }
        }

        private static bool TryGetDimLightSanctuaryTopLeftFromAnyTile(int i, int j, Tile tile, out int topLeftX, out int topLeftY)
        {
            topLeftX = 0;
            topLeftY = 0;

            if (!TryGetDimLightSanctuaryLocalCoords(tile, out int localX, out int localY))
                return false;

            topLeftX = i - localX;
            topLeftY = j - localY;
            return true;
        }

        private static bool TryGetDimLightSanctuaryLocalCoords(Tile tile, out int localX, out int localY)
        {
            const int TileWidth = 34;
            const int TileHeight = 26;
            const int TileFrameStridePixels = 18;
            const int AnimationFrameHeightPixels = TileHeight * TileFrameStridePixels;

            localX = tile.TileFrameX / TileFrameStridePixels;

            int frameY = tile.TileFrameY;
            if (AnimationFrameHeightPixels > 0)
                frameY %= AnimationFrameHeightPixels;

            localY = frameY / TileFrameStridePixels;

            if (localX < 0 || localX >= TileWidth || localY < 0 || localY >= TileHeight)
                return false;

            return true;
        }

        private static long Dist2(int ax, int ay, int bx, int by)
        {
            long dx = ax - bx;
            long dy = ay - by;
            return dx * dx + dy * dy;
        }

        private static bool IsTileCoordinateSane(int tileX, int tileY)
        {
            if (tileX <= 10 || tileX >= Main.maxTilesX - 10)
                return false;
            if (tileY <= 10 || tileY >= Main.maxTilesY - 10)
                return false;
            return true;
        }

        public override void ModifyWorldGenTasks(List<GenPass> tasks, ref double totalWeight)
        {
            WrapVanillaJungleChestsPass(tasks);

        }

        private void WrapVanillaJungleChestsPass(List<GenPass> tasks)
        {
            int passIndex = FindWorldGenIndex(tasks, JungleChestsPassName);
            if (passIndex < 0)
            {
                Mod.Logger.Warn($"[WorldGenCompatibility] Vanilla pass '{JungleChestsPassName}' was not found; compatibility guard was not installed.");
                return;
            }

            GenPass originalPass = tasks[passIndex];
            if (!originalPass.Enabled)
                return;

            tasks[passIndex] = new PassLegacy(
                originalPass.Name,
                (progress, configuration) => RunVanillaJungleChestsPass(originalPass, progress, configuration),
                originalPass.Weight);
        }

        private void RunVanillaJungleChestsPass(
            GenPass originalPass,
            GenerationProgress progress,
            GameConfiguration configuration)
        {
            RepairVanillaJungleChestState();

            try
            {
                originalPass.Apply(progress, configuration);
            }
            catch (IndexOutOfRangeException exception)
            {
                Mod.Logger.Error(
                    $"[WorldGenCompatibility] Vanilla pass '{JungleChestsPassName}' exceeded an array boundary and was stopped so world generation can continue. " +
                    $"Some jungle shrines may be missing. {DescribeVanillaJungleChestState()}",
                    exception);
            }
        }

        private void RepairVanillaJungleChestState()
        {
            if (GenVars.numJChests < 0 || GenVars.numJChests > 100_000)
            {
                Mod.Logger.Warn(
                    $"[WorldGenCompatibility] Reset invalid GenVars.numJChests value {GenVars.numJChests} before '{JungleChestsPassName}'.");
                GenVars.numJChests = 0;
            }

            int widthCapacity = Main.maxTilesX > VanillaLargeWorldWidth
                ? Main.maxTilesX / 100 + JungleChestBufferMargin
                : MinimumJungleChestBufferCapacity;
            int requiredCapacity = Math.Max(
                MinimumJungleChestBufferCapacity,
                Math.Max(widthCapacity, GenVars.numJChests + JungleChestBufferMargin));

            int oldXCapacity = GenVars.JChestX?.Length ?? 0;
            int oldYCapacity = GenVars.JChestY?.Length ?? 0;
            if (oldXCapacity < requiredCapacity)
                Array.Resize(ref GenVars.JChestX, requiredCapacity);
            if (oldYCapacity < requiredCapacity)
                Array.Resize(ref GenVars.JChestY, requiredCapacity);

            if (oldXCapacity < requiredCapacity || oldYCapacity < requiredCapacity)
            {
                Mod.Logger.Warn(
                    $"[WorldGenCompatibility] Resized jungle chest buffers from X={oldXCapacity}, Y={oldYCapacity} " +
                    $"to {requiredCapacity} before '{JungleChestsPassName}'.");
            }

            int tileCount = TileLoader.TileCount;
            int oldTorchCapacity = TileID.Sets.Torch?.Length ?? 0;
            if (oldTorchCapacity < tileCount)
            {
                Array.Resize(ref TileID.Sets.Torch, tileCount);
                Mod.Logger.Warn(
                    $"[WorldGenCompatibility] Resized TileID.Sets.Torch from {oldTorchCapacity} to {tileCount} " +
                    $"before '{JungleChestsPassName}'.");
            }

            Mod.Logger.Debug($"[WorldGenCompatibility] Entering '{JungleChestsPassName}'. {DescribeVanillaJungleChestState()}");
        }

        private static string DescribeVanillaJungleChestState()
        {
            return
                $"World={Main.maxTilesX}x{Main.maxTilesY}, " +
                $"JChests={GenVars.numJChests}, " +
                $"JChestX={GenVars.JChestX?.Length ?? 0}, " +
                $"JChestY={GenVars.JChestY?.Length ?? 0}, " +
                $"TorchSet={TileID.Sets.Torch?.Length ?? 0}, " +
                $"TileCount={TileLoader.TileCount}.";
        }

        private static int FindWorldGenIndex(List<GenPass> tasks, params string[] names)
        {
            for (int i = 0; i < names.Length; i++)
            {
                int index = tasks.FindIndex(genpass => genpass.Name.Equals(names[i]));
                if (index != -1)
                    return index;
            }

            return -1;
        }

        private static int FindLastWorldGenIndex(List<GenPass> tasks, params string[] names)
        {
            int lastIndex = -1;
            for (int i = 0; i < names.Length; i++)
            {
                int index = tasks.FindLastIndex(genpass => genpass.Name.Equals(names[i]));
                if (index > lastIndex)
                    lastIndex = index;
            }

            return lastIndex;
        }

        private void GenerateAshPortalRuins(GenerationProgress progress, GameConfiguration configuration)
        {
            progress.Message = "Generating AncientDeepLightPortal_Broken...";

            int spawnX = Main.spawnTileX;
            int spawnY = Main.spawnTileY;

            const int MinDistance = 100;
            const int MaxDistance = 300;

            const int MaxAttempts = 400;

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {

                int direction = WorldGen.genRand.NextBool() ? 1 : -1;
                int distance = WorldGen.genRand.Next(MinDistance, MaxDistance + 1);
                int targetX = spawnX + (distance * direction);

                if (targetX < AshPortalRuinsWidth + 40 || targetX > Main.maxTilesX - AshPortalRuinsWidth - 40)
                    continue;

                if (!TryFindSurfaceY(targetX, out int surfaceY))
                    continue;

                if (!IsSuitablePlainsSurface(targetX, surfaceY, spawnY))
                    continue;

                if (!CanPlaceRuins(targetX, surfaceY))
                    continue;

                PlaceAshPortalRuins(targetX, surfaceY);
                return;
            }
        }

        private static bool ScanWorldForTile(int tileType)
        {
            if (tileType <= 0)
                return false;

            try
            {
                for (int x = 0; x < Main.maxTilesX; x++)
                {
                    for (int y = 0; y < Main.maxTilesY; y++)
                    {
                        Tile t = Main.tile[x, y];
                        if (t != null && t.HasTile && t.TileType == tileType)
                            return true;
                    }
                }
            }
            catch
            {

            }

            return false;
        }

        public static bool TryGetAncientDeepLightPortalTopLeft(out int tileX, out int tileY)
        {
            if (!ancientDeepLightPortalHasTopLeft)
            {
                tileX = 0;
                tileY = 0;
                return false;
            }

            tileX = ancientDeepLightPortalTopLeftX;
            tileY = ancientDeepLightPortalTopLeftY;
            return true;
        }

        internal static void MarkRaniaArrivalPending()
        {
            if (raniaArrivalPending)
                return;

            raniaArrivalPending = true;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        internal static void ClearRaniaArrivalPending()
        {
            if (!raniaArrivalPending)
                return;

            raniaArrivalPending = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        internal static bool IsRaniaArrivalPending => raniaArrivalPending && !raniaArrived;

        private static void RecoverAncientDeepLightPortalAnchor()
        {
            bool validAnchor = TryGetAncientDeepLightPortalTopLeft(out int x, out int y) &&
                TryGetAncientDeepLightPortalRepairState(x, y, out _);
            if (!validAnchor)
            {
                ancientDeepLightPortalHasTopLeft = TryScanAncientDeepLightPortalTopLeft(out Point topLeft);
                ancientDeepLightPortalTopLeftX = x = topLeft.X;
                ancientDeepLightPortalTopLeftY = y = topLeft.Y;
            }

            if (ancientDeepLightPortalHasTopLeft && TryGetAncientDeepLightPortalRepairState(x, y, out bool repaired))
            {
                bool repairChanged = !ancientDeepLightPortalActivated && !raniaArrived && portalRepaired != repaired;
                if (repairChanged)
                {
                    portalRepaired = repaired;
                    NormalizeAncientPortalStoryState();
                }

                if ((!validAnchor || repairChanged) && Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.WorldData);
            }
        }

        internal static bool TryGetAncientDeepLightPortalRepairState(int x, int y, out bool repaired)
        {
            repaired = false;
            if (!WorldGen.InWorld(x, y))
                return false;

            Tile tile = Main.tile[x, y];
            int tileType = tile.TileType;
            if (!tile.HasTile || (tileType != AncientDeepLightPortalShared.RepairedTileType && tileType != AncientDeepLightPortalShared.BrokenTileType) ||
                !IsAncientDeepLightPortalTopLeft(x, y, tileType))
                return false;

            repaired = tileType == AncientDeepLightPortalShared.RepairedTileType;
            return true;
        }

        private static bool TryScanAncientDeepLightPortalTopLeft(out Point topLeft)
        {
            topLeft = default;
            int repairedType = AncientDeepLightPortalShared.RepairedTileType;
            int brokenType = AncientDeepLightPortalShared.BrokenTileType;
            bool hasOlympus = OlympusRangeWorldSystem.TryGetRegion(out int startX, out int endX);
            Point? brokenSite = null;
            bool ambiguousBrokenSite = false;

            for (int x = 0; x < Main.maxTilesX; x++)
            {
                bool searchBroken = hasOlympus && !ambiguousBrokenSite && x >= startX &&
                    x + AncientDeepLightPortalShared.Width - 1 <= endX;
                for (int y = 0; y < Main.maxTilesY; y++)
                {
                    Tile tile = Main.tile[x, y];
                    if (!tile.HasTile)
                        continue;

                    if (tile.TileType == repairedType && IsAncientDeepLightPortalTopLeft(x, y, repairedType))
                    {
                        topLeft = new Point(x, y);
                        return true;
                    }

                    // Placed portal items share the same tile type as generated ruins.
                    if (searchBroken && !ambiguousBrokenSite && tile.TileType == brokenType &&
                        IsAncientDeepLightPortalTopLeft(x, y, brokenType))
                    {
                        ambiguousBrokenSite = brokenSite.HasValue;
                        brokenSite = new Point(x, y);
                    }
                }
            }

            if (!brokenSite.HasValue || ambiguousBrokenSite)
                return false;

            topLeft = brokenSite.Value;
            return true;
        }

        private static bool IsAncientDeepLightPortalTopLeft(int x, int y, int tileType)
        {
            if (!AncientDeepLightPortalShared.TryGetTopLeft(x, y, tileType, out Point topLeft) ||
                topLeft.X != x || topLeft.Y != y)
                return false;

            int right = x + AncientDeepLightPortalShared.Width - 1;
            int bottom = y + AncientDeepLightPortalShared.Height - 1;
            return AncientDeepLightPortalShared.TryGetTopLeft(right, bottom, tileType, out Point farCorner) &&
                farCorner == topLeft;
        }

        private static bool TryFindSurfaceY(int x, out int surfaceY)
        {
            surfaceY = -1;

            const int StartScanY = 50;
            int endY = (int)Main.worldSurface;

            if (endY <= StartScanY + 5)
                endY = StartScanY + 5;

            for (int y = StartScanY; y < endY; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile != null && tile.HasTile && Main.tileSolid[tile.TileType])
                {

                    if (y - 1 <= 0)
                        continue;

                    Tile above = Main.tile[x, y - 1];
                    bool aboveIsSolid = above != null && above.HasTile && Main.tileSolid[above.TileType];
                    if (!aboveIsSolid)
                    {
                        surfaceY = y;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool IsSuitablePlainsSurface(int centerX, int centerSurfaceY, int spawnSurfaceY)
        {

            const int HeightRangeFromSpawn = 22;
            const int FlatnessMaxDelta = 8;
            const int SampleStep = 4;
            const int Margin = 10;

            const int CaveCheckDepth = 14;
            const int CaveMinSolidCount = 10;

            if (centerSurfaceY < spawnSurfaceY - HeightRangeFromSpawn)
                return false;
            if (centerSurfaceY > spawnSurfaceY + HeightRangeFromSpawn)
                return false;

            int halfW = AshPortalRuinsWidth / 2;
            int left = centerX - halfW - Margin;
            int right = centerX + halfW + Margin;

            if (left < 10 || right >= Main.maxTilesX - 10)
                return false;

            int minY = int.MaxValue;
            int maxY = int.MinValue;

            for (int x = left; x <= right; x += SampleStep)
            {
                if (!TryFindSurfaceY(x, out int sy))
                    return false;

                minY = sy < minY ? sy : minY;
                maxY = sy > maxY ? sy : maxY;

                int solid = 0;
                for (int y = sy + 1; y <= sy + CaveCheckDepth && y < Main.maxTilesY; y++)
                {
                    Tile t = Main.tile[x, y];
                    if (t != null && t.HasTile && Main.tileSolid[t.TileType])
                        solid++;
                }

                if (solid < CaveMinSolidCount)
                    return false;
            }

            if (maxY - minY > FlatnessMaxDelta)
                return false;

            return true;
        }

        private bool CanPlaceRuins(int x, int y)
        {
            int left = x - AshPortalRuinsWidth / 2;
            int top = y - AshPortalRuinsHeight;

            int solidCount = 0;
            for (int i = left; i < left + AshPortalRuinsWidth; i++)
            {
                for (int j = top; j < y; j++)
                {
                    if (i < 0 || i >= Main.maxTilesX || j < 0 || j >= Main.maxTilesY)
                        return false;

                    Tile tile = Main.tile[i, j];
                    if (tile.HasTile && Main.tileSolid[tile.TileType])
                        solidCount++;
                }
            }

            int totalTiles = AshPortalRuinsWidth * AshPortalRuinsHeight;
            return solidCount < totalTiles / 4;
        }

        private void PlaceAshPortalRuins(int x, int y)
        {

            int left = x - AshPortalRuinsWidth / 2;
            int top = y - AshPortalRuinsHeight;

            for (int i = left; i < left + AshPortalRuinsWidth; i++)
            {
                for (int j = top; j < y; j++)
                {
                    if (i >= 0 && i < Main.maxTilesX && j >= 0 && j < Main.maxTilesY)
                    {
                        WorldGen.KillTile(i, j, false, false, true);
                    }
                }
            }

            FillSlabs(left - 5, y, AshPortalRuinsWidth + 10, 2);

            int placeY = y - 1;
            int tileType = ModContent.TileType<AncientDeepLightPortal_Broken>();

            WorldGen.PlaceObject(x, placeY, tileType);
        }

        private void FillSlabs(int startX, int startY, int width, int height)
        {
            for (int i = startX; i < startX + width; i++)
            {
                for (int j = startY; j < startY + height; j++)
                {
                    if (i >= 0 && i < Main.maxTilesX && j >= 0 && j < Main.maxTilesY)
                    {
                        var tile = Main.tile[i, j];
                        tile.TileType = TileID.StoneSlab;
                        tile.HasTile = true;
                        tile.Slope = SlopeType.Solid;
                        tile.IsHalfBlock = false;
                    }
                }
            }
        }
    }
}

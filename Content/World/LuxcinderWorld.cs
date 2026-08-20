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

        // World age (ticks since world created; persisted & world-shared). 1 in-game day = 86400 ticks (24 minutes).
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
        public static bool deepLightTowerPlaced = false;
        public static bool dimLightSanctuaryPlaced = false;
        public static bool dimLightSanctuaryHasAnchor = false;
        public static int dimLightSanctuaryAnchorTileX = 0;
        public static int dimLightSanctuaryAnchorTileY = 0;

        // Siay - Phase1: three books turn-in (world-shared)
        public static bool siayHelpBookEncyclopediaTurnedIn = false;
        public static bool siayHelpBookScienceTechTurnedIn = false;
        public static bool siayHelpBookSurvivalGuideTurnedIn = false;
        public static bool siayPhase1FollowupSeen = false;
        public static bool sylviaGuideHandbookIssued = false;
        public static bool siaySummonDebugActivated = false; // 希娅召唤调试：传送门是否已切换到召唤状态（使用 Portal2 贴图）
        public static bool ancientDeepLightPortalActivated = false;
        public static bool siayArrived = false;
        public static bool ancientDeepLightPortalFirstContactSeen = false;
        public static bool ancientDeepLightPortalHasTopLeft = false;
        public static int ancientDeepLightPortalTopLeftX = 0;
        public static int ancientDeepLightPortalTopLeftY = 0;
        public static bool portalRepaired = false; // 浼犻€侀棬淇鏄惁瀹屾瘯
        public static bool strangeStoneDefeated = false; // 鏄惁宸插湪涓栫晫涓娆″嚮璐?StrangeStoneNPC

        public override void OnWorldLoad()
        {
            luxWorldTicks = 0;
            OlympusRangeWorldGen.Reset();
            downedFrostBitingWorm = false;
            downedEndDemon = false;
            downedFleshSacrificedFang = false;
            downedGoddessDimLight = false;
            downedLightEclipseEye = false;
            downedNightmareCore = false;
            downedNightmaresNucleus = false;
            downedSolarChariot = false;
            deepLightTowerPlaced = false;
            dimLightSanctuaryPlaced = false;
            dimLightSanctuaryHasAnchor = false;
            dimLightSanctuaryAnchorTileX = 0;
            dimLightSanctuaryAnchorTileY = 0;
            portalRepaired = false;
            strangeStoneDefeated = false;
            ancientDeepLightPortalFirstContactSeen = false;
            siayHelpBookEncyclopediaTurnedIn = false;
            siayHelpBookScienceTechTurnedIn = false;
            siayHelpBookSurvivalGuideTurnedIn = false;
            siayPhase1FollowupSeen = false;
            sylviaGuideHandbookIssued = false;
            siaySummonDebugActivated = false;
            ancientDeepLightPortalActivated = false;
            siayArrived = false;
            ancientDeepLightPortalHasTopLeft = false;
            ancientDeepLightPortalTopLeftX = 0;
            ancientDeepLightPortalTopLeftY = 0;
            _scannedAncientDeepLightPortal = false;
            _scannedDimLightSanctuary = false;
        }

        private static bool _scannedDimLightSanctuary;
        private static bool _scannedAncientDeepLightPortal;

        public override void PostUpdateWorld()
        {
            // Only singleplayer/server should advance the authoritative world age.
            if (Main.netMode != NetmodeID.MultiplayerClient)
                luxWorldTicks++;

            // 鍏煎鏃т笘鐣岋細绗竴娆″姞杞芥椂鍙兘宸茬粡鏀剧疆浜嗏€滃菇鍏夊簢鎶ゆ墍鈥濓紝浣?flag 杩樻湭鍐欏叆瀛樻。銆?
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
            if (!_scannedAncientDeepLightPortal && Main.netMode != NetmodeID.MultiplayerClient && !ancientDeepLightPortalHasTopLeft)
            {
                _scannedAncientDeepLightPortal = true;
                if (TryScanAncientDeepLightPortalTopLeft(out Microsoft.Xna.Framework.Point portalTopLeft))
                {
                    ancientDeepLightPortalHasTopLeft = true;
                    ancientDeepLightPortalTopLeftX = portalTopLeft.X;
                    ancientDeepLightPortalTopLeftY = portalTopLeft.Y;
                }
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
            if (siaySummonDebugActivated)
                tag["siaySummonDebugActivated"] = true;
            if (ancientDeepLightPortalActivated)
                tag["ancientDeepLightPortalActivated"] = true;
            if (siayArrived)
                tag["siayArrived"] = true;
            if (ancientDeepLightPortalHasTopLeft)
            {
                tag["ancientDeepLightPortalTopLeftX"] = ancientDeepLightPortalTopLeftX;
                tag["ancientDeepLightPortalTopLeftY"] = ancientDeepLightPortalTopLeftY;
            }
            if (siayHelpBookEncyclopediaTurnedIn)
                tag["siayHelpBookEncyclopediaTurnedIn"] = true;
            if (siayHelpBookScienceTechTurnedIn)
                tag["siayHelpBookScienceTechTurnedIn"] = true;
            if (siayHelpBookSurvivalGuideTurnedIn)
                tag["siayHelpBookSurvivalGuideTurnedIn"] = true;
            if (siayPhase1FollowupSeen)
                tag["siayPhase1FollowupSeen"] = true;
            if (sylviaGuideHandbookIssued)
                tag["sylviaGuideHandbookIssued"] = true;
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
            siaySummonDebugActivated = tag.ContainsKey("siaySummonDebugActivated");
            ancientDeepLightPortalActivated = tag.ContainsKey("ancientDeepLightPortalActivated");
            siayArrived = tag.ContainsKey("siayArrived") || siaySummonDebugActivated || ancientDeepLightPortalActivated;
            ancientDeepLightPortalFirstContactSeen = tag.ContainsKey("ancientDeepLightPortalFirstContactSeen") || strangeStoneDefeated;
            ancientDeepLightPortalHasTopLeft =
                tag.ContainsKey("ancientDeepLightPortalTopLeftX") &&
                tag.ContainsKey("ancientDeepLightPortalTopLeftY");
            ancientDeepLightPortalTopLeftX = ancientDeepLightPortalHasTopLeft ? tag.GetInt("ancientDeepLightPortalTopLeftX") : 0;
            ancientDeepLightPortalTopLeftY = ancientDeepLightPortalHasTopLeft ? tag.GetInt("ancientDeepLightPortalTopLeftY") : 0;
            siayHelpBookEncyclopediaTurnedIn = tag.ContainsKey("siayHelpBookEncyclopediaTurnedIn");
            siayHelpBookScienceTechTurnedIn = tag.ContainsKey("siayHelpBookScienceTechTurnedIn");
            siayHelpBookSurvivalGuideTurnedIn = tag.ContainsKey("siayHelpBookSurvivalGuideTurnedIn");
            siayPhase1FollowupSeen = tag.ContainsKey("siayPhase1FollowupSeen");
            sylviaGuideHandbookIssued = tag.ContainsKey("sylviaGuideHandbookIssued");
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
            flags2[2] = siayHelpBookEncyclopediaTurnedIn;
            flags2[3] = siayHelpBookScienceTechTurnedIn;
            flags2[4] = siayHelpBookSurvivalGuideTurnedIn;
            flags2[5] = dimLightSanctuaryPlaced;
            flags2[6] = siaySummonDebugActivated;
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
            flags3[1] = siayArrived;
            flags3[2] = ancientDeepLightPortalFirstContactSeen;
            flags3[3] = siayPhase1FollowupSeen;
            flags3[4] = sylviaGuideHandbookIssued;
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
            siayHelpBookEncyclopediaTurnedIn = flags2[2];
            siayHelpBookScienceTechTurnedIn = flags2[3];
            siayHelpBookSurvivalGuideTurnedIn = flags2[4];
            dimLightSanctuaryPlaced = flags2[5];
            siaySummonDebugActivated = flags2[6];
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
                siayArrived = flags3[1];
                ancientDeepLightPortalFirstContactSeen = flags3[2];
                siayPhase1FollowupSeen = flags3[3];
                sylviaGuideHandbookIssued = flags3[4];
            }
            else
            {
                downedNightmaresNucleus = false;
                siayArrived = siaySummonDebugActivated;
                ancientDeepLightPortalFirstContactSeen = strangeStoneDefeated;
                siayPhase1FollowupSeen = false;
                sylviaGuideHandbookIssued = false;
            }

            NormalizeAncientPortalStoryState();

            Mod.Logger.Debug(
                $"[WorldSync] Received LuxcinderWorld snapshot " +
                $"(portal={ancientDeepLightPortalActivated}, repaired={portalRepaired}, " +
                $"scorpion={strangeStoneDefeated}, portalAnchor={ancientDeepLightPortalHasTopLeft}).");
        }

        private static void NormalizeAncientPortalStoryState()
        {
            // Later milestones imply every earlier irreversible milestone. Keeping
            // this invariant in one place prevents old saves and network snapshots
            // from producing contradictory portal visuals or dialogue branches.
            if (strangeStoneDefeated || portalRepaired)
                ancientDeepLightPortalFirstContactSeen = true;

            if (siaySummonDebugActivated || ancientDeepLightPortalActivated || siayArrived)
            {
                ancientDeepLightPortalFirstContactSeen = true;
                portalRepaired = true;
                ancientDeepLightPortalActivated = true;
                siayArrived = true;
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
                // ignored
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
            const int TileFrameStridePixels = 18; // 16px tile + 2px padding
            const int AnimationFrameHeightPixels = TileHeight * TileFrameStridePixels; // 468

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

            int skyIslandIndex = FindLastWorldGenIndex(
                tasks,
                "Floating Islands",
                "Floating Island Houses",
                "Floating Islands Houses");
            int terrainIndex = FindWorldGenIndex(tasks, "Caves", "Mount Caves", "Dirt", "Terrain");
            int prepareIndex = skyIslandIndex >= 0
                ? skyIslandIndex + 1
                : terrainIndex >= 0
                    ? terrainIndex + 1
                    : FindWorldGenIndex(tasks, "Final Cleanup", "Final Cleanup 2", "Final Cleanup 3");
            if (prepareIndex < 0)
                prepareIndex = tasks.Count;

            OlympusRangeWorldGen.InsertTasks(tasks, prepareIndex);

            OlympusRangeWorldGen.InsertBuildTasks(tasks);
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

            // 涓庡嚭鐢熺偣鐨勬按骞宠窛绂昏寖鍥达紙鏍硷級
            const int MinDistance = 100;
            const int MaxDistance = 300;

            // 灏濊瘯鐢熸垚娆℃暟
            const int MaxAttempts = 400;

            for (int attempt = 0; attempt < MaxAttempts; attempt++)
            {
                // 闅忔満閫夋嫨宸﹁竟鎴栧彸杈?
                int direction = WorldGen.genRand.NextBool() ? 1 : -1;
                int distance = WorldGen.genRand.Next(MinDistance, MaxDistance + 1);
                int targetX = spawnX + (distance * direction);

                // 杈圭晫妫€鏌ワ紙棰勭暀涓€瀹氱紦鍐诧紝閬垮厤闈犺繎涓栫晫杈圭紭锛?
                if (targetX < AshPortalRuinsWidth + 40 || targetX > Main.maxTilesX - AshPortalRuinsWidth - 40)
                    continue;

                // 鎵惧埌鈥滅湡瀹炲湴琛ㄢ€濓紙绗竴鍧楀疄蹇冨湴闈紝涓斿叾涓婃柟鏄┖姘旓級
                if (!TryFindSurfaceY(targetX, out int surfaceY))
                    continue;

                // 骞冲師/楂樺害/娲炵┐瑙勯伩锛?
                // - 涓嶇敓鎴愬湪楂樺北锛堢浉瀵瑰嚭鐢熺偣澶珮锛?
                // - 涓嶇敓鎴愬湪娣辨矡锛堢浉瀵瑰嚭鐢熺偣澶綆锛?
                // - 涓嶈法瓒婂ぇ鍧″害锛堝缓绛戝お澶э紝璺ㄥ潯浼氬緢鎬級
                // - 涓嶇敓鎴愬湪娲炵┐/娣卞潙鍏ュ彛锛堣〃灞備笅鏂瑰ぇ閲忎负绌烘皵锛?
                if (!IsSuitablePlainsSurface(targetX, surfaceY, spawnY))
                    continue;

                // 妫€鏌ユ槸鍚︽湁瓒冲绌洪棿锛堜笂鏂瑰尯鍩熷簲浠ョ┖姘斾负涓伙紝閬垮厤鏍?鍦熷寘鎸′綇缁撴瀯锛?
                if (!CanPlaceRuins(targetX, surfaceY))
                    continue;

                // 鏀剧疆浼犻€侀棬閬楄抗
                PlaceAshPortalRuins(targetX, surfaceY);
                return; // 鎴愬姛鐢熸垚鍚庨€€鍑?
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
                // 鎵弿澶辫触灏变繚鎸?false锛岄伩鍏嶅姞杞芥湡宕╂簝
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

        private static bool TryScanAncientDeepLightPortalTopLeft(out Microsoft.Xna.Framework.Point topLeft)
        {
            topLeft = default;

            int tileType = ModContent.TileType<AncientDeepLightPortal>();
            if (tileType <= 0)
                return false;

            try
            {
                for (int x = 0; x < Main.maxTilesX; x++)
                {
                    for (int y = 0; y < Main.maxTilesY; y++)
                    {
                        Tile t = Main.tile[x, y];
                        if (t != null && t.HasTile && t.TileType == tileType &&
                            AncientDeepLightPortalShared.TryGetTopLeft(x, y, tileType, out topLeft))
                            return true;
                    }
                }
            }
            catch
            {
                return false;
            }

            return false;
        }

        /// <summary>
        /// 鏌ユ壘鎸囧畾 X 鍧愭爣鐨勨€滅湡瀹炲湴琛ㄢ€漎 鍧愭爣锛氱涓€鍧楀疄蹇冨湴闈紝涓斿叾涓婃柟鏄┖姘斻€?
        /// </summary>
        private static bool TryFindSurfaceY(int x, out int surfaceY)
        {
            surfaceY = -1;

            // 浠庤緝楂樺鍚戜笅鎵弿鍗冲彲銆倅=50 鑳借鐩栧鏁板湴褰紝閬垮厤 0~49 鐨勫ぉ绌烘棤鎰忎箟鎵弿銆?
            const int StartScanY = 50;
            int endY = (int)Main.worldSurface;

            // 闃插尽锛氱‘淇?endY 鍚堟硶
            if (endY <= StartScanY + 5)
                endY = StartScanY + 5;

            for (int y = StartScanY; y < endY; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile != null && tile.HasTile && Main.tileSolid[tile.TileType])
                {
                    // 鍏朵笂涓€鏍煎繀椤绘槸绌烘皵锛堟垨闈炲疄蹇冿級锛屽惁鍒欏彲鑳芥槸娲炵┐椤?鏍戝共绛夈€?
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

        /// <summary>
        /// 鏄惁閫傚悎鍦ㄥ湴琛ㄧ敓鎴愶細鍋忓钩鍘燂紝閬垮紑楂樺北/娣卞潙/娲炵┐鍏ュ彛銆?
        /// </summary>
        private bool IsSuitablePlainsSurface(int centerX, int centerSurfaceY, int spawnSurfaceY)
        {
            // ===== 瑙勫垯鍙傛暟锛堝彲鎸変綋鎰熷井璋冿級 =====
            const int HeightRangeFromSpawn = 22;       // 鐩稿鍑虹敓鐐圭殑鈥滃厑璁镐笂涓嬫诞鍔ㄢ€濓紙瓒婂皬瓒婁笉鍑虹幇鍦ㄥ北椤?娣卞潙锛?
            const int FlatnessMaxDelta = 8;            // 鍦ㄧ粨鏋勫搴﹁寖鍥村唴锛屽湴琛ㄦ渶楂?鏈€浣庣殑鏈€澶у樊鍊?
            const int SampleStep = 4;                  // 閲囨牱姝ラ暱锛堟牸锛?
            const int Margin = 10;                     // 缁撴瀯宸﹀彸棰濆閲囨牱杈硅窛锛堟牸锛?

            // 娲炵┐/娣卞潙瑙勯伩锛氬湪鍦拌〃涓嬫柟 depth 杩欐鑼冨洿鍐咃紝蹇呴』澶ч儴鍒嗘槸瀹炲績
            const int CaveCheckDepth = 14;
            const int CaveMinSolidCount = 10;          // depth=14 鏃惰姹傝嚦灏?10 鏍兼槸瀹炲績锛堢害 70%锛?

            // 楂樺害鑼冨洿锛氶檺鍒垛€滃埆澶珮/鍒お浣庘€?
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

                // 娲炵┐/娣卞潙锛氬湴琛ㄤ笅鏂逛笉鑳藉ぇ闈㈢Н涓虹┖姘?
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

            // 骞冲潶搴︼細缁撴瀯璺ㄨ秺鐨勫湴琛ㄩ珮搴﹀樊涓嶈兘澶ぇ
            if (maxY - minY > FlatnessMaxDelta)
                return false;

            return true;
        }

        /// <summary>
        /// 妫€鏌ユ寚瀹氫綅缃槸鍚﹀彲浠ユ斁缃仐杩?
        /// </summary>
        private bool CanPlaceRuins(int x, int y)
        {
            int left = x - AshPortalRuinsWidth / 2;
            int top = y - AshPortalRuinsHeight;

            // 妫€鏌ュ尯鍩熷唴鏄惁鏈夎冻澶熺┖闂达紙涓婃柟搴旇澶ч儴鍒嗘槸绌烘皵锛?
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

            // 濡傛灉涓婃柟鍖哄煙鍥轰綋鏂瑰潡杩囧锛屽垯涓嶉€傚悎鏀剧疆
            int totalTiles = AshPortalRuinsWidth * AshPortalRuinsHeight;
            return solidCount < totalTiles / 4;
        }

        /// <summary>
        /// 鍦ㄦ寚瀹氫綅缃斁缃紶閫侀棬閬楄抗
        /// </summary>
        private void PlaceAshPortalRuins(int x, int y)
        {
            // 娓呴櫎鏀剧疆鍖哄煙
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

            // 搴曢儴濉厖鐭虫澘锛堝厛濉厖锛屽缓绛戜細瑕嗙洊鍦ㄤ笂闈級
            // 鐭虫澘濉厖鍦ㄥ湴琛?y 鍜?y+1 浣嶇疆锛?鏍奸珮锛?
            FillSlabs(left - 5, y, AshPortalRuinsWidth + 10, 2);

            // 鏀剧疆澶氭牸鐮栧潡
            // Origin is (24, 24) [Bottom Center].
            // We want bottom row (24) to be at y-1 (just above the slab at y).
            // PlaceY corresponds to Origin.Y.
            // So PlaceY = y - 1.
            int placeY = y - 1;
            int tileType = ModContent.TileType<AncientDeepLightPortal_Broken>();

            // 浣跨敤 PlaceObject 浠ョ‘淇濆鏍肩粨鏋勬纭€氳繃 Origin 鏀剧疆
            // 灏濊瘯澶氭浠ラ槻鍥犱负鐜鐗╀綋澶辫触锛堣櫧鐒跺凡缁忔竻鐞嗕簡鍖哄煙锛?
            WorldGen.PlaceObject(x, placeY, tileType);
        }

        /// <summary>
        /// 濉厖鐭虫澘
        /// </summary>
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









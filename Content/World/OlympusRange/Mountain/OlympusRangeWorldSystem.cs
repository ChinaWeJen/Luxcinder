using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange
{
    public sealed class OlympusRangeWorldSystem : ModSystem
    {
        private const int CurrentRootCaveCleanupVersion = 2;

        private static bool _hasRegion;
        private static int _regionStartX;
        private static int _regionEndX;
        private static bool _hasPeakY;
        private static bool _hasRangeBaseY;
        private static int _peakY;
        private static int _rangeBaseY;
        private static bool _hasPeakSpan;
        private static int _leftPeakX;
        private static int _rightPeakX;
        private static bool _hasTempleBounds;
        private static int _templeLeft;
        private static int _templeRight;
        private static int _templeTop;
        private static int _templeBottom;
        private static bool _hasRootCaveBounds;
        private static int _rootCaveLeft;
        private static int _rootCaveRight;
        private static int _rootCaveTop;
        private static int _rootCaveBottom;
        private static int _rootCaveCleanupVersion;
        private static bool _rootCaveCleanupPending;

        public override void Load()
        {
            if (ModLoader.HasMod("Remnants"))
                On_NetMessage.SendTileSquare_int_int_int_int_int_TileChangeType += OlympusRangeWorldGen.RemnantsWorldGenTileSquare;
            On_WorldGen.GenerateWorld += OlympusRangeWorldGen.GenerateWorld;
            Terraria.IO.On_WorldFile.SaveWorld_bool_bool += OlympusRangeWorldGen.BeforeSave;
            Terraria.WorldBuilding.On_StructureMap.AddProtectedStructure += OlympusRangeWorldGen.RecordStructure;
            Terraria.WorldBuilding.On_StructureMap.Reset += OlympusRangeWorldGen.ResetStructures;
        }

        public override void ClearWorld()
        {
            _hasRegion = false;
            _regionStartX = 0;
            _regionEndX = 0;
            _hasPeakY = false;
            _hasRangeBaseY = false;
            _peakY = 0;
            _rangeBaseY = 0;
            _hasPeakSpan = false;
            _leftPeakX = 0;
            _rightPeakX = 0;
            _hasTempleBounds = false;
            _templeLeft = 0;
            _templeRight = 0;
            _templeTop = 0;
            _templeBottom = 0;
            _hasRootCaveBounds = false;
            _rootCaveLeft = 0;
            _rootCaveRight = 0;
            _rootCaveTop = 0;
            _rootCaveBottom = 0;
            _rootCaveCleanupVersion = 0;
            _rootCaveCleanupPending = false;
        }

        public override void SaveWorldData(TagCompound tag)
        {
            if (_hasRegion)
            {
                tag["OlympusRangeStartX"] = _regionStartX;
                tag["OlympusRangeEndX"] = _regionEndX;
                if (_hasPeakY)
                    tag["OlympusRangePeakY"] = _peakY;
                if (_hasRangeBaseY)
                    tag["OlympusRangeBaseY"] = _rangeBaseY;
                if (_hasPeakSpan)
                {
                    tag["OlympusRangeLeftPeakX"] = _leftPeakX;
                    tag["OlympusRangeRightPeakX"] = _rightPeakX;
                }
                if (_hasTempleBounds)
                {
                    tag["OlympusRangeTempleLeft"] = _templeLeft;
                    tag["OlympusRangeTempleRight"] = _templeRight;
                    tag["OlympusRangeTempleTop"] = _templeTop;
                    tag["OlympusRangeTempleBottom"] = _templeBottom;
                }
                if (_hasRootCaveBounds)
                {
                    tag["OlympusRangeRootCaveLeft"] = _rootCaveLeft;
                    tag["OlympusRangeRootCaveRight"] = _rootCaveRight;
                    tag["OlympusRangeRootCaveTop"] = _rootCaveTop;
                    tag["OlympusRangeRootCaveBottom"] = _rootCaveBottom;
                }
            }

            tag["OlympusRangeRootCaveCleanupVersion"] = _rootCaveCleanupVersion;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            if (tag.ContainsKey("OlympusRangeStartX") && tag.ContainsKey("OlympusRangeEndX"))
            {
                _regionStartX = tag.GetInt("OlympusRangeStartX");
                _regionEndX = tag.GetInt("OlympusRangeEndX");
                _hasRegion = IsValidX(_regionStartX) && IsValidX(_regionEndX) && _regionEndX > _regionStartX;
            }
            else
            {
                _hasRegion = false;
                _regionStartX = 0;
                _regionEndX = 0;
            }

            _hasPeakY = false;
            _hasRangeBaseY = false;
            _peakY = 0;
            _rangeBaseY = 0;
            _hasPeakSpan = false;
            _leftPeakX = 0;
            _rightPeakX = 0;
            _hasTempleBounds = false;
            _templeLeft = 0;
            _templeRight = 0;
            _templeTop = 0;
            _templeBottom = 0;
            _hasRootCaveBounds = false;
            _rootCaveLeft = 0;
            _rootCaveRight = 0;
            _rootCaveTop = 0;
            _rootCaveBottom = 0;

            if (tag.ContainsKey("OlympusRangePeakY"))
            {
                _peakY = tag.GetInt("OlympusRangePeakY");
                _hasPeakY = IsValidY(_peakY);
            }
            if (tag.ContainsKey("OlympusRangeBaseY"))
            {
                _rangeBaseY = tag.GetInt("OlympusRangeBaseY");
                _hasRangeBaseY = IsValidY(_rangeBaseY);
            }
            else if (tag.ContainsKey("OlympusRangePitMouthTopY"))
            {
                _rangeBaseY = tag.GetInt("OlympusRangePitMouthTopY");
                _hasRangeBaseY = IsValidY(_rangeBaseY);
            }
            if (tag.ContainsKey("OlympusRangeLeftPeakX") && tag.ContainsKey("OlympusRangeRightPeakX"))
            {
                _leftPeakX = tag.GetInt("OlympusRangeLeftPeakX");
                _rightPeakX = tag.GetInt("OlympusRangeRightPeakX");
                _hasPeakSpan = IsValidX(_leftPeakX) && IsValidX(_rightPeakX) && _rightPeakX > _leftPeakX;
            }
            if (tag.ContainsKey("OlympusRangeTempleLeft") && tag.ContainsKey("OlympusRangeTempleRight") &&
                tag.ContainsKey("OlympusRangeTempleTop") && tag.ContainsKey("OlympusRangeTempleBottom"))
            {
                _templeLeft = tag.GetInt("OlympusRangeTempleLeft");
                _templeRight = tag.GetInt("OlympusRangeTempleRight");
                _templeTop = tag.GetInt("OlympusRangeTempleTop");
                _templeBottom = tag.GetInt("OlympusRangeTempleBottom");
                _hasTempleBounds = AreValidBounds(_templeLeft, _templeRight, _templeTop, _templeBottom);
            }
            if (tag.ContainsKey("OlympusRangeRootCaveLeft") && tag.ContainsKey("OlympusRangeRootCaveRight") &&
                tag.ContainsKey("OlympusRangeRootCaveTop") && tag.ContainsKey("OlympusRangeRootCaveBottom"))
            {
                _rootCaveLeft = tag.GetInt("OlympusRangeRootCaveLeft");
                _rootCaveRight = tag.GetInt("OlympusRangeRootCaveRight");
                _rootCaveTop = tag.GetInt("OlympusRangeRootCaveTop");
                _rootCaveBottom = tag.GetInt("OlympusRangeRootCaveBottom");
                _hasRootCaveBounds = AreValidBounds(_rootCaveLeft, _rootCaveRight, _rootCaveTop, _rootCaveBottom);
            }

            _rootCaveCleanupVersion = tag.ContainsKey("OlympusRangeRootCaveCleanupVersion")
                ? tag.GetInt("OlympusRangeRootCaveCleanupVersion")
                : 0;
            _rootCaveCleanupPending =
                Main.netMode != NetmodeID.MultiplayerClient &&
                _hasRootCaveBounds &&
                _rootCaveCleanupVersion < CurrentRootCaveCleanupVersion;
        }

        public override void PostUpdateWorld()
        {
            if (!_rootCaveCleanupPending || Main.netMode == NetmodeID.MultiplayerClient)
                return;

            _rootCaveCleanupPending = false;
            int removed = RemoveRootCaveObstructions();
            _rootCaveCleanupVersion = CurrentRootCaveCleanupVersion;

            if (removed > 0)
                Mod.Logger.Info($"[OlympusRange] Removed {removed} obstructive tiles from root caves.");
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write(_hasRegion);
            if (_hasRegion)
            {
                writer.Write(_regionStartX);
                writer.Write(_regionEndX);
            }

            writer.Write(_hasPeakY);
            if (_hasPeakY)
                writer.Write(_peakY);
            writer.Write(_hasRangeBaseY);
            if (_hasRangeBaseY)
                writer.Write(_rangeBaseY);
            writer.Write(_hasPeakSpan);
            if (_hasPeakSpan)
            {
                writer.Write(_leftPeakX);
                writer.Write(_rightPeakX);
            }
            writer.Write(_hasTempleBounds);
            if (_hasTempleBounds)
            {
                writer.Write(_templeLeft);
                writer.Write(_templeRight);
                writer.Write(_templeTop);
                writer.Write(_templeBottom);
            }
            writer.Write(_hasRootCaveBounds);
            if (_hasRootCaveBounds)
            {
                writer.Write(_rootCaveLeft);
                writer.Write(_rootCaveRight);
                writer.Write(_rootCaveTop);
                writer.Write(_rootCaveBottom);
            }
        }

        public override void NetReceive(BinaryReader reader)
        {
            _hasRegion = reader.ReadBoolean();
            if (_hasRegion)
            {
                _regionStartX = reader.ReadInt32();
                _regionEndX = reader.ReadInt32();
            }
            else
            {
                _regionStartX = 0;
                _regionEndX = 0;
            }
            _hasRegion &= IsValidX(_regionStartX) && IsValidX(_regionEndX) && _regionEndX > _regionStartX;

            _hasPeakY = reader.ReadBoolean();
            _peakY = _hasPeakY ? reader.ReadInt32() : 0;
            _hasRangeBaseY = reader.ReadBoolean();
            _rangeBaseY = _hasRangeBaseY ? reader.ReadInt32() : 0;
            _hasRangeBaseY &= IsValidY(_rangeBaseY);
            _hasPeakSpan = reader.ReadBoolean();
            if (_hasPeakSpan)
            {
                _leftPeakX = reader.ReadInt32();
                _rightPeakX = reader.ReadInt32();
            }
            else
            {
                _leftPeakX = 0;
                _rightPeakX = 0;
            }
            _hasPeakY &= IsValidY(_peakY);
            _hasPeakSpan &= IsValidX(_leftPeakX) && IsValidX(_rightPeakX) && _rightPeakX > _leftPeakX;
            _hasTempleBounds = reader.ReadBoolean();
            if (_hasTempleBounds)
            {
                _templeLeft = reader.ReadInt32();
                _templeRight = reader.ReadInt32();
                _templeTop = reader.ReadInt32();
                _templeBottom = reader.ReadInt32();
            }
            else
            {
                _templeLeft = 0;
                _templeRight = 0;
                _templeTop = 0;
                _templeBottom = 0;
            }
            _hasTempleBounds &= AreValidBounds(_templeLeft, _templeRight, _templeTop, _templeBottom);
            _hasRootCaveBounds = reader.ReadBoolean();
            if (_hasRootCaveBounds)
            {
                _rootCaveLeft = reader.ReadInt32();
                _rootCaveRight = reader.ReadInt32();
                _rootCaveTop = reader.ReadInt32();
                _rootCaveBottom = reader.ReadInt32();
            }
            else
            {
                _rootCaveLeft = 0;
                _rootCaveRight = 0;
                _rootCaveTop = 0;
                _rootCaveBottom = 0;
            }
            _hasRootCaveBounds &= AreValidBounds(_rootCaveLeft, _rootCaveRight, _rootCaveTop, _rootCaveBottom);
        }

        internal static void SetRegion(int startX, int endX)
        {
            if (!IsValidX(startX) || !IsValidX(endX) || endX <= startX)
                return;

            _hasRegion = true;
            _regionStartX = startX;
            _regionEndX = endX;
        }

        internal static void SetPeakY(int peakY)
        {
            if (!IsValidY(peakY))
                return;

            _hasPeakY = true;
            _peakY = peakY;
        }

        internal static void SetRangeBaseY(int rangeBaseY)
        {
            if (!IsValidY(rangeBaseY))
                return;

            _hasRangeBaseY = true;
            _rangeBaseY = rangeBaseY;
        }

        internal static void SetPeakSpan(int leftPeakX, int rightPeakX)
        {
            if (!IsValidX(leftPeakX) || !IsValidX(rightPeakX) || rightPeakX <= leftPeakX)
                return;

            _hasPeakSpan = true;
            _leftPeakX = leftPeakX;
            _rightPeakX = rightPeakX;
        }

        internal static void SetTempleBounds(int left, int right, int top, int bottom)
        {
            if (!AreValidBounds(left, right, top, bottom))
                return;

            _hasTempleBounds = true;
            _templeLeft = left;
            _templeRight = right;
            _templeTop = top;
            _templeBottom = bottom;
        }

        internal static void SetRootCaveBounds(int left, int right, int top, int bottom)
        {
            if (!AreValidBounds(left, right, top, bottom))
                return;

            _hasRootCaveBounds = true;
            _rootCaveLeft = left;
            _rootCaveRight = right;
            _rootCaveTop = top;
            _rootCaveBottom = bottom;
            _rootCaveCleanupVersion = CurrentRootCaveCleanupVersion;
            _rootCaveCleanupPending = false;
        }

        private static int RemoveRootCaveObstructions()
        {
            if (!_hasRootCaveBounds)
                return 0;

            int left = Utils.Clamp(_rootCaveLeft, 10, Main.maxTilesX - 10);
            int right = Utils.Clamp(_rootCaveRight, left, Main.maxTilesX - 10);
            int top = Utils.Clamp(_rootCaveTop, 10, Main.maxTilesY - 10);
            int bottom = Utils.Clamp(_rootCaveBottom, top, Main.maxTilesY - 10);
            int removed = 0;

            for (int x = left; x <= right; x++)
            {
                for (int y = top; y <= bottom; y++)
                {
                    Tile tile = Framing.GetTileSafely(x, y);
                    if (!tile.HasTile || !OlympusRangeCaveEcology.IsRootCaveWall(tile.WallType))
                    {
                        continue;
                    }

                    bool removableSmallPile = tile.TileType == TileID.SmallPiles;
                    bool removableFailedChestFloor =
                        tile.TileType == TileID.Stone &&
                        !IsPartOfRootCaveChestFoundation(x, y);
                    if (!removableSmallPile && !removableFailedChestFloor)
                        continue;

                    WorldGen.KillTile(x, y, fail: false, effectOnly: false, noItem: true);
                    if (!Framing.GetTileSafely(x, y).HasTile)
                        removed++;
                }
            }

            if (removed > 0)
                WorldGen.RangeFrame(left - 1, top - 1, right + 1, bottom + 1);

            return removed;
        }

        private static bool IsPartOfRootCaveChestFoundation(int x, int floorY)
        {
            for (int offsetX = -1; offsetX <= 1; offsetX++)
            {
                Tile tileAbove = Framing.GetTileSafely(x + offsetX, floorY - 1);
                if (tileAbove.HasTile &&
                    (tileAbove.TileType == TileID.Containers || tileAbove.TileType == TileID.Containers2))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool TryGetRegion(out int startX, out int endX)
        {
            startX = _regionStartX;
            endX = _regionEndX;
            return _hasRegion && endX > startX;
        }

        internal static bool TryGetVerticalBounds(out int peakY, out int rangeBaseY)
        {
            peakY = _peakY;
            rangeBaseY = _rangeBaseY;
            return _hasPeakY && _hasRangeBaseY && rangeBaseY > peakY;
        }

        private static bool IsValidX(int x) => x > 10 && x < Main.maxTilesX - 10;

        private static bool IsValidY(int y) => y > 10 && y < Main.maxTilesY - 10;

        private static bool AreValidBounds(int left, int right, int top, int bottom)
        {
            return IsValidX(left) && IsValidX(right) && IsValidY(top) && IsValidY(bottom) && right > left && bottom > top;
        }

        internal static bool TryGetPeakSpan(out int leftPeakX, out int rightPeakX)
        {
            leftPeakX = _leftPeakX;
            rightPeakX = _rightPeakX;
            return _hasPeakSpan && rightPeakX > leftPeakX;
        }

        internal static bool TryGetTempleBounds(out int left, out int right, out int top, out int bottom)
        {
            left = _templeLeft;
            right = _templeRight;
            top = _templeTop;
            bottom = _templeBottom;
            return _hasTempleBounds && right > left && bottom > top;
        }

        internal static bool TryGetRootCaveBounds(out int left, out int right, out int top, out int bottom)
        {
            left = _rootCaveLeft;
            right = _rootCaveRight;
            top = _rootCaveTop;
            bottom = _rootCaveBottom;
            return _hasRootCaveBounds && right > left && bottom > top;
        }
    }
}

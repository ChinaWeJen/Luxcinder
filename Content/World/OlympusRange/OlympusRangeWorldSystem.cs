using System.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.OlympusRange
{
    public sealed class OlympusRangeWorldSystem : ModSystem
    {
        private static bool _hasRegion;
        private static int _regionStartX;
        private static int _regionEndX;
        private static bool _hasPeakY;
        private static bool _hasPitMouthTopY;
        private static int _peakY;
        private static int _pitMouthTopY;
        private static bool _hasPeakSpan;
        private static int _leftPeakX;
        private static int _rightPeakX;
        private static bool _hasTempleBounds;
        private static int _templeLeft;
        private static int _templeRight;
        private static int _templeTop;
        private static int _templeBottom;

        public override void OnWorldLoad()
        {
            _hasRegion = false;
            _regionStartX = 0;
            _regionEndX = 0;
            _hasPeakY = false;
            _hasPitMouthTopY = false;
            _peakY = 0;
            _pitMouthTopY = 0;
            _hasPeakSpan = false;
            _leftPeakX = 0;
            _rightPeakX = 0;
            _hasTempleBounds = false;
            _templeLeft = 0;
            _templeRight = 0;
            _templeTop = 0;
            _templeBottom = 0;
        }

        public override void SaveWorldData(TagCompound tag)
        {
            if (_hasRegion)
            {
                tag["OlympusRangeStartX"] = _regionStartX;
                tag["OlympusRangeEndX"] = _regionEndX;
                if (_hasPeakY)
                    tag["OlympusRangePeakY"] = _peakY;
                if (_hasPitMouthTopY)
                    tag["OlympusRangePitMouthTopY"] = _pitMouthTopY;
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
            }
        }

        public override void LoadWorldData(TagCompound tag)
        {
            if (tag.ContainsKey("OlympusRangeStartX") && tag.ContainsKey("OlympusRangeEndX"))
            {
                _regionStartX = tag.GetInt("OlympusRangeStartX");
                _regionEndX = tag.GetInt("OlympusRangeEndX");
                _hasRegion = _regionEndX > _regionStartX;
            }
            else
            {
                _hasRegion = false;
                _regionStartX = 0;
                _regionEndX = 0;
            }

            _hasPeakY = false;
            _hasPitMouthTopY = false;
            _peakY = 0;
            _pitMouthTopY = 0;
            _hasPeakSpan = false;
            _leftPeakX = 0;
            _rightPeakX = 0;
            _hasTempleBounds = false;
            _templeLeft = 0;
            _templeRight = 0;
            _templeTop = 0;
            _templeBottom = 0;

            if (tag.ContainsKey("OlympusRangePeakY"))
            {
                _peakY = tag.GetInt("OlympusRangePeakY");
                _hasPeakY = _peakY > 0;
            }
            if (tag.ContainsKey("OlympusRangePitMouthTopY"))
            {
                _pitMouthTopY = tag.GetInt("OlympusRangePitMouthTopY");
                _hasPitMouthTopY = _pitMouthTopY > 0;
            }
            if (tag.ContainsKey("OlympusRangeLeftPeakX") && tag.ContainsKey("OlympusRangeRightPeakX"))
            {
                _leftPeakX = tag.GetInt("OlympusRangeLeftPeakX");
                _rightPeakX = tag.GetInt("OlympusRangeRightPeakX");
                _hasPeakSpan = _rightPeakX > _leftPeakX;
            }
            if (tag.ContainsKey("OlympusRangeTempleLeft") && tag.ContainsKey("OlympusRangeTempleRight") &&
                tag.ContainsKey("OlympusRangeTempleTop") && tag.ContainsKey("OlympusRangeTempleBottom"))
            {
                _templeLeft = tag.GetInt("OlympusRangeTempleLeft");
                _templeRight = tag.GetInt("OlympusRangeTempleRight");
                _templeTop = tag.GetInt("OlympusRangeTempleTop");
                _templeBottom = tag.GetInt("OlympusRangeTempleBottom");
                _hasTempleBounds = _templeRight > _templeLeft && _templeBottom > _templeTop;
            }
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
            writer.Write(_hasPitMouthTopY);
            if (_hasPitMouthTopY)
                writer.Write(_pitMouthTopY);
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

            _hasPeakY = reader.ReadBoolean();
            _peakY = _hasPeakY ? reader.ReadInt32() : 0;
            _hasPitMouthTopY = reader.ReadBoolean();
            _pitMouthTopY = _hasPitMouthTopY ? reader.ReadInt32() : 0;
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
        }

        internal static void SetRegion(int startX, int endX)
        {
            if (endX <= startX)
                return;

            _hasRegion = true;
            _regionStartX = startX;
            _regionEndX = endX;
        }

        internal static void SetPeakY(int peakY)
        {
            if (peakY <= 0)
                return;

            _hasPeakY = true;
            _peakY = peakY;
        }

        internal static void SetPitMouthTopY(int pitMouthTopY)
        {
            if (pitMouthTopY <= 0)
                return;

            _hasPitMouthTopY = true;
            _pitMouthTopY = pitMouthTopY;
        }

        internal static void SetPeakSpan(int leftPeakX, int rightPeakX)
        {
            if (rightPeakX <= leftPeakX)
                return;

            _hasPeakSpan = true;
            _leftPeakX = leftPeakX;
            _rightPeakX = rightPeakX;
        }

        internal static void SetTempleBounds(int left, int right, int top, int bottom)
        {
            if (right <= left || bottom <= top)
                return;

            _hasTempleBounds = true;
            _templeLeft = left;
            _templeRight = right;
            _templeTop = top;
            _templeBottom = bottom;
        }

        internal static bool TryGetRegion(out int startX, out int endX)
        {
            startX = _regionStartX;
            endX = _regionEndX;
            return _hasRegion && endX > startX;
        }

        internal static bool TryGetVerticalBounds(out int peakY, out int pitMouthTopY)
        {
            peakY = _peakY;
            pitMouthTopY = _pitMouthTopY;
            return _hasPeakY && _hasPitMouthTopY && pitMouthTopY > 0 && peakY > 0;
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
    }
}

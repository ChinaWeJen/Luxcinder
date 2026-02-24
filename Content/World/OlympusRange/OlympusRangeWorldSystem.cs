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

        public override void OnWorldLoad()
        {
            _hasRegion = false;
            _regionStartX = 0;
            _regionEndX = 0;
        }

        public override void SaveWorldData(TagCompound tag)
        {
            if (_hasRegion)
            {
                tag["OlympusRangeStartX"] = _regionStartX;
                tag["OlympusRangeEndX"] = _regionEndX;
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
        }

        public override void NetSend(BinaryWriter writer)
        {
            writer.Write(_hasRegion);
            if (_hasRegion)
            {
                writer.Write(_regionStartX);
                writer.Write(_regionEndX);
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
        }

        internal static void SetRegion(int startX, int endX)
        {
            if (endX <= startX)
                return;

            _hasRegion = true;
            _regionStartX = startX;
            _regionEndX = endX;
        }

        internal static bool TryGetRegion(out int startX, out int endX)
        {
            startX = _regionStartX;
            endX = _regionEndX;
            return _hasRegion && endX > startX;
        }
    }
}

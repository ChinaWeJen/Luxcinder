using System.IO;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.Utilities;

namespace Luxcinder
{
    public class LuxcinderWorld : ModSystem
    {
        public static bool downedFrostBitingWorm = false;
        public static bool downedEndDemon = false;
        public static bool downedFleshSacrificedFang = false;
        public static bool downedGoddessDimLight = false;
        public static bool downedLightEclipseEye = false;
        public static bool downedNightmareCorruption = false;
        public static bool downedSolarChariot = false;
        public static bool deepLightTowerPlaced = false;

        public override void OnWorldLoad()
        {
            downedFrostBitingWorm = false;
            downedEndDemon = false;
            downedFleshSacrificedFang = false;
            downedGoddessDimLight = false;
            downedLightEclipseEye = false;
            downedNightmareCorruption = false;
            downedSolarChariot = false;
            deepLightTowerPlaced = false;
        }

        public override void SaveWorldData(TagCompound tag)
        {
            if (downedFrostBitingWorm) tag["downedFrostBitingWorm"] = true;
            if (downedEndDemon) tag["downedEndDemon"] = true;
            if (downedFleshSacrificedFang) tag["downedFleshSacrificedFang"] = true;
            if (downedGoddessDimLight) tag["downedGoddessDimLight"] = true;
            if (downedLightEclipseEye) tag["downedLightEclipseEye"] = true;
            if (downedNightmareCorruption) tag["downedNightmareCorruption"] = true;
            if (downedSolarChariot) tag["downedSolarChariot"] = true;
            if (deepLightTowerPlaced) tag["deepLightTowerPlaced"] = true;
        }

        public override void LoadWorldData(TagCompound tag)
        {
            downedFrostBitingWorm = tag.ContainsKey("downedFrostBitingWorm");
            downedEndDemon = tag.ContainsKey("downedEndDemon");
            downedFleshSacrificedFang = tag.ContainsKey("downedFleshSacrificedFang");
            downedGoddessDimLight = tag.ContainsKey("downedGoddessDimLight");
            downedLightEclipseEye = tag.ContainsKey("downedLightEclipseEye");
            downedNightmareCorruption = tag.ContainsKey("downedNightmareCorruption");
            downedSolarChariot = tag.ContainsKey("downedSolarChariot");
            deepLightTowerPlaced = tag.ContainsKey("deepLightTowerPlaced");
        }

        public override void NetSend(BinaryWriter writer)
        {
            BitsByte flags = new BitsByte();
            flags[0] = downedFrostBitingWorm;
            flags[1] = downedEndDemon;
            flags[2] = downedFleshSacrificedFang;
            flags[3] = downedGoddessDimLight;
            flags[4] = downedLightEclipseEye;
            flags[5] = downedNightmareCorruption;
            flags[6] = downedSolarChariot;
            flags[7] = deepLightTowerPlaced;
            writer.Write(flags);
        }

        public override void NetReceive(BinaryReader reader)
        {
            BitsByte flags = reader.ReadByte();
            downedFrostBitingWorm = flags[0];
            downedEndDemon = flags[1];
            downedFleshSacrificedFang = flags[2];
            downedGoddessDimLight = flags[3];
            downedLightEclipseEye = flags[4];
            downedNightmareCorruption = flags[5];
            downedSolarChariot = flags[6];
            deepLightTowerPlaced = flags[7];
        }
    }
}
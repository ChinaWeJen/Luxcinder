using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSkySystem : ModSystem
    {
        public override void Load()
        {
            if (!Main.dedServ)
                SkyManager.Instance[OlympusRangeSky.SkyKey] = new OlympusRangeSky();
        }

        public override void OnWorldUnload()
        {
            if (!Main.dedServ && SkyManager.Instance[OlympusRangeSky.SkyKey] is OlympusRangeSky sky)
                sky.Reset();
        }
    }
}

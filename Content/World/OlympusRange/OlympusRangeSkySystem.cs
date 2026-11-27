using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSkySystem : ModSystem
    {
        internal static bool IsDrawingWorldBackground { get; private set; }

        public override void Load()
        {
            if (Main.dedServ)
                return;

            SkyManager.Instance[OlympusRangeSky.SkyKey] = new OlympusRangeSky();
            On_Main.DrawBG += DrawWorldBackground;
        }

        public override void Unload()
        {
            if (!Main.dedServ)
                On_Main.DrawBG -= DrawWorldBackground;
        }

        private static void DrawWorldBackground(On_Main.orig_DrawBG orig, Main self)
        {
            IsDrawingWorldBackground = true;
            try
            {
                orig(self);
            }
            finally
            {
                IsDrawingWorldBackground = false;
            }
        }

        public override void OnWorldUnload()
        {
            if (!Main.dedServ && SkyManager.Instance[OlympusRangeSky.SkyKey] is OlympusRangeSky sky)
                sky.Reset();
        }
    }
}

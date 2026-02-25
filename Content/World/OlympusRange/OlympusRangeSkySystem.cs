using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSkySystem : ModSystem
    {
        private const string SkyKey = "Luxcinder:OlympusRangeSky";

        public override void Load()
        {
            if (Main.dedServ)
                return;

            TryRegisterSky();
        }

        public override void PostUpdateEverything()
        {
            if (Main.dedServ || Main.gameMenu)
                return;

            if (!TryRegisterSky())
                return;

            float blend = MathHelper.Clamp(OlympusRangeSceneEffect.BackgroundBlend, 0f, 1f);
            if (blend > 0.001f)
                SkyManager.Instance.Activate(SkyKey);
            else
                SkyManager.Instance.Deactivate(SkyKey);
        }

        public override void Unload()
        {
            if (Main.dedServ)
                return;
        }

        private static bool TryRegisterSky()
        {
            if (SkyManager.Instance == null)
                return false;

            if (SkyManager.Instance[SkyKey] == null)
                SkyManager.Instance[SkyKey] = new OlympusRangeSky();

            return SkyManager.Instance[SkyKey] != null;
        }
    }
}

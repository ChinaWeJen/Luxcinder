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
            // 背景由 OlympusRangeSurfaceBackgroundStyle 负责绘制，避免与 CustomSky 重复叠加。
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

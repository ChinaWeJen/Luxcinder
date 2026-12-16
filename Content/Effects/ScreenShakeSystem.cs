using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.Effects
{
    public sealed class ScreenShakeSystem : ModSystem
    {
        private static float _shakeStrength;

        public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

        public static void ShakeAt(Vector2 worldPos, float strength, float radius)
        {
            if (Main.dedServ)
                return;

            if (strength <= 0f || radius <= 1f)
                return;

            Player p = Main.LocalPlayer;
            if (p == null || !p.active)
                return;

            float dist = Vector2.Distance(p.Center, worldPos);
            if (dist >= radius)
                return;

            float factor = 1f - dist / radius;
            float s = strength * factor;
            if (s > _shakeStrength)
                _shakeStrength = s;
        }

        public override void ModifyScreenPosition()
        {
            if (Main.dedServ)
                return;

            NightmareAwakeningCinematicSystem.ApplyScreenLock();
            NightmaresNucleusArenaCameraSystem.ApplyScreenLock();

            if (_shakeStrength <= 0.01f)
            {
                _shakeStrength = 0f;
                return;
            }

            Vector2 offset = Main.rand.NextVector2Circular(_shakeStrength, _shakeStrength);
            Main.screenPosition += offset;

            _shakeStrength *= 0.87f;
        }

        public override void OnWorldUnload()
        {
            _shakeStrength = 0f;
        }

        public override void Unload()
        {
            _shakeStrength = 0f;
        }
    }
}


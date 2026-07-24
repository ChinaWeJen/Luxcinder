using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion.Systems
{
    internal sealed class GolemScorpionMusicFadeSystem : ModSystem
    {
        private static int _slot = -1;
        private static int _timer;
        private static int _duration;

        internal static void RequestFadeOut(int slot, int durationTicks)
        {
            if (Main.dedServ || Main.gameMenu)
                return;

            if (slot < 0 || slot >= Main.musicFade.Length)
                return;

            _slot = slot;
            _duration = System.Math.Max(1, durationTicks);
            _timer = 0;
        }

        public override void PostUpdateEverything()
        {
            if (Main.dedServ || Main.gameMenu)
                return;

            if (_slot < 0 || _slot >= Main.musicFade.Length)
                return;

            if (_timer >= _duration)
            {
                _slot = -1;
                _timer = 0;
                _duration = 0;
                return;
            }

            _timer++;
            float t = MathHelper.Clamp(_timer / (float)_duration, 0f, 1f);
            float ease = t * t * (3f - 2f * t);
            float fade = 1f - ease;

            if (Main.musicFade[_slot] > fade)
                Main.musicFade[_slot] = fade;

            if (_timer >= _duration)
            {
                _slot = -1;
                _timer = 0;
                _duration = 0;
            }
        }

        public override void OnModUnload()
        {
            _slot = -1;
            _timer = 0;
            _duration = 0;
        }
    }
}

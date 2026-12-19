using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeSkySystem : ModSystem
    {
        private readonly OlympusRangeSky _sky = new();
        private bool _drawingWorldBackground;

        public override void Load()
        {
            if (Main.dedServ)
                return;

            On_Main.DrawBG += DrawWorldBackground;
            On_Main.DrawSurfaceBG += DrawSurfaceBackground;
        }

        public override void Unload()
        {
            if (Main.dedServ)
                return;

            On_Main.DrawSurfaceBG -= DrawSurfaceBackground;
            On_Main.DrawBG -= DrawWorldBackground;
        }

        public override void PostUpdateEverything()
        {
            if (!Main.dedServ)
                _sky.Update(Main.LocalPlayer);
        }

        public override void OnWorldUnload() => _sky.Reset();

        private void DrawWorldBackground(On_Main.orig_DrawBG orig, Main self)
        {
            if (_sky.IsFadingOut && !Main.gameMenu && !Main.mapFullscreen)
            {
                int destinationStyle = Main.GetPreferredBGStyleForPlayer();
                if (Main.bgStyle != destinationStyle)
                {
                    // Start Terraria's normal blend immediately as its landscape becomes visible again.
                    Main.bgStyle = destinationStyle;
                    Main.bgDelay = 0;
                }
            }

            _drawingWorldBackground = true;
            try
            {
                orig(self);
            }
            finally
            {
                _drawingWorldBackground = false;
            }
        }

        private void DrawSurfaceBackground(On_Main.orig_DrawSurfaceBG orig, Main self)
        {
            // The crossing draws its own fixed ocean layer against the actual waterline.
            if (!Main.gameMenu && OlympusCrossing.Active)
                return;

            float opacity = _sky.Opacity;
            if (opacity <= 0f || Main.gameMenu || Main.mapFullscreen || !_sky.TryLoadTextures())
            {
                orig(self);
                return;
            }

            // Fade the terrain tint for this pass so the gaps in the Olympus layers show the sky.
            ref Color baseTint = ref GetSurfaceBackgroundBase(self);
            ref Color modifiedTint = ref GetSurfaceBackgroundModified(self);
            Color previousBaseTint = baseTint;
            Color previousModifiedTint = modifiedTint;
            baseTint *= 1f - opacity;
            try
            {
                orig(self);
            }
            finally
            {
                baseTint = previousBaseTint;
                modifiedTint = previousModifiedTint;
            }

            _sky.Draw(Main.spriteBatch, pixelPerfect: _drawingWorldBackground);
        }

        [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "ColorOfSurfaceBackgroundsBase")]
        private static extern ref Color GetSurfaceBackgroundBase(Main main);

        [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "ColorOfSurfaceBackgroundsModified")]
        private static extern ref Color GetSurfaceBackgroundModified(Main main);
    }
}

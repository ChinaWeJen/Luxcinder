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

        public override void ModifySunLightColor(ref Color tileColor, ref Color backgroundColor)
        {
            if (Main.gameMenu || Main.dedServ)
                return;

            if (_sky.SnowTint > 0f)
            {
                Color floor = new Color(65, 89, 126) * _sky.SnowTint;
                tileColor = new Color(Math.Max(tileColor.R, floor.R), Math.Max(tileColor.G, floor.G),
                    Math.Max(tileColor.B, floor.B), tileColor.A);
            }

            float storm = ModContent.GetInstance<OlympusMountainCloudSystem>().BlizzardStrength;
            if (storm > 0f)
            {
                tileColor = DarkenForBlizzard(tileColor, storm * .72f);
                backgroundColor = DarkenForBlizzard(backgroundColor, storm);
            }
        }

        internal static Color DarkenForBlizzard(Color color, float storm) =>
            Color.Lerp(color, new Color((int)(color.R * .48f), (int)(color.G * .59f), (int)(color.B * .74f), color.A), storm);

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
            if (Main.gameMenu || Main.mapFullscreen)
            {
                orig(self);
                return;
            }

            if (OlympusNemoPoint.Active) return;
            float? layeredCoast = ModContent.GetInstance<OlympusSeaReflectionSystem>().CoastBackdropBlend();
            if (layeredCoast == null && OlympusDarkSea.Local) return;

            float land = 1f - (layeredCoast ?? OlympusMountainIsland.OffshoreBackdrop(Main.LocalPlayer.Center.X));
            if (land <= 0f) return;

            if (land >= 1f && _sky.Opacity <= 0f)
            {
                orig(self);
                return;
            }

            // Fade the terrain tint for this pass so the gaps in the Olympus layers show the sky.
            ref Color baseTint = ref GetSurfaceBackgroundBase(self);
            ref Color modifiedTint = ref GetSurfaceBackgroundModified(self);
            Color previousBaseTint = baseTint;
            Color previousModifiedTint = modifiedTint;
            bool olympusSky = _sky.Opacity > 0f && _sky.TryLoadTextures();
            baseTint *= land * (olympusSky ? 1f - _sky.ForegroundOpacity : 1f);
            try
            {
                orig(self);
            }
            finally
            {
                baseTint = previousBaseTint;
                modifiedTint = previousModifiedTint;
            }

            if (olympusSky)
                _sky.Draw(Main.spriteBatch, pixelPerfect: _drawingWorldBackground, landOpacity: layeredCoast.HasValue ? land : 1f);
        }

        [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "ColorOfSurfaceBackgroundsBase")]
        private static extern ref Color GetSurfaceBackgroundBase(Main main);

        [UnsafeAccessor(UnsafeAccessorKind.StaticField, Name = "ColorOfSurfaceBackgroundsModified")]
        private static extern ref Color GetSurfaceBackgroundModified(Main main);
    }
}

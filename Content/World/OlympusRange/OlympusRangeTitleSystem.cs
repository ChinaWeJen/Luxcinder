using System;
using Luxcinder.Common.Systems;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.World.OlympusRange
{
    internal sealed class OlympusRangeTitleSystem : ModSystem
    {
        private const string BiomeNameKey = "Mods.Luxcinder.WorldGen.OlympusRange.Name";
        private const int FadeInTicks = 42;
        private const int HoldTicks = 150;
        private const int FadeOutTicks = OlympusRangePlayer.TitleDurationTicks - FadeInTicks - HoldTicks;
        private const float TitleScale = 0.78f;
        private const float ScreenYRatio = 0.17f;

        public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

        public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
        {
            int insertionIndex = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
            if (insertionIndex < 0)
                insertionIndex = layers.Count;

            layers.Insert(insertionIndex, new LegacyGameInterfaceLayer(
                "Luxcinder: Olympus Range Title",
                DrawTitle,
                InterfaceScaleType.UI));
        }

        private static bool DrawTitle()
        {
            if (Main.gameMenu || Main.LocalPlayer == null || !Main.LocalPlayer.active)
                return true;

            OlympusRangePlayer rangePlayer = Main.LocalPlayer.GetModPlayer<OlympusRangePlayer>();
            int remaining = rangePlayer.TitleTicksRemaining;
            if (remaining <= 0)
                return true;

            int elapsed = OlympusRangePlayer.TitleDurationTicks - remaining;
            float opacity = CalculateOpacity(elapsed);
            if (opacity <= 0.001f)
                return true;

            float uiScale = Math.Max(Main.UIScale, 0.01f);
            float uiWidth = Main.screenWidth / uiScale;
            float uiHeight = Main.screenHeight / uiScale;
            float entrance = SmoothStep(MathHelper.Clamp(elapsed / (float)FadeInTicks, 0f, 1f));
            Vector2 anchor = new(
                uiWidth * 0.5f,
                uiHeight * ScreenYRatio + MathHelper.Lerp(10f, 0f, entrance));

            string title = GetBiomeName();
            DynamicSpriteFont font = FontAssets.DeathText.Value;
            Vector2 origin = font.MeasureString(title) * 0.5f;
            Color textColor = new Color(224, 241, 246) * opacity;
            Color shadowColor = new Color(7, 16, 22) * (opacity * 0.82f);

            Utils.DrawBorderStringFourWay(
                Main.spriteBatch,
                font,
                title,
                anchor.X,
                anchor.Y,
                textColor,
                shadowColor,
                origin,
                TitleScale);

            DrawAccents(anchor, origin.X * TitleScale, opacity * entrance);
            return true;
        }

        private static void DrawAccents(Vector2 anchor, float halfTextWidth, float opacity)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;
            const float Gap = 18f;
            const float LineWidth = 54f;
            float y = anchor.Y + 4f;
            Color outer = new Color(134, 187, 200) * (opacity * 0.42f);
            Color inner = new Color(225, 244, 247) * (opacity * 0.72f);

            Main.spriteBatch.Draw(pixel, new Rectangle(
                (int)(anchor.X - halfTextWidth - Gap - LineWidth),
                (int)y,
                (int)LineWidth,
                1), outer);
            Main.spriteBatch.Draw(pixel, new Rectangle(
                (int)(anchor.X + halfTextWidth + Gap),
                (int)y,
                (int)LineWidth,
                1), outer);
            Main.spriteBatch.Draw(pixel, new Rectangle(
                (int)(anchor.X - halfTextWidth - Gap - 18f),
                (int)y,
                18,
                1), inner);
            Main.spriteBatch.Draw(pixel, new Rectangle(
                (int)(anchor.X + halfTextWidth + Gap),
                (int)y,
                18,
                1), inner);
        }

        private static float CalculateOpacity(int elapsed)
        {
            if (elapsed < FadeInTicks)
                return SmoothStep(elapsed / (float)FadeInTicks);
            if (elapsed < FadeInTicks + HoldTicks)
                return 1f;

            float fadeOut = (elapsed - FadeInTicks - HoldTicks) / (float)Math.Max(1, FadeOutTicks);
            return 1f - SmoothStep(fadeOut);
        }

        private static string GetBiomeName()
        {
            string value = Language.GetTextValue(BiomeNameKey);
            if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, BiomeNameKey, StringComparison.Ordinal))
                return value;

            return LuxcinderLanguageSystem.CultureName.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                ? "奥林匹斯山脉"
                : "Olympus Range";
        }

        private static float SmoothStep(float value)
        {
            value = MathHelper.Clamp(value, 0f, 1f);
            return value * value * (3f - 2f * value);
        }
    }
}

#nullable enable

using System;
using System.Collections.Generic;
using Luxcinder.Common.Graphics.Vfx;
using Luxcinder.Common.Systems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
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
        private const int FormationTicks = 55;
        private const int HoldTicks = 120;
        private const int DispersalTicks = OlympusRangePlayer.TitleDurationTicks - FormationTicks - HoldTicks;
        private const float TitleScale = 0.94f;
        private const float ScreenInset = 24f;
        private const int MaskPadding = 40;

        private Asset<Effect>? _effect;
        private RenderTarget2D? _glyphMask;
        private DynamicSpriteFont? _cachedFont;
        private string? _cachedTitle;

        public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

        public override void Load()
        {
            _effect = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusMountainClouds");
            Main.OnPreDraw += PrepareGlyphMask;
        }

        public override void Unload()
        {
            Main.OnPreDraw -= PrepareGlyphMask;
            if (_glyphMask is { } mask)
                Main.QueueMainThreadAction(mask.Dispose);
            _glyphMask = null;
            _cachedFont = null;
            _cachedTitle = null;
            _effect = null;
        }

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

        private void PrepareGlyphMask(GameTime _)
        {
            if (_effect is not { IsLoaded: true } || GetRemainingTicks() <= 0)
                return;

            string title = GetBiomeName();
            DynamicSpriteFont font = FontAssets.DeathText.Value;
            SpriteBatch batch = Main.spriteBatch;
            GraphicsDevice device = batch.GraphicsDevice;
            if (_glyphMask is { IsDisposed: false, IsContentLost: false } cached &&
                cached.GraphicsDevice == device && font == _cachedFont && title == _cachedTitle)
                return;

            Vector2 textSize = font.MeasureString(title);
            Vector2 size = textSize * TitleScale;
            int width = (int)MathF.Ceiling(size.X) + MaskPadding * 2;
            int height = (int)MathF.Ceiling(size.Y) + MaskPadding * 2;
            using var state = new VfxDeviceState(device, targets: true);
            if (_glyphMask is not { IsDisposed: false } mask ||
                mask.GraphicsDevice != device || mask.Width != width || mask.Height != height)
            {
                _glyphMask?.Dispose();
                _glyphMask = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0,
                    RenderTargetUsage.PreserveContents);
            }

            device.SetRenderTarget(_glyphMask);
            device.Clear(Color.Transparent);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, RasterizerState.CullNone);
            try
            {
                batch.DrawString(font, title, new Vector2(width, height) * 0.5f, Color.White,
                    0f, textSize * 0.5f, TitleScale, SpriteEffects.None, 0f);
            }
            finally
            {
                batch.End();
            }
            _cachedFont = font;
            _cachedTitle = title;
        }

        private bool DrawTitle()
        {
            int remaining = GetRemainingTicks();
            if (remaining <= 0)
                return true;

            int elapsed = OlympusRangePlayer.TitleDurationTicks - remaining;
            float phase = GetIcePhase(elapsed);

            SpriteBatch batch = Main.spriteBatch;
            Viewport viewport = batch.GraphicsDevice.Viewport;
            Matrix transform = Main.UIScaleMatrix;
            Vector2 bottomRight = Vector2.Transform(new Vector2(viewport.Width, viewport.Height), Matrix.Invert(transform));
            string title = GetBiomeName();
            DynamicSpriteFont font = FontAssets.DeathText.Value;
            if (_effect is { IsLoaded: true } asset && _glyphMask is { IsDisposed: false, IsContentLost: false } mask &&
                _cachedFont == font && _cachedTitle == title)
            {
                Vector2 anchor = bottomRight - new Vector2(ScreenInset) - new Vector2(mask.Width, mask.Height) * 0.5f;
                DrawMistTitle(batch, asset.Value, mask, anchor, transform, elapsed / 60f, phase);
                return true;
            }

            Vector2 origin = font.MeasureString(title) * 0.5f;
            Vector2 fallbackAnchor = bottomRight - new Vector2(ScreenInset + MaskPadding) - origin * TitleScale;
            float opacity = MathHelper.SmoothStep(0f, 1f, 1f - Math.Abs(phase));
            Utils.DrawBorderStringFourWay(
                batch,
                font,
                title,
                fallbackAnchor.X,
                fallbackAnchor.Y,
                new Color(233, 247, 255) * opacity,
                new Color(13, 23, 42) * (opacity * 0.86f),
                origin,
                TitleScale);

            return true;
        }

        private static void DrawMistTitle(SpriteBatch batch, Effect effect, Texture2D mask, Vector2 anchor,
            Matrix transform, float time, float phase)
        {
            GraphicsDevice device = batch.GraphicsDevice;
            Texture previousNoise = device.Textures[2];
            SamplerState previousSampler = device.SamplerStates[2];
            effect.Parameters["uTitle"].SetValue(new Vector4(1f / mask.Width, 1f / mask.Height, time, phase));
            effect.Parameters["uTitleInkSize"].SetValue(new Vector2(mask.Width - MaskPadding * 2, mask.Height - MaskPadding * 2));
            effect.Parameters["uNoise"].SetValue(LuxNoiseTextures.Soft);
            effect.CurrentTechnique = effect.Techniques["OlympusTitle"];
            batch.End();
            try
            {
                batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone, effect, transform);
                try
                {
                    batch.Draw(mask, anchor, null, Color.White, 0f, new Vector2(mask.Width, mask.Height) * 0.5f,
                        1.0f, SpriteEffects.None, 0f);
                }
                finally
                {
                    batch.End();
                }
            }
            finally
            {
                effect.Parameters["uNoise"].SetValue((Texture2D?)null);
                device.Textures[2] = previousNoise;
                device.SamplerStates[2] = previousSampler;
                batch.Begin(SpriteSortMode.Deferred, null, null, null, null, null, transform);
            }
        }

        private static int GetRemainingTicks() =>
            !Main.gameMenu && !Main.mapFullscreen && Main.LocalPlayer is { active: true, dead: false } player
                ? player.GetModPlayer<OlympusRangePlayer>().TitleTicksRemaining
                : 0;

        private static float GetIcePhase(int elapsed)
        {
            if (elapsed < FormationTicks)
                return elapsed / (float)FormationTicks - 1f;

            return MathHelper.Clamp((elapsed - FormationTicks - HoldTicks) / (float)DispersalTicks, 0f, 1f);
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
    }
}

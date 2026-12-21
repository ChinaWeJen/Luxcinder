#nullable enable
using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Systems;
using Luxcinder.Core.Renderer;
using Luxcinder.VFXLibrary.UIsEffect.Advanced;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Menu;

internal static class MainMenuLuxSRBadge
{
    private const string LabelKey = "Mods.Luxcinder.Menu.LuxSREnabled";
    private const string FallbackZh = "LuxSR已启用";
    private const string FallbackEn = "LuxSR Enabled";
    private const string MapAssetPath = "Luxcinder/Content/Menu/LuxSRBadge/";
    private const string NoiseAssetPath = "Luxcinder/Assets/Textures/SoftNoise";
    private const float TextScale = 0.86f;
    private const int EdgePadding = 18;
    private const float IconDiameter = 20f;
    private const float IconGap = 7f;
    private const float ShaderQuadScale = 1.5f;
    private const float PulsePeriod = 2.6f;
    private const float BadgeOpacity = 0.96f;

    internal static void Draw(SpriteBatchX batch, float seconds, MenuSceneLighting lighting)
    {
        if (!ModLoader.HasMod("LuxSR"))
            return;

        string label = GetLabel();
        if (label.Length == 0)
            return;

        DynamicSpriteFont font = MainMenuFontSystem.Body;
        Vector2 textSize = font.MeasureString(label);
        float iconWidth = IconDiameter + IconGap;
        float textScale = TextScale;
        float availableWidth = Math.Max(1f, Main.screenWidth - EdgePadding * 2f);
        if (textSize.X * textScale + iconWidth > availableWidth)
            textScale = Math.Max(0.5f, (availableWidth - iconWidth) / Math.Max(1f, textSize.X));

        float scaledWidth = textSize.X * textScale;
        float scaledHeight = textSize.Y * textScale;
        float x = EdgePadding;
        float y = Main.screenHeight - EdgePadding - scaledHeight;
        float textX = x + iconWidth;
        lighting.DrawTextFog(batch, new Vector2(textX, y), new Vector2(scaledWidth, scaledHeight),
            seconds, opacity: 0.78f, emphasized: true);

        float pulse = 0.5f + 0.5f * MathF.Sin(seconds * MathHelper.TwoPi / PulsePeriod);
        Color accent = Color.Lerp(lighting.Air, lighting.Highlight, 0.55f + 0.25f * pulse);
        Vector2 iconCenter = new(x + IconDiameter * 0.5f, y + scaledHeight * 0.5f);
        Effect? effect = LuxShader.MainMenuLuxSRHypercube;
        bool shaderDrawn = effect is { IsDisposed: false } &&
            TryDrawHypercubeShader(batch, effect, iconCenter, seconds, pulse, accent,
                lighting.Highlight, lighting.Shade);
        if (!shaderDrawn)
        {
            DrawHypercube(batch.WrappedSpriteBatch, TextureAssets.MagicPixel.Value, iconCenter,
                IconDiameter * 0.5f, seconds, accent, pulse);
        }

        float edge = MathHelper.Clamp(textScale, 0.75f, 1.25f);
        Color shadow = Color.Lerp(new Color(8, 13, 24), lighting.Shade, 0.11f) * 0.72f;
        Color face = Color.Lerp(Color.White, lighting.Highlight, 0.30f);
        Vector2 textPosition = new(textX, y);
        batch.WrappedSpriteBatch.DrawString(font, label, textPosition + new Vector2(0f, 1.7f) * edge, shadow,
            0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
        batch.WrappedSpriteBatch.DrawString(font, label, textPosition - lighting.LightDirection * edge * 0.5f, shadow * 0.55f,
            0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
        batch.WrappedSpriteBatch.DrawString(font, label, textPosition, face,
            0f, Vector2.Zero, textScale, SpriteEffects.None, 0f);
    }

    // AE-style dynamic shader: layered pre-baked art maps from Tools/Art/GenerateLuxSRBadgeBakedMaps.ps1
    // (MainMenuLuxSRHypercube.fx), driven by uTime / uPulse / theme accent colors.
    private static bool TryDrawHypercubeShader(SpriteBatchX batch, Effect effect, Vector2 center,
        float seconds, float pulse, Color accent, Color highlight, Color deep)
    {
        Texture2D? bed;
        Texture2D? strokes;
        Texture2D? flow;
        Texture2D? glow;
        Texture2D? noise;
        try
        {
            bed = RequestMap("HypercubeBed");
            strokes = RequestMap("HypercubeStrokes");
            flow = RequestMap("HypercubeFlow");
            glow = RequestMap("HypercubeGlow");
            noise = ModContent.Request<Texture2D>(NoiseAssetPath, AssetRequestMode.ImmediateLoad).Value;
        }
        catch (Exception)
        {
            return false;
        }

        if (bed == null || strokes == null || flow == null || glow == null || noise == null)
            return false;
        if (!UIShaderEffectUtility.TryPush(batch, effect, BlendState.AlphaBlend))
            return false;

        try
        {
            effect.CurrentTechnique = effect.Techniques["Technique1"];
            effect.Parameters["uBed"].SetValue(bed);
            effect.Parameters["uStrokes"].SetValue(strokes);
            effect.Parameters["uFlow"].SetValue(flow);
            effect.Parameters["uGlow"].SetValue(glow);
            effect.Parameters["uNoise"].SetValue(noise);
            effect.Parameters["uTime"].SetValue(seconds);
            effect.Parameters["uPulse"].SetValue(pulse);
            effect.Parameters["uOpacity"].SetValue(BadgeOpacity);
            effect.Parameters["uAccent"].SetValue(accent.ToVector3());
            effect.Parameters["uHighlight"].SetValue(highlight.ToVector3());
            effect.Parameters["uDeep"].SetValue(deep.ToVector3());

            float quad = MathF.Max(1f, IconDiameter * ShaderQuadScale);
            var destination = new Rectangle(
                (int)MathF.Round(center.X - quad * 0.5f),
                (int)MathF.Round(center.Y - quad * 0.5f),
                Math.Max(1, (int)MathF.Round(quad)),
                Math.Max(1, (int)MathF.Round(quad)));
            batch.Draw(TextureAssets.MagicPixel.Value, destination, Color.White);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            batch.Pop();
        }
    }

    private static Texture2D? RequestMap(string name) =>
        ModContent.Request<Texture2D>(MapAssetPath + name, AssetRequestMode.ImmediateLoad).Value;

    // Fallback only when the shader or baked maps are unavailable: CPU-projected 4D tesseract.
    private static void DrawHypercube(SpriteBatch batch, Texture2D pixel, Vector2 center, float radius,
        float seconds, Color accent, float pulse)
    {
        var glowColor = accent * (0.045f + 0.035f * pulse);
        for (int i = 2; i >= 1; i--)
        {
            float glowSize = radius * (1.25f + 0.42f * i);
            batch.Draw(pixel, center, null, glowColor * (i == 1 ? 1f : 0.65f),
                MathHelper.PiOver4 + seconds * 0.18f, new Vector2(0.5f), new Vector2(glowSize, glowSize),
                SpriteEffects.None, 0f);
        }

        float a1 = seconds * 0.42f;
        float a2 = seconds * 0.59f + 0.8f;
        float a3 = seconds * 0.27f + 0.35f;
        float a4 = seconds * 0.19f;
        float yaw = seconds * 0.24f + 0.55f;
        float tilt = 0.42f;
        float cos1 = MathF.Cos(a1), sin1 = MathF.Sin(a1);
        float cos2 = MathF.Cos(a2), sin2 = MathF.Sin(a2);
        float cos3 = MathF.Cos(a3), sin3 = MathF.Sin(a3);
        float cos4 = MathF.Cos(a4), sin4 = MathF.Sin(a4);
        float cosYaw = MathF.Cos(yaw), sinYaw = MathF.Sin(yaw);
        float cosTilt = MathF.Cos(tilt), sinTilt = MathF.Sin(tilt);

        Span<Vector2> points = stackalloc Vector2[16];
        Span<float> depths = stackalloc float[16];
        for (int i = 0; i < 16; i++)
        {
            float px = (i & 1) != 0 ? 1f : -1f;
            float py = (i & 2) != 0 ? 1f : -1f;
            float pz = (i & 4) != 0 ? 1f : -1f;
            float pw = (i & 8) != 0 ? 1f : -1f;

            (px, py) = (px * cos1 - py * sin1, px * sin1 + py * cos1);
            (pz, pw) = (pz * cos2 - pw * sin2, pz * sin2 + pw * cos2);
            (px, pw) = (px * cos3 - pw * sin3, px * sin3 + pw * cos3);
            (py, pz) = (py * cos4 - pz * sin4, py * sin4 + pz * cos4);

            float wScale = 1.75f / (3.4f - pw);
            float x3 = px * wScale;
            float y3 = py * wScale;
            float z3 = pz * wScale;

            (x3, z3) = (x3 * cosYaw + z3 * sinYaw, -x3 * sinYaw + z3 * cosYaw);
            (y3, z3) = (y3 * cosTilt - z3 * sinTilt, y3 * sinTilt + z3 * cosTilt);

            float perspective = 3.9f / (4.4f - z3);
            points[i] = center + new Vector2(x3, y3) * (radius * perspective);
            depths[i] = z3;
        }

        float minDepth = float.PositiveInfinity;
        float maxDepth = float.NegativeInfinity;
        for (int i = 0; i < 16; i++)
        {
            minDepth = MathF.Min(minDepth, depths[i]);
            maxDepth = MathF.Max(maxDepth, depths[i]);
        }
        float depthRange = MathF.Max(0.001f, maxDepth - minDepth);

        for (int i = 0; i < 16; i++)
        {
            for (int bit = 1; bit <= 8; bit <<= 1)
            {
                int j = i | bit;
                if (j == i || (i & bit) != 0)
                    continue;

                Vector2 from = points[i];
                Vector2 to = points[j];
                Vector2 delta = to - from;
                float length = delta.Length();
                if (length < 0.01f)
                    continue;

                float depth = ((depths[i] + depths[j]) * 0.5f - minDepth) / depthRange;
                float brightness = 0.38f + 0.62f * MathHelper.Clamp(depth, 0f, 1f);
                float thickness = 1.0f + 0.45f * depth;
                batch.Draw(pixel, from, null, accent * brightness, delta.ToRotation(),
                    new Vector2(0f, 0.5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
            }
        }
    }

    private static string GetLabel()
    {
        string value = Language.GetTextValue(LabelKey);
        if (!string.IsNullOrWhiteSpace(value) && !string.Equals(value, LabelKey, StringComparison.Ordinal))
            return value;

        return LuxcinderLanguageSystem.CultureName.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? FallbackZh
            : FallbackEn;
    }
}

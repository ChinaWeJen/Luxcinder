using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.PlotSectionUI;

public sealed class LuxMysticScrollCinematicSystem : ModSystem
{
    private const int BlackoutStart = 81;
    private const int SkyBlackEnd = 297;
    private const int GroundBlackStart = 130;
    private const int GroundBlackEnd = 335;
    private const int FragmentStart = 356;
    private const int FragmentInterval = 358;
    private const int FragmentTravelTime = 166;
    private const int FragmentFadeTime = 110;
    private const int TextFadeInTime = 90;
    private const int TextFadeOutTime = 120;
    private const int AssemblyHoldStart = 2014;
    private const int FadeStart = 2320;
    private const int RestoreStart = 2500;
    internal const int CinematicDuration = 2716;
    private const int EndTime = CinematicDuration;
    private const int SkipDuration = 162;
    private const int AudioFadeTime = 180;
    private const float CinematicMusicGain = 1.35f;
    private const float FragmentCompositionScale = 2.5f;

    private const string ScrollTexturePath = "Luxcinder/Content/Items/Mission/LuxMysticScroll";
    private const string FragmentTexturePrefix = "Luxcinder/Functions/PlotSectionUI/PlotFragment";
    internal const string MusicPath = "Assets/Music/MainStory/LuxElegy";

    private static readonly Vector2[] FragmentEntryDirections =
    {
        new(0.10f, -1.05f),
        new(-1.05f, -0.18f),
        new(-1.00f, 0.60f),
        new(0.12f, 1.05f),
        new(1.08f, 0.12f),
    };

    private static readonly float[] FragmentEntryRotations = { -0.10f, 0.085f, -0.075f, 0.065f, -0.09f };

    private static Asset<Texture2D> _scrollTexture;
    private static Asset<Texture2D> _crossGlowTexture;
    private static Asset<Texture2D> _ringTexture;
    private static Asset<Texture2D>[] _fragmentTextures;
    private static bool _active;
    private static bool _skipping;
    private static bool _escapeWasDown;
    private static int _timer;
    private static int _skipTimer;
    private static int _visualTimeAtSkip;
    private static float _skyAlphaAtSkip;
    private static float _groundAlphaAtSkip;
    private static Vector2 _scrollStartWorldPosition;
    private static bool _audioCaptured;
    private static float _originalMusicVolume;
    private static float _originalSoundVolume;
    private static float _originalAmbientVolume;
    private static float[] _originalMusicFades;
    private static float _audioMixAtSkip;

    public static bool IsActive => _active;

    internal static bool WantsMusic =>
        _active && !_skipping && _timer >= BlackoutStart && _timer < RestoreStart;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        _scrollTexture = ModContent.Request<Texture2D>(ScrollTexturePath);
        _crossGlowTexture = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_CrossGlow");
        _ringTexture = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_Ring");
        _fragmentTextures = new Asset<Texture2D>[5];

        for (int i = 0; i < _fragmentTextures.Length; i++)
            _fragmentTextures[i] = ModContent.Request<Texture2D>(FragmentTexturePrefix + (i + 1));
    }

    public override void Unload()
    {
        Reset();
        _scrollTexture = null;
        _crossGlowTexture = null;
        _ringTexture = null;
        _fragmentTextures = null;
    }

    public override void OnWorldUnload()
    {
        Reset();
    }

    public static void Start(Player player)
    {
        if (Main.dedServ || Main.gameMenu || _active || player == null || player.whoAmI != Main.myPlayer)
            return;

        _active = true;
        _skipping = false;
        _escapeWasDown = true;
        _timer = 0;
        _skipTimer = 0;
        _visualTimeAtSkip = 0;
        _scrollStartWorldPosition = player.MountedCenter;
        Main.playerInventory = false;
        player.immune = true;
        player.immuneTime = Math.Max(player.immuneTime, EndTime + 30);
    }

    public override void PostUpdateEverything()
    {
        if (!_active || Main.gameMenu)
            return;

        Main.playerInventory = false;
        bool escapeDown = Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Escape);
        if (!_skipping && escapeDown && !_escapeWasDown && _timer > 10)
            BeginSkip();
        _escapeWasDown = escapeDown;

        if (_skipping)
        {
            _skipTimer++;
            UpdateCinematicAudio();
            if (_skipTimer >= SkipDuration)
                Reset();
            return;
        }

        _timer++;
        UpdateCinematicAudio();
        if (_timer >= EndTime)
            Reset();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!_active)
            return;

        layers.Add(new LegacyGameInterfaceLayer(
            "Luxcinder: Mystic Scroll Cinematic",
            DrawCinematic,
            InterfaceScaleType.None));
        layers.Add(new LegacyGameInterfaceLayer(
            "Luxcinder: Mystic Scroll Captions",
            DrawCaptionLayer,
            InterfaceScaleType.None));
    }

    private static bool DrawCinematic()
    {
        if (!_active || Main.dedServ)
            return true;

        SpriteBatch spriteBatch = Main.spriteBatch;
        int visualTime = _skipping ? _visualTimeAtSkip : _timer;
        float skipOpacity = _skipping ? 1f - EaseSmooth(_skipTimer / (float)SkipDuration) : 1f;
        GetDarkness(visualTime, out float skyAlpha, out float groundAlpha);

        if (_skipping)
        {
            skyAlpha = _skyAlphaAtSkip * skipOpacity;
            groundAlpha = _groundAlphaAtSkip * skipOpacity;
        }

        DrawDarkening(spriteBatch, skyAlpha, groundAlpha);
        DrawScrollAscension(spriteBatch, visualTime, skipOpacity);
        DrawFragments(spriteBatch, visualTime, skipOpacity);
        DrawLetterbox(spriteBatch, visualTime, skipOpacity);
        return true;
    }

    private static bool DrawCaptionLayer()
    {
        if (!_active || Main.dedServ)
            return true;

        int visualTime = _skipping ? _visualTimeAtSkip : _timer;
        float skipOpacity = _skipping ? 1f - EaseSmooth(_skipTimer / (float)SkipDuration) : 1f;
        DrawFragmentText(Main.spriteBatch, visualTime, skipOpacity);
        return true;
    }

    private static void DrawDarkening(SpriteBatch spriteBatch, float skyAlpha, float groundAlpha)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        int horizon = (int)(Main.screenHeight * 0.56f);
        spriteBatch.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, horizon + 2), Color.Black * skyAlpha);
        spriteBatch.Draw(pixel, new Rectangle(0, horizon, Main.screenWidth, Main.screenHeight - horizon), Color.Black * groundAlpha);

        float atmosphere = Math.Max(skyAlpha, groundAlpha);
        if (atmosphere <= 0f)
            return;

        float pulse = 0.5f + 0.5f * (float)Math.Sin(_timer * 0.035f);
        Color veil = new Color(24, 10, 34) * (atmosphere * (0.10f + pulse * 0.025f));
        spriteBatch.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, Main.screenHeight), veil);
    }

    private static void DrawScrollAscension(SpriteBatch spriteBatch, int visualTime, float skipOpacity)
    {
        if (_scrollTexture == null)
            return;

        float motionTime = visualTime / 1.8f;
        float rise = EaseOutCubic(MathHelper.Clamp(visualTime / 238f, 0f, 1f));
        Vector2 start = _scrollStartWorldPosition - Main.screenPosition;
        Vector2 target = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.27f);
        Vector2 position = Vector2.Lerp(start, target, rise);
        position.Y += (float)Math.Sin(motionTime * 0.075f) * 6f * rise;

        float appearance = EaseSmoother(MathHelper.Clamp(visualTime / 32f, 0f, 1f));
        float opacity = appearance * skipOpacity;
        float charge = EaseSmoother(MathHelper.Clamp((visualTime - 50f) / 212f, 0f, 1f));
        float largeGlow = 1f - EaseSmoother(MathHelper.Clamp((visualTime - FragmentStart) / 150f, 0f, 1f));
        float scale = MathHelper.Lerp(1f, 1.58f, charge);
        float rotation = (float)Math.Sin(motionTime * 0.045f) * 0.055f;

        DrawScrollGlow(spriteBatch, position, motionTime, charge, largeGlow, opacity);
        Texture2D texture = _scrollTexture.Value;
        Vector2 origin = texture.Size() * 0.5f;
        spriteBatch.Draw(texture, position, null, Color.White * opacity, rotation, origin, scale, SpriteEffects.None, 0f);
        spriteBatch.Draw(texture, position, null, new Color(255, 220, 112, 0) * (charge * opacity * 0.55f), -rotation, origin, scale * 1.07f, SpriteEffects.None, 0f);
    }

    private static void DrawScrollGlow(SpriteBatch spriteBatch, Vector2 center, float motionTime, float charge, float largeGlow, float opacity)
    {
        if (charge <= 0f || opacity <= 0f)
            return;

        Texture2D glow = _crossGlowTexture.Value;
        Texture2D ring = _ringTexture.Value;
        Vector2 glowOrigin = glow.Size() * 0.5f;
        Vector2 ringOrigin = ring.Size() * 0.5f;
        float breathe = 1f + (float)Math.Sin(motionTime * 0.11f) * 0.08f;
        Color gold = new(255, 198, 72, 0);

        spriteBatch.Draw(glow, center, null, gold * (charge * opacity * 0.34f), -motionTime * 0.009f, glowOrigin, 0.62f * breathe, SpriteEffects.None, 0f);
        spriteBatch.Draw(glow, center, null, gold * (charge * largeGlow * opacity * 0.62f), motionTime * 0.006f, glowOrigin, 1.9f * breathe, SpriteEffects.None, 0f);
        spriteBatch.Draw(ring, center, null, gold * (charge * largeGlow * opacity * 0.42f), motionTime * 0.012f, ringOrigin, 1.35f + charge * 0.55f, SpriteEffects.None, 0f);

        for (int i = 0; i < 28; i++)
        {
            float seed = i * 2.399963f;
            float orbit = 46f + (i % 7) * 9f + charge * 34f;
            float angle = seed + motionTime * (0.008f + (i % 4) * 0.002f);
            Vector2 particlePosition = center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * orbit;
            float twinkle = 0.5f + 0.5f * (float)Math.Sin(motionTime * 0.13f + seed * 3f);
            float particleScale = 0.10f + twinkle * 0.13f;
            spriteBatch.Draw(glow, particlePosition, null, gold * (charge * largeGlow * opacity * (0.25f + twinkle * 0.45f)), angle, glowOrigin, particleScale, SpriteEffects.None, 0f);
        }
    }

    private static void DrawFragments(SpriteBatch spriteBatch, int visualTime, float skipOpacity)
    {
        if (visualTime < FragmentStart || _fragmentTextures == null)
            return;

        Texture2D reference = _fragmentTextures[0].Value;
        float scale = FragmentCompositionScale;
        Vector2 center = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float globalFade = 1f - EaseSmooth(MathHelper.Clamp((visualTime - FadeStart) / (float)(RestoreStart - FadeStart), 0f, 1f));
        float opacityMultiplier = globalFade * skipOpacity;
        float finalPulse = visualTime >= AssemblyHoldStart && visualTime < FadeStart
            ? 0.5f + 0.5f * (float)Math.Sin((visualTime - AssemblyHoldStart) * 0.075f)
            : 0f;

        DrawAssemblyAura(spriteBatch, center, reference, scale, visualTime, finalPulse, opacityMultiplier);

        for (int i = 0; i < _fragmentTextures.Length; i++)
        {
            float localTime = visualTime - (FragmentStart + i * FragmentInterval);
            if (localTime <= 0f)
                continue;

            float travel = MathHelper.Clamp(localTime / FragmentTravelTime, 0f, 1f);
            float settle = EaseSmoother(travel);
            Vector2 entryOffset = new(
                FragmentEntryDirections[i].X * Main.screenWidth * 0.62f,
                FragmentEntryDirections[i].Y * Main.screenHeight * 0.62f);
            Vector2 position = center + entryOffset * (1f - settle);
            float rotation = FragmentEntryRotations[i] * (1f - settle);
            float entryOpacity = EaseSmoother(MathHelper.Clamp(localTime / FragmentFadeTime, 0f, 1f));
            float exit = EaseSmooth(MathHelper.Clamp((visualTime - FadeStart) / (float)(RestoreStart - FadeStart), 0f, 1f));
            position += FragmentEntryDirections[i] * exit * 34f;
            rotation += FragmentEntryRotations[i] * exit * 0.7f;
            float opacity = entryOpacity * opacityMultiplier;

            Texture2D texture = _fragmentTextures[i].Value;
            Vector2 origin = texture.Size() * 0.5f;
            Vector2 trailDirection = FragmentEntryDirections[i];
            if (trailDirection.LengthSquared() > 0f)
                trailDirection.Normalize();

            for (int trail = 3; trail >= 1; trail--)
            {
                Vector2 trailOffset = trailDirection * trail * (7f + (1f - travel) * 14f);
                Color trailColor = new Color(255, 174, 62, 0) * (opacity * (0.045f + trail * 0.018f));
                spriteBatch.Draw(texture, position + trailOffset, null, trailColor, rotation, origin, scale, SpriteEffects.None, 0f);
            }

            spriteBatch.Draw(texture, position, null, Color.White * opacity, rotation, origin, scale, SpriteEffects.None, 0f);
            Color edgeGlow = new Color(255, 204, 104, 0) * (opacity * (0.10f + finalPulse * 0.08f));
            spriteBatch.Draw(texture, position, null, edgeGlow, rotation, origin, scale * (1.002f + finalPulse * 0.002f), SpriteEffects.None, 0f);
        }
    }

    private static void DrawAssemblyAura(SpriteBatch spriteBatch, Vector2 center, Texture2D reference, float scale, int visualTime, float pulse, float opacity)
    {
        if (pulse <= 0f || opacity <= 0f)
            return;

        Texture2D glow = _crossGlowTexture.Value;
        Texture2D ring = _ringTexture.Value;
        Vector2 glowOrigin = glow.Size() * 0.5f;
        Vector2 ringOrigin = ring.Size() * 0.5f;
        float compositionWidth = reference.Width * scale;
        float auraScale = compositionWidth / Math.Max(1f, ring.Width) * (1.06f + pulse * 0.035f);
        Color gold = new(255, 180, 70, 0);
        spriteBatch.Draw(ring, center, null, gold * (opacity * (0.10f + pulse * 0.09f)), visualTime * 0.002f, ringOrigin, auraScale, SpriteEffects.None, 0f);
        spriteBatch.Draw(glow, center, null, gold * (opacity * (0.09f + pulse * 0.08f)), 0f, glowOrigin, auraScale * 0.78f, SpriteEffects.None, 0f);
    }

    private static void DrawFragmentText(SpriteBatch spriteBatch, int visualTime, float skipOpacity)
    {
        if (visualTime < FragmentStart)
            return;

        DynamicSpriteFont font = FontAssets.MouseText.Value;
        float maxWidth = Main.screenWidth * 0.72f;
        const float textScale = 2.40f;

        for (int i = 0; i < 5; i++)
        {
            int start = FragmentStart + i * FragmentInterval;
            if (visualTime < start)
                continue;

            int fadeOutStart = i < 4
                ? FragmentStart + (i + 1) * FragmentInterval - TextFadeOutTime / 2
                : FadeStart - TextFadeOutTime;
            int fadeOutEnd = fadeOutStart + TextFadeOutTime;
            if (visualTime >= fadeOutEnd)
                continue;

            float fadeIn = EaseSmoother((visualTime - start) / (float)TextFadeInTime);
            float fadeOut = 1f - EaseSmoother((visualTime - fadeOutStart) / (float)TextFadeOutTime);
            float opacity = MathHelper.Clamp(fadeIn * fadeOut * skipOpacity, 0f, 1f);
            if (opacity <= 0.001f)
                continue;

            string key = $"Mods.Luxcinder.PlotSectionUI.FragmentText{i + 1}";
            string text = Language.GetTextValue(key);
            if (string.IsNullOrWhiteSpace(text) || text == key)
                continue;

            List<string> lines = WrapText(text, font, maxWidth / textScale);
            float lineHeight = font.MeasureString("国").Y * 1.28f * textScale;
            float totalHeight = lines.Count * lineHeight;
            float y = Main.screenHeight * 0.84f - totalHeight * 0.5f;

            for (int lineIndex = 0; lineIndex < lines.Count; lineIndex++)
            {
                string line = lines[lineIndex];
                Vector2 size = font.MeasureString(line) * textScale;
                float x = (Main.screenWidth - size.X) * 0.5f;
                Utils.DrawBorderStringFourWay(
                    spriteBatch,
                    font,
                    line,
                    x,
                    y + lineIndex * lineHeight,
                    Color.White * opacity,
                    Color.Black * (opacity * 0.82f),
                    Vector2.Zero,
                    textScale);
            }
        }
    }

    private static List<string> WrapText(string text, DynamicSpriteFont font, float maxWidth)
    {
        var lines = new List<string>();
        string[] paragraphs = text.Replace("\r", string.Empty).Split('\n');

        foreach (string paragraph in paragraphs)
        {
            if (paragraph.Length == 0)
            {
                lines.Add(string.Empty);
                continue;
            }

            var currentLine = new StringBuilder();
            foreach (char character in paragraph)
            {
                currentLine.Append(character);
                if (font.MeasureString(currentLine.ToString()).X <= maxWidth || currentLine.Length == 1)
                    continue;

                char overflow = currentLine[currentLine.Length - 1];
                currentLine.Length--;
                lines.Add(currentLine.ToString().TrimEnd());
                currentLine.Clear();
                if (!char.IsWhiteSpace(overflow))
                    currentLine.Append(overflow);
            }

            if (currentLine.Length > 0)
                lines.Add(currentLine.ToString().TrimEnd());
        }

        return lines;
    }

    private static void DrawLetterbox(SpriteBatch spriteBatch, int visualTime, float skipOpacity)
    {
        float appear = EaseSmoother(MathHelper.Clamp((visualTime - BlackoutStart) / 144f, 0f, 1f));
        float disappear = 1f - EaseSmooth(MathHelper.Clamp((visualTime - RestoreStart) / (float)(EndTime - RestoreStart), 0f, 1f));
        float amount = appear * disappear * skipOpacity;
        if (amount <= 0f)
            return;

        int barHeight = (int)(Main.screenHeight * 0.055f * amount);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        spriteBatch.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, barHeight), Color.Black * amount);
        spriteBatch.Draw(pixel, new Rectangle(0, Main.screenHeight - barHeight, Main.screenWidth, barHeight), Color.Black * amount);
    }

    private static void GetDarkness(int time, out float skyAlpha, out float groundAlpha)
    {
        skyAlpha = EaseSmooth(MathHelper.Clamp((time - BlackoutStart) / (float)(SkyBlackEnd - BlackoutStart), 0f, 1f));
        groundAlpha = EaseSmooth(MathHelper.Clamp((time - GroundBlackStart) / (float)(GroundBlackEnd - GroundBlackStart), 0f, 1f));

        if (time >= RestoreStart)
        {
            float restore = EaseSmooth(MathHelper.Clamp((time - RestoreStart) / (float)(EndTime - RestoreStart), 0f, 1f));
            skyAlpha *= 1f - restore;
            groundAlpha *= 1f - restore;
        }
    }

    private static void BeginSkip()
    {
        _audioMixAtSkip = GetNormalAudioMix(_timer);
        _skipping = true;
        _skipTimer = 0;
        _visualTimeAtSkip = _timer;
        GetDarkness(_visualTimeAtSkip, out _skyAlphaAtSkip, out _groundAlphaAtSkip);
    }

    private static void Reset()
    {
        RestoreAudio();
        _active = false;
        _skipping = false;
        _escapeWasDown = false;
        _timer = 0;
        _skipTimer = 0;
        _visualTimeAtSkip = 0;
        _skyAlphaAtSkip = 0f;
        _groundAlphaAtSkip = 0f;
        _scrollStartWorldPosition = default;
    }

    private static void UpdateCinematicAudio()
    {
        if (_timer < BlackoutStart && !_skipping)
            return;

        if (!_audioCaptured)
        {
            _audioCaptured = true;
            _originalMusicVolume = Main.musicVolume;
            _originalSoundVolume = Main.soundVolume;
            _originalAmbientVolume = Main.ambientVolume;
            _originalMusicFades = (float[])Main.musicFade.Clone();
        }

        float mix = _skipping
            ? _audioMixAtSkip * (1f - EaseSmoother(_skipTimer / (float)SkipDuration))
            : GetNormalAudioMix(_timer);
        mix = MathHelper.Clamp(mix, 0f, 1f);

        Main.soundVolume = _originalSoundVolume * (1f - mix);
        Main.ambientVolume = _originalAmbientVolume * (1f - mix);
        Main.musicVolume = MathHelper.Clamp(
            _originalMusicVolume * MathHelper.Lerp(1f, CinematicMusicGain, mix),
            0f,
            1f);

        int cinematicMusicSlot = MusicLoader.GetMusicSlot("Luxcinder/" + MusicPath);
        for (int i = 1; i < Main.musicFade.Length; i++)
        {
            if (i == cinematicMusicSlot)
                continue;

            float originalFade = i < _originalMusicFades.Length ? _originalMusicFades[i] : 0f;
            Main.musicFade[i] = originalFade * (1f - mix);
        }

        if (cinematicMusicSlot > 0 && cinematicMusicSlot < Main.musicFade.Length)
            Main.musicFade[cinematicMusicSlot] = Math.Max(Main.musicFade[cinematicMusicSlot], mix);
    }

    private static float GetNormalAudioMix(int time)
    {
        if (time < RestoreStart)
            return EaseSmoother((time - BlackoutStart) / (float)AudioFadeTime);

        return 1f - EaseSmoother((time - RestoreStart) / (float)(EndTime - RestoreStart));
    }

    private static void RestoreAudio()
    {
        if (!_audioCaptured || Main.dedServ)
            return;

        Main.musicVolume = _originalMusicVolume;
        Main.soundVolume = _originalSoundVolume;
        Main.ambientVolume = _originalAmbientVolume;
        if (_originalMusicFades != null)
            Array.Copy(_originalMusicFades, Main.musicFade, Math.Min(_originalMusicFades.Length, Main.musicFade.Length));
        _audioCaptured = false;
        _originalMusicVolume = 0f;
        _originalSoundVolume = 0f;
        _originalAmbientVolume = 0f;
        _originalMusicFades = null;
        _audioMixAtSkip = 0f;
    }

    private static float EaseSmooth(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * (3f - 2f * value);
    }

    private static float EaseOutCubic(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        float inverse = 1f - value;
        return 1f - inverse * inverse * inverse;
    }

    private static float EaseSmoother(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}

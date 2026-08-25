using System;
using System.Collections.Generic;
using System.Text;
using Luxcinder.Content.Projectiles.Mission;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Functions.PlotSectionUI;

public sealed class LuxMysticScrollCinematicSystem : ModSystem
{
    private enum CinematicState
    {
        Inactive,
        Playing,
        AwaitingExitInput,
        Exiting,
        Skipping,
    }

    private const int BlackoutStart = 81;
    private const int SkyBlackEnd = 297;
    private const int GroundBlackStart = 130;
    private const int GroundBlackEnd = 335;
    private const int FragmentStart = 356;
    private const int FragmentInterval = 358;
    private const int FragmentFadeTime = 110;
    private const int TextFadeInTime = 90;
    private const int TextFadeOutTime = 120;
    private const int FinalFragmentStart = FragmentStart + FragmentInterval * 4;
    private const int ExitPromptStart = FinalFragmentStart + 120;
    private const int ExitPromptReadyTime = ExitPromptStart + FragmentFadeTime;
    private const int FadeStart = 2320;
    private const int RestoreStart = 2500;
    internal const int ScrollReturnDropDuration = 108;
    private const int ScrollReturnFadeStart = 42;
    private const int ScrollReturnFadeDuration = 66;
    internal const int CinematicTimelineDuration = RestoreStart + ScrollReturnDropDuration;
    private const int EndTime = CinematicTimelineDuration;
    private const int SkipDuration = 162;
    private const int AudioFadeTime = 180;
    private const float CinematicMusicGain = 1.35f;
    private const float FragmentCompositionScale = 1f;
    private const float ScrollStoryLiftScreenRatio = 0.15f;
    private const float CinematicPlayerShadow = 0.15f;
    private const int FloatingFragmentCount = 6;
    private const float FragmentFloatSpeedMultiplier = 1.25f;
    private const float ExitPromptScale = 1f;

    private const string ScrollTexturePath = "Luxcinder/Content/Items/Mission/LuxMysticScroll";
    private const string ReadScrollTexturePath = "Luxcinder/Content/Items/Mission/LuxMysticScroll2";
    private const string FragmentTexturePrefix = "Luxcinder/Functions/PlotSectionUI/PlotFragment";
    internal const string MusicPath = "Assets/Music/MainStory/LuxElegy";

    private static Asset<Texture2D> _scrollTexture;
    private static Asset<Texture2D> _readScrollTexture;
    private static Asset<Texture2D> _crossGlowTexture;
    private static Asset<Texture2D>[] _fragmentTextures;
    private static Asset<Texture2D> _exitPromptTexture;
    private static readonly float[] FragmentFloatPhase = new float[FloatingFragmentCount];
    private static readonly float[] FragmentFloatSpeedX = new float[FloatingFragmentCount];
    private static readonly float[] FragmentFloatSpeedY = new float[FloatingFragmentCount];
    private static readonly float[] FragmentFloatAmplitudeX = new float[FloatingFragmentCount];
    private static readonly float[] FragmentFloatAmplitudeY = new float[FloatingFragmentCount];
    private static CinematicState _state;
    private static bool _inputPressedThisTick;
    private static bool _escapeWasDown;
    private static int _timer;
    private static int _skipTimer;
    private static int _visualTimeAtSkip;
    private static float _skyAlphaAtSkip;
    private static float _groundAlphaAtSkip;
    private static Vector2 _scrollStartWorldPosition;
    private static Vector2 _scrollReturnStartWorldPosition;
    private static Vector2 _scrollReturnTargetWorldPosition;
    private static bool _scrollReturnInitialized;
    private static bool _audioCaptured;
    private static float _originalMusicVolume;
    private static float _originalSoundVolume;
    private static float _originalAmbientVolume;
    private static float[] _originalMusicFades;
    private static float _audioMixAtSkip;

    public static bool IsActive => _state != CinematicState.Inactive;

    internal static bool WantsMusic =>
        IsActive && _state != CinematicState.Skipping && _timer >= BlackoutStart && _timer < RestoreStart;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void Load()
    {
        _scrollTexture = ModContent.Request<Texture2D>(ScrollTexturePath);
        _readScrollTexture = ModContent.Request<Texture2D>(ReadScrollTexturePath);
        _crossGlowTexture = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_CrossGlow");
        _fragmentTextures = new Asset<Texture2D>[5];

        for (int i = 0; i < _fragmentTextures.Length; i++)
            _fragmentTextures[i] = ModContent.Request<Texture2D>(FragmentTexturePrefix + (i + 1));

        _exitPromptTexture = ModContent.Request<Texture2D>(FragmentTexturePrefix + "6");
    }

    public override void Unload()
    {
        Reset();
        _scrollTexture = null;
        _readScrollTexture = null;
        _crossGlowTexture = null;
        _fragmentTextures = null;
        _exitPromptTexture = null;
    }

    public override void OnWorldUnload()
    {
        Reset();
    }

    public static void Start(Player player)
    {
        if (Main.dedServ || Main.gameMenu || IsActive || player == null || player.whoAmI != Main.myPlayer)
            return;

        _state = CinematicState.Playing;
        _inputPressedThisTick = false;
        _escapeWasDown = true;
        _timer = 0;
        _skipTimer = 0;
        _visualTimeAtSkip = 0;
        _scrollStartWorldPosition = player.MountedCenter;
        _scrollReturnStartWorldPosition = default;
        _scrollReturnTargetWorldPosition = default;
        _scrollReturnInitialized = false;
        RandomizeFragmentFloatMotion();
        Main.playerInventory = false;
        player.immune = true;
        player.immuneNoBlink = true;
        player.immuneTime = Math.Max(player.immuneTime, 2);
    }

    public override void PostUpdateEverything()
    {
        if (!IsActive || Main.gameMenu)
            return;

        Main.playerInventory = false;
        bool inputPressed = _inputPressedThisTick || WasExitClickJustPressed();
        _inputPressedThisTick = false;
        bool escapeDown = Main.keyState.IsKeyDown(Keys.Escape);
        if ((_state == CinematicState.Playing || _state == CinematicState.Exiting) &&
            escapeDown && !_escapeWasDown && _timer > 10)
        {
            BeginSkip();
        }
        _escapeWasDown = escapeDown;

        if (_state == CinematicState.Skipping)
        {
            _skipTimer++;
            UpdateCinematicAudio();
            if (_skipTimer >= SkipDuration)
                Reset();
            return;
        }

        if (_state == CinematicState.AwaitingExitInput)
        {
            UpdateCinematicAudio();
            if (inputPressed)
            {
                _timer = FadeStart;
                _state = CinematicState.Exiting;
            }
            return;
        }

        _timer++;
        if (_state == CinematicState.Exiting && _timer >= RestoreStart && !_scrollReturnInitialized)
            InitializeScrollReturn(_timer);

        UpdateCinematicAudio();
        if (_state == CinematicState.Playing && _timer >= ExitPromptReadyTime)
        {
            _state = CinematicState.AwaitingExitInput;
            if (inputPressed)
            {
                _timer = FadeStart;
                _state = CinematicState.Exiting;
            }
            return;
        }

        if (_timer >= EndTime)
            Reset();
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!IsActive)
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
        if (!IsActive || Main.dedServ)
            return true;

        SpriteBatch spriteBatch = Main.spriteBatch;
        bool skipping = _state == CinematicState.Skipping;
        int visualTime = skipping ? _visualTimeAtSkip : _timer;
        float skipOpacity = skipping ? 1f - EaseSmooth(_skipTimer / (float)SkipDuration) : 1f;
        GetDarkness(visualTime, out float skyAlpha, out float groundAlpha);

        if (skipping)
        {
            skyAlpha = _skyAlphaAtSkip * skipOpacity;
            groundAlpha = _groundAlphaAtSkip * skipOpacity;
        }

        DrawDarkening(spriteBatch, visualTime, skyAlpha, groundAlpha);
        DrawCinematicPlayer(visualTime, Math.Max(skyAlpha, groundAlpha));
        DrawScrollAscension(spriteBatch, visualTime, skipOpacity);
        DrawFragments(spriteBatch, visualTime, skipOpacity);
        DrawExitPrompt(spriteBatch, visualTime, skipOpacity);
        return true;
    }

    private static bool DrawCaptionLayer()
    {
        if (!IsActive || Main.dedServ)
            return true;

        bool skipping = _state == CinematicState.Skipping;
        int visualTime = skipping ? _visualTimeAtSkip : _timer;
        float skipOpacity = skipping ? 1f - EaseSmooth(_skipTimer / (float)SkipDuration) : 1f;
        DrawFragmentText(Main.spriteBatch, visualTime, skipOpacity);
        return true;
    }

    private static void DrawDarkening(SpriteBatch spriteBatch, int visualTime, float skyAlpha, float groundAlpha)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float atmosphere = Math.Max(skyAlpha, groundAlpha);
        if (atmosphere <= 0.001f)
            return;

        if (visualTime < GroundBlackEnd)
        {
            float progress = EaseSmoother(MathHelper.Clamp(
                (visualTime - BlackoutStart) / (float)(GroundBlackEnd - BlackoutStart),
                0f,
                1f));
            DrawPageTurnBlackout(spriteBatch, pixel, progress, atmosphere);
            return;
        }

        spriteBatch.Draw(
            pixel,
            new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
            Color.Black * atmosphere);
    }

    private static void DrawPageTurnBlackout(SpriteBatch spriteBatch, Texture2D pixel, float progress, float opacity)
    {
        const int bands = 96;
        const float edgeFeather = 18f;
        float width = Main.screenWidth;
        float height = Main.screenHeight;
        float diagonal = progress * (width + height);

        for (int band = 0; band < bands; band++)
        {
            float y = height * band / bands;
            float nextY = height * (band + 1) / bands;
            float normalizedY = (y + nextY) * 0.5f / height;
            float curl = (float)Math.Sin(normalizedY * MathHelper.Pi) * (1f - progress) * 26f;
            float boundary = diagonal - (y + nextY) * 0.5f + curl;

            if (boundary <= -edgeFeather)
                continue;

            int top = (int)y;
            int bandHeight = Math.Max(1, (int)Math.Ceiling(nextY) - top);
            int solidWidth = (int)MathHelper.Clamp(boundary - edgeFeather * 0.5f, 0f, width);
            if (solidWidth > 0)
            {
                spriteBatch.Draw(
                    pixel,
                    new Rectangle(0, top, solidWidth, bandHeight),
                    Color.Black * opacity);
            }

            float featherStart = MathHelper.Clamp(boundary - edgeFeather * 0.5f, 0f, width);
            float featherEnd = MathHelper.Clamp(boundary + edgeFeather * 0.5f, 0f, width);
            int featherWidth = (int)Math.Ceiling(featherEnd - featherStart);
            if (featherWidth > 0)
            {
                spriteBatch.Draw(
                    pixel,
                    new Rectangle((int)featherStart, top, featherWidth, bandHeight),
                    Color.Black * (opacity * 0.62f));
            }
        }
    }

    private static void DrawCinematicPlayer(int visualTime, float darknessOpacity)
    {
        if (visualTime < FragmentStart || darknessOpacity <= 0.001f)
            return;

        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead)
            return;

        float shadow = 1f - (1f - CinematicPlayerShadow) * darknessOpacity;
        Main.PlayerRenderer.DrawPlayer(
            Main.Camera,
            player,
            player.position,
            player.fullRotation,
            player.fullRotationOrigin,
            shadow,
            1f);
    }

    private static void DrawScrollAscension(SpriteBatch spriteBatch, int visualTime, float skipOpacity)
    {
        if (_scrollTexture == null)
            return;

        float loopTime = (float)(Main.GameUpdateCount % 1000000UL) / 1.8f;
        Vector2 position = GetScrollHoverScreenPosition(visualTime, loopTime);
        float returnProgress = GetScrollReturnProgress();
        float morphProgress = GetScrollMorphProgress();
        if (_scrollReturnInitialized && returnProgress > 0f)
        {
            Vector2 worldPosition = Vector2.Lerp(
                _scrollReturnStartWorldPosition,
                _scrollReturnTargetWorldPosition,
                returnProgress);
            position = worldPosition - Main.screenPosition;
        }

        float appearance = EaseSmoother(MathHelper.Clamp(visualTime / 32f, 0f, 1f));
        float opacity = appearance * (_state == CinematicState.Skipping ? 1f : skipOpacity);
        float charge = EaseSmoother(MathHelper.Clamp((visualTime - 50f) / 212f, 0f, 1f));
        float structuredGlowOpacity = 1f - EaseSmoother(MathHelper.Clamp((visualTime - FragmentStart) / 150f, 0f, 1f));
        float scale = MathHelper.Lerp(1f, 1.58f, charge);
        float rotation = (float)Math.Sin(loopTime * 0.045f) * 0.055f;
        rotation = MathHelper.Lerp(
            rotation,
            LuxMysticScrollAscensionProjectile.GetRotation(visualTime),
            returnProgress);
        float glowOpacity = opacity * (1f - returnProgress);

        DrawScrollGlow(spriteBatch, position, loopTime, charge, structuredGlowOpacity, glowOpacity);
        Texture2D normalTexture = _scrollTexture.Value;
        Texture2D readTexture = _readScrollTexture.Value;
        float droppedItemScale = Math.Min(
            1f,
            LuxMysticScrollAscensionProjectile.DroppedItemVisualMaxPixels /
            Math.Max(1f, Math.Max(readTexture.Width, readTexture.Height)));
        scale = MathHelper.Lerp(scale, droppedItemScale, morphProgress);
        Vector2 normalOrigin = normalTexture.Size() * 0.5f;
        Vector2 readOrigin = readTexture.Size() * 0.5f;
        float normalOpacity = opacity * (1f - morphProgress);
        float readOpacity = opacity * morphProgress;

        spriteBatch.Draw(normalTexture, position, null, Color.White * normalOpacity, rotation, normalOrigin, scale, SpriteEffects.None, 0f);
        spriteBatch.Draw(readTexture, position, null, Color.White * readOpacity, rotation, readOrigin, scale, SpriteEffects.None, 0f);
        Color sanctifiedTint = new Color(255, 220, 112, 0) * (charge * glowOpacity * 0.55f);
        spriteBatch.Draw(normalTexture, position, null, sanctifiedTint * (1f - morphProgress), -rotation, normalOrigin, scale * 1.07f, SpriteEffects.None, 0f);
        spriteBatch.Draw(readTexture, position, null, sanctifiedTint * morphProgress, -rotation, readOrigin, scale * 1.07f, SpriteEffects.None, 0f);
    }

    private static Vector2 GetScrollHoverScreenPosition(int visualTime, float loopTime)
    {
        float rise = EaseOutCubic(MathHelper.Clamp(
            visualTime / (float)LuxMysticScrollAscensionProjectile.RiseTime,
            0f,
            1f));
        Vector2 start = _scrollStartWorldPosition - Main.screenPosition;
        Vector2 target = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.27f);
        Vector2 position = Vector2.Lerp(start, target, rise);
        float storyLift = EaseSmoother(MathHelper.Clamp(
            (visualTime - FragmentStart) / (float)FragmentFadeTime,
            0f,
            1f));
        position.Y -= Main.screenHeight * ScrollStoryLiftScreenRatio * storyLift;
        position.Y += (float)Math.Sin(loopTime * 0.075f) * 6f * rise;
        return position;
    }

    private static void InitializeScrollReturn(int visualTime)
    {
        float loopTime = (float)(Main.GameUpdateCount % 1000000UL) / 1.8f;
        _scrollReturnStartWorldPosition =
            GetScrollHoverScreenPosition(visualTime, loopTime) + Main.screenPosition;

        Player player = Main.LocalPlayer;
        Vector2 target = player != null && player.active
            ? player.MountedCenter - Vector2.UnitY * 180f
            : _scrollStartWorldPosition;
        target.Y = Math.Max(target.Y, _scrollReturnStartWorldPosition.Y + 160f);
        _scrollReturnTargetWorldPosition = target;
        _scrollReturnInitialized = true;
    }

    private static float GetScrollReturnProgress()
    {
        if (!_scrollReturnInitialized)
            return 0f;

        float raw = _state == CinematicState.Skipping
            ? _skipTimer / (float)SkipDuration
            : (_timer - RestoreStart) / (float)ScrollReturnDropDuration;
        return EaseSmoother(raw);
    }

    private static float GetScrollMorphProgress()
    {
        if (!_scrollReturnInitialized)
            return 0f;

        float raw = _state == CinematicState.Skipping
            ? (_skipTimer - ScrollReturnFadeStart) /
              (float)Math.Max(1, SkipDuration - ScrollReturnFadeStart)
            : (_timer - RestoreStart - ScrollReturnFadeStart) /
              (float)ScrollReturnFadeDuration;
        return EaseSmoother(raw);
    }

    internal static bool TryGetScrollReturnWorldPose(out Vector2 center, out float rotation, out float progress)
    {
        center = default;
        rotation = 0f;
        progress = GetScrollReturnProgress();
        if (!_scrollReturnInitialized || progress <= 0f)
            return false;

        center = Vector2.Lerp(_scrollReturnStartWorldPosition, _scrollReturnTargetWorldPosition, progress);
        rotation = MathHelper.Lerp(
            GetScrollHoverRotation(),
            LuxMysticScrollAscensionProjectile.GetRotation(_timer),
            progress);
        return true;
    }

    private static float GetScrollHoverRotation()
    {
        float loopTime = (float)(Main.GameUpdateCount % 1000000UL) / 1.8f;
        return (float)Math.Sin(loopTime * 0.045f) * 0.055f;
    }

    private static void DrawScrollGlow(SpriteBatch spriteBatch, Vector2 center, float motionTime, float charge, float structuredGlowOpacity, float opacity)
    {
        if (charge <= 0f || opacity <= 0f)
            return;

        Texture2D glow = _crossGlowTexture.Value;
        Vector2 glowOrigin = glow.Size() * 0.5f;
        float breathe = 1f + (float)Math.Sin(motionTime * 0.11f) * 0.08f;
        Color gold = new(255, 198, 72, 0);

        spriteBatch.Draw(glow, center, null, gold * (charge * structuredGlowOpacity * opacity * 0.34f), -motionTime * 0.009f, glowOrigin, 0.62f * breathe, SpriteEffects.None, 0f);
        spriteBatch.Draw(glow, center, null, gold * (charge * structuredGlowOpacity * opacity * 0.62f), motionTime * 0.006f, glowOrigin, 1.9f * breathe, SpriteEffects.None, 0f);

        for (int i = 0; i < 28; i++)
        {
            float seed = i * 2.399963f;
            float orbit = 46f + (i % 7) * 9f + charge * 34f;
            float angle = seed + motionTime * (0.008f + (i % 4) * 0.002f);
            Vector2 particlePosition = center + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * orbit;
            float twinkle = 0.5f + 0.5f * (float)Math.Sin(motionTime * 0.13f + seed * 3f);
            float particleScale = 0.10f + twinkle * 0.13f;
            spriteBatch.Draw(glow, particlePosition, null, gold * (charge * opacity * (0.25f + twinkle * 0.45f)), angle, glowOrigin, particleScale, SpriteEffects.None, 0f);
        }
    }

    private static void DrawFragments(SpriteBatch spriteBatch, int visualTime, float skipOpacity)
    {
        if (visualTime < FragmentStart || _fragmentTextures == null)
            return;

        float scale = FragmentCompositionScale;
        Vector2 center = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float globalFade = 1f - EaseSmooth(MathHelper.Clamp((visualTime - FadeStart) / (float)(RestoreStart - FadeStart), 0f, 1f));
        float opacityMultiplier = globalFade * skipOpacity;
        for (int i = 0; i < _fragmentTextures.Length; i++)
        {
            float localTime = visualTime - (FragmentStart + i * FragmentInterval);
            if (localTime <= 0f)
                continue;

            float entryOpacity = EaseSmoother(MathHelper.Clamp(localTime / FragmentFadeTime, 0f, 1f));
            float opacity = entryOpacity * opacityMultiplier;

            Texture2D texture = _fragmentTextures[i].Value;
            Vector2 origin = texture.Size() * 0.5f;
            Vector2 floatOffset = GetFragmentFloatOffset(i, 1f);
            spriteBatch.Draw(texture, center + floatOffset, null, Color.White * opacity, 0f, origin, scale, SpriteEffects.None, 0f);
        }
    }

    private static void DrawExitPrompt(SpriteBatch spriteBatch, int visualTime, float skipOpacity)
    {
        if (visualTime < ExitPromptStart || _exitPromptTexture == null)
            return;

        float appear = EaseSmoother(MathHelper.Clamp(
            (visualTime - ExitPromptStart) / (float)FragmentFadeTime,
            0f,
            1f));
        float exitFade = 1f - EaseSmooth(MathHelper.Clamp(
            (visualTime - FadeStart) / (float)(RestoreStart - FadeStart),
            0f,
            1f));
        float opacity = appear * exitFade * skipOpacity;
        if (opacity <= 0.001f)
            return;

        Texture2D texture = _exitPromptTexture.Value;
        Vector2 position = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        position += GetFragmentFloatOffset(5, 1.45f);
        spriteBatch.Draw(
            texture,
            position,
            null,
            Color.White * opacity,
            0f,
            texture.Size() * 0.5f,
            ExitPromptScale,
            SpriteEffects.None,
            0f);
    }

    private static Vector2 GetFragmentFloatOffset(int index, float amplitudeMultiplier)
    {
        float time = (float)(Main.GameUpdateCount % 1000000UL);
        return new Vector2(
            (float)Math.Sin(time * FragmentFloatSpeedX[index] * FragmentFloatSpeedMultiplier + FragmentFloatPhase[index]) * FragmentFloatAmplitudeX[index] * amplitudeMultiplier,
            (float)Math.Sin(time * FragmentFloatSpeedY[index] * FragmentFloatSpeedMultiplier + FragmentFloatPhase[index] * 1.37f) * FragmentFloatAmplitudeY[index] * amplitudeMultiplier);
    }

    private static void RandomizeFragmentFloatMotion()
    {
        for (int i = 0; i < FloatingFragmentCount; i++)
        {
            FragmentFloatPhase[i] = Main.rand.NextFloat(MathHelper.TwoPi);
            FragmentFloatSpeedX[i] = Main.rand.NextFloat(0.0062f, 0.0105f);
            FragmentFloatSpeedY[i] = Main.rand.NextFloat(0.0048f, 0.0084f);
            FragmentFloatAmplitudeX[i] = Main.rand.NextFloat(3.0f, 5.6f);
            FragmentFloatAmplitudeY[i] = Main.rand.NextFloat(4.0f, 7.4f);
        }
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
                : FadeStart;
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
        _state = CinematicState.Skipping;
        _skipTimer = 0;
        _visualTimeAtSkip = _timer;
        GetDarkness(_visualTimeAtSkip, out _skyAlphaAtSkip, out _groundAlphaAtSkip);
        InitializeScrollReturn(_visualTimeAtSkip);
    }

    private static void Reset()
    {
        RestoreAudio();
        _state = CinematicState.Inactive;
        _inputPressedThisTick = false;
        _escapeWasDown = false;
        _timer = 0;
        _skipTimer = 0;
        _visualTimeAtSkip = 0;
        _skyAlphaAtSkip = 0f;
        _groundAlphaAtSkip = 0f;
        _scrollStartWorldPosition = default;
        _scrollReturnStartWorldPosition = default;
        _scrollReturnTargetWorldPosition = default;
        _scrollReturnInitialized = false;
    }

    internal static void CaptureInputForCurrentTick()
    {
        if (IsActive && WasExitClickJustPressed())
            _inputPressedThisTick = true;
    }

    private static bool WasExitClickJustPressed()
    {
        if (!Main.hasFocus)
            return false;

        return PlayerInput.Triggers.JustPressed.MouseLeft;
    }

    private static void UpdateCinematicAudio()
    {
        bool skipping = _state == CinematicState.Skipping;
        if (_timer < BlackoutStart && !skipping)
            return;

        if (!_audioCaptured)
        {
            _audioCaptured = true;
            _originalMusicVolume = Main.musicVolume;
            _originalSoundVolume = Main.soundVolume;
            _originalAmbientVolume = Main.ambientVolume;
            _originalMusicFades = (float[])Main.musicFade.Clone();
        }

        float mix = skipping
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

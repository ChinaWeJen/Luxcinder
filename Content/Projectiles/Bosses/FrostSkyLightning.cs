using System;
using Luxcinder.Assets.Register;
using Luxcinder.Common.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses;

/// <summary>
/// Square lightning zone left behind by 冰雷天闪's portal charge. Warns with a pixel "[!]"
/// zone, then gets struck by a vertical sky bolt for a short window.
/// ai0: warning countdown (spawned with WarningTicks + 1); ai1: square size.
/// </summary>
public sealed class FrostSkyLightning : ModProjectile
{
    public const int WarningTicks = 42;
    public const int ActiveTicks = 14;
    public const float DefaultSize = 64f;
    public const int AlertFrameCount = 2;
    public const int AlertFrameDurationTicks = 5;
    public const int AlertFrameSize = 20;
    public const int WhitePillarTicks = 5;
    public const int ArcFrameCount = 4;
    public const int ArcFrameTicks = 2;
    /// <summary>The arc silhouette occupies 64 of the 384 texture pixels, so quad width = icon width * 6.</summary>
    public const float ArcQuadWidthPerAlertIcon = 6f;
    public const float FrostSkyPillarMaxDrop = 4096f;
    public const float FrostSkyPillarProbeStep = 8f;
    /// <summary>The white pillar texture is drawn narrower than the arc afterimage quad so it reads as the bright core.</summary>
    public const float WhitePillarWidthScale = 0.15f;
    private const string AlertTexturePath = "Luxcinder/Assets/Textures/Particles/FrostSkyAlert";
    private const string PillarTexturePath = "Luxcinder/Assets/Textures/Particles/FrostThunderPillar";
    private const string ArcTexturePath = "Luxcinder/Assets/Textures/Particles/FrostThunderArcs";
    private const string EnergyTexturePath = "Luxcinder/Assets/Textures/Particles/FrostThunderEnergy";
    private const string FlowTexturePath = "Luxcinder/Assets/Textures/Particles/FrostThunderFlow";
    private const string GlowTexturePath = "Luxcinder/Assets/Textures/Particles/FrostThunderGlow";
    private const string NoiseTexturePath = "Luxcinder/Assets/Textures/SoftNoise";
    private const string ThunderSoundPath = "Luxcinder/Assets/Sounds/Boss/FrostBitingGiantWorm/Thunder";
    private static readonly SoundStyle ThunderSound = new(ThunderSoundPath)
    {
        Volume = 0.55f,
        PitchVariance = 0.12f,
        // MaxInstances = 0: no limit, so every lightning strike plays its own thunder once
        // instead of cutting off earlier strikes.
        MaxInstances = 0
    };
    private static Texture2D _pillarPixel;

    /// <summary>Ice-blue tint applied to the residual arc column behind the white pillar.</summary>
    public static readonly Color ArcAfterimageTint = new(115, 205, 255);

    /// <summary>Alternates the two "[!]" frames (yellow/blue) while the zone is warning.</summary>
    public static int GetAlertFrameIndex(int elapsedTicks)
        => (Math.Max(0, elapsedTicks) / AlertFrameDurationTicks) % AlertFrameCount;

    /// <summary>White pillar opacity: full on the first strike tick, gone after WhitePillarTicks.</summary>
    public static float GetWhitePillarFade(int strikeTick, int activeTicks)
    {
        if (activeTicks <= 0)
            return 0f;
        return MathHelper.Clamp((WhitePillarTicks + 1 - strikeTick) / (float)WhitePillarTicks, 0f, 1f);
    }

    /// <summary>Display width of the [!] warning icon in pixels; the lightning pillar width follows it.</summary>
    public static float GetAlertIconSize(float zoneSize)
        => MathHelper.Clamp(zoneSize * 0.40f, 26f, 64f);

    public static float GetFrostSkyPillarWidth(float zoneSize)
        => GetAlertIconSize(zoneSize) * ArcQuadWidthPerAlertIcon;

    /// <summary>
    /// Casts the vertical lightning strip (width = [!] icon width) downward from the zone center
    /// until it meets a solid block; returns the world Y of that block top (or max fallback).
    /// </summary>
    public static float MeasureFrostSkyPillarGroundY(float centerX, float startWorldY, float zoneSize)
    {
        int width = Math.Max(8, (int)MathF.Ceiling(GetAlertIconSize(zoneSize)));
        float left = centerX - width * 0.5f;
        float maxY = startWorldY + FrostSkyPillarMaxDrop;
        for (float y = startWorldY; y <= maxY; y += FrostSkyPillarProbeStep)
        {
            if (Collision.SolidCollision(new Vector2(left, y), width, (int)FrostSkyPillarProbeStep))
            {
                // Refine the exact top inside the first hit step.
                float refineStart = MathF.Max(startWorldY, y - FrostSkyPillarProbeStep + 1f);
                for (float ry = refineStart; ry <= y + FrostSkyPillarProbeStep; ry += 1f)
                {
                    if (Collision.SolidCollision(new Vector2(left, ry), width, 1))
                        return ry;
                }
                return y;
            }
        }
        return maxY;
    }

    private void ComputePillarQuad(Vector2 screenCenter, float size,
        out Vector2 drawPosition, out float pillarWidth, out float pillarHeight)
    {
        pillarWidth = GetFrostSkyPillarWidth(size);
        float groundWorldY = MeasureFrostSkyPillarGroundY(Projectile.Center.X, Projectile.Center.Y, size);
        float bottomScreenY = groundWorldY - Main.screenPosition.Y;
        float topScreenY = MathF.Min(-80f, screenCenter.Y - 900f);
        pillarHeight = MathF.Max(1f, bottomScreenY - topScreenY);
        drawPosition = new Vector2(screenCenter.X, topScreenY + pillarHeight * 0.5f);
    }

    /// <summary>Horizontal strip frame index for the animated arc column / ground-impact afterimage.</summary>
    public static int GetArcFrameIndex(int strikeTick)
        => (Math.Max(0, strikeTick - 1) / ArcFrameTicks) % ArcFrameCount;

    /// <summary>Residual arc column opacity: stays visible after the white pillar vanishes, then fades.</summary>
    public static float GetArcAfterimageFade(int strikeTick, int activeTicks)
    {
        if (activeTicks <= 0)
            return 0f;
        int afterimageTicks = Math.Max(1, activeTicks - WhitePillarTicks);
        return MathHelper.Clamp((activeTicks - strikeTick + 1f) / afterimageTicks, 0f, 1f);
    }

    public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_SharpTearClean";

    public override void SetDefaults()
    {
        Projectile.width = (int)DefaultSize;
        Projectile.height = (int)DefaultSize;
        Projectile.aiStyle = -1;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 140;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.scale = 1f;
        CooldownSlot = ImmunityCooldownID.Bosses;
    }

    private float ZoneSize => MathF.Max(8f, Projectile.ai[1]);

    private float ActiveTickCount => Projectile.ai[2] > 0f ? Projectile.ai[2] : ActiveTicks;

    private bool IsStriking =>
        Projectile.ai[0] <= 0f
        && Projectile.localAI[1] >= 1f
        && Projectile.localAI[1] <= ActiveTickCount;

    public override bool? CanDamage() => IsStriking;

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!IsStriking)
            return false;
        // The visible bolt matches the [!] icon width and runs from the sky down to the first
        // solid block; damage must follow that full vertical column instead of only the small
        // square around its center, otherwise flying/jumping inside the bolt misses.
        float iconSize = GetAlertIconSize(ZoneSize);
        float half = iconSize * 0.5f;
        float groundY = MeasureFrostSkyPillarGroundY(Projectile.Center.X, Projectile.Center.Y, ZoneSize);
        int left = (int)MathF.Floor(Projectile.Center.X - half);
        int top = (int)MathF.Floor(Projectile.Center.Y - FrostSkyPillarMaxDrop);
        int bottom = (int)MathF.Ceiling(groundY);
        var column = new Rectangle(left, top, Math.Max(1, (int)MathF.Ceiling(iconSize)), Math.Max(1, bottom - top));
        return column.Intersects(targetHitbox);
    }

    public override void AI()
    {
        if (Projectile.localAI[0] == 0f)
        {
            Projectile.localAI[0] = 1f;
            Projectile.localAI[2] = MathF.Max(1f, Projectile.ai[0] - 1f);
            Vector2 center = Projectile.Center;
            int size = Math.Max(8, (int)ZoneSize);
            Projectile.width = size;
            Projectile.height = size;
            Projectile.position = center - Projectile.Size * 0.5f;
        }

        if (Projectile.ai[0] > 0f)
        {
            Projectile.velocity = Vector2.Zero;
            Projectile.ai[0] -= 1f;
            if (Projectile.ai[0] > 0f)
                return;
        }

        Projectile.localAI[1] += 1f;
        if (Projectile.localAI[1] > ActiveTickCount)
        {
            Projectile.Kill();
            return;
        }

        if (Main.netMode == NetmodeID.Server)
            return;

        if (Projectile.localAI[1] == 1f)
            SoundEngine.PlaySound(ThunderSound with { Pitch = -0.05f }, Projectile.Center);
        Lighting.AddLight(Projectile.Center, 0.22f, 0.46f, 0.72f);
        if (Main.rand.NextBool(2))
        {
            float half = ZoneSize * 0.5f;
            Vector2 dustPosition = Projectile.Center + new Vector2(
                Main.rand.NextFloat(-half, half),
                Main.rand.NextFloat(-half, half));
            Dust dust = Dust.NewDustPerfect(
                dustPosition,
                DustID.IceTorch,
                Main.rand.NextVector2Circular(0.8f, 0.8f),
                120,
                new Color(160, 225, 255),
                1.1f);
            dust.noGravity = true;
        }
    }

    private static float NextJitter(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0xFFFFFF) / (float)0x1000000 * 2f - 1f;
    }

    private static void DrawLine(Texture2D pixel, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float length = delta.Length();
        if (length <= 0.001f)
            return;
        Main.EntitySpriteDraw(
            pixel,
            from,
            new Rectangle(0, 0, 1, 1),
            color,
            delta.ToRotation(),
            new Vector2(0f, 0.5f),
            new Vector2(length, thickness),
            SpriteEffects.None);
    }

    private static void DrawBox(Texture2D pixel, Vector2 screenCenter, float size, Color fill, Color border)
    {
        Vector2 topLeft = screenCenter - new Vector2(size * 0.5f, size * 0.5f);
        Main.EntitySpriteDraw(pixel, screenCenter, new Rectangle(0, 0, 1, 1), fill, 0f,
            new Vector2(0.5f, 0.5f), new Vector2(size, size), SpriteEffects.None);
        float edge = MathF.Max(2f, size * 0.03f);
        Main.EntitySpriteDraw(pixel, topLeft, new Rectangle(0, 0, 1, 1), border, 0f,
            new Vector2(size * 0.5f, 0f), new Vector2(size, edge), SpriteEffects.None);
        Main.EntitySpriteDraw(pixel, topLeft, new Rectangle(0, 0, 1, 1), border, 0f,
            new Vector2(size * 0.5f, size), new Vector2(size, edge), SpriteEffects.None);
        Main.EntitySpriteDraw(pixel, topLeft, new Rectangle(0, 0, 1, 1), border, 0f,
            new Vector2(edge * 0.5f, size * 0.5f), new Vector2(edge, size), SpriteEffects.None);
        Main.EntitySpriteDraw(pixel, topLeft, new Rectangle(0, 0, 1, 1), border, 0f,
            new Vector2(size - edge * 0.5f, size * 0.5f), new Vector2(edge, size), SpriteEffects.None);
    }

    private static void DrawExclamationBox(Texture2D pixel, Vector2 screenCenter, float size, Color color)
    {
        DrawBox(pixel, screenCenter, size, color * 0.12f, color);
        float brightness = MathHelper.Clamp(color.R / 140f, 0f, 1f);
        Color mark = new Color(240, 252, 255, 0) * brightness;
        float barWidth = Math.Max(2f, size * 0.14f);
        float barHeight = size * 0.42f;
        Main.EntitySpriteDraw(pixel, screenCenter - new Vector2(0f, size * 0.12f), new Rectangle(0, 0, 1, 1), mark, 0f,
            new Vector2(0.5f, 0f), new Vector2(barWidth, barHeight), SpriteEffects.None);
        float dot = Math.Max(2f, size * 0.14f);
        Main.EntitySpriteDraw(pixel, screenCenter + new Vector2(0f, size * 0.29f), new Rectangle(0, 0, 1, 1), mark, 0f,
            new Vector2(0.5f, 0f), new Vector2(dot, dot), SpriteEffects.None);
    }

    private void DrawWarning()
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null)
            return;
        float size = ZoneSize;
        int elapsed = (int)Math.Clamp(Projectile.localAI[2] - Projectile.ai[0], 0f, 1000f);
        Vector2 center = Projectile.Center - Main.screenPosition;
        // The [!] icon is already a 2-frame texture animation, so the zone frame stays steady
        // instead of adding an extra sinusoidal blink on top of it.
        Color border = new Color(130, 215, 255, 0) * 0.90f;
        Color fill = new Color(80, 170, 255, 0) * 0.18f;
        DrawBox(pixel, center, size, fill, border);
        float boxSize = GetAlertIconSize(size);
        DrawAlertGlow(pixel, center, boxSize);
        Texture2D alertTexture = TextureCache.Get(AlertTexturePath);
        if (alertTexture != null && !alertTexture.IsDisposed)
        {
            int frame = GetAlertFrameIndex(elapsed);
            var frameRect = new Rectangle(frame * AlertFrameSize, 0, AlertFrameSize, AlertFrameSize);
            float scale = boxSize / AlertFrameSize;
            Main.EntitySpriteDraw(alertTexture, center, frameRect, Color.White, 0f,
                new Vector2(AlertFrameSize * 0.5f), scale, SpriteEffects.None);
        }
        else
        {
            DrawExclamationBox(pixel, center, boxSize, new Color(140, 225, 255, 0) * 0.90f);
        }
    }

    private static void DrawAlertGlow(Texture2D pixel, Vector2 screenCenter, float iconSize)
    {
        float ring = MathF.Max(2f, iconSize * 0.055f);
        for (int layer = 4; layer >= 0; layer--)
        {
            float outerSize = iconSize + ring * 2f * (layer + 1);
            Color color = layer switch
            {
                0 => new Color(150, 235, 255, 0) * 0.75f,
                1 => new Color(95, 205, 245, 0) * 0.48f,
                2 => new Color(70, 180, 255, 0) * 0.30f,
                3 => new Color(50, 150, 255, 0) * 0.18f,
                _ => new Color(40, 130, 255, 0) * 0.10f
            };
            DrawSquareRing(pixel, screenCenter, outerSize, ring, color);
        }
    }

    private static void DrawSquareRing(Texture2D pixel, Vector2 screenCenter, float size, float thickness, Color color)
    {
        float half = size * 0.5f;
        float edge = thickness;
        float sideHeight = MathF.Max(0f, size - edge * 2f);
        Main.EntitySpriteDraw(pixel, screenCenter + new Vector2(0f, -half + edge * 0.5f),
            new Rectangle(0, 0, 1, 1), color, 0f, new Vector2(0.5f, 0.5f), new Vector2(size, edge), SpriteEffects.None);
        Main.EntitySpriteDraw(pixel, screenCenter + new Vector2(0f, half - edge * 0.5f),
            new Rectangle(0, 0, 1, 1), color, 0f, new Vector2(0.5f, 0.5f), new Vector2(size, edge), SpriteEffects.None);
        if (sideHeight <= 0f)
            return;
        Main.EntitySpriteDraw(pixel, screenCenter + new Vector2(-half + edge * 0.5f, 0f),
            new Rectangle(0, 0, 1, 1), color, 0f, new Vector2(0.5f, 0.5f), new Vector2(edge, sideHeight), SpriteEffects.None);
        Main.EntitySpriteDraw(pixel, screenCenter + new Vector2(half - edge * 0.5f, 0f),
            new Rectangle(0, 0, 1, 1), color, 0f, new Vector2(0.5f, 0.5f), new Vector2(edge, sideHeight), SpriteEffects.None);
    }

    private void DrawStrike()
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null)
            return;
        float size = ZoneSize;
        float fade = 1f - MathHelper.Clamp((Projectile.localAI[1] - 1f) / ActiveTickCount, 0f, 1f);
        Vector2 center = Projectile.Center - Main.screenPosition;

        Color flash = new Color(140, 220, 255, 0) * (0.28f + 0.36f * fade);
        Main.EntitySpriteDraw(pixel, center, new Rectangle(0, 0, 1, 1), flash, 0f,
            new Vector2(0.5f, 0.5f), new Vector2(size, size), SpriteEffects.None);
        DrawBox(pixel, center, size, new Color(190, 240, 255, 0) * (0.25f * fade),
            new Color(225, 248, 255, 0) * (0.65f + 0.35f * fade));

        if (TryDrawPillarTextures(center, size))
            return;
        DrawPixelFallbackBolt(pixel, center, size, fade);
    }

    private bool TryDrawPillarTextures(Vector2 center, float size)
    {
        Texture2D arcs = TextureCache.Get(ArcTexturePath);
        Texture2D pillar = TextureCache.Get(PillarTexturePath);
        if (arcs is not { IsDisposed: false } || pillar is not { IsDisposed: false })
            return false;
        Texture2D energy = TextureCache.Get(EnergyTexturePath);
        Texture2D flow = TextureCache.Get(FlowTexturePath);
        Texture2D glow = TextureCache.Get(GlowTexturePath);
        Texture2D noise = TextureCache.Get(NoiseTexturePath);
        Effect effect = LuxShader.FrostThunderPillar;
        if (effect is { IsDisposed: false }
            && Main.instance?.GraphicsDevice != null
            && energy is { IsDisposed: false }
            && flow is { IsDisposed: false }
            && glow is { IsDisposed: false }
            && noise is { IsDisposed: false })
        {
            return DrawBakedPillar(effect, arcs, pillar, energy, flow, glow, noise, center, size);
        }
        return DrawTexturedPillar(arcs, pillar, center, size);
    }

    private bool DrawBakedPillar(Effect effect, Texture2D arcs, Texture2D pillar, Texture2D energy,
        Texture2D flow, Texture2D glow, Texture2D noise, Vector2 center, float size)
    {
        if (_pillarPixel == null || _pillarPixel.IsDisposed)
        {
            _pillarPixel = new Texture2D(Main.instance.GraphicsDevice, 1, 1);
            _pillarPixel.SetData(new[] { Color.White });
        }
        int strikeTick = Math.Max(1, (int)MathF.Round(Projectile.localAI[1]));
        int activeTicks = Math.Max(1, (int)MathF.Round(ActiveTickCount));
        float whitePillarFade = GetWhitePillarFade(strikeTick, activeTicks);
        float arcAfterimageFade = GetArcAfterimageFade(strikeTick, activeTicks);
        ComputePillarQuad(center, size, out Vector2 drawPosition, out float pillarWidth, out float pillarHeight);
        SpriteBatch spriteBatch = Main.spriteBatch;
        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        if (arcAfterimageFade > 0f)
        {
            Viewport viewport = Main.instance.GraphicsDevice.Viewport;
            Matrix projection = Matrix.CreateOrthographicOffCenter(0f, viewport.Width, viewport.Height, 0f, 0f, 1f);
            effect.CurrentTechnique = effect.Techniques[0];
            EffectParameter transform = effect.Parameters["MatrixTransform"];
            if (transform != null)
                transform.SetValue(Main.GameViewMatrix.TransformationMatrix * projection);
            EffectParameter time = effect.Parameters["uTime"];
            if (time != null)
                time.SetValue((float)Main.GlobalTimeWrappedHourly);
            EffectParameter intensity = effect.Parameters["uIntensity"];
            if (intensity != null)
                intensity.SetValue(arcAfterimageFade);
            EffectParameter seed = effect.Parameters["uSeed"];
            if (seed != null)
                seed.SetValue(Projectile.identity * 0.137f);
            EffectParameter frame = effect.Parameters["uFrame"];
            if (frame != null)
                frame.SetValue(GetArcFrameIndex(strikeTick));
            EffectParameter bedParam = effect.Parameters["uBed"];
            if (bedParam != null)
                bedParam.SetValue(arcs);
            EffectParameter flowParam = effect.Parameters["uFlow"];
            if (flowParam != null)
                flowParam.SetValue(flow);
            EffectParameter energyParam = effect.Parameters["uEnergy"];
            if (energyParam != null)
                energyParam.SetValue(energy);
            EffectParameter glowParam = effect.Parameters["uGlow"];
            if (glowParam != null)
                glowParam.SetValue(glow);
            EffectParameter noiseParam = effect.Parameters["uNoise"];
            if (noiseParam != null)
                noiseParam.SetValue(noise);
            effect.CurrentTechnique.Passes[0].Apply();
            spriteBatch.Draw(_pillarPixel, drawPosition, null, Color.White, 0f, new Vector2(0.5f, 0.5f),
                new Vector2(pillarWidth, pillarHeight), SpriteEffects.None, 0f);
        }
        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        if (whitePillarFade > 0f)
        {
            spriteBatch.Draw(pillar, drawPosition, null, Color.White * whitePillarFade, 0f,
                new Vector2(pillar.Width * 0.5f, pillar.Height * 0.5f),
                new Vector2(pillarWidth * WhitePillarWidthScale / pillar.Width, pillarHeight / pillar.Height),
                SpriteEffects.None, 0f);
        }
        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        return true;
    }

    private bool DrawTexturedPillar(Texture2D arcs, Texture2D pillar, Vector2 center, float size)
    {
        int strikeTick = Math.Max(1, (int)MathF.Round(Projectile.localAI[1]));
        int activeTicks = Math.Max(1, (int)MathF.Round(ActiveTickCount));
        float whitePillarFade = GetWhitePillarFade(strikeTick, activeTicks);
        float arcAfterimageFade = GetArcAfterimageFade(strikeTick, activeTicks);
        ComputePillarQuad(center, size, out Vector2 drawPosition, out float pillarWidth, out float pillarHeight);
        SpriteBatch spriteBatch = Main.spriteBatch;
        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        if (arcAfterimageFade > 0f)
        {
            int frameWidth = arcs.Width / ArcFrameCount;
            int frameHeight = arcs.Height;
            int arcFrame = GetArcFrameIndex(strikeTick);
            var frameRect = new Rectangle(arcFrame * frameWidth, 0, frameWidth, frameHeight);
            spriteBatch.Draw(arcs, drawPosition, frameRect, ArcAfterimageTint * arcAfterimageFade, 0f,
                new Vector2(frameWidth * 0.5f, frameHeight * 0.5f),
                new Vector2(pillarWidth / frameWidth, pillarHeight / frameHeight),
                SpriteEffects.None, 0f);
        }
        if (whitePillarFade > 0f)
        {
            spriteBatch.Draw(pillar, drawPosition, null, Color.White * whitePillarFade, 0f,
                new Vector2(pillar.Width * 0.5f, pillar.Height * 0.5f),
                new Vector2(pillarWidth * WhitePillarWidthScale / pillar.Width, pillarHeight / pillar.Height),
                SpriteEffects.None, 0f);
        }
        spriteBatch.End();
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        return true;
    }

    private void DrawPixelFallbackBolt(Texture2D pixel, Vector2 center, float size, float fade)
    {
        Vector2 top = center - new Vector2(0f, 900f);
        Vector2[] points = new Vector2[15];
        uint state = (uint)((Projectile.identity * 73856093) ^ ((int)(Projectile.localAI[1] * 19349663)));
        float amplitude = size * 0.28f;
        points[0] = top;
        points[14] = center;
        for (int i = 1; i < 14; i++)
        {
            float t = i / 14f;
            points[i] = Vector2.Lerp(top, center, t) + new Vector2(NextJitter(ref state) * amplitude, 0f);
        }
        Color glow = new Color(70, 160, 255, 0) * (0.35f * MathF.Max(0.55f, fade));
        Color mid = new Color(160, 228, 255, 0) * (0.85f * MathF.Max(0.65f, fade));
        Color core = new Color(240, 252, 255, 0) * MathF.Max(0.75f, fade);
        float widthScale = MathF.Max(1f, size / 64f);
        for (int layer = 0; layer < 3; layer++)
        {
            Color color = layer switch
            {
                0 => glow,
                1 => mid,
                _ => core
            };
            float thickness = layer switch
            {
                0 => 16f * widthScale,
                1 => 7f * widthScale,
                _ => 3f * widthScale
            };
            for (int i = 0; i < 14; i++)
                DrawLine(pixel, points[i], points[i + 1], color, thickness);
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.ai[0] > 0f)
            DrawWarning();
        else
            DrawStrike();
        return false;
    }
}

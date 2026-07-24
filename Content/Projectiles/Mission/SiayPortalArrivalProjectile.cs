#nullable enable
using System;
using Luxcinder.Content.NPCs.TownNPCs.Siay;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission;

public sealed class SiayPortalArrivalProjectile : ModProjectile
{
    internal const int CameraEnterEndTick = 60;
    internal const int EffectStartTick = 20;
    internal const int OpeningShakeEndTick = 180;
    internal const int BallLightningFullTick = 180;
    internal const int SpaceRevealStartTick = 90;
    internal const int SpaceRevealEndTick = 630;
    internal const int ParticleStreamStartTick = 70;
    internal const int ParticleStreamEndTick = 780;
    internal const int SiayPreviewStartTick = 480;
    internal const int SiayCrossDurationTicks = 72;
    internal const int SiaySilhouetteStartTick = SiayPreviewStartTick + SiayCrossDurationTicks;
    internal const int LaunchTick = 780;
    internal const int CameraRestoreStartTick = 810;
    internal const int LifetimeTicks = 900;
    internal const float CinematicParticipationRadius = 2400f;
    private const int SpawnRetryEndTick = CameraRestoreStartTick;

    private bool _initialSoundPlayed;
    private bool _launchBurstPlayed;
    private bool _spawnResolved;
    private bool _clientTimelineInitialized;
    private static bool _hasActiveLookupCache;
    private static ulong _activeLookupUpdate;
    private static Point _activeLookupPortal;
    private static int _activeLookupProjectileIndex = -1;

    private ref float ElapsedTime => ref Projectile.ai[2];

    internal static bool IsActiveForPortal(Point topLeft)
        => TryGetActiveForPortal(topLeft, out _);

    internal static float GetSpaceReveal(Point topLeft)
    {
        if (global::Luxcinder.LuxcinderWorld.ancientDeepLightPortalActivated)
            return 1f;

        return TryGetActiveForPortal(topLeft, out Projectile projectile)
            ? CalculateSpaceReveal(projectile.ai[2])
            : 0f;
    }

    internal static bool TryGetCinematicTick(Point topLeft, out float tick)
    {
        if (TryGetActiveForPortal(topLeft, out Projectile projectile))
        {
            tick = projectile.ai[2];
            return true;
        }

        tick = -1f;
        return false;
    }

    private static bool TryGetActiveForPortal(Point topLeft, out Projectile projectile)
    {
        if (_hasActiveLookupCache &&
            _activeLookupUpdate == Main.GameUpdateCount &&
            _activeLookupPortal == topLeft)
        {
            if (_activeLookupProjectileIndex >= 0 &&
                _activeLookupProjectileIndex < Main.maxProjectiles)
            {
                Projectile cached = Main.projectile[_activeLookupProjectileIndex];
                if (cached != null && cached.active)
                {
                    projectile = cached;
                    return true;
                }
            }

            projectile = null!;
            return false;
        }

        int projectileType = ModContent.ProjectileType<SiayPortalArrivalProjectile>();
        int activeIndex = -1;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile candidate = Main.projectile[i];
            if (candidate == null || !candidate.active || candidate.type != projectileType)
                continue;

            if ((int)candidate.ai[0] == topLeft.X && (int)candidate.ai[1] == topLeft.Y)
            {
                activeIndex = i;
                break;
            }
        }

        _hasActiveLookupCache = true;
        _activeLookupUpdate = Main.GameUpdateCount;
        _activeLookupPortal = topLeft;
        _activeLookupProjectileIndex = activeIndex;
        projectile = activeIndex >= 0 ? Main.projectile[activeIndex] : null!;
        return activeIndex >= 0;
    }

    private static float CalculateSpaceReveal(float tick)
    {
        float progress = MathHelper.Clamp(
            (tick - SpaceRevealStartTick) / (SpaceRevealEndTick - SpaceRevealStartTick),
            0f,
            1f);
        return SmootherStep(progress);
    }

    public override void Unload()
    {
        _hasActiveLookupCache = false;
        _activeLookupUpdate = 0;
        _activeLookupPortal = default;
        _activeLookupProjectileIndex = -1;
    }

    public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_Ring";

    public override void SetDefaults()
    {
        Projectile.width = 8;
        Projectile.height = 8;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = LifetimeTicks;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.hide = true;
    }

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Point topLeft = new((int)Projectile.ai[0], (int)Projectile.ai[1]);
        Vector2 apertureCenter = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        Projectile.Center = apertureCenter;

        int tick = (int)ElapsedTime;
        ElapsedTime++;
        int effectTick = tick - EffectStartTick;

        if (Main.netMode == NetmodeID.Server && tick > 0 && tick % 120 == 0)
            Projectile.netUpdate = true;

        if (Main.netMode != NetmodeID.Server)
            UpdateClientEffects(apertureCenter, tick, effectTick);

        if (Main.netMode != NetmodeID.MultiplayerClient &&
            !_spawnResolved &&
            tick >= LaunchTick &&
            tick < SpawnRetryEndTick &&
            (tick - LaunchTick) % 3 == 0)
        {
            _spawnResolved = SiayArrivalService.SpawnEjectedSiay(topLeft, apertureCenter);
            if (_spawnResolved)
                Projectile.netUpdate = true;
        }

        if (effectTick < 0)
            return;

        float formation = SmootherStep(MathHelper.Clamp(
            effectTick / (float)(BallLightningFullTick - EffectStartTick),
            0f,
            1f));
        float afterglow = tick < LaunchTick
            ? 1f
            : 1f - SmootherStep(MathHelper.Clamp((tick - LaunchTick) / 110f, 0f, 1f));
        float nightBoost = Main.dayTime ? 1f : 1.55f;
        if (Main.netMode != NetmodeID.Server)
        {
            Lighting.AddLight(
                apertureCenter,
                new Vector3(0.08f, 1.12f, 1.08f) *
                (0.24f + formation * 0.92f) *
                afterglow *
                nightBoost);
        }
    }

    private void UpdateClientEffects(Vector2 center, int tick, int effectTick)
    {
        if (effectTick < 0)
            return;

        if (!_clientTimelineInitialized)
        {
            _clientTimelineInitialized = true;
            _initialSoundPlayed = tick > EffectStartTick + 6;
            _launchBurstPlayed = tick > LaunchTick + 6;
        }

        if (!_initialSoundPlayed)
        {
            _initialSoundPlayed = true;
            SoundEngine.PlaySound(
                SoundID.DD2_EtherianPortalOpen with { Volume = 0.82f, Pitch = -0.42f },
                center);
        }

        if (!_launchBurstPlayed && tick >= LaunchTick)
        {
            _launchBurstPlayed = true;
            SoundEngine.PlaySound(
                SoundID.Item74 with { Volume = 1f, Pitch = -0.38f },
                center);
            SoundEngine.PlaySound(
                SoundID.DD2_ExplosiveTrapExplode with { Volume = 0.72f, Pitch = 0.18f },
                center);
            SpawnLaunchBurst(center);
        }
    }

    private static void SpawnLaunchBurst(Vector2 center)
    {
        int count = Main.dayTime ? 30 : 44;
        for (int i = 0; i < count; i++)
        {
            float spread = Main.rand.NextFloat(-0.48f, 0.48f);
            Vector2 velocity = new Vector2(-1f, 0f).RotatedBy(spread) * Main.rand.NextFloat(4.5f, 14f);
            Dust dust = Dust.NewDustPerfect(
                center + Main.rand.NextVector2Circular(3f, 3f),
                i % 5 == 0 ? DustID.Electric : DustID.BlueTorch,
                velocity,
                Main.rand.Next(20, 100),
                new Color(85, 255, 242),
                Main.rand.NextFloat(1.15f, 2.15f));
            dust.noGravity = true;
            dust.fadeIn = 1.1f;
        }
    }

    public override bool PreDraw(ref Color lightColor)
        => false;

    internal static void DrawPortalEffects(
        SpriteBatch spriteBatch,
        Rectangle apertureBounds,
        float tick,
        float spaceReveal)
    {
        Vector2 center = apertureBounds.Center.ToVector2();
        float effectTick = tick - EffectStartTick;
        if (effectTick < 0f)
            return;

        float postLaunch = Math.Max(0f, tick - LaunchTick);
        float afterglow = tick < LaunchTick
            ? 1f
            : 1f - SmootherStep(MathHelper.Clamp(postLaunch / 110f, 0f, 1f));
        if (afterglow <= 0.001f)
            return;

        float nightBoost = Main.dayTime ? 1f : 1.42f;

        Texture2D ring = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_Ring").Value;
        Texture2D softOrb = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_FusableBall").Value;
        Texture2D hardOrb = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_ShinyOrbHard").Value;
        DrawCenterOutOrbStream(
            spriteBatch,
            softOrb,
            hardOrb,
            apertureBounds,
            tick,
            spaceReveal,
            afterglow,
            nightBoost);

        if (tick >= LaunchTick)
            DrawLaunchRipple(spriteBatch, ring, center, postLaunch, afterglow, nightBoost);
    }

    private static void DrawCenterOutOrbStream(
        SpriteBatch spriteBatch,
        Texture2D softOrb,
        Texture2D hardOrb,
        Rectangle apertureBounds,
        float tick,
        float spaceReveal,
        float opacity,
        float nightBoost)
    {
        if (tick < ParticleStreamStartTick || tick > ParticleStreamEndTick + 70f ||
            spaceReveal <= 0.001f)
            return;

        float enter = SmootherStep(MathHelper.Clamp(
            (tick - ParticleStreamStartTick) / 90f,
            0f,
            1f));
        float leave = 1f - SmootherStep(MathHelper.Clamp(
            (tick - ParticleStreamEndTick) / 70f,
            0f,
            1f));
        float streamOpacity = enter * leave * opacity;
        if (streamOpacity <= 0.001f)
            return;

        Vector2 softOrigin = softOrb.Size() * 0.5f;
        Vector2 hardOrigin = hardOrb.Size() * 0.5f;
        Vector2 center = apertureBounds.Center.ToVector2();
        float particleExtent = SmootherStep(spaceReveal);
        float verticalRadius = apertureBounds.Height * 0.44f * particleExtent;
        float horizontalRadius = apertureBounds.Width * 0.5f * particleExtent;
        float visibleDensity = MathHelper.Lerp(0.12f, 1f, particleExtent);
        const int ParticleCount = 58;
        for (int i = 0; i < ParticleCount; i++)
        {
            if (DeterministicRange(i * 131 + 211, 0f, 1f) > visibleDensity)
                continue;

            float seed = i * 0.6180339f;
            float elapsed = tick - ParticleStreamStartTick - i * 4f;
            if (elapsed < 0f)
                continue;

            float travelDuration = 240f + i % 7 * 12f;
            float cycleElapsed = elapsed % (travelDuration + 110f);
            if (cycleElapsed > travelDuration)
                continue;

            float travel = cycleElapsed / travelDuration;
            float verticalSample = DeterministicRange(i + 101, -1f, 1f);
            float weightedSample = MathF.Sign(verticalSample) * MathF.Pow(MathF.Abs(verticalSample), 1.65f);
            float spawnY = weightedSample * verticalRadius;
            float ellipseWidth = horizontalRadius * MathF.Sqrt(Math.Max(0f, 1f - weightedSample * weightedSample));
            float spawnX = DeterministicRange(i + 151, -0.16f, 0.08f) * ellipseWidth;
            float x = MathHelper.Lerp(0f, -310f, travel);
            float wave = MathF.Sin(tick * (0.018f + i % 5 * 0.002f) + seed * 13f);
            float verticalDrift = wave * MathHelper.Lerp(2f, 11f, travel);
            Vector2 position = center + new Vector2(spawnX + x, spawnY + verticalDrift);

            float enterFade = SmootherStep(MathHelper.Clamp(travel / 0.10f, 0f, 1f));
            float exitFade = SmootherStep(MathHelper.Clamp((1f - travel) / 0.18f, 0f, 1f));
            float flicker = 0.62f + 0.38f * MathF.Sin(tick * 0.07f + seed * 31f);
            float amount = streamOpacity * enterFade * exitFade * MathHelper.Clamp(flicker, 0.18f, 1f);
            float size = 0.024f + (i % 9) * 0.0045f;
            Color softColor = Color.Lerp(
                new Color(38, 185, 198, 255),
                new Color(154, 255, 241, 255),
                (i % 6) / 5f);

            spriteBatch.Draw(
                softOrb,
                position,
                null,
                softColor * (amount * nightBoost * 0.42f),
                seed * 4f,
                softOrigin,
                new Vector2(size * 1.45f, size),
                SpriteEffects.None,
                0f);

            if (i % 3 == 0)
            {
                spriteBatch.Draw(
                    hardOrb,
                    position,
                    null,
                    new Color(201, 255, 248, 255) * (amount * nightBoost * 0.72f),
                    0f,
                    hardOrigin,
                    0.16f + i % 5 * 0.035f,
                    SpriteEffects.None,
                    0f);
            }
        }
    }

    private static float DeterministicRange(int seed, float minimum, float maximum)
    {
        uint value = unchecked((uint)(seed * 747796405 + 2891336453));
        value = ((value >> ((int)(value >> 28) + 4)) ^ value) * 277803737u;
        value = (value >> 22) ^ value;
        float amount = (value & 0x00FFFFFFu) / 16777215f;
        return MathHelper.Lerp(minimum, maximum, amount);
    }

    internal static void DrawSurfaceVolumeBeams(
        SpriteBatch spriteBatch,
        Rectangle apertureBounds,
        float tick,
        float spaceReveal)
    {
        if (!TryGetSurfaceLightState(
                apertureBounds,
                tick,
                spaceReveal,
                out Vector2 center,
                out float surfaceOpacity,
                out float nightBoost))
            return;

        const int MaximumBeamCount = 16;
        const float BeamBirthInterval = 30f;
        float elapsed = tick - SpaceRevealStartTick;
        float apertureX = Math.Max(4f, apertureBounds.Width * 0.5f * spaceReveal);
        float apertureY = Math.Max(6f, apertureBounds.Height * 0.5f * spaceReveal);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Texture2D softOrb = ModContent.Request<Texture2D>(
            "Luxcinder/Assets/Textures/Particles/Particle_FusableBall").Value;
        Texture2D hardOrb = ModContent.Request<Texture2D>(
            "Luxcinder/Assets/Textures/Particles/Particle_ShinyOrbHard").Value;

        for (int beamIndex = 0; beamIndex < MaximumBeamCount; beamIndex++)
        {
            float beamAge = elapsed - beamIndex * BeamBirthInterval;
            float lifetime = DeterministicRange(beamIndex * 83 + 17, 210f, 340f);
            if (beamAge < 0f || beamAge >= lifetime)
                continue;

            float enter = SmootherStep(MathHelper.Clamp(beamAge / 20f, 0f, 1f));
            float leave = 1f - SmootherStep(MathHelper.Clamp(
                (beamAge - (lifetime - 36f)) / 36f,
                0f,
                1f));
            float intensity = enter * leave * surfaceOpacity;
            if (intensity <= 0.001f)
                continue;

            float angle = 0.41f + MathHelper.TwoPi * beamIndex / MaximumBeamCount;
            angle += MathHelper.ToRadians(DeterministicRange(beamIndex * 47 + 29, -5f, 5f));
            Vector2 direction = angle.ToRotationVector2();
            float ellipseDenominator = MathF.Sqrt(
                direction.X * direction.X / (apertureX * apertureX) +
                direction.Y * direction.Y / (apertureY * apertureY));
            float edgeRadius = ellipseDenominator > 0.0001f ? 1f / ellipseDenominator : 0f;
            float growth = SmootherStep(MathHelper.Clamp(beamAge / 34f, 0f, 1f));
            float lengthMultiplier = DeterministicRange(beamIndex * 61 + 43, 3f, 5f);
            float length = DeterministicRange(beamIndex * 71 + 53, 88f, 142f) *
                growth *
                lengthMultiplier;
            float bodyWidth = DeterministicRange(beamIndex * 89 + 67, 18f, 30f);
            float shimmer = 0.94f + MathF.Sin(tick * 0.034f + beamIndex * 1.91f) * 0.06f;
            Color color = Color.Lerp(
                new Color(42, 196, 207, 255),
                new Color(166, 255, 246, 255),
                DeterministicRange(beamIndex * 97 + 79, 0.18f, 0.82f));

            DrawEntityLightBeam(
                spriteBatch,
                pixel,
                softOrb,
                hardOrb,
                center + direction * Math.Max(2f, edgeRadius * 0.78f),
                direction,
                length,
                bodyWidth,
                beamIndex,
                tick,
                color,
                intensity * shimmer * nightBoost * 0.28f);
        }
    }

    internal static void DrawPortalOpeningFoundation(
        SpriteBatch spriteBatch,
        Rectangle apertureBounds,
        float tick,
        float spaceReveal)
    {
        if (!TryGetPortalOpeningState(
                apertureBounds,
                tick,
                spaceReveal,
                out Vector2 center,
                out Vector2 halfSize,
                out float opacity,
                out float nightBoost))
            return;

        Texture2D softOrb = ModContent.Request<Texture2D>(
            "Luxcinder/Assets/Textures/Particles/Particle_FusableBall").Value;
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Vector2 glowScale = new(
            halfSize.X * 2.55f / Math.Max(1f, softOrb.Width),
            halfSize.Y * 2.55f / Math.Max(1f, softOrb.Height));

        spriteBatch.Draw(
            softOrb,
            center,
            null,
            new Color(26, 190, 207, 255) * (opacity * nightBoost * 0.24f),
            -tick * 0.0015f,
            softOrb.Size() * 0.5f,
            glowScale,
            SpriteEffects.None,
            0f);
        DrawSolidEllipse(
            spriteBatch,
            pixel,
            center,
            halfSize + new Vector2(3f, 4f),
            new Color(6, 54, 62, 236) * opacity);
        DrawSolidEllipse(
            spriteBatch,
            pixel,
            center,
            halfSize,
            new Color(0, 5, 10, 252) * opacity);
    }

    internal static void DrawPortalOpeningRim(
        SpriteBatch spriteBatch,
        Rectangle apertureBounds,
        float tick,
        float spaceReveal)
    {
        if (!TryGetPortalOpeningState(
                apertureBounds,
                tick,
                spaceReveal,
                out Vector2 center,
                out Vector2 halfSize,
                out float opacity,
                out float nightBoost))
            return;

        Texture2D ring = ModContent.Request<Texture2D>(
            "Luxcinder/Assets/Textures/Particles/Particle_RingHard").Value;
        Texture2D softRing = ModContent.Request<Texture2D>(
            "Luxcinder/Assets/Textures/Particles/Particle_Ring").Value;
        float pulse = 1f + MathF.Sin(tick * 0.041f) * 0.018f;
        Vector2 hardScale = new(
            halfSize.X * 2.04f * pulse / Math.Max(1f, ring.Width),
            halfSize.Y * 2.04f * pulse / Math.Max(1f, ring.Height));
        Vector2 softScale = new(
            halfSize.X * 2.25f * pulse / Math.Max(1f, softRing.Width),
            halfSize.Y * 2.25f * pulse / Math.Max(1f, softRing.Height));

        spriteBatch.Draw(
            softRing,
            center,
            null,
            new Color(36, 185, 211, 255) * (opacity * nightBoost * 0.30f),
            tick * 0.0025f,
            softRing.Size() * 0.5f,
            softScale,
            SpriteEffects.None,
            0f);
        spriteBatch.Draw(
            ring,
            center,
            null,
            new Color(116, 255, 245, 255) * (opacity * nightBoost * 0.72f),
            -tick * 0.004f,
            ring.Size() * 0.5f,
            hardScale,
            SpriteEffects.None,
            0f);
    }

    private static bool TryGetPortalOpeningState(
        Rectangle apertureBounds,
        float tick,
        float spaceReveal,
        out Vector2 center,
        out Vector2 halfSize,
        out float opacity,
        out float nightBoost)
    {
        center = apertureBounds.Center.ToVector2();
        halfSize = new Vector2(5f);
        opacity = 0f;
        nightBoost = Main.dayTime ? 1f : 1.42f;
        float effectTick = tick - EffectStartTick;
        if (effectTick < 0f)
            return false;

        float formation = SmootherStep(MathHelper.Clamp(
            effectTick / (BallLightningFullTick - EffectStartTick),
            0f,
            1f));
        float afterglow = tick < LaunchTick
            ? 1f
            : 1f - SmootherStep(MathHelper.Clamp((tick - LaunchTick) / 110f, 0f, 1f));
        float revealProgress = spaceReveal <= 0.001f
            ? 0f
            : 0.045f + spaceReveal * 0.955f;
        float openingProgress = Math.Max(formation * 0.10f, revealProgress);
        halfSize = Vector2.Lerp(
            new Vector2(5f),
            new Vector2(apertureBounds.Width * 0.5f, apertureBounds.Height * 0.5f),
            openingProgress);
        opacity = formation * afterglow;
        return opacity > 0.001f;
    }

    private static bool TryGetSurfaceLightState(
        Rectangle apertureBounds,
        float tick,
        float spaceReveal,
        out Vector2 center,
        out float opacity,
        out float nightBoost)
    {
        center = apertureBounds.Center.ToVector2();
        opacity = 0f;
        nightBoost = Main.dayTime ? 1f : 1.32f;
        if (tick < SpaceRevealStartTick || tick > SpaceRevealEndTick ||
            spaceReveal <= 0.001f || spaceReveal >= 0.995f)
        {
            return false;
        }

        float enter = SmootherStep(MathHelper.Clamp(
            (tick - SpaceRevealStartTick) / 32f,
            0f,
            1f));
        float revealFade = 1f - SmootherStep(MathHelper.Clamp(
            (spaceReveal - 0.88f) / 0.115f,
            0f,
            1f));
        opacity = enter * revealFade;
        return opacity > 0.001f;
    }

    private static void DrawEntityLightBeam(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        Texture2D softOrb,
        Texture2D hardOrb,
        Vector2 start,
        Vector2 direction,
        float length,
        float bodyWidth,
        int beamIndex,
        float tick,
        Color color,
        float opacity)
    {
        float phase = beamIndex * 1.73f + tick * 0.006f;
        float pulse = 0.96f + MathF.Sin(tick * 0.035f + phase) * 0.04f;
        float angle = direction.ToRotation();
        Vector2 center = start + direction * (length * 0.5f);
        Vector2 end = start + direction * length;
        float auraWidth = bodyWidth * 2.8f * pulse;
        float coreWidth = bodyWidth * 0.42f * pulse;
        float auraOpacity = opacity * 0.16f;
        float bodyOpacity = opacity * 0.42f;
        float coreOpacity = opacity * 0.92f;

        // A single stretched soft texture gives the beam a continuous body and
        // rounded energy falloff, instead of visibly stitched pixel segments.
        spriteBatch.Draw(
            softOrb,
            center,
            null,
            new Color(30, 205, 216, 255) * auraOpacity,
            angle,
            softOrb.Size() * 0.5f,
            new Vector2(
                length / Math.Max(1f, softOrb.Width),
                auraWidth / Math.Max(1f, softOrb.Height)),
            SpriteEffects.None,
            0f);

        spriteBatch.Draw(
            pixel,
            center,
            null,
            color * bodyOpacity,
            angle,
            pixel.Size() * 0.5f,
            new Vector2(length / Math.Max(1f, pixel.Width), coreWidth / Math.Max(1f, pixel.Height)),
            SpriteEffects.None,
            0f);

        spriteBatch.Draw(
            pixel,
            center,
            null,
            new Color(218, 255, 250, 255) * coreOpacity,
            angle,
            pixel.Size() * 0.5f,
            new Vector2(length / Math.Max(1f, pixel.Width), Math.Max(2f, coreWidth * 0.26f)),
            SpriteEffects.None,
            0f);

        float capScale = bodyWidth * 0.92f / Math.Max(1f, hardOrb.Width);
        spriteBatch.Draw(
            hardOrb,
            start,
            null,
            new Color(172, 255, 247, 255) * (opacity * 0.72f),
            0f,
            hardOrb.Size() * 0.5f,
            capScale,
            SpriteEffects.None,
            0f);
        spriteBatch.Draw(
            hardOrb,
            end,
            null,
            new Color(160, 248, 241, 255) * (opacity * 0.42f),
            0f,
            hardOrb.Size() * 0.5f,
            capScale * 0.78f,
            SpriteEffects.None,
            0f);
    }

    private static void DrawLaunchRipple(
        SpriteBatch spriteBatch,
        Texture2D ring,
        Vector2 center,
        float postLaunch,
        float opacity,
        float nightBoost)
    {
        float progress = SmootherStep(MathHelper.Clamp(postLaunch / 52f, 0f, 1f));
        float fade = 1f - SmootherStep(MathHelper.Clamp((postLaunch - 18f) / 62f, 0f, 1f));
        float radius = MathHelper.Lerp(42f, 260f, progress);
        float scale = radius * 2f / Math.Max(1f, ring.Width);
        spriteBatch.Draw(
            ring,
            center,
            null,
            new Color(105, 255, 244, 255) * (fade * opacity * nightBoost * 0.68f),
            0f,
            ring.Size() * 0.5f,
            new Vector2(scale * 0.62f, scale),
            SpriteEffects.None,
            0f);
    }

    private static void DrawSolidEllipse(
        SpriteBatch spriteBatch,
        Texture2D pixel,
        Vector2 center,
        Vector2 halfSize,
        Color color)
    {
        int integerRadiusY = Math.Max(1, (int)MathF.Ceiling(halfSize.Y));
        for (int y = -integerRadiusY; y <= integerRadiusY; y += 2)
        {
            float normalizedY = y / Math.Max(1f, halfSize.Y);
            float halfWidth = halfSize.X * MathF.Sqrt(Math.Max(0f, 1f - normalizedY * normalizedY));
            Rectangle line = new(
                (int)MathF.Round(center.X - halfWidth),
                (int)MathF.Round(center.Y + y),
                Math.Max(1, (int)MathF.Ceiling(halfWidth * 2f)),
                2);
            spriteBatch.Draw(pixel, line, color);
        }
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _spawnResolved)
            return;

        Point topLeft = new((int)Projectile.ai[0], (int)Projectile.ai[1]);
        AncientDeepLightPortalActivationSystem.Reset(topLeft);
    }

    private static float SmootherStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }

}

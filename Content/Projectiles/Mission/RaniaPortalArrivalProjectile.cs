#nullable enable
using System;
using System.IO;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission;

public sealed class RaniaPortalArrivalProjectile : ModProjectile
{
    internal const int CameraEnterEndTick = 60;
    internal const int EffectStartTick = 20;
    internal const int OpeningShakeEndTick = 180;
    internal const int BallLightningFullTick = 180;
    internal const int SpaceRevealStartTick = 90;
    internal const int SpaceRevealEndTick = 630;
    internal const int ParticleStreamStartTick = 70;
    internal const int ParticleStreamEndTick = 780;
    internal const int RaniaPreviewStartTick = 480;
    internal const int RaniaCrossDurationTicks = 72;
    internal const int RaniaSilhouetteStartTick = RaniaPreviewStartTick + RaniaCrossDurationTicks;
    internal const int LaunchTick = 780;
    internal const int CameraRestoreDurationTicks = 90;
    internal const int CameraRestoreStartTick = LaunchTick + RaniaArrivalTimeline.FlightTimeout + RaniaArrivalTimeline.RecoveryTicks + 30;
    internal const int LifetimeTicks = CameraRestoreStartTick + CameraRestoreDurationTicks;
    internal const float CinematicParticipationRadius = 2400f;

    private bool _launchBurstPlayed;
    private bool _arrivalMarked;
    private int _arrivalNpcWho = -1;
    private int _cameraRestoreTick = -1;

    internal int CameraRestoreTick => _cameraRestoreTick >= 0 ? _cameraRestoreTick : CameraRestoreStartTick;
    internal NPC? ArrivalNpc => _arrivalNpcWho >= 0 && _arrivalNpcWho < Main.maxNPCs &&
        Main.npc[_arrivalNpcWho].active && Main.npc[_arrivalNpcWho].ModNPC is Rania
        ? Main.npc[_arrivalNpcWho] : null;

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

        int projectileType = ModContent.ProjectileType<RaniaPortalArrivalProjectile>();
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

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write((short)_arrivalNpcWho);
        writer.Write(_cameraRestoreTick);
        writer.Write(_arrivalMarked);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _arrivalNpcWho = reader.ReadInt16();
        _cameraRestoreTick = reader.ReadInt32();
        _arrivalMarked = reader.ReadBoolean();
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
        // timeLeft is not relied on for client-side control release after an early finish.
        if (_cameraRestoreTick >= 0 && tick >= _cameraRestoreTick + CameraRestoreDurationTicks)
        {
            Projectile.Kill();
            return;
        }

        if (Main.netMode == NetmodeID.Server && tick > 0 && tick % 120 == 0)
            Projectile.netUpdate = true;

        if (Main.netMode != NetmodeID.Server)
            UpdateClientEffects(apertureCenter, tick, effectTick);

        if (Main.netMode != NetmodeID.MultiplayerClient &&
            !_arrivalMarked &&
            tick >= LaunchTick)
        {
            global::Luxcinder.LuxcinderWorld.MarkRaniaArrivalPending();
            if (RaniaArrivalService.SpawnEjectedRania(topLeft, apertureCenter))
            {
                _arrivalMarked = true;
                _arrivalNpcWho = NPC.FindFirstNPC(ModContent.NPCType<Rania>());
                global::Luxcinder.LuxcinderWorld.ClearRaniaArrivalPending();
                Projectile.netUpdate = true;
            }
        }

        if (Main.netMode != NetmodeID.MultiplayerClient && _cameraRestoreTick < 0 && tick >= LaunchTick)
        {
            bool recoveryFinished = ArrivalNpc?.ModNPC is Rania rania && !rania.IsPortalEjectionActive;
            if (recoveryFinished || tick >= CameraRestoreStartTick)
            {
                _cameraRestoreTick = tick;
                Projectile.timeLeft = CameraRestoreDurationTicks + 1;
                Projectile.netUpdate = true;
            }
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
        if (!_clientTimelineInitialized)
        {
            _clientTimelineInitialized = true;
            _launchBurstPlayed = tick > LaunchTick + 6;
        }

        if (effectTick < 0)
            return;

        if (!_launchBurstPlayed && tick >= LaunchTick)
        {
            _launchBurstPlayed = true;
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

    internal static void DrawCounterClockwiseGatheringParticles(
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

        Texture2D softOrb = ModContent.Request<Texture2D>(
            "Luxcinder/Assets/Textures/Particles/Particle_FusableBall").Value;
        Texture2D hardOrb = ModContent.Request<Texture2D>(
            "Luxcinder/Assets/Textures/Particles/Particle_ShinyOrbHard").Value;

        float elapsed = Math.Max(0f, tick - SpaceRevealStartTick);
        float revealScale = SmootherStep(MathHelper.Clamp(spaceReveal, 0f, 1f));
        Vector2 outerRadius = new(
            Math.Max(12f, apertureBounds.Width * 0.47f * revealScale),
            Math.Max(14f, apertureBounds.Height * 0.45f * revealScale));

        // Each layer has its own period and angular velocity. The phase is
        // deterministic so multiplayer clients render the same constellation.
        const int LayerCount = 3;
        const int ParticlesPerLayer = 18;
        for (int layer = 0; layer < LayerCount; layer++)
        {
            float layerFade = 1f - SmootherStep(MathHelper.Clamp(
                (spaceReveal - 0.83f + layer * 0.025f) / 0.17f,
                0f,
                1f));
            float layerOpacity = surfaceOpacity * layerFade;
            if (layerOpacity <= 0.001f)
                continue;

            float orbitScale = 1f - layer * 0.16f;
            float period = 190f + layer * 34f;
            float angularVelocity = 0.0105f + layer * 0.0024f;
            for (int particleIndex = 0; particleIndex < ParticlesPerLayer; particleIndex++)
            {
                int seed = layer * 211 + particleIndex * 37 + 701;
                float phase = DeterministicRange(seed, 0f, period);
                float cycle = (elapsed + phase) % period;
                float travel = SmootherStep(cycle / period);
                float fadeIn = SmootherStep(MathHelper.Clamp(cycle / 24f, 0f, 1f));
                float fadeOut = 1f - SmootherStep(MathHelper.Clamp(
                    (cycle - (period - 34f)) / 34f,
                    0f,
                    1f));
                float amount = layerOpacity * fadeIn * fadeOut;
                if (amount <= 0.001f)
                    continue;

                float baseAngle = MathHelper.TwoPi * particleIndex / ParticlesPerLayer +
                    DeterministicRange(seed + 1, -0.16f, 0.16f);
                // Decreasing angle is counter-clockwise in the screen-space
                // coordinate system used by Terraria's SpriteBatch.
                float angle = baseAngle - elapsed * angularVelocity;
                float radialEase = MathHelper.Lerp(1f, 0.08f, travel);
                float wobble = MathF.Sin(elapsed * 0.025f + seed * 0.31f) *
                    MathHelper.Lerp(3f, 0.8f, travel);
                Vector2 radius = outerRadius * orbitScale * radialEase;
                Vector2 position = center + new Vector2(
                    MathF.Cos(angle) * radius.X,
                    MathF.Sin(angle) * radius.Y + wobble);
                float flicker = 0.84f + 0.16f * MathF.Sin(elapsed * 0.055f + seed * 0.17f);
                float size = MathHelper.Lerp(0.075f, 0.17f, DeterministicRange(seed + 2, 0f, 1f));
                Color color = Color.Lerp(
                    new Color(46, 193, 207, 255),
                    new Color(183, 255, 247, 255),
                    DeterministicRange(seed + 3, 0.2f, 0.9f));

                spriteBatch.Draw(
                    softOrb,
                    position,
                    null,
                    color * (amount * flicker * nightBoost * 0.42f),
                    angle,
                    softOrb.Size() * 0.5f,
                    new Vector2(size),
                    SpriteEffects.None,
                    0f);
                spriteBatch.Draw(
                    hardOrb,
                    position,
                    null,
                    new Color(222, 255, 251, 255) * (amount * flicker * nightBoost * 0.72f),
                    0f,
                    hardOrb.Size() * 0.5f,
                    size * 0.52f,
                    SpriteEffects.None,
                    0f);
            }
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
        if (Main.netMode == NetmodeID.MultiplayerClient)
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

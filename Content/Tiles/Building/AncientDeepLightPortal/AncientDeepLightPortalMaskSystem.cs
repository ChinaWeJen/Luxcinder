#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Luxcinder;
using Luxcinder.Content.NPCs.TownNPCs.Siay;
using Luxcinder.Content.Projectiles.Mission;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalMaskSystem : ModSystem
{
    // Portal-space presentation. Increasing zoom reveals a smaller, more enlarged part of Space.png.
    private const float SpaceTextureZoom = 1.35f;
    private const float ParallaxResponse = 0.085f;
    private const int StarAnimationFrameCount = 3;
    private const int BackgroundStarCount = 24;
    private const int IdleBackgroundParticleCount = 18;
    private const int IdleForegroundParticleCount = 12;
    private const string SiayStarTexturePath =
        "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/Star00";
    private const string PortalStarTexturePath =
        "Luxcinder/Content/Tiles/Building/AncientDeepLightPortal/Star01";
    private const string IdleParticleTexturePath =
        "Luxcinder/Assets/Textures/Particles/Particle_FusableBall";
    private static readonly Vector2 CameraParallaxRange = new(22f, 15f);
    private static readonly Vector2 PlayerParallaxRange = new(16f, 11f);
    private static readonly Vector2 MaxParallaxOffset = new(32f, 23f);

    private SpriteBatch? _maskBatch;
    private RenderTarget2D? _interiorTarget;
    private RenderTarget2D? _offscreenBackup;
    private BlendState? _maskMultiplyBlend;
    private Vector2 _spaceParallaxOffset;
    private bool _hasParallaxState;
    private Point _preparedTopLeft;
    private bool _hasPreparedFrame;
    private bool _loggedDrawFailure;
    private bool _loggedBackupFailure;
    private bool _compositorDisabled;
    private int _diagnosticFrame;

    /// <summary>
    /// When true, the compositor is completely bypassed and vanilla tile
    /// drawing is used for the portal.
    /// </summary>
    internal static bool DebugForceDisableCompositor;

    public override void OnWorldUnload()
    {
        _spaceParallaxOffset = Vector2.Zero;
        _hasParallaxState = false;
        _preparedTopLeft = default;
        _hasPreparedFrame = false;
        _loggedDrawFailure = false;
        _loggedBackupFailure = false;
        _compositorDisabled = false;
        _diagnosticFrame = 0;

        // OnWorldUnload may run on a worker thread. GPU resources must stay alive
        // until ModSystem.Unload can dispose them through the main thread.
    }

    /// <summary>
    /// Reset compositor flags so it re-initialises on the next frame.
    /// Called by PortalResetDebugItem.
    /// </summary>
    internal void ResetCompositorState()
    {
        _hasPreparedFrame = false;
        _loggedDrawFailure = false;
        _loggedBackupFailure = false;
        _compositorDisabled = false;
        _diagnosticFrame = 0;
    }

    public override void Unload()
    {
        SpriteBatch? batch = _maskBatch;
        RenderTarget2D? interiorTarget = _interiorTarget;
        RenderTarget2D? offscreenBackup = _offscreenBackup;
        BlendState? maskMultiplyBlend = _maskMultiplyBlend;
        _maskBatch = null;
        _interiorTarget = null;
        _offscreenBackup = null;
        _maskMultiplyBlend = null;
        _spaceParallaxOffset = Vector2.Zero;
        _hasParallaxState = false;
        _preparedTopLeft = default;
        _hasPreparedFrame = false;
        _loggedDrawFailure = false;
        _loggedBackupFailure = false;
        _compositorDisabled = false;
        _diagnosticFrame = 0;

        if (batch == null && interiorTarget == null && offscreenBackup == null && maskMultiplyBlend == null)
            return;

        try
        {
            Main.RunOnMainThread(() =>
            {
                TryDispose(batch);
                TryDispose(interiorTarget);
                TryDispose(offscreenBackup);
                TryDispose(maskMultiplyBlend);
            }).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            Mod.Logger.Warn($"[AncientPortal] Failed to dispose the portal SpriteBatch: {ex.GetType().Name}");
        }
    }

    private void ReleaseRenderResources()
    {
        SpriteBatch? batch = _maskBatch;
        RenderTarget2D? interiorTarget = _interiorTarget;
        RenderTarget2D? offscreenBackup = _offscreenBackup;
        BlendState? maskMultiplyBlend = _maskMultiplyBlend;
        _maskBatch = null;
        _interiorTarget = null;
        _offscreenBackup = null;
        _maskMultiplyBlend = null;
        TryDispose(batch);
        if (interiorTarget != null)
        {
            try { Main.graphics.GraphicsDevice?.SetRenderTarget(null); } catch { }
            TryDispose(interiorTarget);
        }
        TryDispose(offscreenBackup);
        TryDispose(maskMultiplyBlend);
    }

    public override void PostUpdateWorld()
    {
        if (Main.dedServ || Main.gameMenu || !TryResolveTopLeft(out Point topLeft))
            return;

        float opacity = AncientDeepLightPortalActivationSystem.GetLightEffectOpacity(topLeft);
        bool isOpen = LuxcinderWorld.ancientDeepLightPortalActivated ||
            SiayPortalArrivalProjectile.IsActiveForPortal(topLeft);
        if (isOpen)
        {
            float breathing = 0.90f + MathF.Sin(Main.GlobalTimeWrappedHourly * 1.35f) * 0.10f;
            opacity = Math.Max(opacity, breathing);
        }

        if (opacity <= 0.001f)
            return;

        Vector2 center = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        float verticalOffset = AncientDeepLightPortalShared.InteriorHeight * 0.30f;
        float pulse = 0.92f + MathF.Sin(Main.GlobalTimeWrappedHourly * 1.8f) * 0.08f;
        float strength = opacity * AncientDeepLightPortalActivationSystem.AmbientLightStrength * pulse;
        Lighting.AddLight(center, new Vector3(0.20f, 0.82f, 0.76f) * (strength * 1.18f));
        Lighting.AddLight(
            center - Vector2.UnitY * verticalOffset,
            new Vector3(0.12f, 0.56f, 0.53f) * strength);
        Lighting.AddLight(
            center + Vector2.UnitY * verticalOffset,
            new Vector3(0.12f, 0.56f, 0.53f) * strength);
        float horizontalOffset = AncientDeepLightPortalShared.InteriorWidth * 0.34f;
        Vector3 sideLight = new Vector3(0.08f, 0.38f, 0.36f) * strength;
        Lighting.AddLight(center - Vector2.UnitX * horizontalOffset, sideLight);
        Lighting.AddLight(center + Vector2.UnitX * horizontalOffset, sideLight);
    }

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu || _compositorDisabled || DebugForceDisableCompositor)
            return;

        var device = Main.graphics.GraphicsDevice;
        if (device == null)
            return;

        _diagnosticFrame++;

        // A failed restore from the previous frame must never leave the game's
        // world drawing into the small portal render target.
        if (IsRenderTargetBound(device, _interiorTarget))
        {
            _hasPreparedFrame = false;
            _compositorDisabled = true;
            RestoreSafeBackBuffer(device);
            if (!_loggedDrawFailure)
            {
                _loggedDrawFailure = true;
                Mod.Logger.Error("[AncientPortal] Portal render target was still bound at the start of a frame; compositor disabled.");
            }
            return;
        }

        if (!TryResolveTopLeft(out Point topLeft))
            return;

        bool usePortal2 = LuxcinderWorld.ancientDeepLightPortalActivated ||
            SiayPortalArrivalProjectile.IsActiveForPortal(topLeft);
        if (!usePortal2)
            return;

        Vector2 tileDrawOffset = ResolveTileDrawOffset(device);
        if (!IsInDrawRange(topLeft, tileDrawOffset))
            return;

        if (_maskBatch == null || !ReferenceEquals(_maskBatch.GraphicsDevice, device))
        {
            SpriteBatch? oldBatch = _maskBatch;
            _maskBatch = null;
            TryDispose(oldBatch);
            _maskBatch = new SpriteBatch(device);
        }

        try
        {
            PreparePortalInterior(_maskBatch, topLeft);
        }
        catch (Exception ex)
        {
            _hasPreparedFrame = false;
            _compositorDisabled = true;
            ReleaseRenderResources();

            if (!_loggedDrawFailure)
            {
                _loggedDrawFailure = true;
                Mod.Logger.Error($"[AncientPortal] Portal rendering failed; compositor disabled for this world: {ex}");
            }
        }
    }

    private static bool IsInDrawRange(Point topLeft, Vector2 tileDrawOffset)
    {
        int portalWidth = AncientDeepLightPortalShared.Width * 16;
        int portalHeight = AncientDeepLightPortalShared.Height * 16;
        Rectangle viewBounds = new Rectangle(
            -portalWidth,
            -portalHeight,
            Main.screenWidth + portalWidth * 2,
            Main.screenHeight + portalHeight * 2);
        Rectangle portalBounds = new Rectangle(
            (int)(topLeft.X * 16f - Main.screenPosition.X + tileDrawOffset.X),
            (int)(topLeft.Y * 16f - Main.screenPosition.Y + tileDrawOffset.Y),
            portalWidth,
            portalHeight);

        return viewBounds.Intersects(portalBounds);
    }

    private static bool TryResolveTopLeft(out Point topLeft)
    {
        topLeft = default;

        if (LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int cachedX, out int cachedY))
        {
            Point cached = new Point(cachedX, cachedY);
            if (IsValidTopLeft(cached))
            {
                topLeft = cached;
                return true;
            }
        }

        if (TryFindTopLeftInScreen(out Point scanned))
        {
            LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
            LuxcinderWorld.ancientDeepLightPortalTopLeftX = scanned.X;
            LuxcinderWorld.ancientDeepLightPortalTopLeftY = scanned.Y;
            topLeft = scanned;
            return true;
        }

        return false;
    }

    private static bool IsValidTopLeft(Point topLeft)
    {
        int topLeftX = topLeft.X;
        int topLeftY = topLeft.Y;
        if (topLeftX < 0 || topLeftX >= Main.maxTilesX || topLeftY < 0 || topLeftY >= Main.maxTilesY)
            return false;

        Tile t = Main.tile[topLeftX, topLeftY];
        if (t == null || !t.HasTile || t.TileType != ModContent.TileType<AncientDeepLightPortal>())
            return false;

        return true;
    }

    private static bool TryFindTopLeftInScreen(out Point topLeft)
    {
        topLeft = default;
        int tileType = ModContent.TileType<AncientDeepLightPortal>();
        if (tileType <= 0)
            return false;

        int startX = Utils.Clamp((int)(Main.screenPosition.X / 16f) - 2, 0, Main.maxTilesX - 1);
        int endX = Utils.Clamp((int)((Main.screenPosition.X + Main.screenWidth) / 16f) + 2, 0, Main.maxTilesX - 1);
        int startY = Utils.Clamp((int)(Main.screenPosition.Y / 16f) - 2, 0, Main.maxTilesY - 1);
        int endY = Utils.Clamp((int)((Main.screenPosition.Y + Main.screenHeight) / 16f) + 2, 0, Main.maxTilesY - 1);

        for (int x = startX; x <= endX; x++)
        {
            for (int y = startY; y <= endY; y++)
            {
                Tile t = Main.tile[x, y];
                if (t == null || !t.HasTile || t.TileType != tileType)
                    continue;

                if (AncientDeepLightPortalShared.TryGetTopLeft(x, y, tileType, out topLeft))
                    return true;
            }
        }

        return false;
    }

    internal static bool TryDrawPortalAtTileLayer(SpriteBatch spriteBatch, Point topLeft)
    {
        if (Main.dedServ || Main.gameMenu || spriteBatch == null)
            return false;

        AncientDeepLightPortalMaskSystem system =
            ModContent.GetInstance<AncientDeepLightPortalMaskSystem>();
        try
        {
            system.DrawPreparedPortal(spriteBatch, topLeft);
            return true;
        }
        catch (Exception ex)
        {
            system._hasPreparedFrame = false;
            system.LogDrawFailure(ex);
            try
            {
                Texture2D fallbackTexture = ModContent.Request<Texture2D>(
                    AncientDeepLightPortal.PortalTexturePath).Value;
                AncientDeepLightPortalShared.DrawStructure(
                    topLeft.X,
                    topLeft.Y,
                    ModContent.TileType<AncientDeepLightPortal>(),
                    fallbackTexture,
                    spriteBatch,
                    ResolveTileDrawOffset(Main.graphics.GraphicsDevice),
                    0,
                    0);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    private void LogDrawFailure(Exception exception)
    {
        _hasPreparedFrame = false;
        _compositorDisabled = true;

        if (_loggedDrawFailure)
            return;

        _loggedDrawFailure = true;
        Mod.Logger.Error($"[AncientPortal] Portal tile-layer draw failed; using the vanilla tile fallback: {exception}");
    }

    private void PreparePortalInterior(SpriteBatch spriteBatch, Point topLeft)
    {
        var device = Main.graphics.GraphicsDevice;
        if (device == null)
            return;

        Texture2D maskTexture = ModContent.Request<Texture2D>(AncientDeepLightPortalShared.SpaceMaskTexturePath).Value;
        Texture2D spaceTexture = ModContent.Request<Texture2D>(AncientDeepLightPortalShared.SpaceTexturePath).Value;

        UpdateParallax(topLeft);
        float spaceReveal = SiayPortalArrivalProjectile.GetSpaceReveal(topLeft);
        float cinematicTick = SiayPortalArrivalProjectile.TryGetCinematicTick(topLeft, out float activeTick)
            ? activeTick
            : -1f;
        ComposePortalInterior(
            spriteBatch,
            device,
            maskTexture,
            spaceTexture,
            spaceReveal,
            cinematicTick);
        _preparedTopLeft = topLeft;
        _hasPreparedFrame = _interiorTarget != null;
    }

    private void DrawPreparedPortal(SpriteBatch spriteBatch, Point topLeft)
    {
        var device = Main.graphics.GraphicsDevice;
        if (device == null)
            return;

        int portalType = ModContent.TileType<AncientDeepLightPortal>();
        Texture2D portalTexture = ModContent.Request<Texture2D>(AncientDeepLightPortal.PortalTexturePath).Value;
        Texture2D lightEffect = ModContent.Request<Texture2D>(AncientDeepLightPortal.LightEffectTexturePath).Value;
        Texture2D lightEffect2 = ModContent.Request<Texture2D>(AncientDeepLightPortal.LightEffect2TexturePath).Value;
        Texture2D maskTexture = ModContent.Request<Texture2D>(AncientDeepLightPortalShared.SpaceMaskTexturePath).Value;
        Vector2 tileDrawOffset = ResolveTileDrawOffset(device);
        Vector2 drawPosition = new Vector2(topLeft.X * 16f, topLeft.Y * 16f)
            - Main.screenPosition
            + tileDrawOffset
            + new Vector2(AncientDeepLightPortalShared.InteriorOffsetX, AncientDeepLightPortalShared.InteriorOffsetY);
        Rectangle destination = new(
            (int)drawPosition.X,
            (int)drawPosition.Y,
            maskTexture.Width,
            maskTexture.Height);

        float spaceReveal = SiayPortalArrivalProjectile.GetSpaceReveal(topLeft);
        float cinematicTick = SiayPortalArrivalProjectile.TryGetCinematicTick(topLeft, out float activeTick)
            ? activeTick
            : -1f;
        bool drawIdleParticles = IsIdleParticleState(topLeft);
        if (drawIdleParticles)
            DrawIdleParticleLayer(spriteBatch, destination, foreground: false);

        SiayPortalArrivalProjectile.DrawPortalOpeningFoundation(
            spriteBatch,
            destination,
            cinematicTick,
            spaceReveal);

        if (_hasPreparedFrame &&
            _preparedTopLeft == topLeft &&
            _interiorTarget != null &&
            !_interiorTarget.IsDisposed)
        {
            spriteBatch.Draw(_interiorTarget, destination, Color.White);
        }

        SiayPortalArrivalProjectile.DrawCounterClockwiseGatheringParticles(
            spriteBatch,
            destination,
            cinematicTick,
            spaceReveal);

        SiayPortalArrivalProjectile.DrawPortalOpeningRim(
            spriteBatch,
            destination,
            cinematicTick,
            spaceReveal);

        AncientDeepLightPortalShared.DrawStructure(
            topLeft.X,
            topLeft.Y,
            portalType,
            portalTexture,
            spriteBatch,
            tileDrawOffset,
            0,
            0);

        DrawPortalLightEffects(
            spriteBatch,
            lightEffect,
            lightEffect2,
            topLeft,
            portalType,
            tileDrawOffset,
            cinematicTick);

        if (drawIdleParticles)
            DrawIdleParticleLayer(spriteBatch, destination, foreground: true);

        SiayPortalArrivalProjectile.DrawPortalEffects(
            spriteBatch,
            destination,
            cinematicTick,
            spaceReveal);
    }

    private static bool IsIdleParticleState(Point topLeft)
    {
        return LuxcinderWorld.ancientDeepLightPortalActivated &&
            !AncientDeepLightPortalActivationSystem.IsAnimating(topLeft) &&
            !SiayPortalArrivalProjectile.IsActiveForPortal(topLeft);
    }

    private static void DrawIdleParticleLayer(
        SpriteBatch spriteBatch,
        Rectangle apertureBounds,
        bool foreground)
    {
        Texture2D particleTexture = ModContent.Request<Texture2D>(IdleParticleTexturePath).Value;
        Vector2 origin = particleTexture.Size() * 0.5f;
        Vector2 center = apertureBounds.Center.ToVector2();
        float halfWidth = apertureBounds.Width * (foreground ? 0.67f : 0.73f);
        float halfHeight = apertureBounds.Height * (foreground ? 0.48f : 0.54f);
        float travelWidth = halfWidth * 2f;
        float elapsedTicks = Main.GlobalTimeWrappedHourly * 60f;
        float direction = foreground ? -1f : 1f;
        float speed = foreground ? 0.30f : 0.22f;
        int particleCount = foreground ? IdleForegroundParticleCount : IdleBackgroundParticleCount;
        int layerSeed = foreground ? 1709 : 409;

        for (int particleIndex = 0; particleIndex < particleCount; particleIndex++)
        {
            int seed = layerSeed + particleIndex * 67;
            float startingOffset = DeterministicUnit(seed) * travelWidth;
            float travelled = PositiveModulo(startingOffset + elapsedTicks * speed * direction, travelWidth);
            float horizontalProgress = travelled / travelWidth;
            float distanceToEdge = Math.Min(horizontalProgress, 1f - horizontalProgress);
            float edgeFade = MathHelper.Clamp(distanceToEdge / 0.12f, 0f, 1f);
            edgeFade = edgeFade * edgeFade * (3f - 2f * edgeFade);

            float verticalPosition = MathHelper.Lerp(
                -halfHeight,
                halfHeight,
                DeterministicUnit(seed + 1));
            float wave = MathF.Sin(elapsedTicks * 0.018f + DeterministicUnit(seed + 2) * MathHelper.TwoPi) *
                (foreground ? 3.5f : 5f);
            Vector2 position = center + new Vector2(
                MathHelper.Lerp(-halfWidth, halfWidth, horizontalProgress),
                verticalPosition + wave);

            float flicker = 0.76f + MathF.Sin(
                elapsedTicks * 0.032f + DeterministicUnit(seed + 3) * MathHelper.TwoPi) * 0.24f;
            float diameter = MathHelper.Lerp(
                foreground ? 3.5f : 3f,
                foreground ? 7f : 6f,
                DeterministicUnit(seed + 4));
            float scale = diameter / Math.Max(1f, particleTexture.Width);
            float opacity = (foreground ? 0.20f : 0.12f) * edgeFade * flicker;
            Color color = Color.Lerp(
                new Color(53, 178, 190),
                new Color(190, 255, 247),
                DeterministicUnit(seed + 5));

            spriteBatch.Draw(
                particleTexture,
                position,
                null,
                color * opacity,
                0f,
                origin,
                scale,
                SpriteEffects.None,
                0f);
        }
    }

    private static float PositiveModulo(float value, float modulus)
    {
        float result = value % modulus;
        return result < 0f ? result + modulus : result;
    }

    private static void DrawPortalLightEffects(
        SpriteBatch spriteBatch,
        Texture2D lightEffect,
        Texture2D lightEffect2,
        Point topLeft,
        int portalType,
        Vector2 tileDrawOffset,
        float cinematicTick)
    {
        float time = cinematicTick >= 0f
            ? cinematicTick / 60f
            : Main.GlobalTimeWrappedHourly;
        float pulse = 0.72f + MathF.Sin(time * 1.7f) * 0.12f + MathF.Sin(time * 0.63f + 1.4f) * 0.08f;
        float detailPulse = 0.48f + MathF.Sin(time * 2.35f + 0.8f) * 0.22f;
        float alpha = MathHelper.Clamp(pulse, 0.35f, 1f);

        AncientDeepLightPortalShared.DrawStructure(
            topLeft.X,
            topLeft.Y,
            portalType,
            lightEffect,
            spriteBatch,
            tileDrawOffset,
            0,
            0,
            Color.White * (alpha * 0.58f));
        AncientDeepLightPortalShared.DrawStructure(
            topLeft.X,
            topLeft.Y,
            portalType,
            lightEffect2,
            spriteBatch,
            tileDrawOffset,
            0,
            0,
            Color.White * (detailPulse * 0.68f));
    }

    private void UpdateParallax(Point topLeft)
    {
        Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);
        Vector2 cameraCenter = Main.screenPosition + new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;

        Vector2 cameraDirection = new Vector2(
            NormalizeAndClamp(cameraCenter.X - portalCenter.X, Main.screenWidth * 0.5f),
            NormalizeAndClamp(cameraCenter.Y - portalCenter.Y, Main.screenHeight * 0.5f));

        Vector2 playerDirection = Vector2.Zero;
        Player player = Main.LocalPlayer;
        if (player != null && player.active)
        {
            playerDirection = new Vector2(
                NormalizeAndClamp(player.Center.X - portalCenter.X, 640f),
                NormalizeAndClamp(player.Center.Y - portalCenter.Y, 420f));
        }

        Vector2 targetOffset = -(cameraDirection * CameraParallaxRange + playerDirection * PlayerParallaxRange);
        targetOffset.X = MathHelper.Clamp(targetOffset.X, -MaxParallaxOffset.X, MaxParallaxOffset.X);
        targetOffset.Y = MathHelper.Clamp(targetOffset.Y, -MaxParallaxOffset.Y, MaxParallaxOffset.Y);

        if (!_hasParallaxState)
        {
            _spaceParallaxOffset = targetOffset;
            _hasParallaxState = true;
            return;
        }

        _spaceParallaxOffset = Vector2.Lerp(_spaceParallaxOffset, targetOffset, ParallaxResponse);
    }

    private static float NormalizeAndClamp(float value, float range)
    {
        return MathHelper.Clamp(value / Math.Max(range, 1f), -1f, 1f);
    }

    private void ComposePortalInterior(
        SpriteBatch spriteBatch,
        GraphicsDevice device,
        Texture2D maskTexture,
        Texture2D spaceTexture,
        float spaceReveal,
        float cinematicTick)
    {
        EnsureCompositorResources(device, maskTexture.Width, maskTexture.Height);
        if (_interiorTarget == null || _maskMultiplyBlend == null)
            return;

        CompositorDeviceState previousState = CompositorDeviceState.Capture(device);

        // The off-screen render target uses DiscardContents (the tModLoader default).
        // When we switch away to _interiorTarget and then restore the original bindings,
        // SetRenderTarget re-binds the off-screen RT and triggers DiscardContents, wiping
        // all tile / liquid content.  Snapshot the off-screen RT into _offscreenBackup
        // first so we can blit it back after the restore.
        RenderTargetBinding[] originalBindings = previousState.RenderTargets;
        RenderTarget2D? sourceRT = originalBindings.Length > 0
            ? originalBindings[0].RenderTarget as RenderTarget2D
            : null;

        bool madeBackup = false;

        // Rebinding the world off-screen RT after switching to _interiorTarget
        // triggers DiscardContents and wipes all tile / liquid content. We MUST
        // have a complete snapshot of the world RT before we switch away, or we
        // would leave the world render black for this frame. If the snapshot
        // cannot be made (e.g. VRAM exhausted on low-end hardware) we abort this
        // frame entirely without touching the world RT, so the world never goes
        // black and we simply skip the portal interior this frame.
        if (sourceRT != null && !ReferenceEquals(sourceRT, _interiorTarget))
        {
            EnsureBackupRenderTarget(device, sourceRT.Width, sourceRT.Height);
            if (_offscreenBackup == null || _offscreenBackup.IsDisposed)
            {
                if (!_loggedBackupFailure)
                {
                    _loggedBackupFailure = true;
                    Mod.Logger.Error(
                        "[AncientPortal] Could not allocate the world render-target snapshot; " +
                        "skipping portal composition this frame to keep the world visible.");
                }
                return;
            }

            try
            {
                device.SetRenderTarget(_offscreenBackup);
                spriteBatch.Begin(
                    SpriteSortMode.Deferred,
                    BlendState.Opaque,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    RasterizerState.CullNone,
                    null,
                    Matrix.Identity);
                spriteBatch.Draw(sourceRT, Vector2.Zero, Color.White);
                spriteBatch.End();
                madeBackup = true;
            }
            catch
            {
                _compositorDisabled = true;
                RestoreSafeBackBuffer(device);
                ReleaseRenderResources();
                if (!_loggedDrawFailure)
                {
                    _loggedDrawFailure = true;
                    Mod.Logger.Error(
                        "[AncientPortal] Portal composition aborted before switching render targets; " +
                        "world render target left untouched.");
                }
                return;
            }
        }

        bool batchBegun = false;
        try
        {
            device.SetRenderTarget(_interiorTarget);
            device.Clear(Color.Transparent);

            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity);
            batchBegun = true;

            float coverScale = Math.Max(
                maskTexture.Width / (float)spaceTexture.Width,
                maskTexture.Height / (float)spaceTexture.Height) * SpaceTextureZoom;
            Vector2 targetCenter = new(maskTexture.Width * 0.5f, maskTexture.Height * 0.5f);
            Vector2 spaceOrigin = new(spaceTexture.Width * 0.5f, spaceTexture.Height * 0.5f);
            DrawSpaceReveal(
                spriteBatch,
                spaceTexture,
                maskTexture.Width,
                maskTexture.Height,
                targetCenter + _spaceParallaxOffset,
                spaceOrigin,
                coverScale,
                spaceReveal);

            DrawBackgroundStars(
                spriteBatch,
                maskTexture.Width,
                maskTexture.Height,
                spaceReveal,
                cinematicTick);

            DrawSiayInsidePortal(
                spriteBatch,
                maskTexture.Width,
                maskTexture.Height,
                cinematicTick);

            spriteBatch.End();
            batchBegun = false;

            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                _maskMultiplyBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity);
            batchBegun = true;

            spriteBatch.Draw(maskTexture, Vector2.Zero, Color.White);

            spriteBatch.End();
            batchBegun = false;
        }
        finally
        {
            if (batchBegun)
                TryEnd(spriteBatch);

            try
            {
                previousState.Restore(device);

                if (madeBackup && _offscreenBackup != null && sourceRT != null &&
                    !ReferenceEquals(sourceRT, _interiorTarget))
                {
                    spriteBatch.Begin(
                        SpriteSortMode.Deferred,
                        BlendState.Opaque,
                        SamplerState.LinearClamp,
                        DepthStencilState.None,
                        RasterizerState.CullNone,
                        null,
                        Matrix.Identity);
                    spriteBatch.Draw(_offscreenBackup, Vector2.Zero, Color.White);
                    spriteBatch.End();
                }

                if (!previousState.RenderTargetsMatch(device))
                {
                    _hasPreparedFrame = false;
                    _compositorDisabled = true;
                    RestoreSafeBackBuffer(device);
                    if (!_loggedDrawFailure)
                    {
                        _loggedDrawFailure = true;
                        Mod.Logger.Error(
                            "[AncientPortal] Render-target mismatch after compositor restore; " +
                            "compositor disabled to prevent full-screen corruption.");
                    }
                }
            }
            catch (Exception ex)
            {
                RestoreSafeBackBuffer(device);
                _hasPreparedFrame = false;
                _compositorDisabled = true;
                if (!_loggedDrawFailure)
                {
                    _loggedDrawFailure = true;
                    Mod.Logger.Error(
                        $"[AncientPortal] Compositor restore failed ({ex.GetType().Name}); " +
                        $"compositor disabled. {ex.Message}");
                }
            }
        }
    }

    private readonly struct CompositorDeviceState
    {
        private const int MaxSamplers = 8;
        private const int MaxTextures = 8;

        private readonly RenderTargetBinding[] _renderTargets;
        private readonly Viewport _viewport;
        private readonly BlendState _blendState;
        private readonly DepthStencilState _depthStencilState;
        private readonly RasterizerState _rasterizerState;
        private readonly Rectangle _scissorRectangle;
        private readonly SamplerState[] _samplers;
        private readonly Texture?[] _textures;

        private CompositorDeviceState(GraphicsDevice device)
        {
            _renderTargets = device.GetRenderTargets();
            _viewport = device.Viewport;
            _blendState = device.BlendState;
            _depthStencilState = device.DepthStencilState;
            _rasterizerState = device.RasterizerState;
            _scissorRectangle = device.ScissorRectangle;

            _samplers = new SamplerState[MaxSamplers];
            for (int i = 0; i < MaxSamplers; i++)
                _samplers[i] = device.SamplerStates[i];

            _textures = new Texture?[MaxTextures];
            for (int i = 0; i < MaxTextures; i++)
                _textures[i] = device.Textures[i];
        }

        public static CompositorDeviceState Capture(GraphicsDevice device) => new(device);

        public RenderTargetBinding[] RenderTargets => _renderTargets;

        public void Restore(GraphicsDevice device)
        {
            device.SetRenderTargets(_renderTargets);
            device.Viewport = _viewport;
            device.BlendState = _blendState;
            device.DepthStencilState = _depthStencilState;
            device.RasterizerState = _rasterizerState;
            device.ScissorRectangle = _scissorRectangle;

            for (int i = 0; i < MaxSamplers; i++)
                device.SamplerStates[i] = _samplers[i];

            for (int i = 0; i < MaxTextures; i++)
                device.Textures[i] = _textures[i];
        }

        public bool RenderTargetsMatch(GraphicsDevice device)
        {
            try
            {
                RenderTargetBinding[] current = device.GetRenderTargets();
                if (current.Length != _renderTargets.Length)
                    return false;

                for (int i = 0; i < current.Length; i++)
                {
                    if (!ReferenceEquals(current[i].RenderTarget, _renderTargets[i].RenderTarget))
                        return false;
                }

                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    private static void DrawSiayInsidePortal(
        SpriteBatch spriteBatch,
        int targetWidth,
        int targetHeight,
        float tick)
    {
        if (tick < SiayPortalArrivalProjectile.SiayPreviewStartTick ||
            tick >= SiayPortalArrivalProjectile.LaunchTick)
            return;

        Vector2 center = new(targetWidth * 0.5f, targetHeight * 0.5f);
        Vector2 start = center + new Vector2(targetWidth * 0.24f, targetHeight * 0.20f);
        DrawSiayArrivalStar(spriteBatch, start, tick);
        if (tick < SiayPortalArrivalProjectile.SiaySilhouetteStartTick)
            return;

        float appearance = MathHelper.Clamp(
            (tick - SiayPortalArrivalProjectile.SiaySilhouetteStartTick) /
            (SiayPortalArrivalProjectile.LaunchTick - SiayPortalArrivalProjectile.SiaySilhouetteStartTick - 1f),
            0f,
            1f);
        if (appearance <= 0.001f)
            return;

        int siayType = ModContent.NPCType<Siay>();
        Texture2D texture = TextureAssets.Npc[siayType].Value;
        int frameCount = Math.Max(1, Main.npcFrameCount[siayType]);
        Rectangle frame = new(0, 0, texture.Width, texture.Height / frameCount);
        Vector2 origin = frame.Size() * 0.5f;
        Vector2 end = center + new Vector2(-8f, 2f);
        const float EjectionHandoffTicks = 10f;
        float elapsedTicks = tick - SiayPortalArrivalProjectile.SiaySilhouetteStartTick;
        float totalTicks = SiayPortalArrivalProjectile.LaunchTick -
            SiayPortalArrivalProjectile.SiaySilhouetteStartTick - 1f;
        float approachTicks = totalTicks - EjectionHandoffTicks;
        Vector2 ejectionVelocity = Siay.PortalEjectionVelocity;
        Vector2 handoff = end - ejectionVelocity * 4.3f;
        Vector2 position;
        if (elapsedTicks < approachTicks)
        {
            float approach = MathHelper.Clamp(elapsedTicks / approachTicks, 0f, 1f);
            float movementProgress = EaseInWithMovingExit(approach);
            Vector2 controlA = center + new Vector2(-targetWidth * 0.28f, -targetHeight * 0.34f);
            Vector2 launchDirection = Vector2.Normalize(ejectionVelocity);
            Vector2 controlB = handoff - launchDirection * Math.Min(targetWidth, targetHeight) * 0.12f;
            position = CubicBezier(start, controlA, controlB, handoff, movementProgress);
        }
        else
        {
            float handoffProgress = MathHelper.Clamp(
                (elapsedTicks - approachTicks) / EjectionHandoffTicks,
                0f,
                1f);
            position = CubicHermite(
                handoff,
                ejectionVelocity * 0.03f * EjectionHandoffTicks,
                end,
                ejectionVelocity * EjectionHandoffTicks,
                handoffProgress);
        }
        float scale = MathHelper.Lerp(0.06f, Siay.PortalEjectionStartScale, SmootherStep(appearance));
        float opacity = SmootherStep(MathHelper.Clamp(appearance / 0.12f, 0f, 1f));
        float rotationProgress = SmootherStep(appearance);
        float rotation = MathHelper.Lerp(
            Siay.PortalEjectionStartRotation - MathHelper.TwoPi * 0.85f,
            Siay.PortalEjectionStartRotation,
            rotationProgress);
        float colorProgress = SmootherStep(MathHelper.Clamp((appearance - 0.22f) / 0.78f, 0f, 1f));

        DrawSiayFollowStar(spriteBatch, position, appearance, tick);

        spriteBatch.Draw(
            texture,
            position,
            frame,
            Color.Lerp(new Color(5, 23, 31), new Color(224, 246, 244), colorProgress) * opacity,
            rotation,
            origin,
            scale,
            SpriteEffects.FlipHorizontally,
            0f);
    }

    private static void DrawSiayArrivalStar(
        SpriteBatch spriteBatch,
        Vector2 position,
        float tick)
    {
        float progress = MathHelper.Clamp(
            (tick - SiayPortalArrivalProjectile.SiayPreviewStartTick) /
            SiayPortalArrivalProjectile.SiayCrossDurationTicks,
            0f,
            1f);
        float enter = SmootherStep(MathHelper.Clamp(progress / 0.18f, 0f, 1f));
        float leave = 1f - SmootherStep(MathHelper.Clamp((progress - 0.28f) / 0.72f, 0f, 1f));
        float opacity = enter * leave;
        if (opacity <= 0.001f)
            return;

        Texture2D star = ModContent.Request<Texture2D>(SiayStarTexturePath).Value;
        Rectangle frame = GetAnimationFrame(star, progress, loop: false);
        Vector2 origin = frame.Size() * 0.5f;
        float pulse = 1f + MathF.Sin(tick * 0.16f) * 0.05f;
        float scale = MathHelper.Lerp(1.55f, 0.95f, SmootherStep(progress)) * pulse;

        spriteBatch.Draw(
            star,
            position,
            frame,
            new Color(70, 234, 223, 255) * (opacity * 0.46f),
            0f,
            origin,
            scale * 1.45f,
            SpriteEffects.None,
            0f);
        spriteBatch.Draw(
            star,
            position,
            frame,
            new Color(232, 255, 250, 255) * (opacity * 0.92f),
            0f,
            origin,
            scale,
            SpriteEffects.None,
            0f);
    }

    private static void DrawSiayFollowStar(
        SpriteBatch spriteBatch,
        Vector2 position,
        float appearance,
        float tick)
    {
        Texture2D star = ModContent.Request<Texture2D>(SiayStarTexturePath).Value;
        Rectangle frame = GetAnimationFrame(star, tick / 18f, loop: true);
        float opacity = SmootherStep(MathHelper.Clamp(appearance / 0.18f, 0f, 1f));
        float pulse = 0.96f + MathF.Sin(tick * 0.11f) * 0.06f;
        float scale = MathHelper.Lerp(0.35f, 1.15f, SmootherStep(appearance)) * pulse;

        spriteBatch.Draw(
            star,
            position,
            frame,
            new Color(60, 221, 211, 255) * (opacity * 0.42f),
            0f,
            frame.Size() * 0.5f,
            scale * 1.35f,
            SpriteEffects.None,
            0f);
        spriteBatch.Draw(
            star,
            position,
            frame,
            new Color(224, 255, 249, 255) * (opacity * 0.82f),
            0f,
            frame.Size() * 0.5f,
            scale,
            SpriteEffects.None,
            0f);
    }

    private static Rectangle GetAnimationFrame(Texture2D texture, float progress, bool loop)
    {
        int frameWidth = texture.Width / StarAnimationFrameCount;
        float normalized = loop
            ? progress - MathF.Floor(progress)
            : MathHelper.Clamp(progress, 0f, 0.9999f);
        int frameIndex = Math.Min(StarAnimationFrameCount - 1, (int)(normalized * StarAnimationFrameCount));
        return new Rectangle(frameIndex * frameWidth, 0, frameWidth, texture.Height);
    }

    private static void DrawBackgroundStars(
        SpriteBatch spriteBatch,
        int targetWidth,
        int targetHeight,
        float reveal,
        float cinematicTick)
    {
        reveal = SmootherStep(MathHelper.Clamp(reveal, 0f, 1f));
        if (reveal <= 0.001f)
            return;

        Texture2D star = ModContent.Request<Texture2D>(PortalStarTexturePath).Value;
        float time = cinematicTick >= 0f
            ? cinematicTick
            : Main.GlobalTimeWrappedHourly * 60f;

        for (int index = 0; index < BackgroundStarCount; index++)
        {
            float x = MathHelper.Lerp(8f, targetWidth - 8f, DeterministicUnit(index * 17 + 3));
            float y = MathHelper.Lerp(10f, targetHeight - 10f, DeterministicUnit(index * 29 + 7));
            float cycleTicks = MathHelper.Lerp(78f, 176f, DeterministicUnit(index * 43 + 11));
            float visibleTicks = MathHelper.Lerp(24f, 52f, DeterministicUnit(index * 59 + 13));
            float phaseTicks = DeterministicUnit(index * 71 + 17) * cycleTicks;
            float localTick = PositiveModulo(time + phaseTicks, cycleTicks);
            if (localTick >= visibleTicks)
                continue;

            float progress = localTick / visibleTicks;
            float animationProgress = progress <= 0.5f
                ? progress * 2f
                : (1f - progress) * 2f;
            Rectangle frame = GetAnimationFrame(star, animationProgress, loop: false);
            float opacity = reveal * MathF.Sin(progress * MathHelper.Pi);
            float scale = MathHelper.Lerp(0.42f, 1.05f, DeterministicUnit(index * 83 + 19));
            float pulse = 0.94f + MathF.Sin(localTick * 0.24f + index) * 0.06f;
            Vector2 position = new(x, y);
            Color color = Color.Lerp(
                new Color(94, 224, 216, 255),
                new Color(238, 255, 251, 255),
                DeterministicUnit(index * 97 + 23));

            spriteBatch.Draw(
                star,
                position,
                frame,
                color * opacity,
                0f,
                frame.Size() * 0.5f,
                scale * pulse,
                SpriteEffects.None,
                0f);
        }
    }

    private static float DeterministicUnit(int seed)
    {
        uint value = unchecked((uint)seed);
        value ^= value >> 16;
        value *= 0x7FEB352Du;
        value ^= value >> 15;
        value *= 0x846CA68Bu;
        value ^= value >> 16;
        return (value & 0x00FFFFFFu) / 16777215f;
    }

    private static Vector2 CubicBezier(
        Vector2 start,
        Vector2 controlA,
        Vector2 controlB,
        Vector2 end,
        float progress)
    {
        float inverse = 1f - progress;
        return inverse * inverse * inverse * start +
            3f * inverse * inverse * progress * controlA +
            3f * inverse * progress * progress * controlB +
            progress * progress * progress * end;
    }

    private static Vector2 CubicHermite(
        Vector2 start,
        Vector2 startTangent,
        Vector2 end,
        Vector2 endTangent,
        float progress)
    {
        float progressSquared = progress * progress;
        float progressCubed = progressSquared * progress;
        float startWeight = 2f * progressCubed - 3f * progressSquared + 1f;
        float startTangentWeight = progressCubed - 2f * progressSquared + progress;
        float endWeight = -2f * progressCubed + 3f * progressSquared;
        float endTangentWeight = progressCubed - progressSquared;
        return start * startWeight +
            startTangent * startTangentWeight +
            end * endWeight +
            endTangent * endTangentWeight;
    }

    private static float EaseInWithMovingExit(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * (2f - value);
    }

    private static void DrawSpaceReveal(
        SpriteBatch spriteBatch,
        Texture2D spaceTexture,
        int targetWidth,
        int targetHeight,
        Vector2 textureCenter,
        Vector2 textureOrigin,
        float textureScale,
        float reveal)
    {
        reveal = MathHelper.Clamp(reveal, 0f, 1f);
        if (reveal <= 0.001f)
            return;

        if (reveal >= 1f)
        {
            spriteBatch.Draw(
                spaceTexture,
                textureCenter,
                null,
                Color.White,
                0f,
                textureOrigin,
                textureScale,
                SpriteEffects.None,
                0f);
            return;
        }

        Vector2 revealCenter = new(targetWidth * 0.5f, targetHeight * 0.5f);
        Vector2 outerRadii = new(
            (targetWidth * 0.5f + 2f) * reveal,
            (targetHeight * 0.5f + 2f) * reveal);

        DrawSpaceRevealLayer(
            spriteBatch,
            spaceTexture,
            targetWidth,
            targetHeight,
            textureCenter,
            textureScale,
            revealCenter,
            outerRadii,
            0.16f);
        DrawSpaceRevealLayer(
            spriteBatch,
            spaceTexture,
            targetWidth,
            targetHeight,
            textureCenter,
            textureScale,
            revealCenter,
            Vector2.Max(Vector2.Zero, outerRadii - new Vector2(3f, 5f)),
            0.34f);
        DrawSpaceRevealLayer(
            spriteBatch,
            spaceTexture,
            targetWidth,
            targetHeight,
            textureCenter,
            textureScale,
            revealCenter,
            Vector2.Max(Vector2.Zero, outerRadii - new Vector2(7f, 11f)),
            0.68f);
        DrawSpaceRevealLayer(
            spriteBatch,
            spaceTexture,
            targetWidth,
            targetHeight,
            textureCenter,
            textureScale,
            revealCenter,
            Vector2.Max(Vector2.Zero, outerRadii - new Vector2(12f, 18f)),
            1f);
    }

    private static void DrawSpaceRevealLayer(
        SpriteBatch spriteBatch,
        Texture2D spaceTexture,
        int targetWidth,
        int targetHeight,
        Vector2 textureCenter,
        float textureScale,
        Vector2 revealCenter,
        Vector2 radii,
        float opacity)
    {
        if (radii.X <= 0.5f || radii.Y <= 0.5f || textureScale <= 0.001f)
            return;

        float textureLeft = textureCenter.X - spaceTexture.Width * textureScale * 0.5f;
        float textureTop = textureCenter.Y - spaceTexture.Height * textureScale * 0.5f;
        const int BandHeight = 3;
        int startY = Math.Max(0, (int)MathF.Floor(revealCenter.Y - radii.Y));
        int endY = Math.Min(targetHeight, (int)MathF.Ceiling(revealCenter.Y + radii.Y));

        for (int y = startY; y < endY; y += BandHeight)
        {
            int bandHeight = Math.Min(BandHeight, endY - y);
            float sampleY = y + bandHeight * 0.5f;
            float normalizedY = (sampleY - revealCenter.Y) / radii.Y;
            float halfWidthFactor = 1f - normalizedY * normalizedY;
            if (halfWidthFactor <= 0f)
                continue;

            float halfWidth = radii.X * MathF.Sqrt(halfWidthFactor);
            int left = Math.Max(0, (int)MathF.Floor(revealCenter.X - halfWidth));
            int right = Math.Min(targetWidth, (int)MathF.Ceiling(revealCenter.X + halfWidth));
            if (right <= left)
                continue;

            int sourceX = Utils.Clamp((int)MathF.Floor((left - textureLeft) / textureScale), 0, spaceTexture.Width - 1);
            int sourceY = Utils.Clamp((int)MathF.Floor((y - textureTop) / textureScale), 0, spaceTexture.Height - 1);
            int sourceRight = Utils.Clamp(
                (int)MathF.Ceiling((right - textureLeft) / textureScale),
                sourceX + 1,
                spaceTexture.Width);
            int sourceBottom = Utils.Clamp(
                (int)MathF.Ceiling((y + bandHeight - textureTop) / textureScale),
                sourceY + 1,
                spaceTexture.Height);

            spriteBatch.Draw(
                spaceTexture,
                new Rectangle(left, y, right - left, bandHeight),
                new Rectangle(sourceX, sourceY, sourceRight - sourceX, sourceBottom - sourceY),
                Color.White * opacity);
        }
    }

    private void EnsureCompositorResources(GraphicsDevice device, int width, int height)
    {
        if (_interiorTarget == null || _interiorTarget.IsDisposed ||
            !ReferenceEquals(_interiorTarget.GraphicsDevice, device) ||
            _interiorTarget.Width != width || _interiorTarget.Height != height)
        {
            TryDispose(_interiorTarget);
            _interiorTarget = new RenderTarget2D(
                device,
                width,
                height,
                false,
                SurfaceFormat.Color,
                DepthFormat.None,
                0,
                RenderTargetUsage.PreserveContents);
        }

        if (_offscreenBackup == null || _offscreenBackup.IsDisposed ||
            !ReferenceEquals(_offscreenBackup.GraphicsDevice, device))
        {
            TryDispose(_offscreenBackup);
            _offscreenBackup = null;
        }

        if (_maskMultiplyBlend == null || _maskMultiplyBlend.IsDisposed ||
            !ReferenceEquals(_maskMultiplyBlend.GraphicsDevice, device))
        {
            TryDispose(_maskMultiplyBlend);
            _maskMultiplyBlend = new BlendState
            {
                ColorSourceBlend = Blend.Zero,
                ColorDestinationBlend = Blend.SourceAlpha,
                ColorBlendFunction = BlendFunction.Add,
                AlphaSourceBlend = Blend.Zero,
                AlphaDestinationBlend = Blend.SourceAlpha,
                AlphaBlendFunction = BlendFunction.Add
            };
        }
    }

    private void EnsureBackupRenderTarget(GraphicsDevice device, int width, int height)
    {
        if (_offscreenBackup != null && !_offscreenBackup.IsDisposed &&
            ReferenceEquals(_offscreenBackup.GraphicsDevice, device) &&
            _offscreenBackup.Width == width && _offscreenBackup.Height == height)
            return;

        TryDispose(_offscreenBackup);
        _offscreenBackup = new RenderTarget2D(
            device,
            width,
            height,
            false,
            SurfaceFormat.Color,
            DepthFormat.None,
            0,
            RenderTargetUsage.PreserveContents);
    }

    private static Vector2 ResolveTileDrawOffset(GraphicsDevice device)
    {
        if (Main.drawToScreen || Main.offScreenRange <= 0)
            return Vector2.Zero;

        int surfaceWidth = device.Viewport.Width;
        int surfaceHeight = device.Viewport.Height;
        try
        {
            RenderTargetBinding[] targets = device.GetRenderTargets();
            if (targets.Length > 0 && targets[0].RenderTarget is RenderTarget2D target)
            {
                surfaceWidth = target.Width;
                surfaceHeight = target.Height;
            }
        }
        catch
        {
        }

        // Render-target mods can leave drawToScreen false while drawing to an
        // unpadded target. Only add offScreenRange when that padding truly exists.
        float offsetX = HasOffScreenPadding(surfaceWidth, Main.screenWidth)
            ? Main.offScreenRange
            : 0f;
        float offsetY = HasOffScreenPadding(surfaceHeight, Main.screenHeight)
            ? Main.offScreenRange
            : 0f;
        return new Vector2(offsetX, offsetY);
    }

    private static bool HasOffScreenPadding(int surfaceSize, int screenSize)
    {
        int expectedSize = screenSize + Main.offScreenRange * 2;
        return Math.Abs(surfaceSize - expectedSize) <= 2;
    }

    private static bool IsRenderTargetBound(GraphicsDevice device, RenderTarget2D? target)
    {
        if (target == null)
            return false;

        try
        {
            RenderTargetBinding[] bindings = device.GetRenderTargets();
            foreach (RenderTargetBinding binding in bindings)
            {
                if (ReferenceEquals(binding.RenderTarget, target))
                    return true;
            }
        }
        catch
        {
        }

        return false;
    }

    private static void RestoreSafeBackBuffer(GraphicsDevice device)
    {
        try
        {
            device.Textures[0] = null;
            device.Textures[1] = null;
        }
        catch
        {
        }

        try
        {
            device.SetRenderTarget(null);
        }
        catch
        {
        }

        try
        {
            int width = Math.Max(1, device.PresentationParameters.BackBufferWidth);
            int height = Math.Max(1, device.PresentationParameters.BackBufferHeight);
            device.Viewport = new Viewport(0, 0, width, height);
            device.ScissorRectangle = new Rectangle(0, 0, width, height);
        }
        catch
        {
        }

        try
        {
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.None;
            device.RasterizerState = RasterizerState.CullNone;
            device.SamplerStates[0] = SamplerState.LinearClamp;
            device.SamplerStates[1] = SamplerState.LinearClamp;
        }
        catch
        {
        }
    }

    private static void TryEnd(SpriteBatch spriteBatch)
    {
        try
        {
            spriteBatch.End();
        }
        catch
        {
        }
    }

    private static void TryDispose(SpriteBatch? spriteBatch)
    {
        if (spriteBatch == null)
            return;

        try
        {
            spriteBatch.Dispose();
        }
        catch
        {
        }
    }

    private static void TryDispose(IDisposable? disposable)
    {
        if (disposable == null)
            return;

        try
        {
            disposable.Dispose();
        }
        catch
        {
        }
    }

    private static float SmootherStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}

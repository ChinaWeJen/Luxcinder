#nullable enable
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Luxcinder;
using Luxcinder.Content.NPCs.TownNPCs.Rania;
using Luxcinder.Content.Projectiles.Mission;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal sealed class AncientDeepLightPortalMaskSystem : ModSystem
{
    // The activation compose shades a 1036x948 target every frame. Recomposing
    // every other frame keeps the electrical shimmer and halves that cost; the
    // previous composition (and its tick) is what Draw keeps using meanwhile.
    private const int ActivationRefreshInterval = 2;
    // Increasing zoom reveals a smaller, more enlarged part of SpaceRift.png.
    private const float SpaceTextureZoom = 1.35f;
    private const float ParallaxResponse = 0.085f;
    private static readonly Vector2 CameraParallaxRange = new(22f, 15f);
    private static readonly Vector2 PlayerParallaxRange = new(16f, 11f);
    private static readonly Vector2 MaxParallaxOffset = new(32f, 23f);

    private SpriteBatch? _maskBatch;
    private RenderTarget2D? _interiorTarget;
    private BlendState? _maskMultiplyBlend;
    private readonly PortalTearRenderer _tearRenderer = new();
    private readonly PortalActivationRenderer _activationRenderer = new();
    private int _preparedActivation = -1;
    private int _activationRefreshFrame;
    private Point _preparedAltarTopLeft;
    private float _preparedActivationTick = -1f;
    private Vector2 _spaceParallaxOffset;
    private bool _hasParallaxState;
    private Point _preparedTopLeft;
    private bool _hasPreparedFrame;
    private bool _loggedDrawFailure;
    private bool _compositorDisabled;
    private int _diagnosticFrame;

    /// <summary>
    /// When true, the compositor is completely bypassed and vanilla tile
    /// drawing is used for the portal.
    /// </summary>
    internal static bool DebugForceDisableCompositor;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        On_Main.CheckMonoliths += ComposePortalPriorToWorldDraw;
    }

    public override void OnWorldUnload()
    {
        _spaceParallaxOffset = Vector2.Zero;
        _hasParallaxState = false;
        _preparedTopLeft = default;
        _hasPreparedFrame = false;
        _loggedDrawFailure = false;
        _compositorDisabled = false;
        _diagnosticFrame = 0;
        _preparedActivation = -1;

        // OnWorldUnload may run on a worker thread. GPU resources must stay alive
        // until ModSystem.Unload can dispose them through the main thread.
    }

    /// <summary>
    /// Reset compositor flags so it re-initialises on the next frame.
    /// Called by PortalResetDebugItem.
    /// </summary>
    internal void ResetCompositorState()
    {
        _preparedActivation = -1;
        _hasPreparedFrame = false;
        _loggedDrawFailure = false;
        _compositorDisabled = false;
        _diagnosticFrame = 0;
    }

    public override void Unload()
    {
        if (!Main.dedServ)
            On_Main.CheckMonoliths -= ComposePortalPriorToWorldDraw;

        SpriteBatch? batch = _maskBatch;
        RenderTarget2D? interiorTarget = _interiorTarget;
        BlendState? maskMultiplyBlend = _maskMultiplyBlend;
        _maskBatch = null;
        _interiorTarget = null;
        _maskMultiplyBlend = null;
        _spaceParallaxOffset = Vector2.Zero;
        _hasParallaxState = false;
        _preparedTopLeft = default;
        _hasPreparedFrame = false;
        _loggedDrawFailure = false;
        _compositorDisabled = false;
        _diagnosticFrame = 0;

        if (batch == null && interiorTarget == null && maskMultiplyBlend == null)
            return;

        try
        {
            Main.RunOnMainThread(() =>
            {
                TryDispose(batch);
                TryDispose(interiorTarget);
                TryDispose(maskMultiplyBlend);
                _tearRenderer.Dispose();
                _activationRenderer.Dispose();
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
        BlendState? maskMultiplyBlend = _maskMultiplyBlend;
        _maskBatch = null;
        _interiorTarget = null;
        _maskMultiplyBlend = null;
        TryDispose(batch);
        if (interiorTarget != null)
        {
            try { Main.graphics.GraphicsDevice?.SetRenderTarget(null); } catch { }
            TryDispose(interiorTarget);
        }
        TryDispose(maskMultiplyBlend);
        _tearRenderer.Dispose();
        _activationRenderer.Dispose();
    }

    public override void PostUpdateWorld()
    {
        if (Main.dedServ || Main.gameMenu || !TryResolveTopLeft(out Point topLeft))
            return;

        float opacity = AncientDeepLightPortalActivationSystem.GetLightEffectOpacity(topLeft);
        bool arrivalActive = RaniaPortalArrivalProjectile.TryGetCinematicTick(topLeft, out float cinematicTick);
        int collapseAge = PortalCollapseSystem.AgeAt(topLeft);
        bool isOpen = PortalCollapseSystem.HasPower || arrivalActive;
        float remainingPower = PortalCollapseTimeline.RemainingPower(collapseAge);
        if (isOpen)
        {
            float breathing = 0.90f + MathF.Sin(Main.GlobalTimeWrappedHourly * 1.35f) * 0.10f;
            opacity = Math.Max(opacity, breathing);
            Vector2 altarOrigin = new(topLeft.X * 16f + AncientDeepLightPortalShared.InteriorOffsetX,
                topLeft.Y * 16f + AncientDeepLightPortalShared.InteriorOffsetY);
            float altarTick = PortalActivationTimeline.ActivationTickFromArrival(arrivalActive ? cinematicTick : -1f);
            float charge = PortalActivationTimeline.ElectricalEnvelope(altarTick) *
                (.20f + PortalActivationTimeline.ElectricalPulse(Main.GlobalTimeWrappedHourly) * .80f);
            Vector2 stone = altarOrigin + PortalCollapseSystem.CrystalLocal;
            Vector2 altar = altarOrigin + new Vector2(PortalActivationTimeline.AltarX, PortalActivationTimeline.AltarY);
            if (collapseAge < PortalCollapseTimeline.Burst)
                Lighting.AddLight(stone, new Vector3(.08f,.16f,.30f) * (.12f + charge * .50f));
            Lighting.AddLight(altar, new Vector3(.23f,.06f,.40f) * (charge * .38f * remainingPower));
        }

        if (opacity <= 0.001f)
            return;

        Vector2 center = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        float verticalOffset = AncientDeepLightPortalShared.InteriorHeight * 0.30f;
        float pulse = 0.92f + MathF.Sin(Main.GlobalTimeWrappedHourly * 1.8f) * 0.08f;
        float nightFactor = GetNightFactor();
        float nightBoost = 1f + nightFactor * 1.35f;
        var beats = PortalTearTimeline.LightBeats(arrivalActive ? cinematicTick : -1f);
        float burst = Math.Max(beats.Cut, Math.Max(beats.Fusion * 0.55f, Math.Max(beats.Opened * 0.75f, beats.Ejection)));
        float strength = opacity * AncientDeepLightPortalActivationSystem.AmbientLightStrength * pulse * nightBoost *
            (1f + burst * 0.65f) * remainingPower;
        float violet = arrivalActive ? PortalTearTimeline.EdgeSoftness(cinematicTick) : 1f;
        if (arrivalActive)
            strength *= 0.05f + 0.95f * PortalTearTimeline.Ease((cinematicTick - PortalTearTimeline.NeedleStart) / 120f);
        Vector3 centerLight = Vector3.Lerp(new(0.22f, 0.28f, 1f), new(0.44f, 0.065f, 0.76f), violet);
        Vector3 verticalLight = Vector3.Lerp(new(0.18f, 0.10f, 0.61f), new(0.29f, 0.035f, 0.49f), violet);
        Lighting.AddLight(center, centerLight * (strength * 1.18f));
        Lighting.AddLight(center - Vector2.UnitY * verticalOffset, verticalLight * strength);
        Lighting.AddLight(center + Vector2.UnitY * verticalOffset, verticalLight * strength);
        float horizontalOffset = AncientDeepLightPortalShared.InteriorWidth * 0.34f;
        Vector3 sideLight = Vector3.Lerp(new(0.11f, 0.14f, 0.46f), new(0.26f, 0.035f, 0.42f), violet) * strength;
        Lighting.AddLight(center - Vector2.UnitX * horizontalOffset, sideLight);
        Lighting.AddLight(center + Vector2.UnitX * horizontalOffset, sideLight);
        float farStrength = strength * nightFactor * 0.65f;
        Vector3 farLight = Vector3.Lerp(new(0.07f, 0.09f, 0.30f), new(0.16f, 0.025f, 0.32f), violet) * farStrength;
        // The emitted lobe leans toward screen-left, matching the portal normal.
        Vector2 nearSideOffset = new(-14f, 0f);
        Lighting.AddLight(center + nearSideOffset - Vector2.UnitX * horizontalOffset * 2.05f, farLight);
        Lighting.AddLight(center + nearSideOffset + Vector2.UnitX * horizontalOffset * 1.80f, farLight * 0.88f);
        Lighting.AddLight(center + nearSideOffset - Vector2.UnitY * verticalOffset * 1.85f, farLight * 0.82f);
        Lighting.AddLight(center + nearSideOffset + Vector2.UnitY * verticalOffset * 1.85f, farLight * 0.82f);
    }

    private static float GetNightFactor() => PortalTearTimeline.NightFactor(Main.dayTime, Main.time);

    public override void PostDrawTiles()
    {
        if (Main.dedServ || Main.gameMenu || _compositorDisabled || DebugForceDisableCompositor)
            return;

        var device = Main.graphics.GraphicsDevice;
        if (device == null)
            return;

        _diagnosticFrame++;

        // A failed restore from the previous frame must never leave the game's
        // world drawing continuing into the small portal render target. The
        // interior itself is composed earlier in the frame (see
        // ComposePortalPriorToWorldDraw) so nothing must still be bound here.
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
        }
    }

    private static void ComposePortalPriorToWorldDraw(On_Main.orig_CheckMonoliths orig)
    {
        orig();

        if (Main.dedServ || Main.gameMenu)
            return;

        AncientDeepLightPortalMaskSystem system =
            ModContent.GetInstance<AncientDeepLightPortalMaskSystem>();
        system.ComposeActivationForFrame();
        system.ComposePortalInteriorForFrame();
    }

    private void ComposeActivationForFrame()
    {
        // Skip every other frame once a composition exists: _preparedActivation /
        // _preparedActivationTick must stay from the frame we actually composed,
        // because Draw rejects a tick mismatch.
        if (_preparedActivation != -1 &&
            ++_activationRefreshFrame % ActivationRefreshInterval != 0)
        {
            return;
        }
        _activationRefreshFrame = 0;

        _preparedActivation=-1;
        var device=Main.graphics?.GraphicsDevice;
        if(device==null || _compositorDisabled || DebugForceDisableCompositor)return;
        int type=ModContent.ProjectileType<AncientDeepLightPortalActivationStoneProjectile>();
        for(int i=0;i<Main.maxProjectiles;i++)
        {
            Projectile actor=Main.projectile[i];
            if(!actor.active || actor.type!=type)continue;
            if(_maskBatch==null || !ReferenceEquals(_maskBatch.GraphicsDevice,device))
            {TryDispose(_maskBatch);_maskBatch=new SpriteBatch(device);}
            Vector2 origin=new(actor.ai[0]*16+AncientDeepLightPortalShared.InteriorOffsetX,
                actor.ai[1]*16+AncientDeepLightPortalShared.InteriorOffsetY);
            CompositorDeviceState state=CompositorDeviceState.Capture(device);
            try
            {
                _activationRenderer.Compose(_maskBatch,device,actor.ai[2],actor.Center-origin,Main.GlobalTimeWrappedHourly);
                _preparedActivation=i;_preparedActivationTick=actor.ai[2];
            }
            catch(Exception ex)
            {
                if(!_loggedDrawFailure)Mod.Logger.Error($"[AncientPortal] Activation rendering failed: {ex}");
                _loggedDrawFailure=true;_compositorDisabled=true;
            }
            finally {state.Restore(device);}
            return;
        }
        // The awakened key belongs to the altar, not a permanent network projectile.
        if (!LuxcinderWorld.ancientDeepLightPortalHasTopLeft && !LuxcinderWorld.ancientDeepLightPortalActivated) return;
        if (!TryResolveTopLeft(out Point topLeft) || !IsInDrawRange(topLeft, ResolveTileDrawOffset(device))) return;
        bool arriving = RaniaPortalArrivalProjectile.TryGetCinematicTick(topLeft, out float arrivalTick);
        if (!arriving && !PortalCollapseSystem.HasPower) return;
        if (_maskBatch == null || !ReferenceEquals(_maskBatch.GraphicsDevice, device))
        { TryDispose(_maskBatch); _maskBatch = new SpriteBatch(device); }
        CompositorDeviceState idleState = CompositorDeviceState.Capture(device);
        try
        {
            _preparedActivationTick = PortalActivationTimeline.ActivationTickFromArrival(arriving ? arrivalTick : -1f);
            _activationRenderer.Compose(_maskBatch, device, _preparedActivationTick,
                PortalCollapseSystem.CrystalLocal, Main.GlobalTimeWrappedHourly, PortalCollapseSystem.AgeAt(topLeft));
            _preparedAltarTopLeft = topLeft;
            _preparedActivation = -2;
        }
        catch (Exception ex)
        {
            if (!_loggedDrawFailure) Mod.Logger.Error($"[AncientPortal] Altar rendering failed: {ex}");
            _loggedDrawFailure = true; _compositorDisabled = true;
        }
        finally { idleState.Restore(device); }
    }

    internal static void DrawActivation(SpriteBatch batch,Projectile actor)
    {
        var system=ModContent.GetInstance<AncientDeepLightPortalMaskSystem>();
        if(system._preparedActivation!=actor.whoAmI)return;
        Vector2 position=new Vector2(actor.ai[0]*16+AncientDeepLightPortalShared.InteriorOffsetX,
            actor.ai[1]*16+AncientDeepLightPortalShared.InteriorOffsetY)-Main.screenPosition;
        system._activationRenderer.Draw(batch,new Rectangle((int)position.X,(int)position.Y,
            AncientDeepLightPortalShared.InteriorWidth,AncientDeepLightPortalShared.InteriorHeight),
            system._preparedActivationTick);
    }

    /// <summary>
    /// Composes the portal interior before the world tiles are drawn. At this
    /// point in the frame the world off-screen render target is not being
    /// populated, so we can bind the small interior target and restore the
    /// previous bindings without ever wiping a live world render target. This
    /// removes the need for a full-screen world snapshot (which could not be
    /// allocated on low-end integrated GPUs and caused a black screen).
    /// </summary>
    private void ComposePortalInteriorForFrame()
    {
        if (_compositorDisabled || DebugForceDisableCompositor)
            return;

        var device = Main.graphics?.GraphicsDevice;
        if (device == null)
            return;

        if (!TryResolveTopLeft(out Point topLeft))
            return;

        bool usePortal2 = PortalCollapseSystem.HasPower ||
            RaniaPortalArrivalProjectile.IsActiveForPortal(topLeft);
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

        Texture2D maskTexture = ModContent.Request<Texture2D>(AncientDeepLightPortalShared.SpaceMaskTexturePath, AssetRequestMode.ImmediateLoad).Value;
        Texture2D spaceTexture = ModContent.Request<Texture2D>(AncientDeepLightPortalShared.SpaceTexturePath, AssetRequestMode.ImmediateLoad).Value;

        UpdateParallax(topLeft);
        float spaceReveal = RaniaPortalArrivalProjectile.GetSpaceReveal(topLeft);
        float cinematicTick = RaniaPortalArrivalProjectile.TryGetCinematicTick(topLeft, out float activeTick)
            ? activeTick
            : -1f;
        ComposePortalInterior(
            spriteBatch,
            device,
            maskTexture,
            spaceTexture,
            spaceReveal,
            cinematicTick,
            PortalReboundSystem.Membrane(topLeft),
            AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft),
            PortalCollapseSystem.AgeAt(topLeft));
        _preparedTopLeft = topLeft;
        _hasPreparedFrame = _interiorTarget != null;
    }

    private void DrawPreparedPortal(SpriteBatch spriteBatch, Point topLeft)
    {
        var device = Main.graphics.GraphicsDevice;
        if (device == null)
            return;

        int portalType = ModContent.TileType<AncientDeepLightPortal>();
        Texture2D portalTexture = ModContent.Request<Texture2D>(AncientDeepLightPortal.PortalTexturePath, AssetRequestMode.ImmediateLoad).Value;
        int frameOffsetX = 0, frameOffsetY = 0;
        bool architectureActive = AncientDeepLightPortalActivationSystem.TryGetAnimationFrame(topLeft,
            out Texture2D animationTexture, out frameOffsetX, out frameOffsetY);
        if (architectureActive) portalTexture = animationTexture;
        Texture2D maskTexture = ModContent.Request<Texture2D>(AncientDeepLightPortalShared.SpaceMaskTexturePath, AssetRequestMode.ImmediateLoad).Value;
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

        float cinematicTick = RaniaPortalArrivalProjectile.TryGetCinematicTick(topLeft, out float activeTick)
            ? activeTick
            : -1f;
        if (_hasPreparedFrame &&
            _preparedTopLeft == topLeft &&
            _interiorTarget != null &&
            !_interiorTarget.IsDisposed)
        {
            spriteBatch.Draw(_interiorTarget, destination, Color.White);
        }

        _tearRenderer.DrawPlane(spriteBatch, destination, cinematicTick);
        AncientDeepLightPortalShared.DrawStructure(
            topLeft.X,
            topLeft.Y,
            portalType,
            portalTexture,
            spriteBatch,
            tileDrawOffset,
            frameOffsetX,
            frameOffsetY);

        if (architectureActive)
        {
            float opacity = AncientDeepLightPortalActivationSystem.GetLightEffectOpacity(topLeft);
            Texture2D glow = ModContent.Request<Texture2D>(AncientDeepLightPortal.LightEffectTexturePath).Value;
            Texture2D glow2 = ModContent.Request<Texture2D>(AncientDeepLightPortal.LightEffect2TexturePath).Value;
            AncientDeepLightPortalShared.DrawStructure(topLeft.X, topLeft.Y, portalType, glow,
                spriteBatch, tileDrawOffset, 0, 0, Color.White * (opacity * .46f));
            AncientDeepLightPortalShared.DrawStructure(topLeft.X, topLeft.Y, portalType, glow2,
                spriteBatch, tileDrawOffset, 0, 0, Color.White * (opacity * .43f));
        }

        _tearRenderer.DrawExterior(spriteBatch, destination, cinematicTick);
        if (_preparedActivation == -2 && _preparedAltarTopLeft == topLeft)
            _activationRenderer.Draw(spriteBatch, destination, _preparedActivationTick);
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
        float cinematicTick,
        Vector4 membrane,
        Vector2 apertureCenter,
        int collapseAge)
    {
        EnsureCompositorResources(device, maskTexture.Width, maskTexture.Height);
        if (_interiorTarget == null || _maskMultiplyBlend == null)
            return;

        // This runs before the world tiles are drawn (see
        // ComposePortalPriorToWorldDraw), so the currently bound target is not a
        // live world render target that would be wiped by a SetRenderTarget
        // rebind. We can therefore bind the small interior target and restore
        // the previous bindings afterwards without needing a full-screen world
        // snapshot. That snapshot could not be allocated on low-end integrated
        // GPUs and caused the whole screen to go black.
        CompositorDeviceState previousState = CompositorDeviceState.Capture(device);

        bool batchBegun = false;
        try
        {
            // Build the shared liquid field before touching interior contents.
            float dissolve = PortalCollapseTimeline.DissolveProgress(collapseAge);
            Vector2 crystal = PortalCollapseSystem.CrystalLocal;
            _tearRenderer.Prepare(spriteBatch, device, maskTexture.Width, maskTexture.Height,
                cinematicTick, Main.GlobalTimeWrappedHourly, GetNightFactor(), pointIntro: true, membrane: membrane,
                collapseWave: new Vector4(crystal, PortalCollapseTimeline.Radius(collapseAge), dissolve));
            device.SetRenderTarget(_interiorTarget);
            device.Clear(Color.Transparent);

            float coverScale = Math.Max(
                maskTexture.Width / (float)spaceTexture.Width,
                maskTexture.Height / (float)spaceTexture.Height) * SpaceTextureZoom;
            Vector2 targetCenter = new(maskTexture.Width * 0.5f, maskTexture.Height * 0.5f);
            Vector2 spaceOrigin = new(spaceTexture.Width * 0.5f, spaceTexture.Height * 0.5f);
            // One continuous field clock spans the arrival and the open state.
            Effect? depthEffect = _tearRenderer.DepthEffect(device, cinematicTick,
                targetCenter + _spaceParallaxOffset, spaceTexture.Size() * coverScale);

            spriteBatch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                depthEffect,
                Matrix.Identity);
            batchBegun = true;

            if (depthEffect != null)
            {
                _tearRenderer.DrawDepth(spriteBatch);
                spriteBatch.End();
                batchBegun = false;
                // Falling limestone belongs behind the character and final
                // aperture clip. Stone sidewalls are supplied by the atlas.
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
                    SamplerState.LinearClamp, DepthStencilState.None,
                    RasterizerState.CullNone, _tearRenderer.StonefallEffect(device, cinematicTick), Matrix.Identity);
                batchBegun = true;
                _tearRenderer.DrawStonefall(spriteBatch);
                spriteBatch.End();
                batchBegun = false;
                // Distant matter remains behind the character and shares the
                // aperture clip below. Only matter crossing Z=0 is foreground.
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
                    SamplerState.LinearClamp, DepthStencilState.None,
                    RasterizerState.CullNone, _tearRenderer.DebrisEffect(device, cinematicTick), Matrix.Identity);
                batchBegun = true;
                _tearRenderer.DrawDebris(spriteBatch);
                spriteBatch.End();
                batchBegun = false;
                // The procedural depth must never shade the character/stars.
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
                    SamplerState.LinearClamp, DepthStencilState.None,
                    RasterizerState.CullNone, null, Matrix.Identity);
                batchBegun = true;
            }
            else
            {
                DrawSpaceReveal(
                    spriteBatch,
                    spaceTexture,
                    maskTexture.Width,
                    maskTexture.Height,
                    targetCenter + _spaceParallaxOffset,
                    spaceOrigin,
                    coverScale,
                    cinematicTick >= 0f ? 1f : spaceReveal);
            }

            var characterLight = DrawRaniaInsidePortal(
                spriteBatch,
                maskTexture.Width,
                maskTexture.Height,
                cinematicTick,
                Lighting.GetColor((int)((apertureCenter.X - 8f) / 16f), (int)((apertureCenter.Y + 2f) / 16f)));

            spriteBatch.End();
            batchBegun = false;

            if (characterLight.Glow > 0.001f)
            {
                Effect lightEffect = _tearRenderer.CharacterEffect(device, cinematicTick,
                    characterLight.Position, characterLight.Glow, characterLight.Radius);
                spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
                    SamplerState.LinearClamp, DepthStencilState.None,
                    RasterizerState.CullNone, lightEffect, Matrix.Identity);
                batchBegun = true;
                _tearRenderer.DrawCharacterLight(spriteBatch);
                spriteBatch.End();
                batchBegun = false;
            }

            if (cinematicTick >= 0f && cinematicTick < PortalTearTimeline.FillEnd)
            {
                Effect clipEffect = _tearRenderer.ClipEffect(device, cinematicTick);
                spriteBatch.Begin(SpriteSortMode.Deferred, _maskMultiplyBlend,
                    SamplerState.LinearClamp, DepthStencilState.None,
                    RasterizerState.CullNone, clipEffect, Matrix.Identity);
                batchBegun = true;
                _tearRenderer.Clip(spriteBatch);
                spriteBatch.End();
                batchBegun = false;
            }

            if (dissolve > 0f)
            {
                spriteBatch.Begin(SpriteSortMode.Deferred, _maskMultiplyBlend, SamplerState.LinearClamp,
                    DepthStencilState.None, RasterizerState.CullNone,
                    _tearRenderer.CollapseClipEffect(device, cinematicTick), Matrix.Identity);
                batchBegun = true;
                _tearRenderer.Clip(spriteBatch);
                spriteBatch.End();
                batchBegun = false;
            }

            // Clip the space and falling limestone together; external plasma
            // and mist remain separate from the aperture.
            spriteBatch.Begin(SpriteSortMode.Deferred, _maskMultiplyBlend,
                SamplerState.LinearClamp, DepthStencilState.None,
                RasterizerState.CullNone, null, Matrix.Identity);
            batchBegun = true;
            spriteBatch.Draw(maskTexture, Vector2.Zero, Color.White);
            spriteBatch.End();
            batchBegun = false;

            _tearRenderer.ComposeExterior(spriteBatch, device, cinematicTick);
        }
        finally
        {
            if (batchBegun)
                TryEnd(spriteBatch);

            try
            {
                previousState.Restore(device);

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

    private static (Vector2 Position, float Glow, float Radius) DrawRaniaInsidePortal(
        SpriteBatch spriteBatch,
        int targetWidth,
        int targetHeight,
        float tick,
        Color exitColor)
    {
        if (tick < RaniaPortalArrivalProjectile.RaniaPreviewStartTick ||
            tick >= RaniaPortalArrivalProjectile.LaunchTick)
            return default;

        Vector2 center = new(targetWidth * 0.5f, targetHeight * 0.5f);
        Vector2 start = center + new Vector2(targetWidth * 0.025f, targetHeight * 0.02f);
        if (tick < RaniaPortalArrivalProjectile.RaniaSilhouetteStartTick)
        {
            float progress = MathHelper.Clamp((tick - RaniaPortalArrivalProjectile.RaniaPreviewStartTick) /
                RaniaPortalArrivalProjectile.RaniaCrossDurationTicks, 0f, 1f);
            float glow = SmootherStep(progress / 0.18f) * (1f - SmootherStep((progress - 0.28f) / 0.72f));
            return (start, glow, MathHelper.Lerp(24f, 12f, progress));
        }

        float appearance = MathHelper.Clamp(
            (tick - RaniaPortalArrivalProjectile.RaniaSilhouetteStartTick) /
            (RaniaPortalArrivalProjectile.LaunchTick - RaniaPortalArrivalProjectile.RaniaSilhouetteStartTick - 1f),
            0f,
            1f);
        if (appearance <= 0.001f)
            return default;

        int raniaType = ModContent.NPCType<Rania>();
        Texture2D texture = TextureAssets.Npc[raniaType].Value;
        int frameCount = Math.Max(1, Main.npcFrameCount[raniaType]);
        Rectangle frame = new(0, 0, texture.Width, texture.Height / frameCount);
        Vector2 origin = frame.Size() * 0.5f;
        Vector2 end = center + new Vector2(-8f, 2f);
        const float EjectionHandoffTicks = 10f;
        float elapsedTicks = tick - RaniaPortalArrivalProjectile.RaniaSilhouetteStartTick;
        float totalTicks = RaniaPortalArrivalProjectile.LaunchTick -
            RaniaPortalArrivalProjectile.RaniaSilhouetteStartTick - 1f;
        float approachTicks = totalTicks - EjectionHandoffTicks;
        Vector2 ejectionVelocity = Rania.PortalEjectionVelocity;
        Vector2 handoff = end - ejectionVelocity * 4.3f;
        Vector2 position;
        if (elapsedTicks < approachTicks)
        {
            float approach = MathHelper.Clamp(elapsedTicks / approachTicks, 0f, 1f);
            float movementProgress = EaseInWithMovingExit(approach);
            Vector2 controlA = center + new Vector2(-targetWidth * 0.12f, -targetHeight * 0.16f);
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
        float scale = MathHelper.Lerp(0.06f, Rania.PortalEjectionStartScale, SmootherStep(appearance));
        float opacity = SmootherStep(MathHelper.Clamp(appearance / 0.12f, 0f, 1f));
        float rotation = RaniaArrivalTimeline.PortalApproachRotation(totalTicks + 1f - elapsedTicks, totalTicks + 1f);
        float colorProgress = SmootherStep((appearance - 0.12f) / 0.55f);
        float exitBlend = SmootherStep((elapsedTicks - approachTicks + 8f) / (EjectionHandoffTicks + 8f));
        Color depthColor = Color.Lerp(new Color(18, 12, 37), new Color(154, 171, 206), colorProgress);
        Color color = Color.Lerp(depthColor, exitColor, exitBlend);

        spriteBatch.Draw(
            texture,
            position,
            frame,
            color * opacity,
            rotation,
            origin,
            scale,
            SpriteEffects.FlipHorizontally,
            0f);
        return (position, SmootherStep(appearance / 0.18f) * 0.22f * (1f - exitBlend), MathHelper.Lerp(7f, 18f, appearance));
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

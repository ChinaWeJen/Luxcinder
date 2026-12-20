using System.Buffers;
using System.Diagnostics;
using Luxcinder.Content.Vehicles.Boats;
using ReLogic.Content;
using Terraria.Graphics.Effects;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyage
{
    private const double RetainedLoadingLimitSeconds = 12d;
    private Texture2D _passageFrame;
    private Asset<Effect> _passageEffect;
    private long _captureRequestedAt;
    private bool _passageCaptureFailed;
    private bool _passageWorldDrawn;
    private float? _passageHorizon;
    private bool _loadingFallbackLogged;

    private bool HasPassageFrame => _passageFrame is { IsDisposed: false };
    private bool CapturingDeparture => _captureRequestedAt != 0 && _transferAt == 0 && !Main.gameMenu &&
        !HasPassageFrame && !_passageCaptureFailed;
    private bool ShowsRetainedLoading => HasPassageFrame && (_transferAt == 0 ||
        Stopwatch.GetElapsedTime(_transferAt).TotalSeconds < RetainedLoadingLimitSeconds);
    internal bool CoversLoadingMenu => Sailing && (SailingToNemoPoint || ShowsRetainedLoading);

    private bool WaitingForDepartureView()
    {
        if (HasPassageFrame) return false;
        if (_developmentMooring.HasValue && Stopwatch.GetElapsedTime(_departure).TotalSeconds < .35d)
            return true;
        if (_captureRequestedAt == 0) _captureRequestedAt = Stopwatch.GetTimestamp();
        if (!_passageCaptureFailed && Stopwatch.GetElapsedTime(_captureRequestedAt).TotalSeconds < .75d)
            return true;
        Mod.Logger.Info("[Olympus voyage] No departure scene available. Using the native loading display.");
        return false;
    }

    private bool CaptureDepartureFilter(On_FilterManager.orig_CanCapture orig, FilterManager manager) =>
        CapturingDeparture && ReferenceEquals(manager, Filters.Scene) || orig(manager);

    private void RetainFilteredDeparture(On_FilterManager.orig_EndCapture orig, FilterManager manager,
        RenderTarget2D output, RenderTarget2D scene, RenderTarget2D swap, Color clearColor)
    {
        if (output != null || !ReferenceEquals(manager, Filters.Scene) || !CapturingDeparture ||
            !_passageWorldDrawn || !LandingInView(scene.Bounds))
        {
            orig(manager, output, scene, swap, clearColor);
            return;
        }

        RenderTarget2D retained;
        try
        {
            retained = new RenderTarget2D(scene.GraphicsDevice, scene.Width, scene.Height, false,
                scene.Format, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        }
        catch (Exception error)
        {
            Mod.Logger.Warn("[Olympus voyage] Could not allocate a departure render target.", error);
            orig(manager, output, scene, swap, clearColor);
            return;
        }

        _passageFrame = retained;
        // Resolve Terraria's filters directly into the retained scene before the HUD is drawn.
        orig(manager, retained, scene, swap, clearColor);
        scene.GraphicsDevice.SetRenderTarget(null);
        DrawPassageFrame(retained.Bounds, 1f, 0f);
        RecordDepartureView(retained.Bounds);
    }

    private void DrawRetainedTransfer(On_Main.orig_Draw orig, Main game, GameTime time)
    {
        _passageWorldDrawn = false;
        bool hideInterface = Main.hideUI;
        if (CapturingDeparture) Main.hideUI = true;
        // The retained sea already covers Terraria's spawn fade. Let lighting and UI
        // draw normally so their first visible frame is ready beneath the reveal.
        if (!Main.gameMenu && _landedAt != 0 && HasPassageFrame) Main.BlackFadeIn = 0;
        try { orig(game, time); }
        finally { Main.hideUI = hideInterface; }

        if (Main.gameMenu && (Main.menuMode == 0 || _transferAt == 0))
        {
            Stop();
            return;
        }
        if (Main.gameMenu && !ShowsRetainedLoading)
        {
            if (HasPassageFrame && !_loadingFallbackLogged)
            {
                _loadingFallbackLogged = true;
                Mod.Logger.Warn($"[Olympus voyage] Still loading {_destination}: {Main.statusText}");
            }
            return;
        }

        var device = game.GraphicsDevice;
        var presentation = device.PresentationParameters;
        var screen = new Rectangle(0, 0, presentation.BackBufferWidth, presentation.BackBufferHeight);
        if (screen.IsEmpty) return;
        bool backBuffer = device.GetRenderTargets().Length == 0;
        bool worldFrame = _passageWorldDrawn && backBuffer && !Main.gameMenu;
        if (_transferAt == 0)
        {
            // Retro lighting bypasses Terraria's scene render target.
            if (CapturingDeparture && worldFrame && LandingInView(screen))
                CaptureDirectDeparture(device, screen);
            return;
        }

        if (_landedAt != 0 && _arrival == 0)
            _landingFrames = worldFrame && LandingInView(screen) ? _landingFrames + 1 : 0;

        double revealSeconds = _arrival == 0 ? 0d : Stopwatch.GetElapsedTime(_arrival).TotalSeconds;
        float skyOpacity = MathHelper.SmoothStep(1f, 0f, (float)(revealSeconds / ArrivalRevealSeconds));
        if (skyOpacity <= 0f || !HasPassageFrame) return;
        float foregroundOpacity = RevealsSailingSky
            ? MathHelper.SmoothStep(1f, 0f, (float)(revealSeconds / SailingForegroundRevealSeconds))
            : skyOpacity;
        if (!backBuffer) device.SetRenderTarget(null);
        Vector2 alignment = Vector2.Zero;
        if (foregroundOpacity < 1f && _landedAt != 0 && _passageScreenFeet is Vector2 departureFeet && worldFrame)
        {
            Vector2 feet = Vector2.Transform(Main.LocalPlayer.Bottom - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
            alignment = (feet / new Vector2(screen.Width, screen.Height) - departureFeet) * (1f - foregroundOpacity);
        }
        DrawPassageFrame(screen, foregroundOpacity, (float)Stopwatch.GetElapsedTime(_transferAt).TotalSeconds,
            alignment, skyOpacity);
        if (_continuousPassage) UpdatePassageAudio(foregroundOpacity);
    }

    private void CaptureDirectDeparture(GraphicsDevice device, Rectangle screen)
    {
        int count = checked(screen.Width * screen.Height);
        Color[] pixels = ArrayPool<Color>.Shared.Rent(count);
        try
        {
            device.GetBackBufferData(screen, pixels, 0, count);
            _passageFrame = new Texture2D(device, screen.Width, screen.Height);
            _passageFrame.SetData(pixels, 0, count);
            RecordDepartureView(screen);
        }
        catch (Exception error)
        {
            ReleasePassageFrame();
            _passageCaptureFailed = true;
            Mod.Logger.Warn("[Olympus voyage] Could not retain the directly drawn departure scene.", error);
        }
        finally { ArrayPool<Color>.Shared.Return(pixels); }
    }

    private void RecordDepartureView(Rectangle screen)
    {
        CapturePassageView(screen);
        if (_continuousPassage) CaptureDeparture(Main.LocalPlayer);
        Mod.Logger.Debug($"[Olympus voyage] Retained the departure scene for {_destination}.");
    }

    private void DrawPassageFrame(Rectangle screen, float opacity, float seconds, Vector2 alignment = default,
        float skyOpacity = 1f)
    {
        Texture2D frame = _passageFrame;
        Effect effect = seconds > 0f && _passageEffect?.IsLoaded == true ? _passageEffect.Value : null;
        if (effect != null)
        {
            float speed = Math.Clamp(Math.Abs(_passageSpeed), 2f, BoatDriver.BoostSpeed);
            effect.Parameters["uScene"].SetValue(new Vector4(seconds, opacity, _passageHorizon ?? 1f,
                Westbound ? -speed : speed));
            effect.Parameters["uSkyOpacity"].SetValue(skyOpacity);
            effect.Parameters["uPixel"].SetValue(new Vector2(1f / frame.Width, 1f / frame.Height));
            effect.Parameters["uAlignment"].SetValue(alignment);
            Vector2 feet = _passageScreenFeet ?? new Vector2(.5f);
            effect.Parameters["uRider"].SetValue(new Vector3(feet.X, feet.Y,
                (BoatMount.HullHalfWidth + 16f) * Main.GameViewMatrix.Zoom.X / frame.Width));
        }

        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, opacity >= 1f ? BlendState.Opaque : BlendState.AlphaBlend,
            SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, effect);
        try { batch.Draw(frame, screen, frame.Bounds, effect == null ? Color.White * opacity : Color.White); }
        finally { batch.End(); }
    }

    private void ReleasePassageFrame()
    {
        _passageFrame?.Dispose();
        _passageFrame = null;
        _captureRequestedAt = 0;
        _passageHorizon = null;
        _passageCaptureFailed = false;
        _loadingFallbackLogged = false;
    }
}

using System.Buffers;
using System.Diagnostics;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyage
{
    private Texture2D _passageFrame;
    private Color[] _passagePixels;
    private Point _passageFrameSize;
    private bool _passageCaptureFailed;
    private bool _passageWorldDrawn;
    private bool _passageFrameComplete;
    private float? _passageHorizon;
    internal bool CoversLoadingMenu => Sailing && (SailingToNemoPoint || _passagePixels != null);

    private void MarkPassageFrameComplete(GameTime time)
    {
        if (Sailing && RetainsDepartureView && !Main.gameMenu && _passageWorldDrawn)
            _passageFrameComplete = true;
    }

    private bool WaitingForDepartureView()
    {
        if (_passageFrame != null) return false;
        if (!_passageCaptureFailed && Stopwatch.GetElapsedTime(_departure).TotalSeconds < (_developmentMooring.HasValue ? .75d : .20d))
            return true;
        Mod.Logger.Info("[Olympus voyage] No departure frame available. Using the native loading display.");
        return false;
    }

    private void DrawRetainedTransfer(On_Main.orig_Draw orig, Main game, GameTime time)
    {
        _passageWorldDrawn = _passageFrameComplete = false;
        orig(game, time);
        if (Main.gameMenu && (Main.menuMode == 0 || _transferAt == 0))
        {
            Stop();
            return;
        }

        var device = game.GraphicsDevice;
        var presentation = device.PresentationParameters;
        var screen = new Rectangle(0, 0, presentation.BackBufferWidth, presentation.BackBufferHeight);
        if (screen.IsEmpty) return;
        bool backBuffer = device.GetRenderTargets().Length == 0;
        bool worldFrame = _passageFrameComplete && backBuffer;
        if (_transferAt == 0)
        {
            if (!worldFrame || _passageCaptureFailed || _passageFrame != null || !LandingInView(screen))
                return;
            // A tool entry can jump from spawn to the coast. Give the new lighting
            // and background targets time to fill before retaining the frame.
            if (_developmentMooring.HasValue && Stopwatch.GetElapsedTime(_departure).TotalSeconds < .35d)
                return;
            CapturePassageFrame(device, screen);
            return;
        }

        if (_landedAt != 0 && _arrival == 0)
            _landingFrames = worldFrame && LandingInView(screen) ? _landingFrames + 1 : 0;

        float opacity = _arrival == 0 ? 1f :
            MathHelper.SmoothStep(1f, 0f, (float)(Stopwatch.GetElapsedTime(_arrival).TotalSeconds / PassageRevealSeconds));
        if (opacity <= 0f) return;

        if (_passagePixels == null) return;
        if (_passageFrame is not { IsDisposed: false } && !RestorePassageTexture(device)) return;
        if (!backBuffer) device.SetRenderTarget(null);
        DrawPassageFrame(screen, opacity, (float)Stopwatch.GetElapsedTime(_transferAt).TotalSeconds);
        if (_continuousPassage) UpdatePassageAudio(opacity);
    }

    private bool RestorePassageTexture(GraphicsDevice device)
    {
        try
        {
            _passageFrame = new Texture2D(device, _passageFrameSize.X, _passageFrameSize.Y);
            _passageFrame.SetData(_passagePixels, 0, _passageFrameSize.X * _passageFrameSize.Y);
            return true;
        }
        catch (Exception error)
        {
            ReleasePassageFrame();
            _passageCaptureFailed = true;
            Mod.Logger.Warn("[Olympus voyage] Could not upload the departure frame.", error);
            return false;
        }
    }

    private void CapturePassageFrame(GraphicsDevice device, Rectangle screen)
    {
        int count = checked(screen.Width * screen.Height);
        Color[] pixels = ArrayPool<Color>.Shared.Rent(count);
        try
        {
            device.GetBackBufferData(screen, pixels, 0, count);
            if (!HasDepartureScene(pixels, screen.Width, screen.Height)) return;
            for (int i = 0; i < count; i++)
                pixels[i].A = byte.MaxValue;

            _passagePixels = pixels;
            pixels = null;
            _passageFrameSize = new Point(screen.Width, screen.Height);
            if (RestorePassageTexture(device))
            {
                CapturePassageView(screen);
                Mod.Logger.Debug($"[Olympus voyage] Retained a rendered departure view for {_destination}.");
            }
        }
        catch (Exception error)
        {
            ReleasePassageFrame();
            _passageCaptureFailed = true;
            Mod.Logger.Warn("[Olympus voyage] Could not retain the departure view.", error);
        }
        finally { if (pixels != null) ArrayPool<Color>.Shared.Return(pixels); }
    }

    private static bool HasDepartureScene(Color[] pixels, int width, int height)
    {
        // A cleared back buffer can still contain the HUD. Sample the scene interior and
        // allow dark ocean frames as long as the sky and sea contain spatial detail.
        int darkest = 3 * byte.MaxValue;
        int brightest = 0;
        int visibleSamples = 0;
        for (int row = 3; row <= 8; row++)
            for (int column = 1; column <= 8; column++)
            {
                Color pixel = pixels[row * height / 10 * width + column * width / 10];
                int brightness = pixel.R + pixel.G + pixel.B;
                if (brightness >= 24) visibleSamples++;
                darkest = Math.Min(darkest, brightness);
                brightest = Math.Max(brightest, brightness);
            }
        return visibleSamples >= 12 && brightest - darkest >= 12;
    }

    private void DrawPassageFrame(Rectangle screen, float opacity, float seconds)
    {
        Texture2D frame = _passageFrame;
        int width = frame.Width;
        int height = frame.Height;
        int water = Math.Clamp((int)(((_passageHorizon ?? 1f) + .06f) * height), 0, height);
        int screenWater = water * screen.Height / height;
        Color tint = Color.White * opacity;
        var batch = Main.spriteBatch;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        try
        {
            if (water <= 0 || water >= height || width < 32)
            {
                batch.Draw(frame, screen, new Rectangle(0, 0, width, height), tint);
                return;
            }

            batch.Draw(frame, new Rectangle(0, 0, screen.Width, screenWater),
                new Rectangle(0, 0, width, water), tint);
            // Refract the retained underwater pixels below the hull and the voyage caption.
            const int stripHeight = 12;
            for (int y = water; y < height; y += stripHeight)
            {
                int bottom = Math.Min(height, y + stripHeight);
                int topScreen = y * screen.Height / height;
                int bottomScreen = bottom * screen.Height / height;
                int margin = Math.Min(4, (y - water) / stripHeight);
                int shift = (int)MathF.Round(MathF.Sin(seconds * 2.4f + y * .046f) * margin);
                batch.Draw(frame, new Rectangle(0, topScreen, screen.Width, bottomScreen - topScreen),
                    new Rectangle(margin + shift, y, width - 2 * margin, bottom - y), tint);
            }
        }
        finally { batch.End(); }
    }

    private void ReleasePassageFrame()
    {
        _passageFrame?.Dispose();
        _passageFrame = null;
        if (_passagePixels != null) ArrayPool<Color>.Shared.Return(_passagePixels);
        _passagePixels = null;
        _passageFrameSize = default;
        _passageHorizon = null;
        _passageCaptureFailed = false;
    }
}

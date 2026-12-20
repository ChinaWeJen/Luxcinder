using System.Diagnostics;
using Luxcinder.Content.Vehicles.Boats;

namespace Luxcinder.Content.World.OlympusRange;

public sealed partial class OlympusVoyage
{
    private void UpdatePassageAudio(float opacity)
    {
        if (_passageWash?.IsLoaded != true) return;
        float gain = Math.Clamp(.10f + .30f * Math.Abs(_passageSpeed) / BoatDriver.BoostSpeed, 0f, .40f);
        float volume = opacity * gain * Main.ambientVolume;
        if (_passageLoop == null && volume > .004f)
        {
            _passageLoop = _passageWash.Value.CreateInstance();
            _passageLoop.IsLooped = true;
            _passageLoop.Volume = volume;
            _passageLoop.Play();
        }
        if (_passageLoop != null)
            _passageLoop.Volume = volume;
    }

    private void StopPassageAudio()
    {
        _passageLoop?.Dispose();
        _passageLoop = null;
    }

    private void CapturePassageView(Rectangle screen)
    {
        Player player = Main.LocalPlayer;
        if (screen.IsEmpty || !player.active || player.dead) return;
        Vector2 size = new(screen.Width, screen.Height);
        _passageScreenFeet = Vector2.Transform(player.Bottom - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix) / size;
        _passageHorizon = FindSeaHorizon(screen);
    }

    public override void ModifyScreenPosition()
    {
        if (!RetainsDepartureView || _landedAt == 0 || _passageScreenFeet is not Vector2 feet) return;
        Vector2 screen = new(Main.screenWidth, Main.screenHeight);
        Matrix inverse = Matrix.Invert(Main.GameViewMatrix.TransformationMatrix);
        Vector2 anchoredCamera = Main.LocalPlayer.Bottom - Vector2.Transform(feet * screen, inverse);
        float reveal = _arrival == 0 ? 0f : (float)(Stopwatch.GetElapsedTime(_arrival).TotalSeconds / ArrivalRevealSeconds);
        anchoredCamera.X = Math.Clamp(anchoredCamera.X, Main.leftWorld, Math.Max(Main.leftWorld, Main.rightWorld - screen.X));
        anchoredCamera.Y = Math.Clamp(anchoredCamera.Y, Main.topWorld, Math.Max(Main.topWorld, Main.bottomWorld - screen.Y));
        Main.screenPosition = Vector2.SmoothStep(anchoredCamera, Main.screenPosition, reveal);
    }

    private float PassageCoverage(double elapsed, double? reveal) => reveal is double seconds
        ? MathHelper.SmoothStep(_revealCoverage, 0f, (float)(seconds / PassageRevealSeconds))
        : MathHelper.SmoothStep(0f, 1f, (float)(elapsed / PassageCloseSeconds));
}

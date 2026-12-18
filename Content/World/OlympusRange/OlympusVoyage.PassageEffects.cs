using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using Luxcinder.Configs;
using Luxcinder.Content.Items.Vehicles;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Functions.Networking;
using Microsoft.Xna.Framework.Audio;
using ReLogic.Content;
using SubworldLibrary;
using Terraria.ModLoader.IO;
using Terraria.Net.Sockets;
using Terraria.Utilities;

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
        float reveal = _arrival == 0 ? 0f : (float)(Stopwatch.GetElapsedTime(_arrival).TotalSeconds / PassageRevealSeconds);
        anchoredCamera.X = Math.Clamp(anchoredCamera.X, Main.leftWorld, Math.Max(Main.leftWorld, Main.rightWorld - screen.X));
        anchoredCamera.Y = Math.Clamp(anchoredCamera.Y, Main.topWorld, Math.Max(Main.topWorld, Main.bottomWorld - screen.Y));
        Main.screenPosition = Vector2.SmoothStep(anchoredCamera, Main.screenPosition, reveal);
    }

    private float PassageCoverage(double elapsed, double? reveal) => reveal is double seconds
        ? MathHelper.SmoothStep(_revealCoverage, 0f, (float)(seconds / PassageRevealSeconds))
        : MathHelper.SmoothStep(0f, 1f, (float)(elapsed / PassageCloseSeconds));

    private void DrawPassageBuoy(SpriteBatch batch, Texture2D pixel)
    {
        Player player = Main.LocalPlayer;
        float gate;
        float waterline;
        bool waiting = false;
        if (OlympusDarkSea.VoyageActive)
        {
            gate = SeaWestGateX;
            waterline = OlympusDarkSea.WaterY * 16f;
            if (Math.Abs(player.Center.X - gate) > Main.screenWidth ||
                !OlympusDarkSeaWaterDepth.OpenWater(gate, waterline + 16f)) return;
        }
        else
        {
            gate = OlympusMainlandSea.GateX;
            if (SubworldSystem.Current != null || !OlympusMainlandSea.NearGate(player) ||
                Math.Abs(player.Center.X - gate) > Main.screenWidth ||
                !OlympusMainlandSea.TryGetGateSurface(player, out waterline)) return;
            if (Main.netMode == NetmodeID.SinglePlayer ? IsLegacyRoute() : PassagePrepared && !_preparedContinuous) return;
            waiting = Main.netMode == NetmodeID.MultiplayerClient && !PassagePrepared;
        }

        Vector2 position = new(gate, waterline + MathF.Sin(Main.GlobalTimeWrappedHourly * 1.4f) * 2f);
        position = (position - Main.screenPosition).Floor();
        float night = OlympusDarkSea.NightAmount();
        Color tint = Color.Lerp(Color.White, new Color(119, 133, 164), night);
        Color lamp = waiting ? new Color(232, 167, 90) : new Color(161, 235, 205);
        var source = new Rectangle(0, 0, 1, 1);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);
        try
        {
            int x = (int)position.X, y = (int)position.Y;
            batch.Draw(pixel, new Rectangle(x - 5, y - 28, 10, 5), source, new Color(54, 42, 45).MultiplyRGB(tint));
            batch.Draw(pixel, new Rectangle(x - 3, y - 23, 6, 19), source, new Color(116, 79, 63).MultiplyRGB(tint));
            batch.Draw(pixel, new Rectangle(x - 10, y - 7, 20, 9), source, new Color(134, 68, 55).MultiplyRGB(tint));
            batch.Draw(pixel, new Rectangle(x - 8, y - 9, 16, 4), source, new Color(233, 172, 105).MultiplyRGB(tint));
            batch.Draw(pixel, new Rectangle(x - 2, y - 25, 4, 7), source, Color.Lerp(lamp, Color.White, night * .2f));
        }
        finally { batch.End(); }
    }
}

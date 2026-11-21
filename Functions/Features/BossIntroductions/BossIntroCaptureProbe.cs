#if !LUXCINDER_PRODUCTION
using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using MonoMod.Cil;
using Terraria;
using Terraria.DataStructures;
using Terraria.IO;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.BossIntroductions;

/// <summary>Explicitly opted-in, isolated-save integration probe. Never active in an ordinary game.</summary>
public sealed class BossIntroCaptureProbe : ModSystem
{
    private static readonly float[] Moments = [.33f, 1.02f, 1.30f, 1.50f, 1.66f, 1.82f, 2.14f, 2.70f, 3.25f, 3.60f, 3.78f, 4.08f];
    private bool _enabled, _pending, _failed, _finished, _started, _backgroundCaptured, _hidingUi, _previousHideUi;
    private int _tick, _index, _bossId = -1, _spawnTick, _requestedAt, _exitDelay;
    private string _directory;
    private System.Threading.Timer _diagnostics;

    public override void Load()
    {
        _enabled = !Main.dedServ && Terraria.Program.LaunchParameters.ContainsKey("-luxintroprobe")
            && File.Exists(Path.Combine(Main.SavePath, ".boss-intro-probe"));
        if (!_enabled) return;
        _directory = Path.Combine(Main.SavePath, "BossIntroCaptures");
        Directory.CreateDirectory(_directory);
        IL_Main.DoUpdate += ContinueIsolatedWorldInBackground;
        Main.OnPostDraw += Capture;
        _diagnostics = new System.Threading.Timer(_ =>
        {
            if (!_finished && !_failed)
                Mod.Logger.Info($"[BossIntroProbe] Progress tick={_tick}, menu={Main.gameMenu}/{Main.menuMode}, paused={Main.gamePaused}, active={Main.instance.IsActive}, pending={_pending}.");
        }, null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10));
    }

    private void ContinueIsolatedWorldInBackground(ILContext il)
    {
        // Terraria pauses single-player worlds on focus loss even with AutoPause disabled.
        // Override only the probe's gameplay gate, without activating the OS window.
        var cursor = new ILCursor(il);
        if (!cursor.TryGotoNext(MoveType.Before, instruction => instruction.MatchStsfld<Main>(nameof(Main.hasFocus))))
            throw new InvalidOperationException("The isolated capture probe could not find Terraria's focus gate.");
        cursor.EmitDelegate<Func<bool, bool>>(active => active || _enabled);
    }

    private void StartWorld()
    {
        if (!_enabled || _failed) return;
        try
        {
            string path = Path.GetFullPath(Path.Combine(Main.SavePath, "Worlds", "BossIntroProbe.wld"));
            Main.LoadWorlds();
            var world = Main.WorldList.Single(w => !w.IsCloudSave && Path.GetFullPath(w.Path) == path);
            world.SetAsActive();
            // Loading a complete local copy also initializes Terraria's creative-power serialization state.
            Player.GetFileData(Path.Combine(Main.SavePath, "Players", "BossIntroProbe.plr"), false).SetAsActive();
            WorldGen.playWorld();
            Mod.Logger.Info("[BossIntroProbe] Entering isolated copied world.");
        }
        catch (Exception error) { Fail(error); }
    }

    public override void PostUpdateEverything()
    {
        if (!_enabled || _failed || Main.gameMenu || Main.LocalPlayer == null) return;
        if (_finished) { if (++_exitDelay >= 30) Main.instance.Exit(); return; }
        Main.LocalPlayer.immune = true; Main.LocalPlayer.immuneTime = 60;
        _tick++;
        if (!_backgroundCaptured && !_hidingUi && _tick >= 568 && _tick < 600)
        { _previousHideUi = Main.hideUI; Main.hideUI = true; _hidingUi = true; }
        if (_index < Moments.Length)
        {
            if (_tick >= 600 && !_pending && _tick % 20 == 0)
            {
                string name = Mod.TryFind<ModNPC>("NightmaresNucleus", out var npc) ? npc.DisplayName.Value : "Boss";
                BossIntroSystem.Preview(name, Moments[_index]);
                _pending = true;
                _requestedAt = _tick;
                Mod.Logger.Info("[BossIntroProbe] Requested " + BossIntroSystem.CaptureState);
            }
            return;
        }
        if (_bossId < 0)
        {
            BossIntroSystem.StopPreview();
            if (!Mod.TryFind<ModNPC>("AquariusMirus", out var npc)) { Fail(new Exception("Aquarius profile is unavailable.")); return; }
            _bossId = NPC.NewNPC(new EntitySource_Misc("BossIntroProbe"), (int)Main.LocalPlayer.Center.X + 300,
                (int)Main.LocalPlayer.Center.Y - 80, npc.Type);
            _spawnTick = _tick;
            if (_bossId >= Main.maxNPCs) { Fail(new Exception("No free NPC slot for integration check.")); return; }
            Mod.Logger.Info("[BossIntroProbe] Automatic spawn token: " + Main.npc[_bossId].GetGlobalNPC<BossIntroGlobalNPC>().Clock.Token);
        }
        if (_tick - _spawnTick == 112) { _pending = true; _requestedAt = _tick; }
    }

    private void Capture(GameTime time)
    {
        if (_enabled && !_started && !_failed && Main.gameMenu && Main.menuMode == 0)
        { _started = true; StartWorld(); return; }
        if (!_enabled || _failed || Main.gameMenu) return;
        if (!_backgroundCaptured && _tick >= 570 && _tick < 600)
        {
            try
            {
                SaveBackBuffer("00-background.png"); _backgroundCaptured = true;
                Main.hideUI = _previousHideUi; _hidingUi = false;
            }
            catch (Exception error) { Fail(error); }
            return;
        }
        if (!_pending || _tick - _requestedAt < 3) return;
        try
        {
            if (!BossIntroSystem.CaptureReady)
                throw new InvalidOperationException("Entrance was not rendered: " + BossIntroSystem.CaptureState);
            string name = _index < Moments.Length ? $"{_index + 1:00}-{Moments[_index]:0.00}.png" : $"{Moments.Length + 1:00}-automatic-encounter.png";
            SaveBackBuffer(name);
            Mod.Logger.Info("[BossIntroProbe] Captured " + name + ": " + BossIntroSystem.CaptureState);
            _pending = false;
            _index++;
            if (_index > Moments.Length)
            {
                _finished = true;
                File.WriteAllText(Path.Combine(_directory, "complete.txt"), $"Captured {Moments.Length} timeline phases and a real automatic encounter.");
            }
        }
        catch (Exception error) { Fail(error); }
    }

    private void SaveBackBuffer(string name)
    {
        GraphicsDevice device = Main.instance.GraphicsDevice;
        int width = device.PresentationParameters.BackBufferWidth, height = device.PresentationParameters.BackBufferHeight;
        var pixels = new Color[width * height];
        device.GetBackBufferData(pixels);
        using var image = new Texture2D(device, width, height);
        image.SetData(pixels);
        using var output = File.Create(Path.Combine(_directory, name));
        image.SaveAsPng(output, width, height);
    }

    private void Fail(Exception error)
    {
        _failed = true; _pending = false;
        if (_hidingUi) { Main.hideUI = _previousHideUi; _hidingUi = false; }
        Mod.Logger.Error("[BossIntroProbe] Isolated integration probe failed.", error);
        File.WriteAllText(Path.Combine(_directory, "error.txt"), error.ToString());
    }

    public override void Unload()
    {
        if (_enabled)
        {
            _diagnostics?.Dispose(); _diagnostics = null;
            IL_Main.DoUpdate -= ContinueIsolatedWorldInBackground;
            Main.OnPostDraw -= Capture;
            if (_hidingUi) Main.hideUI = _previousHideUi;
        }
    }
}
#endif

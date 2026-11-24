#if !LUXCINDER_PRODUCTION
using System;
using System.Collections.Generic;
using Luxcinder.Common.Graphics.Starflight;
using Microsoft.Xna.Framework;
using SubworldLibrary;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.World.Troy;

[Autoload(Side = ModSide.Client)]
public sealed class TroyDepartureSystem : ModSystem
{
    private const int LiftStart = 34;
    private const int SprintStart = 214;
    private const int AirFades = 456;
    private const int Night = 568;
    private const int Handoff = 700;
    private const int RollStart = 552;
    private const int RollSync = 684;
    private const float WorldCrossing = .68f;
    private static readonly float RollAtSync = StarflightFrame.At(FlightTime(RollSync), 0).Roll;
    private static readonly float RollStep = StarflightFrame.At(FlightTime(RollSync + 1), 0).Roll - RollAtSync;
    private Player _traveler;
    private int _age;
    private Vector2 _anchor;
    private Vector2 _flightEnd;
    private Vector2 _pilotStart;
    private bool _overlayDrawn;
    private int _previousMapStyle;
    private bool Airborne => _age >= LiftStart;

    private static SubworldStarflightSystem Starflight => ModContent.GetInstance<SubworldStarflightSystem>();

    public override void Load() => On_Main.Draw += DrawDeparture;
    public override void Unload()
    {
        On_Main.Draw -= DrawDeparture;
        StopFlight();
    }

    public override void OnWorldUnload() => StopFlight();

    internal bool IsFlying(Player player) =>
        _traveler != null && ReferenceEquals(_traveler, player) && !Main.gameMenu && !SubworldSystem.AnyActive();

    internal bool ReplacesAvatar(Player player) => Airborne && IsFlying(player);

    internal bool TryStart(Player player)
    {
        if (_traveler != null || !TroySubworld.CanTravel(player, returning: false))
            return false;

        _traveler = player;
        _anchor = player.Center;
        float right = Main.maxTilesX * 16f - Math.Max(Main.screenWidth * .85f, 576f) - 64f;
        float distance = Math.Clamp(right - _anchor.X, 0, Main.maxTilesX * 16f * WorldCrossing);
        float altitude = Math.Max(640, (float)Main.worldSurface * 16 * .35f);
        _flightEnd = new Vector2(_anchor.X + distance, Math.Min(_anchor.Y, altitude));
        Vector2 screen = Vector2.Transform(_anchor - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        _pilotStart = screen / new Vector2(Main.screenWidth, Main.screenHeight);
        _age = 0;
        _previousMapStyle = Main.mapStyle;
        if (Main.mapEnabled) Main.mapStyle = 1;
        Starflight.ResetDepartureAvatar();
        return true;
    }

    public override void PostUpdateEverything()
    {
        Player player = _traveler;
        if (player == null) return;
        if (!TroySubworld.CanTravel(player, returning: false))
        {
            if (!player.dead && !SubworldSystem.AnyActive())
                RestoreDeparturePoint(player);
            StopFlight();
            return;
        }
        if (++_age < Handoff)
        {
            DrivePlayer(player);
            return;
        }

        // Preserve the departure point in the parent world save.
        StopFlight();
        RestoreDeparturePoint(player);
        if (TroySubworld.TryTravel(player, returning: false))
            Starflight.ContinueDeparture(ModContent.GetInstance<TroySubworld>(), StarflightFrame.LaunchDuration);
        else
            Main.NewText(TroySubworld.Text("Busy"));
    }

    private void RestoreDeparturePoint(Player player)
    {
        player.Center = _anchor;
        player.velocity = Vector2.Zero;
        player.fallStart = (int)(player.position.Y / 16);
    }

    private void StopFlight()
    {
        if (_traveler == null) return;
        _traveler = null;
        Main.mapStyle = _previousMapStyle;
    }

    internal void DrivePlayer(Player player)
    {
        float lift = Range(_age, LiftStart, SprintStart);
        float sprint = Range(_age, SprintStart, Handoff);
        player.Center = new Vector2(
            MathHelper.Lerp(_anchor.X, _flightEnd.X, MathF.Pow(sprint, 2.45f)),
            MathHelper.Lerp(_anchor.Y, _flightEnd.Y, lift * lift * lift * (10 + lift * (-15 + 6 * lift))));
        player.velocity = Vector2.Zero;
        player.gravity = 0;
        player.noFallDmg = true;
        player.fallStart = (int)(player.position.Y / 16);
    }

    public override void ModifyTransformMatrix(ref SpriteViewMatrix transform)
    {
        if (IsFlying(Main.LocalPlayer))
            transform.Zoom *= 1 - .16f * Ease(_age, 0, 94) * (1 - Ease(_age, 130, AirFades));
    }

    public override void ModifyScreenPosition()
    {
        if (!Airborne || !IsFlying(Main.LocalPlayer)) return;
        Vector2 view = new(Main.screenWidth, Main.screenHeight);
        Vector2 offset = (PilotScreenPosition() - new Vector2(.5f)) * view / Main.GameViewMatrix.Zoom;
        Vector2 target = _traveler.Center - view * .5f - offset;
        Vector2 max = new(Main.maxTilesX * 16f - view.X - 32, Main.maxTilesY * 16f - view.Y - 32);
        Main.screenPosition = Vector2.Lerp(Main.screenPosition, Vector2.Clamp(target, new Vector2(32), max),
            Ease(_age, LiftStart, LiftStart + 27));
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!Airborne || !IsFlying(Main.LocalPlayer)) return;
        int map = layers.FindIndex(layer => layer.Name == "Vanilla: Map / Minimap");
        foreach (GameInterfaceLayer layer in layers)
            if (layer.Name != "Vanilla: Map / Minimap")
                layer.Active = false;
        layers.Insert(map < 0 ? layers.Count : map,
            new LegacyGameInterfaceLayer("Luxcinder: Troy Departure", DrawFlight, InterfaceScaleType.None));
    }

    private bool DrawFlight()
    {
        Starflight.DrawDeparture(Frame(), ModContent.GetInstance<TroySubworld>().StarflightColor);
        _overlayDrawn = true;
        return true;
    }

    private void DrawDeparture(On_Main.orig_Draw original, Main game, GameTime gameTime)
    {
        if (!IsFlying(Main.LocalPlayer))
        {
            original(game, gameTime);
            return;
        }

        Starflight.CaptureAvatar(fullbright: true);
        bool previousHideUI = Main.hideUI;
        _overlayDrawn = false;
        if (Airborne) Main.hideUI = false;
        try { original(game, gameTime); }
        finally { Main.hideUI = previousHideUI; }
        if (Airborne && !_overlayDrawn && IsFlying(Main.LocalPlayer))
            DrawFlight();
    }

    private Vector2 PilotScreenPosition()
    {
        float lift = Range(_age, LiftStart, SprintStart);
        float sprint = Range(_age, SprintStart, Handoff);
        float wind = Ease(_age, SprintStart, SprintStart + 115) * (1 - Ease(_age, AirFades, Night - 28));
        float time = _age / 60f * MathHelper.TwoPi;
        float gust = .71f + .29f * MathF.Sin(time * .51f + .5f);
        return new Vector2(
            MathHelper.SmoothStep(_pilotStart.X, .30f, lift) + .235f * MathF.Pow(sprint, 1.85f)
                + .013f * wind * gust * MathF.Sin(time * 1.55f),
            MathHelper.SmoothStep(_pilotStart.Y, .48f, lift) - .105f * MathF.Sin(lift * MathHelper.Pi)
                + .022f * wind * gust * MathF.Sin(time * 1.88f + .8f));
    }

    private StarflightFrame Frame()
    {
        double flightTime = FlightTime(_age);
        StarflightFrame space = StarflightFrame.At(Math.Max(0, flightTime), 0);
        float lift = Range(_age, LiftStart, SprintStart);
        float sprint = Range(_age, SprintStart, Handoff);
        float darkness = Ease(_age, 326, Night);
        float stars = Ease(_age, Night - 16, Handoff - 12);
        float blend = Ease(_age, Handoff - 67, Handoff - 7);
        float verticalWind = Ease(_age, LiftStart + 18, 147) * (1 - Ease(_age, 182, 255));
        float horizontalWind = Ease(_age, SprintStart, 422) * (1 - Ease(_age, AirFades, Night));
        float bank = .88f * Ease(_age, 163, 320);
        bank += .10f * horizontalWind * MathF.Sin(_age * .18f);
        float pressure = Ease(_age, 175, 338) * (1 - Ease(_age, AirFades, Night));
        float ignition = (1 - Ease(_age, LiftStart + 9, 132)) * Ease(_age, LiftStart, LiftStart + 12);
        Vector2 screen = PilotScreenPosition();
        var pilot = new Vector4(screen, 1, MathHelper.SmoothStep(.54f, .90f, lift));

        // The same frame generator takes over before the world switch, including its phase and roll.
        float spin = _age < RollSync
            ? MathHelper.Hermite(bank, 0, RollAtSync, RollStep * (RollSync - RollStart), Range(_age, RollStart, RollSync))
            : space.Roll;
        Vector4 pose = Vector4.Lerp(pilot, space.Pilot, blend);
        pose.X = MathHelper.Lerp(pilot.X, space.Pilot.X, Ease(_age, Handoff - 18, Handoff - 2));
        Vector4 flight = space.Flight;
        flight.Y = (float)flightTime;
        if (flightTime < 0) flight.X = (float)(flightTime * flight.Z);
        return space with
        {
            Flight = flight,
            Pilot = pose,
            Roll = spin,
            Atmosphere = new Vector4(darkness, stars, horizontalWind * .7f, verticalWind * .55f),
            AirLight = new Vector4(ignition, pressure, lift * lift * 2.2f, sprint * sprint * 9.5f)
        };
    }

    private static double FlightTime(int age) => StarflightFrame.LaunchDuration + (age - Handoff) / 60.0;
    private static float Range(float age, float start, float end) => Math.Clamp((age - start) / (end - start), 0, 1);
    private static float Ease(float age, float start, float end) => MathHelper.SmoothStep(0, 1, Range(age, start, end));
}

[Autoload(Side = ModSide.Client)]
public sealed class TroyDeparturePlayer : ModPlayer
{
    private TroyDepartureSystem Departure => ModContent.GetInstance<TroyDepartureSystem>();

    public override void SetControls()
    {
        if (!Departure.IsFlying(Player)) return;
        Main.playerInventory = Main.mapFullscreen = false;
        Player.controlLeft = Player.controlRight = Player.controlUp = Player.controlDown =
            Player.controlJump = Player.controlHook = Player.controlMount = Player.controlInv =
            Player.controlUseItem = Player.controlUseTile = Player.controlThrow =
            Player.controlQuickHeal = Player.controlQuickMana = Player.controlTorch =
            Player.controlMap = Player.mapFullScreen = false;
    }

    public override bool CanUseItem(Item item) => !Departure.IsFlying(Player);

    public override void PreUpdateMovement()
    {
        if (Departure.IsFlying(Player)) Departure.DrivePlayer(Player);
    }

    public override bool ImmuneTo(PlayerDeathReason damageSource, int cooldownCounter, bool dodgeable) =>
        Departure.IsFlying(Player);

    public override void HideDrawLayers(PlayerDrawSet drawInfo)
    {
        if (drawInfo.headOnlyRender || !Departure.ReplacesAvatar(drawInfo.drawPlayer)) return;
        foreach (PlayerDrawLayer layer in PlayerDrawLayerLoader.DrawOrder)
            layer.Hide();
    }
}
#endif

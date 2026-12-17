using System;
using System.Diagnostics;
using Luxcinder.Common.Graphics.Starflight;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using SubworldLibrary;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.WorldBuilding;

namespace Luxcinder.Content.World;

public abstract class StarflightSubworld : Subworld
{
    internal virtual Color StarflightColor => new(191, 158, 222);

    public override void PostReadFile()
    {
        // 官方 PostLoadWorldFile 每次从存档载入子世界都会对整张地图反复跑
        // Liquid.QuickWater / WorldGen.WaterCheck / UpdateLiquid。星程子世界均为无液体地图，
        // 先做一次廉价的全图液体探测；确无液体时只补齐非液体状态，跳过整套空转扫描。
        if (HasLiquid())
        {
            base.PostReadFile();
            return;
        }
        GenVars.waterLine = Main.maxTilesY;
        // 与 WorldGen.WaterCheck 清空液体队列的副作用保持一致（系统线程调用，避免沿用旧世界计数）。
        Liquid.numLiquid = 0;
        LiquidBuffer.numLiquidBuffer = 0;
        Main.weatherCounter = WorldGen.genRand.Next(3600, 18000);
        Cloud.resetClouds();
        NPC.setFireFlyChance();
        NPC.SetWorldSpecificMonstersByWorldID();
        if (Main.slimeRainTime > 0.0) Main.StartSlimeRain(false);
    }

    private static bool HasLiquid()
    {
        int width = Main.maxTilesX, height = Main.maxTilesY;
        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                if (Main.tile[x, y].LiquidAmount != 0) return true;
        return false;
    }

    public sealed override void DrawMenu(GameTime gameTime)
    {
        // SubworldLibrary also calls the departing world's menu when returning to the parent.
        if (SubworldSystem.Current == this)
            ModContent.GetInstance<SubworldStarflightSystem>().DrawLoading(this);
        else
            base.DrawMenu(gameTime);
    }
}

[Autoload(Side = ModSide.Client)]
public sealed class SubworldStarflightSystem : ModSystem
{
    private Asset<Effect> _shader;
    private Asset<Texture2D> _noise;
    private StarflightRenderer _renderer;
    private RenderTarget2D _avatar;
    private bool _hasAvatar;
    private StarflightSubworld _destination;
    private long _departedAt;
    private long _earliestArrival;
    // Zero while loading, positive during the reveal, negative once the world is fully visible.
    private long _arrivedAt;

    public override void Load() => On_Main.Draw += DrawArrival;

    public override void Unload()
    {
        On_Main.Draw -= DrawArrival;
        StarflightRenderer renderer = _renderer;
        RenderTarget2D avatar = _avatar;
        Main.QueueMainThreadAction(() =>
        {
            renderer?.Dispose();
            avatar?.Dispose();
        });
        _renderer = null;
        _avatar = null;
        _shader = null;
        _noise = null;
        _destination = null;
    }

    private void Depart(StarflightSubworld world, long now)
    {
        _destination = world;
        _departedAt = now;
        _earliestArrival = now + (long)(StarflightFrame.LaunchDuration * Stopwatch.Frequency);
        _arrivedAt = 0;
        _hasAvatar = false;
    }

    internal void ResetDepartureAvatar() => _hasAvatar = false;

    internal void ContinueDeparture(StarflightSubworld world, double flightSeconds)
    {
        long now = Stopwatch.GetTimestamp();
        _destination = world;
        _departedAt = now - (long)(flightSeconds * Stopwatch.Frequency);
        _earliestArrival = now + (long)(.32 * Stopwatch.Frequency);
        _arrivedAt = 0;
    }

    internal void DrawLoading(StarflightSubworld world)
    {
        long now = Stopwatch.GetTimestamp();
        if (_destination != world || _arrivedAt != 0)
            Depart(world, now);
        var frame = StarflightFrame.At(Stopwatch.GetElapsedTime(_departedAt, now).TotalSeconds, 0);
        DrawDeparture(frame, world.StarflightColor);
        // The library owns this UI batch and draws its cursor after DrawMenu returns.
        DrawCaption(frame, Main.statusText);
    }

    private void DrawArrival(On_Main.orig_Draw original, Main game, GameTime gameTime)
    {
        if (SubworldSystem.Current is StarflightSubworld pending)
        {
            if (_destination != pending)
                Depart(pending, Stopwatch.GetTimestamp());
            if (_arrivedAt >= 0)
                CaptureAvatar();
        }
        else if (_destination != null)
        {
            _destination = null;
            _arrivedAt = 0;
            _hasAvatar = false;
        }

        bool hideInterface = !Main.gameMenu && _destination != null && _arrivedAt >= 0 &&
            (_arrivedAt == 0 || Stopwatch.GetElapsedTime(_arrivedAt).TotalSeconds < StarflightFrame.ArrivalDuration);
        bool previousHideUI = Main.hideUI;
        if (hideInterface) Main.hideUI = true;
        try { original(game, gameTime); }
        finally
        {
            if (hideInterface) Main.hideUI = previousHideUI;
        }
        if (Main.gameMenu || SubworldSystem.Current is not StarflightSubworld world) return;
        if (_destination == world && _arrivedAt < 0) return;

        long now = Stopwatch.GetTimestamp();
        if (_destination != world)
            Depart(world, now);
        // Keep the launch readable when a cached world skips the loading menu.
        if (_arrivedAt == 0)
            _arrivedAt = Math.Max(now, _earliestArrival);
        long handoff = Math.Min(_arrivedAt, now);
        double landing = Stopwatch.GetElapsedTime(handoff, now).TotalSeconds;
        if (landing >= StarflightFrame.ArrivalDuration)
        {
            _arrivedAt = -1;
            return;
        }
        var frame = StarflightFrame.At(Stopwatch.GetElapsedTime(_departedAt, handoff).TotalSeconds, landing);
        DrawDeparture(frame, world.StarflightColor);
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);
        try { DrawCaption(frame, null); }
        finally { Main.spriteBatch.End(); }
    }

    internal void CaptureAvatar(bool fullbright = false)
    {
        GraphicsDevice device = Main.instance.GraphicsDevice;
        if (_hasAvatar && _avatar is { IsDisposed: false, IsContentLost: false } && _avatar.GraphicsDevice == device)
            return;
        Player source = Main.ActivePlayerFileData?.Player ?? Main.LocalPlayer;
        if (source == null || !source.active && string.IsNullOrEmpty(source.name))
            return;

        const int size = 160;
        using var state = new VfxDeviceState(device, targets: true);
        if (_avatar is not { IsDisposed: false } || _avatar.GraphicsDevice != device)
        {
            _avatar?.Dispose();
            _avatar = new RenderTarget2D(device, size, size, false, SurfaceFormat.Color, DepthFormat.None, 0,
                RenderTargetUsage.PreserveContents);
        }
        // Prepare the same vanity and dyes as the character-select portrait on a separate player.
        var traveler = new Player();
        traveler.CopyVisuals(source);
        traveler.direction = 1;
        traveler.gravDir = 1;
        traveler.velocity = new Vector2(2f, -.1f);
        traveler.inventory[traveler.selectedItem] = new Item();
        using var player = new Main.CurrentPlayerOverride(traveler);
        traveler.ResetEffects();
        traveler.ResetVisibleAccessories();
        traveler.UpdateDyes();
        traveler.PlayerFrame();
        traveler.bodyFrame.Y = traveler.headFrame.Y = 0;
        traveler.legFrame.Y = traveler.legFrame.Height * 5;
        traveler.heldProj = -1;

        device.SetRenderTarget(_avatar);
        device.Clear(Color.Transparent);
        Main.spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone);
        if (fullbright) On_Lighting.GetColorClamped += AvatarLight;
        try
        {
            Vector2 position = Main.screenPosition + new Vector2(size - traveler.width, size - traveler.height) * .5f;
            Main.PlayerRenderer.DrawPlayer(Main.Camera, traveler, position, 0, Vector2.Zero);
        }
        finally
        {
            if (fullbright) On_Lighting.GetColorClamped -= AvatarLight;
            Main.spriteBatch.End();
        }
        _hasAvatar = true;
    }

    internal bool DrawAvatar(SpriteBatch batch, Vector2 position, Color color, SpriteEffects effects)
    {
        if (!_hasAvatar || _avatar is not { IsDisposed: false, IsContentLost: false })
            return false;

        Rectangle character = new(60, 45, 40, 60);
        batch.Draw(_avatar, position, character, color, 0f, Vector2.Zero,
            1.0f, effects, 0f);
        return true;
    }

    private static Color AvatarLight(On_Lighting.orig_GetColorClamped original, int x, int y, Color color)
        => Program.IsMainThread ? color : original(x, y, color);

    internal void DrawDeparture(StarflightFrame frame, Color destinationColor)
    {
        GraphicsDevice device = Main.instance.GraphicsDevice;
        _shader ??= ModContent.Request<Effect>("Luxcinder/Assets/Shaders/SubworldStarflight", AssetRequestMode.ImmediateLoad);
        _noise ??= ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Procedural/PortalVolumeNoise", AssetRequestMode.ImmediateLoad);
        using var state = new VfxDeviceState(device, targets: false);
        if (_renderer?.Ready(device) != true)
        {
            _renderer?.Dispose();
            _renderer = new StarflightRenderer(device);
        }
        _renderer.Draw(device, _shader.Value, _noise.Value, _hasAvatar ? _avatar : null, frame,
            VfxSystem.Settings.FlashGain, destinationColor);
    }

    private void DrawCaption(StarflightFrame frame, string status)
    {
        var viewport = Main.instance.GraphicsDevice.Viewport;
        var toUI = Matrix.Invert(Main.UIScaleMatrix);
        var extent = Vector2.TransformNormal(new Vector2(viewport.Width, viewport.Height), toUI);
        Vector3 mark = StarflightRenderer.DestinationMark(viewport);
        var anchor = Vector2.Transform(new Vector2(mark.X + mark.Z * 10, mark.Y), toUI);
        anchor.Y -= FontAssets.MouseText.Value.LineSpacing * .48f;
        anchor = new Vector2(MathF.Round(anchor.X), MathF.Round(anchor.Y));
        float appear = MathHelper.SmoothStep(0, 1, Math.Clamp((frame.Flight.Y - .12f) / .45f, 0, 1));
        float fade = 1 - MathHelper.SmoothStep(0, 1, Math.Min(frame.Flight.W * 1.85f, 1));
        var labelColor = Color.Lerp(_destination.StarflightColor, new Color(246, 239, 240), .78f);
        Caption(_destination.DisplayName.Value, anchor, extent.X, .96f, labelColor * (appear * fade));
        if (!string.IsNullOrWhiteSpace(status))
        {
            float opacity = MathHelper.SmoothStep(0, .72f, Math.Clamp((frame.Flight.Y - .45f) / .9f, 0, 1));
            Caption(status, anchor + new Vector2(0, FontAssets.MouseText.Value.LineSpacing + 3), extent.X, .75f,
                new Color(202, 191, 221) * opacity);
        }
    }

    private static void Caption(string text, Vector2 anchor, float width, float scale, Color color)
    {
        float availableWidth = width - anchor.X - 12f;
        if (color.A == 0 || availableWidth <= 0) return;
        var font = FontAssets.MouseText.Value;
        scale = Math.Min(scale, availableWidth / Math.Max(font.MeasureString(text).X, 1f));
        Main.spriteBatch.DrawString(font, text, anchor + Vector2.UnitY, Color.Black * (color.A / 420f),
            0, Vector2.Zero, scale, SpriteEffects.None, 0);
        Main.spriteBatch.DrawString(font, text, anchor, color, 0, Vector2.Zero, scale, SpriteEffects.None, 0);
    }
}

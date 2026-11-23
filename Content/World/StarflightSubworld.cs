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

namespace Luxcinder.Content.World;

public abstract class StarflightSubworld : Subworld
{
    internal virtual Color StarflightColor => new(191, 158, 222);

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
    private StarflightSubworld _destination;
    private long _departedAt;
    // Zero while loading, positive during the reveal, negative once the world is fully visible.
    private long _arrivedAt;

    public override void Load() => On_Main.Draw += DrawArrival;

    public override void Unload()
    {
        On_Main.Draw -= DrawArrival;
        StarflightRenderer renderer = _renderer;
        Main.QueueMainThreadAction(() => renderer?.Dispose());
        _renderer = null;
        _shader = null;
        _noise = null;
        _destination = null;
    }

    private void Depart(StarflightSubworld world, long now)
    {
        _destination = world;
        _departedAt = now;
        _arrivedAt = 0;
    }

    internal void DrawLoading(StarflightSubworld world)
    {
        long now = Stopwatch.GetTimestamp();
        if (_destination != world || _arrivedAt != 0)
            Depart(world, now);
        var frame = StarflightFrame.At(Stopwatch.GetElapsedTime(_departedAt, now).TotalSeconds, 0);
        DrawSky(frame);
        // The library owns this UI batch and draws its cursor after DrawMenu returns.
        DrawCaption(frame, Main.statusText);
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu) return;
        if (SubworldSystem.Current is not StarflightSubworld world)
        {
            _destination = null;
            _arrivedAt = 0;
            return;
        }
        if (_destination == world && _arrivedAt != 0) return;

        long now = Stopwatch.GetTimestamp();
        if (_destination != world)
            Depart(world, now); // A cached world can finish loading between two draws.
        _arrivedAt = now;
    }

    private void DrawArrival(On_Main.orig_Draw original, Main game, GameTime gameTime)
    {
        original(game, gameTime);
        if (Main.gameMenu || SubworldSystem.Current is not StarflightSubworld world) return;
        if (_destination == world && _arrivedAt < 0) return;

        long now = Stopwatch.GetTimestamp();
        if (_destination != world)
            Depart(world, now);
        // SpawnPlayer can close the loading menu before the first world update. Terraria
        // has early-return draw paths here, including ones that skip Main.OnPostDraw.
        long handoff = _arrivedAt == 0 ? now : _arrivedAt;
        double landing = Stopwatch.GetElapsedTime(handoff, now).TotalSeconds;
        if (landing >= StarflightFrame.ArrivalDuration)
        {
            _arrivedAt = -1;
            return;
        }
        var frame = StarflightFrame.At(Stopwatch.GetElapsedTime(_departedAt, handoff).TotalSeconds, landing);
        DrawSky(frame);
        Main.spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, Main.UIScaleMatrix);
        try { DrawCaption(frame, null); }
        finally { Main.spriteBatch.End(); }
    }

    private void DrawSky(StarflightFrame frame)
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
        _renderer.Draw(device, _shader.Value, _noise.Value, frame, VfxSystem.Settings.FlashGain, _destination.StarflightColor);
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

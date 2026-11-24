using System;
using Luxcinder.Functions.Features.Missions.Core;
using Luxcinder.VFXLibrary.UIsEffect.Drawing;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Localization;

namespace Luxcinder.Functions.Features.GloomMessenger.UI;

internal sealed class GloomMessengerTracker
{
    private const int Width = 280;
    private const int Height = 78;
    private const string TextRoot = "Mods.Luxcinder.GloomMessenger.Records.";
    private readonly record struct Progress(int Met, int Total);

    private float _visibility;
    private float _hover;
    private bool _pressed;
    private bool _ready;
    private Progress _progress;
    private Mission _lastMission;
    private ulong _lastSample;

    internal bool IsVisible => _visibility > .01f;
    internal bool CanClick => _visibility >= .55f;

    internal static bool CanTrack(Mission mission) =>
        mission?.Status is MissionStatus.InProgress or MissionStatus.CanComplete;

    internal static string PersonalProgressText(Mission mission)
    {
        Progress progress = GetProgress(mission);
        return Language.GetTextValue(TextRoot + "Objectives", progress.Met, progress.Total);
    }

    private static Progress GetProgress(Mission mission)
    {
        int total = 0;
        int met = 0;
        foreach (MissionCondition condition in mission.Conditions)
        {
            if (condition == null)
                continue;
            total++;
            if (condition.IsAccomplished(Main.LocalPlayer))
                met++;
        }
        return new(met, total);
    }

    internal static Rectangle GetBounds(Rectangle icon, int screenWidth, int screenHeight)
    {
        int width = Math.Clamp(screenWidth - 24, 1, Width);
        int roomRight = screenWidth - icon.Right;
        int left = roomRight >= width + 22 || roomRight >= icon.Left ? icon.Right + 14 : icon.Left - width - 14;
        int top = icon.Center.Y - Height / 2;
        return new Rectangle(Math.Clamp(left, 0, Math.Max(0, screenWidth - width - 6)),
            Math.Clamp(top, 0, Math.Max(0, screenHeight - Height - 8)), width, Height);
    }

    internal bool HandlePointer(Rectangle bounds, Vector2 mouse, bool leftPressed, bool leftReleased, out bool open)
    {
        bool hovered = CanClick && bounds.Contains(mouse.ToPoint());
        if (leftPressed)
            _pressed = hovered;
        open = leftReleased && _pressed && hovered;
        bool captured = _pressed;
        if (leftReleased || !CanClick)
            _pressed = false;
        return hovered || captured;
    }

    internal void Update(float dt, Mission mission, bool visible, bool hovered)
    {
        _visibility = Approach(_visibility, visible ? 1f : 0f, dt, 13f);
        _hover = Approach(_hover, hovered ? 1f : 0f, dt, 19f);
        if (mission == null)
            return;

        _ready = mission.Status == MissionStatus.CanComplete;
        if (_lastMission != mission || Main.GameUpdateCount - _lastSample >= 15)
        {
            _lastMission = mission;
            _lastSample = Main.GameUpdateCount;
            _progress = GetProgress(mission);
        }
    }

    internal void Draw(SpriteBatch batch, DynamicSpriteFont font, Texture2D frame, Rectangle b, Mission mission)
    {
        if (!IsVisible || mission == null || b.Width < 42)
            return;

        b.Y += (int)(4f * (1f - _visibility));
        float opacity = MathHelper.SmoothStep(0f, 1f, _visibility);
        Color accent = _ready ? new Color(171, 224, 184) : GloomMessengerMenu.Accent(GloomMessengerPage.FatePerception);
        Color tint = Color.Lerp(new Color(225, 216, 235), Color.White, _hover * (_pressed ? .55f : 1f));
        UIStretchBoxEffect.Draw(batch, frame, b, tint * opacity, assetScale: GloomMessengerUILayoutCalculator.FrameScale);

        int inset = Math.Min(25, b.Width / 6);
        int x = b.X + inset;
        bool showArrow = b.Width >= 110;
        int textWidth = b.Width - inset * 2 - (showArrow ? 17 : 0);
        DrawLine(mission.Name?.Value ?? mission.Id, b.Y + 19, .8f, new Color(244, 239, 231));
        string status = _ready ? Language.GetTextValue(TextRoot + "ReadyToTurnIn")
            : _progress.Total > 0 ? Language.GetTextValue(TextRoot + "Objectives", _progress.Met, _progress.Total)
            : Language.GetTextValue(TextRoot + "Status.InProgress");
        DrawLine(status, b.Y + 41, .68f, accent);
        if (showArrow)
        {
            Color arrow = Color.Lerp(new Color(212, 203, 226), accent, _hover) * opacity;
            Utils.DrawBorderStringFourWay(batch, font, "\u203A", b.Right - inset - 9 + 3 * _hover, b.Y + 24,
                arrow, Color.Black * (.62f * opacity), Vector2.Zero, 1f);
        }
        void DrawLine(string label, int y, float scale, Color color)
        {
            Vector2 size = font.MeasureString(label);
            float fit = Math.Min(scale, Math.Max(1, textWidth) / Math.Max(1f, size.X));
            Utils.DrawBorderStringFourWay(batch, font, label, x, y, color * opacity,
                Color.Black * (.62f * opacity), Vector2.Zero, fit);
        }
    }

    internal void CancelPointer() => _pressed = false;

    internal void Reset()
    {
        (_visibility, _hover, _pressed) = (0f, 0f, false);
        _lastMission = null;
    }

    private static float Approach(float value, float target, float dt, float rate) =>
        MathHelper.Lerp(value, target, 1f - MathF.Exp(-dt * rate));
}

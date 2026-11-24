#nullable enable
using System;
using System.Collections.Generic;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.MainDialogueSystem.UI.Avatars;

internal sealed partial class FacialAvatarRenderer
{
    private readonly FacialAvatarComposer _composer;
    private readonly FacialAvatarGaze _gaze;
    private readonly FacialAvatarBlink _blink;
    private readonly FacialAvatarAttention _attention;
    private string _expression = "";
    private string _eyePose = "Open";
    private string? _heldPose;
    private bool _showMasks;
    private bool _mouthOpen;
    private FacialEyeOffset _left, _right;
    public FacialAvatarLayout Layout { get; }
    public Texture2D Texture { get; }

    public FacialAvatarRenderer(FacialAvatarLayout layout, Func<string, FacialAvatarImage> load)
    {
        Layout = layout;
        _composer = new FacialAvatarComposer(layout, load);
        _gaze = new FacialAvatarGaze(layout);
        _blink = new FacialAvatarBlink(null, (uint)Random.Shared.NextInt64(1, uint.MaxValue));
        _attention = new FacialAvatarAttention(layout.Attention, (uint)Random.Shared.NextInt64(1, uint.MaxValue), layout);
        Texture = new Texture2D(Main.graphics.GraphicsDevice, layout.Width, layout.Height, false, SurfaceFormat.Color);
        FacialAvatarResources.Own(Texture);
        SetExpression("Default");
    }

    public void SetExpression(string expression)
    {
        string key = Layout.Expressions.ContainsKey(expression) ? expression : "Default";
        if (_expression == key) return;
        _expression = key;
        var expressionLayout = Layout.Expressions[key];
        Layout.Blinks.TryGetValue(expressionLayout.BlinkProfile, out var profile);
        _blink.SetProfile(expressionLayout.AllowBlink ? profile : null);
        _eyePose = ResolveEyePose();
        _mouthOpen = false;
        Upload();
    }

    public void Update(float dt, bool following, float sourceX, float sourceY, bool animate = true,
        bool speaking = false, bool mouthOpen = false)
    {
        var expression = Layout.Expressions[_expression];
        float pointerX = (sourceX - (Layout.Eyes[0].CenterX + Layout.Eyes[1].CenterX) * 0.5f) / (Layout.Width * 0.65f);
        float pointerY = (sourceY - (Layout.Eyes[0].CenterY + Layout.Eyes[1].CenterY) * 0.5f) / (Layout.Width * 0.65f);
        _attention.Update(dt, speaking || expression.FocusGaze, following, animate,
            expression.AllowIdleGaze, pointerX, pointerY);
        if (!Layout.Attention.Enabled && _attention.DebugMode == FacialAttentionDebugMode.Auto)
            _gaze.Update(dt, _attention.Mode == FacialAttentionMode.MouseTracking, sourceX, sourceY, Layout.Attention.MouseResponse);
        else if (_attention.Mode == FacialAttentionMode.MouseTracking)
            _gaze.UpdateNormalized(dt, _attention.TargetX, _attention.TargetY,
                MathF.Log(10f) / _attention.MoveDurationSeconds);
        else
            _gaze.MoveNormalized(dt, _attention.TargetX, _attention.TargetY, _attention.MoveDurationSeconds);
        _blink.TryPlayGlanceBlink(_attention.ConsumeBlinkRequest() && expression.AllowBlink && _heldPose == null);
        _blink.Update(dt, animate);
        var left = _gaze.GetOffset(0); var right = _gaze.GetOffset(1);
        string eyePose = ResolveEyePose();
        bool useSpeakingMouth = animate && mouthOpen && expression.SpeakingMouth != null;
        if (left == _left && right == _right && eyePose == _eyePose && useSpeakingMouth == _mouthOpen) return;
        _left = left; _right = right;
        _eyePose = eyePose;
        _mouthOpen = useSpeakingMouth;
        Upload();
    }

    public void Reset()
    {
        _gaze.Reset();
        _blink.Reset();
        _attention.Reset();
        bool changed = _left != default || _right != default || _showMasks || _mouthOpen ||
            _eyePose != Layout.Expressions[_expression].EyePose;
        _heldPose = null; _showMasks = false;
        _mouthOpen = false;
        _eyePose = ResolveEyePose();
        _left = _right = default;
        if (changed) Upload();
    }

    private string ResolveEyePose() => _heldPose ??
        (_blink.Pose != "Open" ? _blink.Pose : Layout.Expressions[_expression].EyePose);

    private void Upload()
    {
        _composer.Compose(_expression, _left, _right, _eyePose, _showMasks, _mouthOpen);
        Texture.SetData(_composer.Pixels);
    }
}

public sealed class FacialAvatarResources : ModSystem
{
    private static readonly Dictionary<string, (FacialAvatarLayout Layout, Dictionary<string, FacialAvatarImage> Images)> Layouts = new();
    private static readonly List<Texture2D> OwnedTextures = new();
    internal static FacialAvatarRenderer? ActiveRenderer { get; set; }
    internal static void Own(Texture2D texture) => OwnedTextures.Add(texture);

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    internal static FacialAvatarRenderer Load(string layoutPath)
    {
        if (!Layouts.TryGetValue(layoutPath, out var cached))
        {
            int separator = layoutPath.IndexOf('/');
            if (separator < 1 || !ModLoader.TryGetMod(layoutPath[..separator], out Mod mod))
                throw new InvalidOperationException("Facial avatar layout must name its owning mod.");
            var layout = JsonSerializer.Deserialize<FacialAvatarLayout>(mod.GetFileBytes(layoutPath[(separator + 1)..]))
                ?? throw new InvalidOperationException("Facial avatar layout is missing.");
            layout.Validate();
            cached = (layout, new Dictionary<string, FacialAvatarImage>(StringComparer.Ordinal));
            Layouts.Add(layoutPath, cached);
        }
        string directory = layoutPath[..(layoutPath.LastIndexOf('/') + 1)];
        FacialAvatarImage Read(string name)
        {
            if (cached.Images.TryGetValue(name, out var image)) return image;
            var texture = ModContent.Request<Texture2D>(directory + name, AssetRequestMode.ImmediateLoad).Value;
            var colors = new Color[texture.Width * texture.Height];
            texture.GetData(colors);
            var pixels = new uint[colors.Length];
            for (int i = 0; i < colors.Length; i++) pixels[i] = colors[i].PackedValue;
            image = new FacialAvatarImage(texture.Width, texture.Height, pixels);
            cached.Images.Add(name, image);
            return image;
        }
        return new FacialAvatarRenderer(cached.Layout, Read);
    }

    public override void Unload()
    {
        var textures = OwnedTextures.ToArray();
        OwnedTextures.Clear();
        Layouts.Clear();
        ActiveRenderer = null;
        Main.QueueMainThreadAction(() =>
        {
            foreach (var texture in textures) texture.Dispose();
        });
    }
}

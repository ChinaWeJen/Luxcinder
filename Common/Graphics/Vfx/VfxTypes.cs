using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Vfx;

public enum VfxQuality { Low, Balanced, High, Cinematic }
public enum VfxKind { Impact, Charge, Rift, CurveBeam, ForkBeam, Dissolve, Reassemble, Barrier, Sigil, PressureWave }
public enum VfxLayer { AfterTiles, OverWorld }
public enum VfxMaskShape { None, Ellipse, Rectangle }

/// <summary>Local mask extents relative to the preset radius, rotating with the effect.</summary>
public readonly record struct VfxMask(VfxMaskShape Shape, Vector2 HalfSize, float Feather = 0.08f);
/// <summary>Control points relative to the instance center, in world pixels.</summary>
public readonly record struct VfxBeamPath(Vector2 Start, Vector2 Control, Vector2 End, float Width = 12, float Spread = 90);

/// <summary>Reusable visual material. Radius is in world pixels; duration is in game ticks.</summary>
public readonly record struct VfxPreset(VfxKind Kind, float Radius, int DurationTicks,
    Color Primary, Color Secondary, float NoiseScale = 1f, float FlowSpeed = 1f,
    float Glow = 1f, float Distortion = 0.3f);

public readonly record struct VfxOptions
{
    public float Scale { get; init; } = 1f;
    public float Intensity { get; init; } = 1f;
    public float Rotation { get; init; }
    public int Seed { get; init; }
    public int Priority { get; init; }
    public VfxLayer Layer { get; init; }
    public VfxMask Mask { get; init; }
    public float ScreenDistortion { get; init; }
    public VfxBeamPath Beam { get; init; }
    public VfxAnimation Animation { get; init; }
    public VfxSurface Surface { get; init; }
    /// <summary>Borrowed texture; the caller retains ownership for the lifetime of the effect.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public Texture2D Sprite { get; init; }
    public Rectangle SpriteSource { get; init; }
    public Vector2 SpriteSize { get; init; }
    public VfxOptions() { }
}

public static class VfxPresets
{
    public static VfxPreset AbyssImpact => new(VfxKind.Impact, 160f, 48,
        new Color(50, 145, 255), new Color(152, 65, 240), Glow: 1.1f);
    public static VfxPreset AetherCharge => new(VfxKind.Charge, 104f, 90,
        new Color(80, 210, 255), new Color(124, 90, 255), FlowSpeed: 1.2f);
    public static VfxPreset SpatialRift => new(VfxKind.Rift, 145f, 120,
        new Color(100, 145, 255), new Color(215, 75, 240), Distortion: 0.65f);
    public static VfxPreset ArcBeam => new(VfxKind.CurveBeam, 300f, 48, new Color(55,190,255), new Color(160,80,255));
    public static VfxPreset ForkedLightning => new(VfxKind.ForkBeam, 300f, 36, new Color(150,210,255), new Color(100,80,255));
    public static VfxPreset PhaseDissolve => new(VfxKind.Dissolve, 100f, 75, new Color(80,200,255), new Color(180,90,255));
    public static VfxPreset PrismaticBarrier => new(VfxKind.Barrier,150,90,new Color(65,170,255),new Color(165,90,255),Glow:.8f,Distortion:.25f);
    public static VfxPreset ArcaneSigil => new(VfxKind.Sigil,180,120,new Color(255,183,70),new Color(255,105,45),Glow:.65f,Distortion:.15f);
}

internal readonly record struct VfxQualityProfile(int MaxInstances, float ResolutionScale,
    int NoiseOctaves, int DetailLayers, int TrailStride)
{
    internal float PixelBudget => MaxInstances switch { 24 => 2_000_000f, 48 => 5_000_000f, 128 => 16_000_000f, _ => 10_000_000f };
    internal static VfxQualityProfile For(VfxQuality quality) => quality switch
    {
        VfxQuality.Low => new(24, 0.5f, 1, 1, 3),
        VfxQuality.Balanced => new(48, 0.75f, 2, 2, 2),
        VfxQuality.Cinematic => new(128, 1f, 4, 4, 1),
        _ => new(96, 1f, 3, 3, 1)
    };
}

internal readonly record struct VfxSettings(VfxQuality Quality, float Intensity, float Glow,
    float Distortion, bool ReducedFlashes, bool Refraction, int InstanceLimit, float Bloom = 0.35f,VfxArtStyle ArtStyle=VfxArtStyle.Pixel)
{
    internal VfxQualityProfile Profile => VfxQualityProfile.For(Quality);
    internal int Budget => Math.Clamp(InstanceLimit, 1, Profile.MaxInstances);
    internal float FlashGain => ReducedFlashes ? 0.55f : 1f;
    internal static VfxSettings Default => new(VfxQuality.High, 1f, 1f, 1f, false, true, 96);
}

internal struct VfxInstance
{
    internal long Id;
    internal VfxPreset Preset;
    internal VfxOptions Options;
    internal Vector2 Position;
    internal int Age;
    internal int AnimationAge;
    internal bool ExternalAge;
    internal bool Sustained;
    internal int StopRemaining;
    internal int StopDuration;
    internal float StopOpacity;
    internal float StopAnimationTime;
    internal readonly float CurveTime => StopDuration>0 ? StopAnimationTime
        : Options.Animation.LoopTicks>0 ? AnimationAge/(float)Options.Animation.LoopTicks : Progress;
    internal readonly float Progress => Math.Clamp(Age / (float)Preset.DurationTicks, 0f, 1f);
    internal readonly float Opacity => StopDuration > 0
        ? StopOpacity * VfxMath.Smooth(StopRemaining / (float)StopDuration)
        : VfxMath.Smooth(Age / 3f) * (Sustained || Preset.Kind is VfxKind.Dissolve or VfxKind.Reassemble
            ? 1f : 1f - VfxMath.Smooth((Progress - 0.7f) / 0.3f));
    internal readonly VfxInstance Sample()
    {
        var result=this;
        VfxAnimation a=Options.Animation;
        float t=CurveTime;
        result.Options=Options with {
            Scale=Options.Scale*(a.Scale?.Evaluate(t)??1),
            Intensity=Options.Intensity*(a.Intensity?.Evaluate(t)??1),
            Rotation=Options.Rotation+(a.Rotation?.Evaluate(t)??0),
            ScreenDistortion=Options.ScreenDistortion*(a.ScreenDistortion?.Evaluate(t)??1) };
        result.Preset=Preset with { Glow=Preset.Glow*(a.Glow?.Evaluate(t)??1),
            Distortion=Preset.Distortion*(a.Distortion?.Evaluate(t)??1) };
        return result;
    }
}

internal static class VfxMath
{
    internal static bool Finite(Vector2 value) => float.IsFinite(value.X) && float.IsFinite(value.Y);
    internal static float Smooth(float value)
    {
        float t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
    internal static bool Valid(VfxPreset preset, Vector2 position, VfxOptions options, bool requireTexture=true)
        => Enum.IsDefined(preset.Kind) && Finite(position)
        && float.IsFinite(preset.Radius) && preset.Radius > 0 && preset.Radius <= 2048f
        && preset.DurationTicks is >= 4 and <= 3600
        && float.IsFinite(preset.NoiseScale) && preset.NoiseScale is >= 0.1f and <= 8f
        && float.IsFinite(preset.FlowSpeed) && Math.Abs(preset.FlowSpeed) <= 8f
        && float.IsFinite(preset.Glow) && preset.Glow is >= 0f and <= 3f
        && float.IsFinite(preset.Distortion) && preset.Distortion is >= 0f and <= 2f
        && float.IsFinite(options.Scale) && options.Scale is > 0f and <= 8f
        && float.IsFinite(options.Intensity) && options.Intensity is >= 0f and <= 3f
        && float.IsFinite(options.Rotation) && preset.Radius * options.Scale <= 4096f
        && ValidAnimation(preset,options)
        && options.Surface.Valid
        && Enum.IsDefined(options.Layer) && Enum.IsDefined(options.Mask.Shape)
        && float.IsFinite(options.ScreenDistortion) && options.ScreenDistortion is >= 0 and <= 2
        && (options.Mask.Shape == VfxMaskShape.None || Finite(options.Mask.HalfSize)
            && options.Mask.HalfSize.X is > 0 and <= 4 && options.Mask.HalfSize.Y is > 0 and <= 4
            && float.IsFinite(options.Mask.Feather) && options.Mask.Feather is >= 0.001f and <= 1)
        && (preset.Kind is not (VfxKind.CurveBeam or VfxKind.ForkBeam) || ValidBeam(preset, options.Beam))
        && (preset.Kind is not (VfxKind.Dissolve or VfxKind.Reassemble) || ValidSprite(options,requireTexture));
    private static bool Track(VfxCurve curve,float min,float max) => curve==null || curve.Minimum>=min && curve.Maximum<=max;
    private static float Peak(VfxCurve curve) => curve?.Maximum??1;
    private static bool ValidAnimation(VfxPreset preset,VfxOptions o)
    {
        VfxAnimation a=o.Animation;
        return a.LoopTicks is >= 0 and <= 3600 && Track(a.Scale,0,8) && Track(a.Intensity,0,3)
            && Track(a.Rotation,-100,100) && Track(a.Glow,0,3) && Track(a.Distortion,0,2) && Track(a.ScreenDistortion,0,2)
            && o.Scale*Peak(a.Scale)<=8 && preset.Radius*o.Scale*Peak(a.Scale)<=4096
            && o.Intensity*Peak(a.Intensity)<=3 && preset.Glow*Peak(a.Glow)<=3
            && preset.Distortion*Peak(a.Distortion)<=2 && o.ScreenDistortion*Peak(a.ScreenDistortion)<=2;
    }
    private static bool ValidBeam(VfxPreset preset, VfxBeamPath beam) => Finite(beam.Start) && Finite(beam.Control) && Finite(beam.End)
        && float.IsFinite(beam.Width) && beam.Width is >= 1 and <= 128
        && float.IsFinite(beam.Spread) && beam.Spread is >= 0 and <= 512
        && Vector2.DistanceSquared(beam.Start, beam.End) >= 1
        && Math.Max(beam.Start.Length(), Math.Max(beam.Control.Length(), beam.End.Length())) + beam.Width + beam.Spread <= preset.Radius;
    private static bool ValidSprite(VfxOptions options,bool requireTexture) => (!requireTexture || options.Sprite != null && !options.Sprite.IsDisposed)
        && Finite(options.SpriteSize) && options.SpriteSize.X is > 0 and <= 2048 && options.SpriteSize.Y is > 0 and <= 2048
        && options.SpriteSize.Length()*options.Scale*Peak(options.Animation.Scale)*0.5f <= 4096
        && (!requireTexture && options.SpriteSource==Rectangle.Empty || options.SpriteSource.X >= 0 && options.SpriteSource.Y >= 0
            && options.SpriteSource.Width > 0 && options.SpriteSource.Height > 0
            && (!requireTexture || (long)options.SpriteSource.X + options.SpriteSource.Width <= options.Sprite.Width
                && (long)options.SpriteSource.Y + options.SpriteSource.Height <= options.Sprite.Height));
}

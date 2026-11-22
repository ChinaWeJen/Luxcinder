using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics.Vfx;

public enum VfxEase { Linear, Smooth, Hold }
public readonly record struct VfxKeyframe(float Time, float Value);

/// <summary>Immutable, bounded scalar curve over normalized time. Hold changes at the next key.</summary>
public sealed class VfxCurve
{
    private readonly VfxKeyframe[] _keys;
    public VfxEase Ease { get; }
    public ReadOnlySpan<VfxKeyframe> Keys => _keys;
    internal float Minimum { get; }
    internal float Maximum { get; }
    public VfxCurve(VfxEase ease, params VfxKeyframe[] keys)
    {
        if (!Enum.IsDefined(ease) || keys == null || keys.Length is < 2 or > 16)
            throw new ArgumentException("A curve requires 2..16 ordered keys and a defined easing mode.");
        _keys = (VfxKeyframe[])keys.Clone(); Ease = ease;
        float min=float.MaxValue,max=float.MinValue,previous=-1;
        foreach (var key in _keys)
        {
            if (!float.IsFinite(key.Time) || !float.IsFinite(key.Value) || key.Time is < 0 or > 1 || key.Time <= previous)
                throw new ArgumentException("Curve times must be finite, strictly increasing and inside 0..1; values must be finite.");
            previous=key.Time; min=Math.Min(min,key.Value); max=Math.Max(max,key.Value);
        }
        if (_keys[0].Time != 0 || _keys[^1].Time != 1) throw new ArgumentException("Curve endpoints must be at zero and one.");
        Minimum=min; Maximum=max;
    }
    public float Evaluate(float time)
    {
        if (!float.IsFinite(time)) return _keys[0].Value;
        if (time <= 0) return _keys[0].Value;
        for (int i=1;i<_keys.Length;i++)
        {
            if (time >= _keys[i].Time) continue;
            VfxKeyframe a=_keys[i-1],b=_keys[i];
            float t=(time-a.Time)/(b.Time-a.Time);
            if (Ease==VfxEase.Hold) return a.Value;
            if (Ease==VfxEase.Smooth) t=VfxMath.Smooth(t);
            return (float)((double)a.Value+((double)b.Value-a.Value)*t);
        }
        return _keys[^1].Value;
    }
    public static VfxCurve Linear(float start,float end) => new(VfxEase.Linear,new(0,start),new(1,end));
    public static VfxCurve Pulse(float low=0.65f,float high=1f) => new(VfxEase.Smooth,new(0,low),new(0.5f,high),new(1,low));
}

/// <summary>Multipliers except Rotation (radian offset). Zero LoopTicks follows lifetime; a positive period loops.</summary>
public readonly record struct VfxAnimation
{
    public VfxCurve Scale { get; init; }
    public VfxCurve Intensity { get; init; }
    public VfxCurve Rotation { get; init; }
    public VfxCurve Glow { get; init; }
    public VfxCurve Distortion { get; init; }
    public VfxCurve ScreenDistortion { get; init; }
    public int LoopTicks { get; init; }
}

/// <summary>Atomic patch. Null fields preserve the current value; duration, kind and identity never change.</summary>
public readonly record struct VfxUpdate
{
    public Vector2? Position { get; init; }
    public float? Radius { get; init; }
    public Color? Primary { get; init; }
    public Color? Secondary { get; init; }
    public float? NoiseScale { get; init; }
    public float? FlowSpeed { get; init; }
    public float? Scale { get; init; }
    public float? Intensity { get; init; }
    public float? Rotation { get; init; }
    public float? Glow { get; init; }
    public float? Distortion { get; init; }
    public float? ScreenDistortion { get; init; }
    public VfxLayer? Layer { get; init; }
    public VfxMask? Mask { get; init; }
    public VfxBeamPath? Beam { get; init; }
    public Rectangle? SpriteSource { get; init; }
    public Vector2? SpriteSize { get; init; }
    public VfxAnimation? Animation { get; init; }
    public VfxSurface? Surface { get; init; }
}

public readonly record struct VfxState(Vector2 Position,VfxPreset Preset,VfxOptions Options,
    float Progress,bool Sustained,bool Stopping);

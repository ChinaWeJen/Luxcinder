using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics.Vfx;

public enum VfxArtStyle { Pixel, Cinematic, Legacy }

/// <summary>Optional emission material controls. Disabled preserves legacy color/edge response.</summary>
public readonly record struct VfxSurface
{
    public bool Enabled { get; init; }
    public float Roughness { get; init; } = 0.35f;
    public float RimPower { get; init; } = 3f;
    public float DetailStrength { get; init; } = 0.45f;
    public float DetailScale { get; init; } = 7f;
    public Vector2 Flow { get; init; } = new(0.15f,-0.3f);
    public float Exposure { get; init; } = 1f;
    public float Saturation { get; init; } = 1f;
    public float EdgeSoftness { get; init; } = 1f;
    public Color Highlight { get; init; } = new(200,235,255);
    public VfxSurface() { }
    internal bool Valid => !Enabled || float.IsFinite(Roughness+RimPower+DetailStrength+DetailScale+Exposure+Saturation+EdgeSoftness)
        && Roughness is >= 0.05f and <= 1 && RimPower is >= 1 and <= 8
        && DetailStrength is >= 0 and <= 1 && DetailScale is >= 2 and <= 24
        && VfxMath.Finite(Flow) && Math.Abs(Flow.X)<=3 && Math.Abs(Flow.Y)<=3
        && Exposure is >= 0.1f and <= 2 && Saturation is >= 0 and <= 1.5f && EdgeSoftness is >= 0.5f and <= 2;
}

public static class VfxSurfaces
{
    public static VfxSurface PrismaticGlass => new() { Enabled=true,Roughness=.16f,RimPower=4.2f,DetailStrength=.3f,
        DetailScale=8,Highlight=new Color(215,245,255),Exposure=.9f,Saturation=1.1f };
    public static VfxSurface ArcaneGold => new() { Enabled=true,Roughness=.42f,RimPower=3.2f,DetailStrength=.65f,
        DetailScale=10,Flow=new(.12f,-.12f),Highlight=new Color(255,237,180),Exposure=.95f,Saturation=1.15f };
    public static VfxSurface VoidEnergy => new() { Enabled=true,Roughness=.7f,RimPower=5,DetailStrength=.6f,
        DetailScale=6,Flow=new(-.15f,.22f),Highlight=new Color(201,135,255),Exposure=.75f,Saturation=1.2f,EdgeSoftness=1.25f };
    public static VfxSurface MoltenPlasma => new() { Enabled=true,Roughness=.3f,RimPower=2,DetailStrength=.8f,
        DetailScale=12,Flow=new(.18f,-.75f),Highlight=new Color(255,225,160),Exposure=1.15f,Saturation=1.1f };
}

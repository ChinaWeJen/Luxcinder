using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Vfx;

public readonly record struct BeamMaterial(Vector2 From, Vector2 To, float Beam = 1f,
    float Orb = 1f, float Opacity = 1f, bool Anchor = false);
public readonly record struct ShockwaveMaterial(Vector2 Center, float Radius, float Progress,
    float Opacity = 1f, float Charge = 0f, float Brightness = 1f);
public readonly record struct FlowTrailMaterial(Color Color, float Width = 1f,
    float Opacity = 1f, float Offset = 1f, float TextureLength = 50f);

/// <summary>Typed bindings for legacy materials. The caller owns its SpriteBatch Begin/End.</summary>
public static partial class VfxMaterials
{
    private static readonly ConditionalWeakTable<Effect, MaterialBinding> Beams = new();
    private static readonly ConditionalWeakTable<Effect, MaterialBinding> Waves = new();

    public static bool TryConfigureBeam(Effect effect, BeamMaterial material, Matrix projection, float time, float zoom)
        => ConfigureBeam(effect, material, projection, time, zoom, VfxSystem.Settings);

    public static bool TryConfigureShockwave(Effect effect, ShockwaveMaterial material,
        Matrix projection, Vector2 screenSize, float time, float zoom)
        => ConfigureShockwave(effect, material, projection, screenSize, time, zoom, VfxSystem.Settings);

    internal static bool ConfigureBeam(Effect effect, BeamMaterial m, Matrix projection, float time,
        float zoom, VfxSettings settings)
    {
        if (effect == null || effect.IsDisposed || !VfxMath.Finite(m.From) || !VfxMath.Finite(m.To)
            || !float.IsFinite(m.Beam + m.Orb + m.Opacity + time + zoom) || zoom <= 0f) return false;
        MaterialBinding b = Beams.GetValue(effect, static e => new MaterialBinding(e,
            new[] { "MatrixTransform", "uFrom", "uTo", "uTime", "uBeam", "uOrb", "uScale", "uMode", "uOpacity" },
            new[] { "AquariusPrismBeam", "AquariusPrismAnchors" }));
        if (!b.Valid) return false;
        effect.CurrentTechnique = b.Techniques[m.Anchor ? 1 : 0];
        b[0].SetValue(projection); b[1].SetValue(m.From); b[2].SetValue(m.To); b[3].SetValue(time);
        b[4].SetValue(Math.Clamp(m.Beam, 0, 3)); b[5].SetValue(Math.Clamp(m.Orb, 0, 3));
        b[6].SetValue(zoom); b[7].SetValue(m.Anchor ? 1f : 0f);
        b[8].SetValue(Math.Clamp(m.Opacity, 0, 3) * settings.Intensity * settings.FlashGain);
        return true;
    }
    internal static bool ConfigureShockwave(Effect effect, ShockwaveMaterial m, Matrix projection,
        Vector2 size, float time, float zoom, VfxSettings settings)
    {
        if (effect == null || effect.IsDisposed || !VfxMath.Finite(m.Center) || !VfxMath.Finite(size)
            || size.X <= 0 || size.Y <= 0 || m.Radius <= 0 || zoom <= 0
            || !float.IsFinite(m.Radius + m.Progress + m.Opacity + m.Charge + m.Brightness + time + zoom)) return false;
        MaterialBinding b = Waves.GetValue(effect, static e => new MaterialBinding(e,
            new[] { "MatrixTransform", "uCenter", "uRadius", "uScale", "uSize", "uTime", "uProgress", "uOpacity", "uCharge", "uBrightness" },
            new[] { "AquariusAbyssShockwave" }));
        if (!b.Valid) return false;
        effect.CurrentTechnique = b.Techniques[0];
        b[0].SetValue(projection); b[1].SetValue(m.Center); b[2].SetValue(m.Radius);
        b[3].SetValue(zoom); b[4].SetValue(size); b[5].SetValue(time);
        b[6].SetValue(Math.Clamp(m.Progress, 0, 1)); b[7].SetValue(Math.Clamp(m.Opacity, 0, 1));
        b[8].SetValue(Math.Clamp(m.Charge, 0, 1));
        b[9].SetValue(Math.Clamp(m.Brightness, 0, 3) * settings.Intensity * settings.FlashGain);
        return true;
    }
}

internal sealed class MaterialBinding
{
    private readonly EffectParameter[] _parameters;
    internal EffectTechnique[] Techniques { get; }
    internal bool Valid { get; }
    internal EffectParameter this[int index] => _parameters[index];
    internal MaterialBinding(Effect effect, string[] parameters, string[] techniques)
    {
        _parameters = parameters.Select(name => effect.Parameters[name]).ToArray();
        Techniques = techniques.Select(name => effect.Techniques[name]).ToArray();
        Valid = _parameters.All(p => p != null) && Techniques.All(t => t != null);
    }
}

internal sealed class ProceduralVfxMaterial
{
    private readonly Effect _effect;
    private readonly MaterialBinding _binding;
    internal ProceduralVfxMaterial(Effect effect)
    {
        _effect = effect;
        _binding = new MaterialBinding(effect,
            new[] { "MatrixTransform", "uOrigin", "uRadius", "uTime", "uProgress", "uRotation", "uSeed",
                "uOpacity", "uPrimary", "uSecondary", "uFlow", "uQuality", "uFlash",
                "uMask", "uMaskFeather", "uPath", "uPathEnd", "uBeamShape", "uSpriteSize", "uSourceUV", "uSprite",
                "uSurfaceA", "uSurfaceB", "uSurfaceFlow", "uHighlight", "uArt" },
            new[] { "Impact", "Charge", "Rift", "CurveBeam", "ForkBeam", "Dissolve", "Reassemble", "Barrier", "Sigil", "PressureWave" });
        if (!_binding.Valid) throw new InvalidOperationException("LuxVfxProcedural has an incompatible material contract. Rebuild its XNB.");
    }
    internal void Configure(in VfxInstance item, Vector2 origin, float screenScale, Matrix projection,
        float time, VfxSettings settings)
    {
        MaterialBinding b = _binding;
        VfxPreset p = item.Preset;
        b[25].SetValue(new Vector2((float)settings.ArtStyle,2f/p.Radius));
        _effect.CurrentTechnique = b.Techniques[(int)p.Kind];
        b[0].SetValue(projection); b[1].SetValue(origin);
        b[2].SetValue(p.Radius * item.Options.Scale * screenScale);
        b[3].SetValue(time); b[4].SetValue(item.Progress); b[5].SetValue(item.Options.Rotation);
        b[6].SetValue((item.Options.Seed == 0 ? item.Id % 4096 : item.Options.Seed % 4096) * 0.03125f);
        b[7].SetValue(item.Opacity * item.Options.Intensity * settings.Intensity);
        b[8].SetValue(p.Primary.ToVector3()); b[9].SetValue(p.Secondary.ToVector3());
        b[10].SetValue(new Vector2(p.NoiseScale, p.FlowSpeed));
        b[11].SetValue(new Vector4(settings.Profile.NoiseOctaves, settings.Profile.DetailLayers,
            p.Glow * settings.Glow, p.Distortion * settings.Distortion));
        b[12].SetValue(settings.FlashGain);
        VfxOptions o = item.Options;
        b[13].SetValue(new Vector4((float)o.Mask.Shape,o.Mask.HalfSize.X,o.Mask.HalfSize.Y,0));
        b[14].SetValue(o.Mask.Feather);
        b[15].SetValue(new Vector4(o.Beam.Start/p.Radius,o.Beam.Control.X/p.Radius,o.Beam.Control.Y/p.Radius));
        b[16].SetValue(o.Beam.End/p.Radius);
        b[17].SetValue(new Vector2(o.Beam.Width,o.Beam.Spread)/p.Radius);
        b[18].SetValue(o.SpriteSize/p.Radius);
        VfxSurface surface=o.Surface.Enabled?o.Surface:new VfxSurface();
        b[21].SetValue(new Vector4(surface.Roughness,surface.RimPower,surface.DetailStrength,surface.DetailScale));
        b[22].SetValue(new Vector4(surface.Exposure,surface.Saturation,surface.EdgeSoftness,o.Surface.Enabled?1:0));
        b[23].SetValue(surface.Flow); b[24].SetValue(surface.Highlight.ToVector3());
        if (o.Sprite != null && !o.Sprite.IsDisposed)
        {
            b[19].SetValue(new Vector4((o.SpriteSource.X+0.5f)/o.Sprite.Width,(o.SpriteSource.Y+0.5f)/o.Sprite.Height,
                (o.SpriteSource.Width-1f)/o.Sprite.Width,(o.SpriteSource.Height-1f)/o.Sprite.Height));
            b[20].SetValue(o.Sprite);
        }
    }
}

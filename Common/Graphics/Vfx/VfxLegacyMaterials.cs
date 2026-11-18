using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Vfx;

public readonly record struct SpriteFieldMaterial(float Progress, Vector2 Size, Vector3 Primary, Vector3 Secondary);
public readonly record struct TextFieldMaterial(Vector2 Position, Vector2 Size, Vector3 Outer = default, Vector3 Inner = default);
public readonly record struct LightWallMaterial(Vector4 Bounds, float Blur, float Crack, float Opacity, float Seed, bool Shattered = false);
public readonly record struct LightShardMaterial(Vector2 Center, Vector4 Transform, float Opacity, float Seed);

public static partial class VfxMaterials
{
    private static readonly ConditionalWeakTable<Effect,MaterialBinding> Primitive = new(), Fields = new(), Portals = new(),
        FrozenText = new(), MetalText = new(), Brightness = new(), Pixels = new(), Walls = new(), Shards = new(), Gas = new(), IceCracks = new(), Flows = new();
    private static bool Usable(Effect effect, Matrix matrix, float time) => effect?.IsDisposed == false
        && float.IsFinite(time) && float.IsFinite(matrix.Determinant());
    private static bool Finite(Vector3 value) => float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);
    private static bool Finite(Vector4 value) => Finite(new Vector3(value.X,value.Y,value.Z)) && float.IsFinite(value.W);

    public static bool TryConfigurePrimitive(Effect effect, Matrix worldViewProjection, float time)
    {
        if (!Usable(effect,worldViewProjection,time)) return false;
        var b=Primitive.GetValue(effect,static e=>new MaterialBinding(e,new[]{"uWorldViewProjection","uTime"},new[]{"Technique1"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(worldViewProjection); b[1].SetValue(time); return true;
    }
    public static bool TryConfigureSpriteField(Effect effect, SpriteFieldMaterial material, Matrix projection, float time)
    {
        if (!Usable(effect,projection,time) || !VfxMath.Finite(material.Size) || material.Size.X<=0 || material.Size.Y<=0
            || !float.IsFinite(material.Progress) || !Finite(material.Primary) || !Finite(material.Secondary)) return false;
        var b=Fields.GetValue(effect,static e=>new MaterialBinding(e,
            new[]{"MatrixTransform","uTime","uProgress","uSpriteSize","uColorMain","uColorSecondary"},new[]{"Technique1"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(projection); b[1].SetValue(time);
        b[2].SetValue(Math.Clamp(material.Progress,0,1)); b[3].SetValue(material.Size);
        b[4].SetValue(material.Primary); b[5].SetValue(material.Secondary); return true;
    }
    public static bool TryConfigurePortal(Effect effect, float progress, Matrix projection, float time)
    {
        if (!Usable(effect,projection,time) || !float.IsFinite(progress)) return false;
        var b=Portals.GetValue(effect,static e=>new MaterialBinding(e,new[]{"MatrixTransform","uTime","uProgress"},new[]{"Technique1"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(projection); b[1].SetValue(time); b[2].SetValue(Math.Clamp(progress,0,1)); return true;
    }
    public static bool TryConfigureText(Effect effect, TextFieldMaterial material, Matrix projection, float time, bool metallic = false)
    {
        if (!Usable(effect,projection,time) || !VfxMath.Finite(material.Position) || !VfxMath.Finite(material.Size)
            || material.Size.X<=0 || material.Size.Y<=0 || !Finite(material.Outer) || !Finite(material.Inner)) return false;
        MaterialBinding b=metallic ? MetalText.GetValue(effect,static e=>new MaterialBinding(e,
            new[]{"MatrixTransform","uTime","uTextMin","uTextSize","uColorOuter","uColorInner"},new[]{"Technique1"}))
            : FrozenText.GetValue(effect,static e=>new MaterialBinding(e,new[]{"MatrixTransform","uTime","uTextMin","uTextSize"},new[]{"Technique1"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(projection); b[1].SetValue(time);
        b[2].SetValue(material.Position); b[3].SetValue(material.Size);
        if (metallic) { b[4].SetValue(material.Outer); b[5].SetValue(material.Inner); } return true;
    }
    public static bool TryConfigureBrightness(Effect effect, float brightness, float opacity)
    {
        if (effect?.IsDisposed != false || !float.IsFinite(brightness) || !float.IsFinite(opacity)) return false;
        var b=Brightness.GetValue(effect,static e=>new MaterialBinding(e,new[]{"uBrightness","uOpacity"},new[]{"Technique1"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(Math.Clamp(brightness,0,4)); b[1].SetValue(Math.Clamp(opacity,0,1)); return true;
    }
    public static bool TryConfigurePixelation(Effect effect, Vector2 resolution)
    {
        if (effect?.IsDisposed != false || !VfxMath.Finite(resolution)) return false;
        var b=Pixels.GetValue(effect,static e=>new MaterialBinding(e,new[]{"uTargetResolution"},new[]{"SpriteDrawing"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(Vector2.Clamp(resolution,Vector2.One,new Vector2(4096))); return true;
    }
    public static bool TryConfigureLightWall(Effect effect, LightWallMaterial material, Matrix projection, float time, float zoom)
    {
        if (!Usable(effect,projection,time) || !Finite(material.Bounds) || !float.IsFinite(material.Blur+material.Crack+material.Opacity+material.Seed+zoom) || zoom<=0) return false;
        var b=Walls.GetValue(effect,static e=>new MaterialBinding(e,new[]{"MatrixTransform","uBounds","uTime","uScale","uBlur","uCrack","uOpacity","uSeed"},
            new[]{"AquariusLightWalls","AquariusLightShards"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[material.Shattered?1:0]; b[0].SetValue(projection); b[1].SetValue(material.Bounds);
        b[2].SetValue(time); b[3].SetValue(zoom); b[4].SetValue(Math.Clamp(material.Blur,0,1)); b[5].SetValue(Math.Clamp(material.Crack,0,1));
        b[6].SetValue(Math.Clamp(material.Opacity,0,1)*VfxSystem.Settings.Intensity*VfxSystem.Settings.FlashGain); b[7].SetValue(material.Seed); return true;
    }
    public static bool TryConfigureLightShard(Effect effect, LightShardMaterial material)
    {
        if (effect?.IsDisposed != false || !VfxMath.Finite(material.Center) || !Finite(material.Transform)
            || !float.IsFinite(material.Opacity+material.Seed)) return false;
        var b=Shards.GetValue(effect,static e=>new MaterialBinding(e,new[]{"uShardCenter","uShardTransform","uOpacity","uSeed"},new[]{"AquariusLightShards"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(material.Center); b[1].SetValue(material.Transform);
        b[2].SetValue(Math.Clamp(material.Opacity,0,1)*VfxSystem.Settings.Intensity*VfxSystem.Settings.FlashGain); b[3].SetValue(material.Seed); return true;
    }
    public static bool TryConfigureGas(Effect effect, Matrix projection, float time, float opacity)
    {
        if (!Usable(effect,projection,time) || !float.IsFinite(opacity)) return false;
        var b=Gas.GetValue(effect,static e=>new MaterialBinding(e,new[]{"MatrixTransform","uTime","uOpacity"},new[]{"Technique1"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(projection); b[1].SetValue(time);
        b[2].SetValue(Math.Clamp(opacity,0,1)*VfxSystem.Settings.Intensity); return true;
    }
    public static bool TryConfigureIceCrack(Effect effect,float time,float speed = 1,float jag = 1)
    {
        if (effect?.IsDisposed != false || !float.IsFinite(time+speed+jag)) return false;
        var b=IceCracks.GetValue(effect,static e=>new MaterialBinding(e,new[]{"uTime","uSpeed","uJag"},new[]{"Technique1"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(time); b[1].SetValue(Math.Clamp(speed,0,8)); b[2].SetValue(Math.Clamp(jag,0,4)); return true;
    }
    public static bool TryConfigureFlow(Effect effect,Vector2 textureSize,Vector2 targetSize,float time,Vector4 color,
        float fadeIn = 0.1f,float fadeOut = 0.8f)
    {
        if (effect?.IsDisposed != false || !VfxMath.Finite(textureSize) || !VfxMath.Finite(targetSize) || !Finite(color)
            || !float.IsFinite(time+fadeIn+fadeOut)) return false;
        var b=Flows.GetValue(effect,static e=>new MaterialBinding(e,
            new[]{"FlowTextureSize","targetSize","uTime","uColor","uFadeinLength","uFadeoutLength"},new[]{"Technique1"}));
        if (!b.Valid) return false;
        effect.CurrentTechnique=b.Techniques[0]; b[0].SetValue(Vector2.Max(textureSize,Vector2.One)); b[1].SetValue(Vector2.Max(targetSize,Vector2.One));
        b[2].SetValue(time); b[3].SetValue(color); b[4].SetValue(Math.Clamp(fadeIn,0.001f,1)); b[5].SetValue(Math.Clamp(fadeOut,0.001f,1)); return true;
    }
}

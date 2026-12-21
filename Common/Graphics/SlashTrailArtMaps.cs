#nullable enable
using System;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics;

/// <summary>
/// AE 烘焙拖尾分层贴图（Bed / Strokes / Mask / Flow / Glow）。
/// 由 <c>Tools/Art/GenerateSlashTrailBakedMaps.ps1</c> 离线生成，放在
/// <c>Assets/Textures/Trails/&lt;prefix&gt;Bed|Strokes|Mask|Flow|Glow.png</c>。
/// 贴图把数据全部放在 RGB、alpha 恒为 255（FNA/tML 载入 PNG 会按 alpha 预乘 RGB）。
/// 五张图全部可用才算成功；缺失时让调用方回退旧拖尾 shader。
/// </summary>
internal sealed class SlashTrailArtMaps
{
    private const string Root = "Luxcinder/Assets/Textures/Trails/";

    private readonly Texture2D _bed;
    private readonly Texture2D _strokes;
    private readonly Texture2D _mask;
    private readonly Texture2D _flow;
    private readonly Texture2D _glow;

    private SlashTrailArtMaps(Texture2D bed, Texture2D strokes, Texture2D mask, Texture2D flow, Texture2D glow)
    {
        _bed = bed;
        _strokes = strokes;
        _mask = mask;
        _flow = flow;
        _glow = glow;
    }

    public static bool TryLoad(string prefix, out SlashTrailArtMaps? maps)
    {
        maps = null;
        try
        {
            Texture2D bed = TextureCache.Get(Root + prefix + "Bed");
            Texture2D strokes = TextureCache.Get(Root + prefix + "Strokes");
            Texture2D mask = TextureCache.Get(Root + prefix + "Mask");
            Texture2D flow = TextureCache.Get(Root + prefix + "Flow");
            Texture2D glow = TextureCache.Get(Root + prefix + "Glow");
            if (bed is not { IsDisposed: false } || strokes is not { IsDisposed: false } ||
                mask is not { IsDisposed: false } || flow is not { IsDisposed: false } ||
                glow is not { IsDisposed: false })
                return false;

            maps = new SlashTrailArtMaps(bed, strokes, mask, flow, glow);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool TryBind(Effect effect)
    {
        if (effect is null || effect.IsDisposed)
            return false;

        EffectParameter? bed = effect.Parameters["uBed"];
        EffectParameter? strokes = effect.Parameters["uStrokes"];
        EffectParameter? mask = effect.Parameters["uMask"];
        EffectParameter? flow = effect.Parameters["uFlow"];
        EffectParameter? glow = effect.Parameters["uGlow"];
        if (bed is null || strokes is null || mask is null || flow is null || glow is null)
            return false;

        bed.SetValue(_bed);
        strokes.SetValue(_strokes);
        mask.SetValue(_mask);
        flow.SetValue(_flow);
        glow.SetValue(_glow);
        return true;
    }
}

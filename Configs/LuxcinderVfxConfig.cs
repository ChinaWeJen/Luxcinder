using System.ComponentModel;
using Luxcinder.Common.Graphics.Vfx;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;

namespace Luxcinder.Configs;

public sealed class LuxcinderVfxConfig : ModConfig
{
    public override ConfigScope Mode => ConfigScope.ClientSide;
    [DefaultValue(VfxQuality.High)]
    public VfxQuality Quality { get; set; } = VfxQuality.High;
    [DefaultValue(VfxArtStyle.Pixel)]
    public VfxArtStyle ArtStyle { get; set; } = VfxArtStyle.Pixel;
    [DefaultValue(1f), Range(0f, 2f), Increment(0.05f), Slider]
    public float Intensity { get; set; } = 1f;
    [DefaultValue(1f), Range(0f, 2f), Increment(0.05f), Slider]
    public float Glow { get; set; } = 1f;
    [DefaultValue(0.35f), Range(0f,2f), Increment(0.05f), Slider]
    public float Bloom { get; set; } = 0.35f;
    [DefaultValue(1f), Range(0f, 2f), Increment(0.05f), Slider]
    public float Distortion { get; set; } = 1f;
    [DefaultValue(true)]
    public bool EnableRefraction { get; set; } = true;
    [DefaultValue(false)]
    public bool ReducedFlashes { get; set; }
    [DefaultValue(96), Range(8, 128), Increment(8), Slider]
    public int InstanceLimit { get; set; } = 96;

    internal static VfxSettings Read()
    {
        var config = ModContent.GetInstance<LuxcinderVfxConfig>();
        return new VfxSettings(config.Quality, Safe(config.Intensity), Safe(config.Glow),
            Safe(config.Distortion), config.ReducedFlashes, config.EnableRefraction, config.InstanceLimit,Safe(config.Bloom),
            System.Enum.IsDefined(config.ArtStyle)?config.ArtStyle:VfxArtStyle.Pixel);
    }
    private static float Safe(float value) => float.IsFinite(value) ? System.Math.Clamp(value, 0f, 2f) : 1f;
}

using ReLogic.Content;
using Terraria.ModLoader;

namespace Luxcinder.Assets.Register;

// Bake assets with Tools/ProceduralNoiseBaker. The mod asset repository owns the textures.
public partial class ProceduralNoises : ModSystem
{
    private const string TexturePath = "Luxcinder/Assets/Textures/Procedural/Baked/";

    private static Asset<Texture2D> _pixelationNoise;
    private static Asset<Texture2D> _metaballEdgeNoise;
    private static Asset<Texture2D> _chromaticBurstNoise;
    private static Asset<Texture2D> _shineFlareNoise;
    private static Asset<Texture2D> _dendriticNoise;
    private static Asset<Texture2D> _turbulentNoise;
    private static Asset<Texture2D> _wavyBlotchNoise;
    private static Asset<Texture2D> _softCloudNoise;
    private static Asset<Texture2D> _softGasStrip;
    private static Asset<Texture2D> _softStripPremultiplied;
    private static Asset<Texture2D> _softBloomCircle;
    private static Asset<Texture2D> _softBloomCircleAdditive;
    private static Asset<Texture2D> _vowroseDiscOuter;
    private static Asset<Texture2D> _vowroseDiscInner;
    private static Asset<Texture2D> _tooltipMistStreak;
    private static Asset<Texture2D> _tooltipSparkle;
    private static Asset<Texture2D> _crtStaticNoise;
    private static Asset<Texture2D> _eldritchNoise;
    private static Asset<Texture2D> _fractalNoise;

    public static Texture2D PixelationNoise => GetTexture(ref _pixelationNoise, nameof(PixelationNoise));
    public static Texture2D MetaballEdgeNoise => GetTexture(ref _metaballEdgeNoise, nameof(MetaballEdgeNoise));
    public static Texture2D ChromaticBurstNoise => GetTexture(ref _chromaticBurstNoise, nameof(ChromaticBurstNoise));
    public static Texture2D ShineFlareNoise => GetTexture(ref _shineFlareNoise, nameof(ShineFlareNoise));
    public static Texture2D DendriticNoise => GetTexture(ref _dendriticNoise, nameof(DendriticNoise));
    public static Texture2D TurbulentNoise => GetTexture(ref _turbulentNoise, nameof(TurbulentNoise));
    public static Texture2D WavyBlotchNoise => GetTexture(ref _wavyBlotchNoise, nameof(WavyBlotchNoise));
    public static Texture2D SoftCloudNoise => GetTexture(ref _softCloudNoise, nameof(SoftCloudNoise));
    public static Texture2D SoftGasStrip => GetTexture(ref _softGasStrip, nameof(SoftGasStrip));
    public static Texture2D SoftStripPremultiplied => GetTexture(ref _softStripPremultiplied, nameof(SoftStripPremultiplied));
    public static Texture2D SoftBloomCircle => GetTexture(ref _softBloomCircle, nameof(SoftBloomCircle));
    public static Texture2D SoftBloomCircleAdditive => GetTexture(ref _softBloomCircleAdditive, nameof(SoftBloomCircleAdditive));
    public static Texture2D VowroseDiscOuter => GetTexture(ref _vowroseDiscOuter, nameof(VowroseDiscOuter));
    public static Texture2D VowroseDiscInner => GetTexture(ref _vowroseDiscInner, nameof(VowroseDiscInner));
    public static Texture2D TooltipMistStreak => GetTexture(ref _tooltipMistStreak, nameof(TooltipMistStreak));
    public static Texture2D TooltipSparkle => GetTexture(ref _tooltipSparkle, nameof(TooltipSparkle));
    public static Texture2D CrtStaticNoise => GetTexture(ref _crtStaticNoise, nameof(CrtStaticNoise));
    public static Texture2D EldritchNoise => GetTexture(ref _eldritchNoise, nameof(EldritchNoise));
    /// <summary>通用无缝分形杂色（RGB 灰度、A=255）：R=fBm / G=ridged fBm / B=turbulence，四方连续可平铺。</summary>
    public static Texture2D FractalNoise => GetTexture(ref _fractalNoise, nameof(FractalNoise));

    private static Texture2D GetTexture(ref Asset<Texture2D> asset, string name)
    {
        if (Main.dedServ)
            return null;

        // The first draw needs the real texture dimensions and channels.
        return (asset ??= ModContent.Request<Texture2D>(TexturePath + name, AssetRequestMode.ImmediateLoad)).Value;
    }

    public override void Unload()
    {
        _pixelationNoise = null;
        _metaballEdgeNoise = null;
        _chromaticBurstNoise = null;
        _shineFlareNoise = null;
        _dendriticNoise = null;
        _turbulentNoise = null;
        _wavyBlotchNoise = null;
        _softCloudNoise = null;
        _softGasStrip = null;
        _softStripPremultiplied = null;
        _softBloomCircle = null;
        _softBloomCircleAdditive = null;
        _vowroseDiscOuter = null;
        _vowroseDiscInner = null;
        _tooltipMistStreak = null;
        _tooltipSparkle = null;
        _crtStaticNoise = null;
        _eldritchNoise = null;
        _fractalNoise = null;
    }
}

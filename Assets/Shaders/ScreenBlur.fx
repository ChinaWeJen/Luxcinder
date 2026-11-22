// ScreenBlur.fx — 通用屏幕模糊（参考 WotG GaussianBlurShader 的 16-tap 结构）
// 作为 Terraria Filter 使用：s0 = 屏幕纹理，coords = 屏幕 UV。
// uIntensity  = 模糊半径（像素，由 UseIntensity 传入）
// uOpacity    = 模糊混合比例（0 = 原图，1 = 全模糊，由 UseOpacity 传入）
sampler uImage0 : register(s0);

float uIntensity;
float uOpacity;
float2 uScreenResolution;

float4 PixelShaderFunction(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float4 original = tex2D(uImage0, coords);

    float2 texel = 1.0 / max(uScreenResolution, float2(1.0, 1.0));
    float4 color = 0;

    // 16 taps：4 方向 × 4 距离
    for (int i = 0; i < 4; i++)
    {
        float o = uIntensity * (i + 1) * 0.25;
        color += tex2D(uImage0, coords + float2(o, 0.0) * texel);
        color += tex2D(uImage0, coords + float2(0.0, o) * texel);
        color += tex2D(uImage0, coords - float2(o, 0.0) * texel);
        color += tex2D(uImage0, coords - float2(0.0, o) * texel);
    }

    float4 blurred = color * 0.0625;
    return lerp(original, blurred, saturate(uOpacity));
}

technique Technique1
{
    pass ScreenBlurPass
    {
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

sampler FlowTexture : register(s0);
float2 FlowTextureSize;
float2 targetSize;
float uTime;
float4 uColor;
float uFadeoutLength;
float uFadeinLength;

float4 StandarFlowFunction(float2 coords : TEXCOORD0) : COLOR0
{
    float2 pixelPos = coords * targetSize;
    float2 bgUV = pixelPos / max(FlowTextureSize, float2(1, 1));
    bgUV.x += uTime * 0.01;
    float4 color = tex2D(FlowTexture, frac(bgUV)) * uColor;
    float fadeIn = smoothstep(0, max(uFadeinLength, 0.001), coords.x);
    float fadeOut = 1 - smoothstep(1 - max(uFadeoutLength, 0.001), 1, coords.x);
    // Fade radiance and coverage together, including under additive blending.
    return color * (fadeIn * fadeOut);
}

technique Technique1
{
    pass UCAStandardFlowPass
    {
        PixelShader = compile ps_2_0 StandarFlowFunction();
    }
}
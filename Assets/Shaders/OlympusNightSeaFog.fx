#include "WindowMist.fxh"

float4 uFogArea;
float4 uFogWorld;
float3 uFogFrame;

float4 NightSeaFog(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pixel = uFogArea.xy + uv * uFogArea.zw;
    float2 world = (pixel - uFogWorld.xy) * uFogWorld.zw;
    float height = -world.y;
    float time = uFogFrame.x;

    // Two wind speeds and separate heights keep the banks from moving as a slab.
    float farX = world.x - time * 7.7;
    float farBend = MistNoise(float2(farX * 0.0042, 5.69));
    float farY = height - 24.0 - farBend * 43.0;
    float farShape = MistNoise(float2(farX * 0.009, farY * 0.029 + 8.81));
    float farGaps = smoothstep(0.24, 0.78, 0.68 * farBend + 0.32 * farShape);
    float farBank = (1.0 - smoothstep(2.0, 66.0, abs(farY))) * farGaps;

    float nearX = world.x - time * 19.4;
    float curl = MistNoise(float2(nearX * 0.0071, height * 0.016 + 2.93));
    float fold = MistNoise(float2(nearX * 0.018 + curl * 0.67, height * 0.042 + 3.87));
    float nearY = height - 4.0 - 23.0 * curl - 12.0 * fold;
    float nearGaps = smoothstep(0.34, 0.86, 0.70 * curl + 0.30 * fold);
    float nearBank = (1.0 - smoothstep(1.4, 32.0 + 18.0 * curl, abs(nearY))) * nearGaps;

    float edge = smoothstep(0.0, 13.0, height) *
        (1.0 - smoothstep(uFogFrame.z * 0.56, uFogFrame.z, height));
    float farAlpha = farBank * 0.36;
    float nearAlpha = nearBank * 0.55;
    float3 farTint = float3(0.24, 0.31, 0.45);
    float3 nearTint = lerp(float3(0.29, 0.31, 0.44), float3(0.51, 0.53, 0.67), fold);
    float3 fog = farTint * farAlpha * (1.0 - nearAlpha) + nearTint * nearAlpha;
    return float4(fog, farAlpha + nearAlpha - farAlpha * nearAlpha) * (edge * uFogFrame.y);
}

technique OlympusNightSeaFog
{
    pass Fog { PixelShader = compile ps_3_0 NightSeaFog(); }
}

#include "WindowMist.fxh"

float4 uFogArea;
float4 uFogWorld;
float4 uFogFrame;
float2 uStormMap;
float3 uStormLight; // ray steps, lightning, depth below the waterline
static const float NightFogHeight = 176.0;
texture uStormProfile;
sampler StormProfile : register(s1) = sampler_state
{
    Texture = <uStormProfile>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uFogNoise;
sampler FogNoise : register(s2) = sampler_state
{
    Texture = <uFogNoise>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Wrap;
    AddressV = Wrap;
};

float4 NightSeaFog(float x, float height, float time)
{
    // Two wind speeds and separate heights keep the banks from moving as a slab.
    float farX = x - time * 7.7;
    float farBend = MistNoise(float2(farX * 0.0042, 5.69));
    float farY = height - 24.0 - farBend * 43.0;
    float farShape = MistNoise(float2(farX * 0.009, farY * 0.029 + 8.81));
    float farGaps = smoothstep(0.24, 0.78, 0.68 * farBend + 0.32 * farShape);
    float farBank = (1.0 - smoothstep(2.0, 66.0, abs(farY))) * farGaps;

    float nearX = x - time * 19.4;
    float curl = MistNoise(float2(nearX * 0.0071, height * 0.016 + 2.93));
    float fold = MistNoise(float2(nearX * 0.018 + curl * 0.67, height * 0.042 + 3.87));
    float nearY = height - 4.0 - 23.0 * curl - 12.0 * fold;
    float nearGaps = smoothstep(0.34, 0.86, 0.70 * curl + 0.30 * fold);
    float nearBank = (1.0 - smoothstep(1.4, 32.0 + 18.0 * curl, abs(nearY))) * nearGaps;

    float edge = smoothstep(0.0, 13.0, height) * (1.0 - smoothstep(NightFogHeight * 0.56, NightFogHeight, height));
    float farAlpha = farBank * 0.36;
    float nearAlpha = nearBank * 0.55;
    float3 farTint = float3(0.24, 0.31, 0.45);
    float3 nearTint = lerp(float3(0.29, 0.31, 0.44), float3(0.51, 0.53, 0.67), fold);
    float3 fog = farTint * farAlpha * (1.0 - nearAlpha) + nearTint * nearAlpha;
    return float4(fog, farAlpha + nearAlpha - farAlpha * nearAlpha) * (edge * uFogFrame.y);
}

float3 SeaNoise(float2 coord)
{
    float2 cell = floor(coord);
    float2 fraction = frac(coord);
    fraction = fraction * fraction * (3.0 - 2.0 * fraction);
    return tex2Dlod(FogNoise, float4((cell + fraction + 0.5) / 256.0, 0.0, 0.0)).rgb;
}

float4 StormSeaFog(float x, float height, float storm)
{
    float time = uFogFrame.x;
    float night = uFogFrame.z;
    float3 shadow = lerp(float3(0.16, 0.23, 0.28), float3(0.07, 0.12, 0.17), night);
    float3 silver = lerp(float3(0.47, 0.55, 0.60), float3(0.25, 0.35, 0.43), night);
    silver += float3(0.20, 0.23, 0.30) * uStormLight.y;
    float reach = 1.0 - smoothstep(235.0, uFogFrame.w, height);
    float water = smoothstep(-uStormLight.z, 13.0, height);
    float coverage = water * reach * lerp(0.59, 0.98, smoothstep(12.0, 115.0, height));
    float stepSize = 1.0 / uStormLight.x;
    float3 light = 0.0;
    float transmittance = 1.0;
    float2 flow = float2((x - time * 22.0) * 0.0086, height * 0.0116);

    // Two differently oriented noise planes form a 3D density field. Integrate
    // the foreground first so dense folds hide the banks behind them.
    [loop]
    for (int i = 0; i < (int)uStormLight.x; i++)
    {
        float depth = (i + 0.5) * stepSize;
        float2 p = flow + float2(-2.50, 1.47) * depth;
        float3 bank = SeaNoise(p + float2(17.4, 31.8));
        float2 turned = float2(p.x * 0.84 + p.y * 0.69, p.y * 1.25 - p.x * 0.48);
        float3 curl = SeaNoise(turned * 1.72 + float2(3.16, -2.14) * depth + float2(67.1, 22.5));
        float lobe = 0.77 * bank.r + 0.23 * curl.g;
        float billow = smoothstep(0.23, 0.73, lobe);
        float ceiling = lerp(135.0, 412.0, bank.r) - 52.0 * depth;
        float vertical = 1.0 - smoothstep(60.0, max(95.0, ceiling), height);
        float mass = (0.12 + 1.43 * billow) * vertical;
        float upper = SeaNoise(p + float2(17.06, 32.22)).r;
        float rim = saturate(0.38 + (bank.r - upper) * 1.85);
        float selfShadow = exp2(-2.2 * upper * vertical);
        float glow = saturate(0.08 + 0.66 * selfShadow + 0.39 * rim + 0.09 * curl.b);
        float absorb = 1.0 - exp2(-8.65 * mass * storm * stepSize);
        light += transmittance * absorb * lerp(shadow, silver, glow);
        transmittance *= 1.0 - absorb;
        if (transmittance < 0.024) break;
    }

    return float4(light, 1.0 - transmittance) * coverage;
}

float4 SeaFog(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pixel = uFogArea.xy + uv * uFogArea.zw;
    float2 world = (pixel - uFogWorld.xy) * uFogWorld.zw;
    float height = -world.y;
    float time = uFogFrame.x;
    float storm = tex2D(StormProfile, float2(world.x * uStormMap.x + uStormMap.y, 0.5)).r;
    float4 fog = 0.0;
    [branch]
    if (uFogFrame.y > 0.0 && height > 0.0 && height < NightFogHeight && storm < 1.0)
        fog = NightSeaFog(world.x, height, time);
    [branch]
    if (storm > 0.0 && height > -uStormLight.z && height < uFogFrame.w)
    {
        float4 volume = StormSeaFog(world.x, height, smoothstep(0.0, 1.0, storm));
        fog = volume + fog * ((1.0 - volume.a) * (1.0 - storm));
    }
    return fog;
}

technique OlympusNightSeaFog
{
    pass Fog { PixelShader = compile ps_3_0 SeaFog(); }
}

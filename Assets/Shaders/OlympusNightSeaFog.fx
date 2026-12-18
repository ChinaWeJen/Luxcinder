#include "WindowMist.fxh"
#include "OlympusLanternLight.fxh"

float4 uFogArea;
float4 uFogWorld;
float4 uFogFrame;
float2 uStormMap;
float2 uFogSceneSize;
float3 uStormLight; // ray steps, lightning, depth below the waterline
float4 uFogMotion; // wind travel, visibility from below, horizontal excursion, projected horizon
static const float NightFogHeight = 176.0;
sampler Scene : register(s0);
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
    farTint += (1.0 - farTint) * saturate(BoatLanternScatter(float2(x, -height), 86.0) * 0.77);
    nearTint += (1.0 - nearTint) * saturate(BoatLanternScatter(float2(x, -height), 22.0) * (1.11 + 0.65 * fold));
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

float4 OverFog(float4 front, float4 back)
{
    return front + back * (1.0 - front.a);
}

float4 DistantBank(float x, float height, float storm)
{
    float position = (x - uFogMotion.x * 0.39) * 0.0028;
    float2 p = float2(position, height * 0.0062);
    float3 bank = SeaNoise(p + float2(34.2, 19.4));
    float eddies = SeaNoise(p * 1.72 + bank.gb * 0.58 + 7.1).g;
    float ceiling = lerp(195.0, 392.0, bank.r);
    float upper = 1.0 - smoothstep(63.0, ceiling, height);
    float lower = smoothstep(-78.0, -14.0, height + (bank.b - 0.5) * 32.0);
    float mass = (0.29 + 0.70 * smoothstep(0.24, 0.77, 0.75 * bank.r + 0.25 * eddies)) * upper * lower;
    float alpha = (1.0 - exp2(-2.05 * mass * storm)) * uFogMotion.y;
    float3 tint = lerp(float3(0.37, 0.44, 0.49), float3(0.16, 0.23, 0.31), uFogFrame.z);
    tint *= 0.83 + 0.25 * eddies;
    tint += (1.0 - tint) * saturate(BoatLanternScatter(float2(x, -height), 112.0) * 0.64);
    return float4(tint * alpha, alpha);
}

float4 RollingBanks(float x, float height, float storm)
{
    float night = uFogFrame.z;
    float3 shadow = lerp(float3(0.21, 0.28, 0.33), float3(0.07, 0.12, 0.18), night);
    float3 silver = lerp(float3(0.55, 0.63, 0.67), float3(0.25, 0.34, 0.44), night);
    float vertical = (1.0 - smoothstep(48.0, 258.0, height)) *
        smoothstep(-63.0, 15.0, height);
    float stepSize = 1.0 / uStormLight.x;
    float3 light = 0.0;
    float transmittance = 1.0;
    float2 flow = float2((x - uFogMotion.x * 0.86) * 0.0074, height * 0.0136);
    float3 lamp = BoatLanternScatter(float2(x, -height), 32.0);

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
        float billow = smoothstep(0.27, 0.76, 0.71 * bank.r + 0.29 * curl.g);
        float center = lerp(12.0, 118.0, bank.b) - 37.0 * depth;
        float fold = 1.0 - smoothstep(5.0, lerp(57.0, 134.0, bank.r), abs(height - center));
        float mass = (0.10 + 1.13 * billow) * fold * vertical;
        float upper = SeaNoise(p + float2(17.06, 32.22)).r;
        float rim = saturate(0.38 + (bank.r - upper) * 1.85);
        float selfShadow = exp2(-2.25 * upper * vertical);
        float glow = saturate(0.07 + 0.55 * selfShadow + 0.43 * rim + 0.09 * curl.b);
        float absorb = 1.0 - exp2(-2.65 * mass * storm * stepSize);
        float3 lit = lerp(shadow, silver, glow) + float3(0.13, 0.17, 0.23) * (rim * uStormLight.y);
        lit += (1.0 - lit) * saturate(lamp * exp2(-depth * 1.50) * (0.55 + 0.42 * rim));
        light += transmittance * absorb * lit;
        transmittance *= 1.0 - absorb;
        if (transmittance < 0.024) break;
    }

    return float4(light, 1.0 - transmittance) * uFogMotion.y;
}

float4 WaveVeils(float x, float height, float waveTravel, float storm)
{
    float waveInfluence = 1.0 - smoothstep(10.0, 88.0, abs(height - 14.0));
    float travel = x - uFogMotion.x * 1.51 - waveTravel * waveInfluence;
    float time = uFogFrame.x;
    float3 swell = SeaNoise(float2(travel * 0.0074, height * 0.007 + 42.8));
    float3 streak = SeaNoise(float2(travel * 0.015 + swell.g * 0.62, height * 0.027 - time * 0.11));
    float breaks = smoothstep(0.24, 0.78, 0.62 * swell.r + 0.38 * streak.g);
    float sheetY = height - lerp(-10.0, 25.0, swell.b) + (streak.r - 0.5) * 20.0;
    float sheet = smoothstep(-62.0, -12.0, sheetY) *
        (1.0 - smoothstep(8.0, lerp(30.0, 67.0, swell.g), sheetY));

    // The trailing vapor breaks at different depths, then fades into the blue of the water.
    float lower = smoothstep(-uStormLight.z, lerp(-48.0, 0.0, swell.g), height);
    float skirt = smoothstep(-96.0, -14.0, height) *
        (1.0 - smoothstep(13.0, lerp(62.0, 96.0, swell.r), height));
    float mass = sheet * (0.12 + 1.18 * breaks) + skirt * (0.36 + 0.48 * swell.r);
    float alpha = (1.0 - exp2(-3.18 * storm * mass)) * lower * uFogMotion.y;
    float depth = 1.0 - smoothstep(-79.0, -1.0, height);
    float highlight = smoothstep(0.22, 0.78, 0.65 * streak.r + 0.35 * swell.g);
    float3 tint = lerp(float3(0.29, 0.38, 0.43), float3(0.48, 0.57, 0.61), highlight);
    tint = lerp(tint, float3(0.17, 0.31, 0.45), depth * 0.74);
    tint *= lerp(1.0, 0.54, uFogFrame.z);
    tint += float3(0.10, 0.15, 0.19) * (highlight * uStormLight.y * (1.0 - depth));
    tint += (1.0 - tint) * saturate(BoatLanternScatter(float2(x, -height), 16.0) *
        (0.66 + 0.91 * highlight) * exp2(min(0.0, height) * 0.046));
    return float4(tint * alpha, alpha);
}

float4 SeaFogAt(float2 pixel, bool behindPlayers)
{
    float2 world = (pixel - uFogWorld.xy) * uFogWorld.zw;
    float height = -world.y;
    [branch]
    if (uFogFrame.w <= 0.0 || height <= -uStormLight.z || height >= uFogFrame.w)
        return 0.0;

    float time = uFogFrame.x;
    float2 profile = tex2D(StormProfile, float2(world.x * uStormMap.x + uStormMap.y, 0.5)).rg;
    float storm = profile.r;
    float rain = smoothstep(0.0, 1.0, storm);
    float aboveSea = smoothstep(-20.0, 62.0, height);
    // Over the visible sea the sightline ends at the water, before crossing the full bank.
    float surface = uFogMotion.w > 0.0 ? 1.0 - smoothstep(32.0, uFogMotion.w, height) : 0.0;
    if (behindPlayers)
        return storm * uFogMotion.y > 0.0
            ? DistantBank(world.x, height, rain) * lerp(0.24, 1.0, aboveSea) * (1.0 - 0.78 * surface) : 0.0;

    float4 fog = 0.0;
    [branch]
    if (uFogFrame.y > 0.0 && height > 0.0 && height < NightFogHeight && storm < 1.0)
        fog = NightSeaFog(world.x, height, time) * (1.0 - storm);
    [branch]
    if (storm * uFogMotion.y > 0.0)
    {
        if (height > -63.0 && height < 258.0)
            fog = OverFog(RollingBanks(world.x, height, rain) * lerp(0.42, 1.0, aboveSea) * (1.0 - 0.63 * surface), fog);
        if (height < 103.0)
        {
            float waveTravel = (2.0 * profile.g - 1.0) * uFogMotion.z;
            fog = OverFog(WaveVeils(world.x, height, waveTravel, rain) * lerp(0.78, 0.88, aboveSea) * (1.0 - 0.65 * surface), fog);
        }
    }
    return fog;
}

float4 SeaFog(float2 uv : TEXCOORD0) : COLOR0
{
    return SeaFogAt(uFogArea.xy + uv * uFogArea.zw, false);
}

float4 BackgroundSeaFog(float2 uv : TEXCOORD0) : COLOR0
{
    return SeaFogAt(uFogArea.xy + uv * uFogArea.zw, true);
}

float4 CompositeSeaFog(float2 uv : TEXCOORD0) : COLOR0
{
    float4 scene = tex2D(Scene, uv);
    float4 fog = SeaFogAt(uv * uFogSceneSize, false);
    return float4(fog.rgb + scene.rgb * (1.0 - fog.a), scene.a);
}

technique OlympusNightSeaFog
{
    pass Fog { PixelShader = compile ps_3_0 SeaFog(); }
}

technique OlympusDistantSeaFog
{
    pass Background { PixelShader = compile ps_3_0 BackgroundSeaFog(); }
}

technique OlympusSeaFogComposite
{
    pass Composite { PixelShader = compile ps_3_0 CompositeSeaFog(); }
}

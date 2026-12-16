#include "WindowMist.fxh"

// x: seconds, y: direction, z: curtain progress, w: direction of the curtain
float4 uVoyage;
float2 uScreen;
float uHorizon;
float uFogOnly;

float Ridge(float x)
{
    float broad = MistNoise(float2(x * 2.5, 8.3));
    return broad * 0.096 + MistNoise(float2(x * 8.6, 5.2)) * 0.032;
}

float4 VoyageMist(float2 uv : TEXCOORD0) : COLOR0
{
    float t = uVoyage.x;
    float direction = uVoyage.y;
    float cover = uVoyage.z;
    float aspect = uScreen.x / uScreen.y;
    // The leading edge crosses with the voyage heading, and keeps crossing
    // in that direction when the trailing edge uncovers the destination.
    float travelX = direction * (uv.x - 0.5);
    float x = (uv.x - 0.5) * aspect;
    float y = uv.y;
    float2 p = float2(x - direction * t * 0.082, y);
    float2 eddies = float2(
        MistNoise(p * float2(2.3, 3.0) + float2(4.4, 7.1)),
        MistNoise(p * float2(3.1, 3.8) - float2(3.6, t * 0.027)));
    float2 curl = p + (eddies - 0.5) * float2(0.34, 0.28);
    float billow = MistNoise(curl * float2(3.2, 5.8) + float2(9.2, 1.7));
    float weave = MistNoise(curl * float2(7.4, 15.3) - float2(direction * t * 0.28, t * 0.061));
    float fine = MistNoise(curl * float2(15.1, 26.3) - float2(direction * t * 0.49, 8.3));
    float density = billow * 0.61 + weave * 0.28 + fine * 0.11;

    if (uFogOnly > 0.5)
    {
        float wideFold = MistNoise(float2(x * 2.0 - t * 0.045, y * 3.2 + 4.7));
        float vapor = MistNoise(float2(x * 6.6 + t * 0.11, y * 8.4 - t * 0.035));
        float cloud = saturate(density * 0.62 + wideFold * 0.25 + vapor * 0.13);
        float3 deepFog = float3(0.105, 0.205, 0.247);
        float3 rollingFog = float3(0.345, 0.493, 0.520);
        float3 silverFog = float3(0.643, 0.714, 0.694);
        float3 fog = lerp(deepFog, rollingFog, smoothstep(0.20, 0.78, cloud));
        fog = lerp(fog, silverFog, smoothstep(0.73, 0.98, cloud) * 0.34);
        float grain = Hash(floor(uv * uScreen));
        fog += (grain - 0.5) * 0.008;
        return float4(fog, 1.0);
    }

    float horizon = uHorizon;
    float d = y - horizon;
    float dusk = step(direction, 0.0);
    float3 slate = float3(0.065, 0.135, 0.193);
    float3 teal = float3(0.203, 0.388, 0.420);
    float3 warm = lerp(float3(0.840, 0.800, 0.638), float3(0.673, 0.766, 0.763), dusk);
    float glow = exp(-abs(d) * 5.4) * exp(-abs(x + direction * 0.24) * 0.75);
    float3 sky = lerp(slate, teal, saturate(y * 1.65 + density * 0.14));
    sky = lerp(sky, warm, glow * 0.58);

    float ridgeX = x - direction * t * 0.025 + 11.2;
    float ridge = Ridge(ridgeX);
    float island = smoothstep(horizon - ridge - 0.006, horizon - ridge + 0.002, y);
    float crest = Ridge(ridgeX + 2.81) * 0.77;
    float closeIsland = smoothstep(horizon - crest - 0.003, horizon - crest + 0.002, y);
    sky = lerp(sky, float3(0.205, 0.351, 0.388), island * (0.28 + 0.16 * density));
    sky = lerp(sky, float3(0.097, 0.216, 0.270), closeIsland * 0.35);

    float seaDepth = saturate(d * 2.15);
    // Perspective stretches the wind ripples toward the foreground.
    float2 water = float2((x - direction * t * 0.035) * 0.54, 1.0 / (0.125 + seaDepth));
    float flow = MistNoise(water * float2(9.6, 2.4) + float2(-direction * t * 0.23, t * 0.20));
    float ripple = MistNoise(water * float2(15.0, 7.3) + float2(t * 0.1, flow * 0.65));
    float sheen = smoothstep(0.51, 0.86, ripple * 0.73 + flow * 0.27);
    float3 sea = lerp(float3(0.151, 0.299, 0.348), float3(0.045, 0.111, 0.159), seaDepth);
    sea = lerp(sea, warm, sheen * glow * 0.38 + sheen * 0.049);
    float3 scene = lerp(sky, sea, smoothstep(-0.003, 0.005, d));

    float distantVapor = exp(-abs(d + (weave - 0.5) * 0.094) * 9.1);
    float pockets = smoothstep(0.25, 0.82, density);
    float surfaceVapor = exp(-abs(d - 0.169 + (billow - 0.5) * 0.212) * 7.3);
    float vapour = distantVapor * (0.31 + pockets * 0.26) + surfaceVapor * pockets * 0.39;
    float3 mist = lerp(float3(0.268, 0.453, 0.494), warm, glow * 0.67 + pockets * 0.31);
    scene = lerp(scene, mist, saturate(vapour));

    float tendril = (density - 0.5) * 0.53 + (eddies.x - 0.5) * 0.15;
    float front = travelX * uVoyage.w * 0.51 + (0.60 - y) * 0.39 + tendril;
    float veil = lerp(smoothstep(0.0, 0.29, cover * 1.71 - 0.61 - front), 1.0, smoothstep(0.90, 1.0, cover));
    // Exact endpoints are part of the handoff contract: there is no residual
    // alpha at clear and no source-world pixel at full coverage.
    float alpha = veil * smoothstep(0.0, 0.16, cover);
    float rim = 4.0 * veil * (1.0 - veil) * (0.45 + density * 0.55);
    scene = lerp(scene, mist, rim * 0.53);
    float grain = Hash(floor(uv * uScreen));
    scene += (grain - 0.5) * 0.010;
    return float4(scene * alpha, alpha);
}

technique OlympusVoyageMist
{
    pass DrawMist { PixelShader = compile ps_3_0 VoyageMist(); }
}

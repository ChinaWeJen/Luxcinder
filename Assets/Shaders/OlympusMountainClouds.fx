#include "WindowMist.fxh"

// The view maps screen UVs back into world space after camera zoom.
float4 uViewX;
float4 uViewY;
// x: wind time, y: outdoor exposure, z: profile half texel, w: summit clearance
float4 uCloud;
// x: lowest elevation, y: lower feather, z: upper feather
float3 uBand;
// xy: player screen position, z: clear radius, w: immersion
float4 uSight;
float2 uViewport;
float3 uShadow;
float3 uLight;
texture uSurfaceProfile;
sampler SurfaceProfile : register(s1) = sampler_state
{
    Texture = <uSurfaceProfile>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float4 MountainClouds(float2 uv : TEXCOORD0) : COLOR0
{
    float3 screen = float3(1.0, uv);
    float x = dot(screen, uViewX.xyz);
    float elevation = dot(screen, uViewY.xyz);
    float edgeDistance = min(x, 1.0 - x);
    [branch]
    if (elevation <= uBand.x || elevation >= uCloud.w || edgeDistance <= 0.0)
        return 0;

    float2 bounds = tex2D(SurfaceProfile, float2(lerp(uCloud.z, 1.0 - uCloud.z, x), 0.5)).rg * uCloud.w;
    float bottom = bounds.x;
    float top = bounds.y;
    [branch]
    if (elevation <= bottom || elevation >= top)
        return 0;

    float wind = uCloud.x;
    float2 air = float2(x * 25.0 - wind * 0.065, elevation * 13.0);
    float curl = MistNoise(air * float2(0.32, 0.41) + float2(1.4, 6.8));
    float lift = MistNoise(float2(air.x * 0.24, 3.6));
    float rim = MistNoise(float2(air.x * 1.12 + curl * 1.6, 2.4));
    float topErosion = lerp(0.078, 0.014, smoothstep(0.96, 1.025, top)) *
        smoothstep(0.17, 0.78, rim * 0.63 + lift * 0.37);
    float ceiling = 1.0 - smoothstep(top - topErosion - uBand.z, top - topErosion, elevation);
    float floorRoughness = smoothstep(0.22, 0.80, curl * 0.63 + rim * 0.37) * 0.085;
    float envelope = smoothstep(bottom + floorRoughness, bottom + floorRoughness + uBand.y, elevation) * ceiling;
    float edge = smoothstep(0.0, uViewX.w * lerp(0.68, 1.6, curl), edgeDistance);
    float displaced = elevation + (lift - 0.5) * 0.13 + (curl - 0.5) * 0.05;
    float skirt = 1.0 - smoothstep(bottom + 0.035, bottom + 0.14, displaced);
    float2 flow = air + float2(curl * 1.24, 2.5 * (lift - 0.5) + curl * 1.14);
    float billows = MistNoise(flow * float2(0.62, 1.07));
    float folds = MistNoise(flow * float2(1.30, 2.12) - float2(wind * 0.10, wind * 0.013));
    float wisps = MistNoise(flow * float2(2.8, 4.3) - float2(wind * 0.19, 5.1));
    float body = smoothstep(0.24, 0.77, billows * 0.65 + folds * 0.26 + wisps * 0.09);
    float sheet = pow(saturate(folds * 0.61 + wisps * 0.39), 3.0);
    float filament = MistNoise(float2(x * 108.0 - wind * 0.64, elevation * 88.0 + curl * 2.4));
    float depth = 0.88 + body * 2.35 +
        (1.0 + skirt) * smoothstep(0.26, 0.78, filament) * sheet * 0.92;
    float litBillows = MistNoise((flow + float2(-0.23, 0.30)) * float2(0.62, 1.07));
    float contour = (billows - litBillows) * 1.78 + (folds - 0.5) * 0.48;
    float scatter = saturate(0.44 + (displaced - (bottom + top) * 0.5) * 0.92 +
        contour + body * 0.34);
    float highlight = smoothstep(0.44, 0.94, contour + body * .43);
    float3 illuminatedCloud = lerp(uLight, float3(0.93, 0.95, 0.96), highlight * 0.58);
    float3 shadedCloud = lerp(uShadow, float3(0.17, 0.21, 0.27), (1.0 - scatter) * 0.35);
    float3 cloud = lerp(shadedCloud, illuminatedCloud, scatter);
    float distanceToPlayer = length(uv * uViewport - uSight.xy) / uSight.z;
    float nearPlayer = 1.0 - smoothstep(0.72, 1.28, distanceToPlayer);
    float alpha = (1.0 - exp2(-depth * 1.85)) * envelope * edge * uCloud.y * 0.94;
    alpha *= 1.0 - nearPlayer * uSight.w * 0.79;
    return float4(cloud * alpha, alpha);
}

float4 CloudVision(float2 uv : TEXCOORD0) : COLOR0
{
    float2 offset = (uv * uViewport - uSight.xy) / uSight.z;
    float distance = length(offset);
    float edge = smoothstep(0.77, 1.20, distance);
    float alpha = edge * uSight.w * 0.985;
    return float4(float3(0.008, 0.013, 0.022) * alpha, alpha);
}

technique OlympusMountainClouds
{
    pass DrawClouds { PixelShader = compile ps_3_0 MountainClouds(); }
}

technique OlympusCloudVision
{
    pass DrawVision { PixelShader = compile ps_3_0 CloudVision(); }
}

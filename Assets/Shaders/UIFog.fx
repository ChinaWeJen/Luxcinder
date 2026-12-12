#include "WindowMist.fxh"

float2 uFlow;
float2 uFeather;
float3 uShade;
float3 uMist;
float uOpacity;
float uDepth;
float4 uScrollGeometry;
float2 uScrollMotion;

float4 FogPS(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = uv * float2(4.7, 3.5);
    float curl = MistNoise(p * 0.70 + uFlow * float2(2.2, -0.8) + 3.7);
    float2 stream = p + float2((curl - 0.5) * 0.66, (curl - 0.5) * 1.42);
    float bank = MistNoise(stream - uFlow * float2(3.1, 1.3));
    float fold = MistNoise(stream * float2(1.8, 2.25) + uFlow * float2(3.8, -2.6) + 9.4);
    float fiber = MistNoise(stream * float2(2.4, 4.4) - uFlow * float2(4.8, 2.9) - 7.2);
    float clouds = bank * 0.57 + fold * 0.30 + fiber * 0.13;
    float veil = smoothstep(0.19, 0.82, clouds);

    // Noise breaks up the wisps while the feather guarantees a transparent quad boundary.
    float2 edge = min(uv, 1.0 - uv);
    float2 feather = smoothstep(0.0, uFeather * (1.18 - clouds * 0.58), edge);
    float2 centered = (uv - 0.5) * float2(2.0, 2.0);
    float wisps = exp(-dot(centered, centered * float2(1.1, 2.45)));
    float footprint = feather.x * feather.y * lerp(wisps, 1.0, uDepth);
    float coverage = lerp(0.15 + veil * 0.42, 0.69 + veil * 0.17, uDepth);
    float3 color = lerp(uShade, uMist, lerp(0.10 + veil * 0.60, 0.04 + veil * 0.25, uDepth));
    float alpha = footprint * coverage * uOpacity;
    return float4(color * alpha, alpha);
}

float4 ScrollbarPS(float2 uv : TEXCOORD0) : COLOR0
{
    float x = (uv.x - 0.5) * uScrollGeometry.x;
    float y = uv.y * uScrollGeometry.y;
    float time = uScrollMotion.x;
    float ends = smoothstep(0.0, 11.0, min(y, uScrollGeometry.y - y));
    float grain = MistNoise(float2(x * 1.45 + 6.2, y * 0.074 + time * 0.25));
    float drift = x + (grain - 0.5) * 0.46;
    float envelope = 1.0 - smoothstep(1.05, 1.9, abs(x));
    float fringe = exp(-drift * drift * 0.9) * (0.035 + 0.13 * grain) * envelope;
    float fill = (1.0 - smoothstep(0.16, 1.20, abs(x))) * 0.30;
    float4 track = float4(float3(0.051, 0.061, 0.084) * fill, fill);
    float4 vapor = float4(float3(0.55, 0.62, 0.74) * fringe, fringe);
    track = (vapor + track * (1.0 - fringe)) * ends;

    float thumbY = (y - uScrollGeometry.z) / uScrollGeometry.w;
    float2 p = float2(drift * 0.72, thumbY * 0.90);
    float radius = length(p);
    float angle = atan2(p.y, p.x + 0.0001);
    float spin = 0.5 + 0.5 * cos(2.0 * angle - radius * 6.6 - time * 1.7);
    float curl = lerp(0.45, spin, smoothstep(0.12, 0.48, radius));
    float shape = (1.0 - smoothstep(0.12, 1.0, radius)) * envelope;
    float alpha = shape * (0.21 + grain * 0.16 + curl * 0.16) * uScrollMotion.y;
    float3 mist = lerp(float3(0.51, 0.59, 0.72), float3(0.75, 0.79, 0.85), grain);
    float4 thumb = float4(mist * alpha, alpha);
    return thumb + track * (1.0 - alpha);
}

technique UIFog
{
    pass DrawFog { PixelShader = compile ps_3_0 FogPS(); }
}

technique UIFogScrollbar
{
    pass DrawScrollbar { PixelShader = compile ps_3_0 ScrollbarPS(); }
}

#include "WindowMist.fxh"

float2 uFlow;
float2 uContentSize;
float2 uPadding;
float3 uShade;
float3 uMist;
float uOpacity;
float uDepth;
float4 uScrollGeometry;
float2 uScrollMotion;

float4 FogPS(float2 uv : TEXCOORD0) : COLOR0
{
    float2 pos = (uv - 0.5) * (uContentSize + 2.0 * uPadding);
    float2 halfSize = uContentSize * 0.5;
    float2 core = pos / (halfSize + uPadding * float2(0.74, 0.66));
    float2 coreSq = core * core;
    float coreCoverage = 1.0 - smoothstep(0.18, 1.18, dot(coreSq, coreSq));
    // The dense panel core absorbs more background light under the text.
    float panelCore = uDepth * coreCoverage * coreCoverage;
    float backing = coreCoverage * (lerp(0.30, 0.71, uDepth) + panelCore * 0.19);
    float3 backingColor = uShade * (1.0 - panelCore * 0.20);

    float scale = lerp(1.0, clamp(uContentSize.y / 300.0, 0.74, 1.55), uDepth);
    float2 p = pos / scale;
    float billow = MistNoise(p * float2(0.006, 0.012) + uFlow * 1.25 + float2(8.3, 2.7));
    float2 stream = float2(p.x + p.y * 0.18, p.y - p.x * 0.13 + (billow - 0.5) * 56.0);
    float folds = MistNoise(stream * float2(0.013, 0.043) - uFlow * float2(2.1, 1.4) + 17.4);
    float fibers = MistNoise((stream + float2(folds * 16.0, folds * 8.0)) * float2(0.023, 0.086)
        + uFlow * float2(3.3, -1.6) - 6.2);

    float2 reach = pos / (halfSize + uPadding * float2(0.78, 0.76));
    reach += float2(billow - 0.5, folds - 0.5) * float2(0.19, 0.24);
    float halo = 1.0 - smoothstep(0.15, 1.25, dot(reach, reach));
    float clouds = smoothstep(0.19, 0.84, billow * 0.58 + folds * 0.42);
    float ribbons = smoothstep(0.44, 0.88, folds * 0.67 + fibers * 0.33);
    float mist = halo * (clouds * lerp(0.30, 0.36, uDepth) + ribbons * 0.14);
    float mistLight = (0.15 + clouds * 0.24 + ribbons * 0.17) * (1.0 - panelCore * 0.54);
    float3 vapor = lerp(uShade, uMist, mistLight);

    // Leave the mesh edge clear even where a flowing layer reaches its full extent.
    float2 margin = (halfSize + uPadding - abs(pos)) / uPadding;
    float fade = smoothstep(0.02, 0.45, min(margin.x, margin.y));
    float shade = backing * (1.0 - mist);
    return float4(backingColor * shade + vapor * mist, shade + mist) * (fade * uOpacity);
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

// MainMenuLuxSRHypercube.fx - LuxSR-enabled badge hypercube (AE-style baked layered art).
// Baked by Tools/Art/GenerateLuxSRBadgeBakedMaps.ps1 into Content/Menu/LuxSRBadge:
//   uBed     (s1): per-frame facet glass body      (R=shade, A=coverage)
//   uStrokes (s2): per-frame crisp edges/nodes     (R=depth, G=node, B=strand, A=coverage)
//   uFlow    (s3): per-frame edge travel time      (RG=16-bit path time, B=strand, A=edge mask)
//   uGlow    (s4): per-frame halo/core bloom       (R=near, G=wide, B=core)
//   uNoise   (s5): FractalNoise for slow shimmer
// Atlas: 12x10 cells, 64px cell, 120 frames, 20s seamless loop.
// Contract: uTime / uPulse / uOpacity / uAccent / uHighlight / uDeep (+ uBed/uStrokes/uFlow/uGlow/uNoise).
// Pixel-shader only, drawn through SpriteBatch so the sprite vertex shader handles placement/UI scale.
// Output is premultiplied alpha for AlphaBlend; no bare additive clipping.
sampler Source : register(s0);

texture uBed;
sampler Bed : register(s1) = sampler_state
{
    Texture = <uBed>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uStrokes;
sampler Strokes : register(s2) = sampler_state
{
    Texture = <uStrokes>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uFlow;
sampler Flow : register(s3) = sampler_state
{
    Texture = <uFlow>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uGlow;
sampler Glow : register(s4) = sampler_state
{
    Texture = <uGlow>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uNoise;
sampler Noise : register(s5) = sampler_state
{
    Texture = <uNoise>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Wrap;
    AddressV = Wrap;
};

float uTime;
float uPulse;
float uOpacity;
float3 uAccent;
float3 uHighlight;
float3 uDeep;

float3 ScreenAdd(float3 acc, float3 color, float amount)
{
    return acc + (1.0 - acc) * color * saturate(amount);
}

float4 SampleFrame(sampler map, float2 uv, float frame)
{
    float row = floor(frame / 12.0);
    float col = frame - row * 12.0;
    // Keep bilinear taps inside the cell centres so adjacent frames never bleed.
    float2 local = clamp(uv, 0.5 / 64.0, 1.0 - 0.5 / 64.0);
    float2 atlasUv = (float2(col, row) + local) / float2(12.0, 10.0);
    return tex2Dlod(map, float4(atlasUv, 0.0, 0.0));
}

float4 PS_Main(float2 uv : TEXCOORD0) : COLOR0
{
    float fpos = frac(uTime / 20.0) * 120.0;
    float f0 = floor(fpos);
    float f1 = f0 + 1.0;
    if (f0 > 118.5)
        f1 = 0.0;
    float mixF = fpos - f0;
    float pulse = saturate(uPulse);

    float4 bed = lerp(SampleFrame(Bed, uv, f0), SampleFrame(Bed, uv, f1), mixF);
    float4 stroke = lerp(SampleFrame(Strokes, uv, f0), SampleFrame(Strokes, uv, f1), mixF);
    float4 glow = lerp(SampleFrame(Glow, uv, f0), SampleFrame(Glow, uv, f1), mixF);

    float4 flowA = SampleFrame(Flow, uv, f0);
    float4 flowB = SampleFrame(Flow, uv, f1);
    float pathA = dot(flowA.rg, float2(65280.0, 255.0)) / 65535.0;
    float pathB = dot(flowB.rg, float2(65280.0, 255.0)) / 65535.0;
    float path = lerp(pathA, pathB, mixF);
    float strand = lerp(flowA.b, flowB.b, mixF);
    float flowMask = lerp(flowA.a, flowB.a, mixF);

    float n1 = tex2Dlod(Noise, float4(uv.x * 0.70 + uTime * 0.017, uv.y * 0.70 - uTime * 0.011, 0.0, 0.0)).r;
    float n2 = tex2Dlod(Noise, float4(uv.x * 0.33 - uTime * 0.009 + 0.37, uv.y * 0.33 + uTime * 0.013, 0.0, 0.0)).g;
    float shimmer = 0.86 + 0.14 * n1;

    float3 light = float3(0.0, 0.0, 0.0);

    // Facet glass body.
    float3 bedTint = lerp(uDeep * 0.85, uAccent, 0.55 + 0.20 * bed.r);
    light = ScreenAdd(light, bedTint, bed.a * 0.48);

    // Halo layers.
    float3 wideTint = lerp(uAccent, uDeep, 0.28);
    light = ScreenAdd(light, wideTint, glow.g * (0.34 + 0.10 * pulse) * shimmer);
    float3 nearTint = lerp(uAccent, uHighlight, 0.42 + 0.18 * pulse);
    light = ScreenAdd(light, nearTint, glow.r * (0.56 + 0.12 * pulse));
    light = ScreenAdd(light, lerp(uAccent, uHighlight, 0.75), glow.b * (0.22 + 0.06 * pulse));

    // Energy packets travelling along the baked 16-bit edge paths.
    float p1 = frac(path - uTime * 0.52 + strand * 0.37);
    float p2 = frac(path - uTime * 0.31 + strand * 0.71 + 0.5);
    float packet1 = pow(saturate(sin(p1 * 3.14159265)), 7.0);
    float packet2 = pow(saturate(sin(p2 * 3.14159265)), 11.0);
    float packet = flowMask * (packet1 + 0.45 * packet2) * (0.78 + 0.22 * n2) * (0.82 + 0.18 * pulse);
    light = ScreenAdd(light, lerp(uAccent, uHighlight, 0.65), packet * 0.62);

    // Crisp edges and vertex nodes.
    float depth = stroke.r;
    float node = stroke.g;
    float cover = stroke.a;
    float3 deepLine = lerp(uDeep, uAccent, 0.80);
    float3 lineTint = lerp(uAccent, uHighlight, saturate(0.20 + 0.65 * depth));
    float3 lineColor = lerp(deepLine, lineTint, saturate(0.25 + 0.85 * depth));
    light = ScreenAdd(light, lineColor, cover * (0.42 + 0.58 * depth + 0.30 * node));
    light = ScreenAdd(light, uHighlight, cover * node * (0.30 + 0.25 * pulse));
    light = ScreenAdd(light, uHighlight, cover * packet * 0.75);

    float energy = saturate(max(light.r, max(light.g, light.b)));
    float alpha = saturate(energy * 1.30 + 0.06 * glow.b) * uOpacity;
    return float4(saturate(light) * alpha, alpha);
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_Main();
    }
}

sampler TextureSampler : register(s0);
sampler uNoise : register(s1);
float4x4 MatrixTransform;
float uProgress;
float uReveal;
float uGrid;
float uTime;
float4 uColor;
float4 uBounds;
float4 uTileRange;
float4 uTile;
float uFinish;
float uFlash;
float uFadeToReal;
float uMode;
float uQuality;

struct VS_INPUT {
    float4 color : COLOR0;
    float3 position : POSITION;
    float2 texCoord : TEXCOORD0;
};

struct PS_INPUT {
    float4 position : POSITION;
    float4 color : COLOR0;
    float2 texCoord0 : TEXCOORD0;
};

PS_INPUT VS_Main(VS_INPUT input) {
    PS_INPUT output;
    output.position = mul(float4(input.position, 1.0f), MatrixTransform);
    output.color = input.color;
    output.texCoord0 = input.texCoord;
    return output;
}

float hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float4 MainPS(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float4 tex = tex2D(TextureSampler, uv);
    float texVis = smoothstep(0.02, 0.22, tex.a);

    float2 cellUV = (uv - uTile.xy) / uTile.zw;
    float localY = lerp(uTileRange.x, uTileRange.y, cellUV.y);
    float localX = lerp(uTileRange.z, uTileRange.w, cellUV.x);

    float2 chunk = floor(float2(localX * 32.0, localY * 32.0));
    float n = hash21(chunk + floor(uTime * 0.3) * 7.0);
    float kept = 1.0 - smoothstep(0.08, 0.92, uProgress + (n - 0.5) * 0.45);
    float4 res = tex;
    res.rgb *= lerp(1.0, 0.4, uProgress);
    res.a = tex.a * saturate(kept * texVis);

    float front = 1.0 - uProgress;
    float buildFront = 1.0 - uReveal;
    float deltaY = localY - buildFront;

    float edgeZone = saturate(1.0 - abs(deltaY) * 22.0);
    float tearN = hash21(float2(floor(localX * 56.0), floor(uTime * 8.0)));
    float tear = (tearN - 0.5) * 0.035 * edgeZone * uQuality;

    float edgeF = deltaY - tear;
    float reveal = smoothstep(0.0, 0.35, edgeF);

    float fn = hash21(float2(localX * 6.0 + uTime * 0.6, localY * 6.0 - uTime * 0.25));
    float flow = lerp(1.0, 0.82 + 0.35 * smoothstep(0.2, 0.9, fn), uQuality);

    float tvScanY = floor(localY * 24.0) * (1.0 / 24.0);
    float tvN = tex2D(uNoise, float2(localX * 6.0, tvScanY + uTime * 0.6)).g;
    float tvDrift = (tex2D(uNoise, float2(uTime * 0.18, 0.37)).r - 0.5) * 0.03;
    float bandShift = ((tvN - 0.5) * 0.05 + tvDrift) * uQuality;
    float d = abs(deltaY - bandShift);
    float coreLine = exp(-d * 110.0);
    float glow = exp(-d * 28.0);

    float scanMul = lerp(1.0, 0.7 + 0.3 * smoothstep(0.02, 0.25, abs(frac(localY * 36.0 + uTime * 1.5) - 0.5)), uQuality);
    float band = (coreLine * 1.8 + glow * 0.6) * (0.6 + 0.4 * flow) * scanMul;
    band *= texVis;

    float regionW = 1.0 / max(uTileRange.w - uTileRange.z, 1e-4);
    float regionH = 1.0 / max(uTileRange.y - uTileRange.x, 1e-4);
    float colEdgeTiles = min(uTileRange.z, 1.0 - uTileRange.w) * regionW;
    float topTiles = (1.0 - localY) * regionH;
    float bandEdge = smoothstep(0.0, 1.5, colEdgeTiles) * smoothstep(0.0, 1.5, topTiles);
    band *= bandEdge;

    float outAlpha = tex.a * reveal;

    outAlpha = max(outAlpha, saturate(band * reveal * 0.9));
    float3 outRGB = tex.rgb * reveal;

    outRGB += uColor.rgb * glow * reveal * (1.0 - reveal) * 0.8 * texVis;
    outRGB += uColor.rgb * band;

    float gx = min(cellUV.x, 1.0 - cellUV.x);
    float gy = min(cellUV.y, 1.0 - cellUV.y);
    float gridMask = 1.0 - smoothstep(0.0, 0.25, gx) * smoothstep(0.0, 0.25, gy);
    outRGB += uColor.rgb * gridMask * uGrid * reveal * texVis * 0.3;

    float finishOn = saturate(uFinish * 1000.0);
    float dist  = abs(localX - 0.5);
    float waveFront = uFinish * 0.52;
    float wave  = saturate(1.0 - abs(dist - front) * 30.0);
    float fade  = 1.0 - smoothstep(0.45, 1.0, uFinish);
    outRGB += uColor.rgb * wave * fade * texVis * 0.7 * finishOn;

    float flashOn = saturate(uFlash * 1000.0);
    float2 px = float2(uTile.z / 16.0, 0.0);
    float2 py = float2(0.0, uTile.w / 16.0);
    float aL = tex2D(TextureSampler, uv - px).a;
    float aR = tex2D(TextureSampler, uv + px).a;
    float aU = tex2D(TextureSampler, uv - py).a;
    float aD = tex2D(TextureSampler, uv + py).a;
    float nMin = min(min(aL, aR), min(aU, aD));
    float edge = texVis * smoothstep(0.12, 0.55, saturate(1.0 - nMin * 4.0));
    outRGB += uColor.rgb * edge * uFlash * 1.5 * flashOn;

    float crumbleMix = saturate(uMode * 1000.0);
    float fadeToReal = 1.0 - uFadeToReal;
    float3 finalRGB = lerp(outRGB, res.rgb, crumbleMix) * fadeToReal;
    float finalAlpha = lerp(outAlpha, res.a, crumbleMix) * fadeToReal;
    return float4(finalRGB, finalAlpha);
}

technique StrangeConstructionPass
{
    pass
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 MainPS();
    }
}
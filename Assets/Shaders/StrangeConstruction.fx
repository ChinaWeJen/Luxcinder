sampler TextureSampler : register(s0);
float uProgress;
float uTime;
float4 uColor;
float4 uBounds;
float2 uTileRange;
float uFinish;

float hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float4 MainPS(float2 uv : TEXCOORD0, float4 color : COLOR0) : COLOR0
{
    float localY = lerp(uTileRange.x, uTileRange.y, uv.y);
    float edge = smoothstep(uProgress - 0.08, uProgress + 0.015, localY);
    float alpha = saturate(1.0 - edge);

    float scanLine = exp(-abs(localY - uProgress) * 85.0);
    float glow = exp(-abs(localY - uProgress) * 18.0);
    float flow = 1.0;
    float4 result = color;
    result.rgb = lerp(result.rgb, result.rgb + uColor.rgb * (glow * 0.55 + scanLine * 1.8) * flow, saturate(glow));
    // 完成波：从建筑中心向左右同时推进，中心初始亮、随后形成双侧柔和光带。
    float sideDistance = abs(uv.x - 0.5) * 2.0;
    float waveRadius = saturate(uFinish) * 1.08;
    float waveLine = saturate(1.0 - abs(sideDistance - waveRadius) * 18.0);
    float completionPulse = waveLine * flow;
    result.rgb += uColor.rgb * completionPulse;
    result.a *= alpha;
    return result;
}

technique StrangeConstructionPass
{
    pass
    {
        PixelShader = compile ps_4_0_level_9_1 MainPS();
    }
}

// 血肉祭牙 · 血刃（2026-11-21）
// SpriteBatch 像素着色器：s0 = 月牙贴图，s1 = SoftNoise
sampler s0 : register(s0);
sampler uNoise : register(s1);

float uTime;

float4 PS_Main(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    // 两层噪声：低频血纹 + 高频火星
    float2 n1 = tex2D(uNoise, float2(uv.x * 2.2 - uTime * 0.9, uv.y + uTime * 0.08)).rg;
    float2 n2 = tex2D(uNoise, float2(uv.x * 6.0 - uTime * 2.7, uv.y * 1.4)).rg;

    // 轻微 UV 扭曲，让月牙边缘“烧”起来
    float2 warpedUv = uv + (n1 - 0.5) * 0.06;
    float4 tex = tex2D(s0, warpedUv);

    float edge = saturate(tex.a * 1.25);
    float streak = saturate(n2.r * 1.2 + n1.r * 0.4 - 0.25);
    float core = pow(edge, 4.5);

    float3 blood = lerp(float3(0.30, 0.0, 0.02), float3(1.0, 0.10, 0.06), edge);
    float3 rgb = blood * (0.70 + 0.80 * streak);
    rgb += float3(1.0, 0.55, 0.45) * core * 0.55;
    rgb = lerp(rgb, float3(1.0, 0.35, 0.28), core * 0.15);

    float alpha = edge * (0.55 + 0.45 * streak);
    return float4(rgb * 1.05, alpha) * color;
}

technique Technique1
{
    pass P0
    {
        PixelShader = compile ps_3_0 PS_Main();
    }
}

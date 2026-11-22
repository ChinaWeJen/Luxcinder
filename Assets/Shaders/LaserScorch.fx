// LaserScorch.fx — 激光扫过的「灼烧带」：暗色焦痕 + 紫罗兰余烬 + 白紫热芯
// 契约同 primitive：uNoise(s1) / uWorldViewProjection / uTime
// 顶点的 TEXCOORD0 = (沿段进度 u, 横截面 0.5±半宽, 半宽)，VS 里把 y 归一化回 0..1。
//
// 2026-11-22 离线渲染（Tools/VfxRenderTests --laser）实测：前一版"中间一圈"的余烬曲线
// 会在带子两侧各留一条平行亮线（看着像硬边），且段端一刀平切。
// 现在：横截面单调衰减到 0，长度两端各留 8% 渐隐（段与段叠起来也不会露缝）。
sampler uNoise : register(s1);

matrix uWorldViewProjection;
float uTime;

struct VertexShaderInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float3 TextureCoordinates : TEXCOORD0;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
};

VertexShaderOutput VertexShaderFunction(in VertexShaderInput input)
{
    VertexShaderOutput output = (VertexShaderOutput)0;
    output.Position = mul(input.Position, uWorldViewProjection);
    output.Color = input.Color;
    output.UV = input.TextureCoordinates.xy;
    output.UV.y = (input.TextureCoordinates.y - 0.5f) / max(abs(input.TextureCoordinates.z), 0.0001f) + 0.5f;
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float u = saturate(input.UV.x);
    float v = input.UV.y * 2.0f - 1.0f;
    float t = uTime;
    float av = saturate(abs(v));

    // 两层噪声：低频让焦痕纹理不均，高频做颗粒
    float n1 = tex2D(uNoise, float2(frac(u * 5.0f - t * 0.03f), v * 0.22f + 0.5f)).r;
    float n2 = tex2D(uNoise, float2(frac(u * 17.0f + t * 0.05f), v * 0.38f + 0.5f)).r;
    float grain = saturate(n1 * 0.65f + n2 * 0.45f);

    // 横截面：中心最亮 → 边缘单调到 0（不留环线）
    float mask = pow(saturate(1.0f - av), 1.25f);
    float core = pow(saturate(1.0f - av * 3.2f), 2.0f);

    float3 charCol = lerp(float3(0.03f, 0.0f, 0.06f), float3(0.13f, 0.03f, 0.19f), grain);
    float3 emberCol = lerp(float3(0.62f, 0.20f, 1.0f), float3(0.95f, 0.62f, 1.0f), n1);

    float3 col = charCol * mask * (0.7f + 0.3f * grain);
    col += emberCol * pow(mask, 2.0f) * (0.45f + 0.55f * n2) * 0.85f;
    col += float3(0.95f, 0.85f, 1.0f) * core * 0.35f * (0.5f + 0.5f * grain);

    // 段端渐隐 8%：段与段重叠时不会互相切边
    float endFade = saturate(u / 0.08f) * saturate((1.0f - u) / 0.08f);
    endFade = endFade * endFade;

    float alpha = input.Color.a * mask * (0.55f + 0.45f * grain) * endFade;
    return float4(col * alpha, alpha);
}

technique Technique1
{
    pass ScorchPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

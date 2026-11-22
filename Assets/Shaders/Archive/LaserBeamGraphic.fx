// 梦魇核心 · 激光束（Ares 大激光式流动）
// 契约与 RingTrail 一致：uNoise(s1) / uWorldViewProjection / uTime，
// 绘制端用 LuxPrimitiveTrail（顶点 TEXCOORD = (沿长进度, 横截面, 宽度)）。
// 流动感来源（参考 Infernum AresLaserShader）：
//   沿长度方向高频重复采样 + 高速滚动（18 段 × 4.8/s），而不是整条光束一张低频噪声。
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
    float3 TextureCoordinates : TEXCOORD0;
};

VertexShaderOutput VertexShaderFunction(in VertexShaderInput input)
{
    VertexShaderOutput output = (VertexShaderOutput)0;
    output.Position = mul(input.Position, uWorldViewProjection);
    output.Color = input.Color;
    output.TextureCoordinates = input.TextureCoordinates;
    output.TextureCoordinates.y =
        (output.TextureCoordinates.y - 0.5) / max(abs(input.TextureCoordinates.z), 0.0001) + 0.5;
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 uv = input.TextureCoordinates.xy;
    float t = uTime;

    // 三档频率沿长度滚动：18 段（主条带）/ 7 段（电弧）/ 31 段（细碎火星）
    float r1 = tex2D(uNoise, float2(frac(uv.x * 18.0 - t * 4.8), uv.y * 0.45 + 0.27)).r;
    float r2 = tex2D(uNoise, float2(frac(uv.x * 7.0 - t * 2.2), uv.y * 1.10 + 0.41)).r;
    float r3 = tex2D(uNoise, float2(frac(uv.x * 31.0 - t * 7.5), uv.y * 1.60 + 0.63)).r;

    // 横截面：中心 0、边缘 1；warp 用平滑噪声、幅度压低（避免锯齿）
    float radial = abs(uv.y * 2.0 - 1.0);
    float warp = (r1 - 0.5) * 0.22 + (r2 - 0.5) * 0.12;
    float across = saturate(radial + warp * radial);

    // 头尾收口
    float head = saturate(uv.x / 0.02);
    head = head * head;
    float tail = saturate((1.0 - uv.x) / 0.20);
    tail = tail * tail;
    float fade = head * tail;

    // 流动：平滑噪声沿长度调制亮度（不二值化 → 不会断成珠子/白块）
    float flow = 0.70 + 0.45 * r1;

    // 白芯：几何驱动（窄、干净、可抗锯齿），只在中心
    float core = (1.0 - smoothstep(0.03, 0.15, across)) * flow;

    // 光晕：宽的色带（平滑噪声调制，不做斑驳）
    float bloom = (1.0 - smoothstep(0.10, 0.90, across)) * (0.55 + 0.45 * r2);

    // 外缘亮线：干净的剪影
    float edge = smoothstep(0.72, 0.82, across) * (1.0 - smoothstep(0.90, 0.99, across));

    float3 baseColor = color.rgb;

    // 只有正中心超阈值才 pure white
    if (core * fade > 0.88)
        return float4(1.0f, 1.0f, 1.0f, 1.0f);

    float3 flame = bloom * baseColor * 0.85f
                 + core * lerp(baseColor, float3(1.0f, 1.0f, 1.0f), 0.70f) * 1.30f
                 + edge * lerp(baseColor, float3(1.0f, 1.0f, 1.0f), 0.25f) * 0.55f;

    return float4(flame * fade * color.a * 1.30f, 1.0f);
}

technique Technique1
{
    pass TrailPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

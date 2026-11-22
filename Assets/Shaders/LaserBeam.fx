// LaserBeam.fx — 梦魇核心 · 激光光柱
// 契约同 RingTrail：uNoise(s1) / uWorldViewProjection / uTime，technique 名 Technique1
// 绘制端用 LuxPrimitiveTrail（顶点 TEXCOORD = (沿长进度, 横截面, 半宽)）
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

    // 顶点给的是 (0.5 ± 半宽*0.5, 半宽)：把 y 归一化回 0..1 再交给 PS
    float halfWidth = max(abs(input.TextureCoordinates.z), 0.0001);
    float across = (input.TextureCoordinates.y - 0.5) / halfWidth + 0.5;
    output.TextureCoordinates = float3(input.TextureCoordinates.x, across, input.TextureCoordinates.z);
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 uv = input.TextureCoordinates.xy;
    float t = uTime;

    // 三档频率沿长度重复：18 段（主条带）/ 7 段（电弧）/ 31 段（细火星）
    float n1 = tex2D(uNoise, float2(frac(uv.x * 18.0 - t * 4.8), uv.y * 0.45 + 0.27)).r;
    float n2 = tex2D(uNoise, float2(frac(uv.x * 7.0 - t * 2.2), uv.y * 1.10 + 0.41)).r;
    float n3 = tex2D(uNoise, float2(frac(uv.x * 31.0 - t * 7.5), uv.y * 1.60 + 0.63)).r;

    // 横截面：中间 0、边缘 1；噪声只在外缘撕口
    float radial = abs(uv.y * 2.0 - 1.0);
    float warp = (n1 - 0.5) * 0.45 + (n2 - 0.5) * 0.25;
    float across = saturate(radial + warp * radial);

    float body = pow(saturate(1.0 - across), 1.1);
    float hot = pow(saturate(1.0 - across), 8.0);
    float streak = 0.35 + n1 * 1.10;          // 主条带
    float arc = saturate((n2 - 0.42) * 3.0);  // 电弧
    float fine = saturate((n3 - 0.55) * 2.5); // 细火星

    // 头尾开口
    float head = saturate(uv.x / 0.02);
    head = head * head;
    float tail = saturate((1.0 - uv.x) / 0.03);
    tail = tail * tail;
    float fade = head * tail;

    // 紫色火焰：条带 + 电弧 + 细火星，中心叠一层热粉（不削顶成纯白）
    float3 baseColor = color.rgb;
    float3 flame = baseColor * (body * streak * 1.5 + arc * body * 0.9 + fine * hot * 1.2);
    flame += lerp(baseColor, float3(1.0, 0.55, 1.0), 0.45) * hot * 0.35;

    float alpha = saturate(body * streak + arc * 0.8 + fine * 0.6) * color.a * fade;
    return float4(flame * alpha * 1.5, 1.0);
}

technique Technique1
{
    pass TrailPass
    {
        VertexShader = compile vs_2_0 VertexShaderFunction();
        PixelShader = compile ps_2_0 PixelShaderFunction();
    }
}

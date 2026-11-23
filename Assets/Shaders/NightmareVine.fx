// NightmareVine.fx — 梦魇花藤：藤身完全由 shader 程序化生成（噪声驱动纤维 / 叶脉 / 尖刺 / 尖端白热）
// 契约同 RingTrail：uNoise(s1) / uWorldViewProjection / uTime
// 顶点由 LuxPrimitiveTrail 生成：TEXCOORD0 = (沿藤进度 u, 横截面 0.5±半宽, 半宽)，VS 里把 y 归一化回 0..1。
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
    output.UV.y = (input.TextureCoordinates.y - 0.5) / max(abs(input.TextureCoordinates.z), 0.0001) + 0.5;
    return output;
}

// 三层各向异性噪声：沿藤拉长 → 纤维条；横向高一点频率 → 绒毛；再叠一层细碎
float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float u = saturate(input.UV.x);
    float v0 = input.UV.y * 2.0 - 1.0;   // -1..1
    float t = uTime;

    float n1 = tex2D(uNoise, float2(frac(u * 6.0 - t * 0.40), 0.50 + v0 * 0.10)).r;
    float n2 = tex2D(uNoise, float2(frac(u * 19.0 - t * 0.95), 0.50 + v0 * 0.28)).r;
    float n3 = tex2D(uNoise, float2(frac(u * 43.0 - t * 1.70), 0.50 + v0 * 0.45)).r;

    // 噪声把轮廓揉弯：藤身不是直筒，边缘有软的起伏
    float wobble = (n1 - 0.5) * 0.30 + (n2 - 0.5) * 0.14;
    float v = v0 + wobble * smoothstep(0.05, 0.75, u);
    float av = saturate(abs(v));

    float body = pow(saturate(1.0 - av), 1.35);
    float rim  = smoothstep(0.55, 0.95, av);
    float core = smoothstep(0.22, 0.00, av);

    // 纤维：低频长条压高频细毛；两层都只在噪声亮处出现，避免"均匀纹"
    float fiber = smoothstep(0.48, 0.82, n1 * 0.70 + n2 * 0.45);
    fiber *= 0.55 + 0.55 * n3;
    float fuzz = smoothstep(0.62, 0.90, n2 * 0.60 + n3 * 0.55);

    // 边上的尖刺：按噪声阈值成簇出现，不做规则锯齿
    float spikeBand = smoothstep(0.58, 0.78, n1 * 0.60 + n2 * 0.55);
    float spikes = spikeBand * smoothstep(0.35, 0.90, av);

    float base = smoothstep(0.0, 0.035, u);
    float tipHot = smoothstep(0.90, 1.0, u);

    // 根紫 → 叶绿；边缘/尖刺提亮；尖端白热
    float3 tint = input.Color.rgb;
    float3 baseCol = lerp(float3(0.30, 0.12, 0.52), float3(0.44, 0.86, 0.56), pow(u, 0.80));
    float3 col = baseCol * (0.55 + 0.60 * fiber + 0.30 * fuzz);
    col += float3(0.48, 0.95, 0.62) * (rim * 0.28 + spikes * 0.55);
    col += float3(0.96, 1.00, 0.96) * tipHot * 0.75;

    // 中脉：先压暗出沟，再补一条细亮线
    col *= 1.0 - core * 0.40;
    col += float3(0.55, 1.00, 0.70) * smoothstep(0.12, 0.0, abs(v)) * 0.45;

    col *= tint;

    float alpha = input.Color.a * body * (0.60 + 0.60 * fiber + 0.35 * spikes + 0.50 * tipHot) * base;
    return float4(col * alpha * 1.35, 1.0);
}

technique Technique1
{
    pass VinePass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

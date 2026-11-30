// FlowerbedFlameTrail.fx — 花丛「精神污染」场（primitive 契约）
//   sampler uNoise(s1) / matrix uWorldViewProjection / float uTime / technique Technique1
// 顶点 TEXCOORD 直接是 **世界坐标 / 420**（C# 端写入）⇒ 二维世界图案，横带竖带一致。
sampler uNoise : register(s1);

matrix uWorldViewProjection;
float uTime;
float3 uAccent;      // 互补色点缀（黄紫配色用）
float uAccentMode;  // 0 = 花纹变黑；1 = 花纹混入 uAccent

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
    // 原样透传：不能用 z 重算 across，否则世界 Y 会被压成 0..1（竖条纹）
    output.TextureCoordinates = input.TextureCoordinates;
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 wp = input.TextureCoordinates.xy;   // 世界坐标 / 420
    float t = uTime;

    // 三层噪声（流速加快）
    float m1 = tex2D(uNoise, wp * 1.00 + float2(-t * 0.14, 0.13)).r;
    float m2 = tex2D(uNoise, wp * 2.30 + float2(-t * 0.28, 0.47)).r;
    float m3 = tex2D(uNoise, wp * 4.60 + float2(-t * 0.50, 0.71)).r;

    // 同心环 + 五臂螺旋 + 血管脊
    float warp = (m1 - 0.5) * 1.8;
    float rings = 0.5 + 0.5 * sin((wp.x * 2.2 + wp.y * 1.7 + warp) * 6.2831853 - t * 3.0);
    float spiral = 0.5 + 0.5 * sin((wp.x * 1.1 + wp.y * 2.4 + warp * 0.7) * 6.2831853 + t * 2.0);
    float vein = pow(saturate(1.0 - abs(m2 * 2.0 - 1.0)), 3.0);

    float motif = saturate(rings * 0.45 + spiral * 0.25 + vein * 0.85);

    // 花纹越强越**黑**：原来叠加的白高光改成"啃掉颜色"的黑洞纹
    float darkness = smoothstep(0.18, 0.92, motif);

    float3 rgb = color.rgb * (0.42 + 0.18 * (1.0 - darkness));
    if (uAccentMode > 0.5)
    {
        // 互补色：紫底 + 花纹处混入黄
        rgb = color.rgb * (0.55 + 0.25 * (1.0 - darkness));
        rgb = lerp(rgb, uAccent, darkness * 0.85);
    }
    else
    {
        // 不再压成纯黑（黑洞会和背景形成强反差，把方形轮廓暴露出来）
        // 改成朝「深紫 / 深蓝」过渡，明度差收敛，轮廓自然融进场景
        rgb = lerp(rgb, uAccent * 0.55f, darkness * 0.85f);
    }

    // 渐变线性 + 边界被噪声推挤
    float edgeNoise = tex2D(uNoise, wp * 2.6f + float2(0.13f, -t * 0.05f)).r;
    float grad = saturate(color.a + (edgeNoise - 0.5f) * 0.45f);

    // 噪声遮罩：把实心区的边界和内部"啃"出洞，不再是规整的填色块
    float maskN = tex2D(uNoise, wp * 4.20f + float2(0.0f, t * 0.02f)).r;
    float mask = lerp(0.30f, 1.25f, smoothstep(0.42f, 0.60f, maskN));

    float alpha = grad * mask * lerp(0.95f, 0.45f, darkness);
    alpha *= 0.94 + 0.06 * sin(t * 2.6 + wp.x * 3.0 + wp.y * 2.0);

    return float4(rgb * alpha * 1.05, 1.0);
}

technique Technique1
{
    pass TrailPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

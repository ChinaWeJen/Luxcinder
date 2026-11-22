// 嗜血之刃挥砍轨迹（2026-11-21）
// 契约与 RingTrail 相同：uNoise(s1) / uWorldViewProjection / uTime / Technique1
// 由 LuxPrimitiveTrail 的顶点带驱动：TEXCOORD.x = 沿刀路进度，TEXCOORD.y = 横截面 0~1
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
    // 把横截面坐标按当前宽度还原到 0~1（同 RingTrail）
    output.TextureCoordinates.y = (output.TextureCoordinates.y - 0.5) / max(abs(input.TextureCoordinates.z), 0.0001) + 0.5;
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 uv = input.TextureCoordinates.xy;
    float along = saturate(uv.x);
    float across = saturate(uv.y);

    // 横截面：柔和外缘 + 很窄的热粉芯（不要再削成白）
    float edge = pow(saturate(1.0 - abs(across * 2.0 - 1.0)), 1.35);
    float spine = pow(saturate(1.0 - abs(across * 2.0 - 1.0)), 28.0);

    // 沿刀路滚动的双层噪声：低频血纹 + 高频火星
    float slow = tex2D(uNoise, float2(frac(along * 2.1 - uTime * 1.6), across)).r;
    float fast = tex2D(uNoise, float2(frac(along * 8.5 - uTime * 4.4), across * 0.8 + 0.1)).r;
    float vein = saturate(slow * 1.2 + fast * 0.4 - 0.3);

    // 刀头略亮，尾部渐隐
    float head = smoothstep(0.58, 1.0, along);
    float tail = smoothstep(0.0, 0.32, along);

    // 顶点色提供血红渐变，shader 只负责结构、血纹与一点点热芯
    float3 rgb = color.rgb * (0.75 + 0.65 * vein);
    rgb *= lerp(0.60, 1.00, edge);
    rgb += float3(1.0, 0.55, 0.45) * spine * (0.05 + 0.35 * head);
    rgb *= edge * tail * 1.15;

    float alpha = color.a * edge * tail * (0.50 + 0.50 * vein);
    return float4(rgb, alpha);
}

technique Technique1
{
    pass BloodSlashTrailPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

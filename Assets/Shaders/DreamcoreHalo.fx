// 梦核碎片 · 红房子的紫色光晕（2026-11-24）
// 契约同 RadialPulse.fx（SpriteFieldMaterial）：MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 用 shader 复刻贴图里那圈暗紫晕：贴着物体的柔紫底光 + 慢速旋涡纹理，加法叠加。
sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;
float2 uSpriteSize;
float3 uColorMain;
float3 uColorSecondary;

struct VS_INPUT
{
    float4 color : COLOR0;
    float3 position : POSITION;
    float2 texCoord : TEXCOORD0;
};

struct PS_INPUT
{
    float4 position : POSITION;
    float4 color : COLOR0;
    float2 texCoord0 : TEXCOORD0;
};

PS_INPUT VS_Main(VS_INPUT input)
{
    PS_INPUT output;
    output.position = mul(float4(input.position, 1.0f), MatrixTransform);
    output.color = input.color;
    output.texCoord0 = input.texCoord;
    return output;
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 p = (uv - 0.5f) * 2.0f;
    float g = length(p);
    float ang = atan2(p.y, p.x);
    float t = saturate(uProgress);

    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float aa = 1.4f / max(halfPx, 1.0f);

    // 呼吸：光晕大小与亮度都轻微起伏
    float breath = 0.90f + 0.10f * sin(uTime * 1.9f + t * 6.2831853f);

    // 底盘：贴物体的柔光（外缘平滑收掉）
    float core = pow(saturate(1.0f - g / (0.62f * breath)), 2.4f);
    float rim = pow(saturate(1.0f - g / (0.94f * breath)), 1.5f);

    // 旋涡 UV：越靠内扭得越狠，制造"梦"那种缓慢流动
    float bend = (0.55f + 0.45f * sin(uTime * 0.35f)) / (0.30f + g);
    float cb = cos(bend);
    float sb = sin(bend);
    float2 rp = float2(p.x * cb - p.y * sb, p.x * sb + p.y * cb);
    float n = tex2D(uNoise, rp * 1.15f + float2(uTime * 0.035f, -uTime * 0.028f)).r;
    float swirl = saturate(pow(saturate(n * 1.25f), 1.7f));

    // 下沿更亮一点（原图光晕压在下半部分）
    float unders = 0.78f + 0.22f * saturate(p.y * 0.5f + 0.5f);

    // 中心稍微避开，别把红房子本体糊成一片紫
    float centerHole = smoothstep(0.10f, 0.42f, g);

    float3 col = 0.0f;
    col += uColorMain * (rim * 0.85f + core * 0.55f) * unders;
    col += uColorSecondary * (swirl * rim * 0.55f + rim * 0.18f) * unders;
    col += uColorSecondary * core * 0.25f * unders;
    col *= centerHole * breath;

    float alpha = saturate(rim * 0.85f + core * 0.55f) * centerHole * breath;
    alpha *= 1.0f - smoothstep(0.92f, 1.0f, g + aa);

    return float4(col, alpha) * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

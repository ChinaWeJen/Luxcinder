// LaserOriginVeil.fx — 虚影激光起点的「遮罩涡流」
// 契约同 RadialPulse / ManaAftermathBurst（VfxMaterials.TryConfigureSpriteField）：
//   MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 用一层近黑紫的实心旋涡盖住光束起点，边缘羽化 + 亮紫外环，避免看到生硬的激光截断。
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
    float2 p = (uv - 0.5f) * 2.0f;      // [-1,1]
    float g = length(p);
    float ang = atan2(p.y, p.x);
    float t = saturate(uProgress);

    // 中心实心遮罩：盖住激光起点，边缘羽化
    float core = 1.0f - smoothstep(0.22f, 0.92f, g);
    core = pow(saturate(core), 0.62f);

    // 旋转的紫黑涡流（噪声 + 正弦双通道）
    float2 nUV = float2(ang * 0.15915494f + uTime * 0.06f, g * 2.6f - uTime * 0.7f);
    float noise = saturate(tex2D(uNoise, nUV).r);
    float swirl = 0.5f + 0.5f * sin(ang * 5.0f + g * 12.0f - uTime * 2.8f);
    float streak = saturate((noise * 0.65f + swirl * 0.55f - 0.42f) * 2.3f);

    // 外缘亮环（按像素等宽，quad 放大也不变粗）
    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float rim = 1.0f - saturate(abs(g - 0.80f) * halfPx / 3.2f);
    rim *= rim;

    float3 col = lerp(uColorMain, uColorSecondary, saturate(streak * 0.70f + rim * 0.55f));
    col += uColorSecondary * rim * 0.75f;

    float alpha = saturate(core * 0.96f + rim * 0.38f + streak * core * 0.20f) * t;
    float edge = 1.0f - smoothstep(0.94f, 1.0f, g);
    alpha *= edge;

    // AlphaBlend 用 premultiplied
    return float4(col * alpha, alpha) * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

sampler uImage0 : register(s0);
sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float2 uTextMin;
float2 uTextSize;
float3 uColorOuter;  // 大圈暗警示色（金属暗部）
float3 uColorInner;  // 小圈亮庇护色（金属亮部/高光）

struct VS_INPUT {
    float4 color : COLOR0;
    float3 position : POSITION;
    float2 texCoord : TEXCOORD0;
};

struct PS_INPUT {
    float4 position : POSITION;
    float4 color : COLOR0;
    float2 texCoord0 : TEXCOORD0;
    float2 objPos : TEXCOORD1;
};

PS_INPUT VS_Main(VS_INPUT input) {
    PS_INPUT output;
    output.position = mul(float4(input.position, 1.0f), MatrixTransform);
    output.color = input.color;
    output.texCoord0 = input.texCoord;
    output.objPos = input.position.xy;
    return output;
}

float4 PS_Main(PS_INPUT input) : COLOR0 {
    float4 glyph = tex2D(uImage0, input.texCoord0);
    float a = glyph.a;
    if (a <= 0.003f)
        return float4(0.0f, 0.0f, 0.0f, 0.0f);

    float2 suv = (input.objPos - uTextMin) / max(uTextSize, float2(1.0f, 1.0f));
    float t = suv.y;

    // 圆柱金属明暗：顶部受光（亮部=内圈色）→ 底部背光（暗部=外圈色）
    float3 bright = uColorInner;
    float3 dark = uColorOuter;
    float3 col = lerp(bright, dark, smoothstep(0.0f, 0.6f, t));
    col = lerp(col, dark * 0.8f, smoothstep(0.75f, 1.0f, t));   // 底部再压暗
    col += bright * smoothstep(1.0f, 0.9f, t) * 0.30f;          // 底缘反弹光

    // 顶部高光
    col += float3(1.0f, 1.0f, 1.0f) * pow(saturate(1.0f - t), 6.0f) * 0.25f;

    // 拉丝纹理：横向细纹（SoftNoise 在 Y 上极度拉伸 = 水平丝纹，读 .r 通道）
    float grain = tex2D(uNoise, float2(input.objPos.x * 0.015f, input.objPos.y * 0.35f)).r;
    col *= 0.90f + 0.20f * grain;

    // 行进高光带：白金光泽沿字面斜向扫过（周期约 4.5 秒）
    float bandPos = frac(suv.x * 0.45f + suv.y * 0.25f - uTime * 0.22f);
    float sheen = pow(saturate(1.0f - abs(bandPos - 0.5f) * 5.0f), 2.5f);
    col += float3(1.0f, 1.0f, 1.0f) * sheen * 0.55f;

    // 边缘倒角：微亮描一圈，保持字缘清晰（不学 FrozenRarity 的 ×1.6 炸白边）
    float edge = smoothstep(0.05f, 0.30f, a) * (1.0f - smoothstep(0.30f, 0.85f, a));
    col += lerp(dark, bright, 0.35f) * edge * 0.9f;

    return float4(col, a) * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

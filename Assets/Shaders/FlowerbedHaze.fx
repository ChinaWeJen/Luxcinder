// FlowerbedHaze.fx — 花丛紫雾滤镜 **v2：不模糊，只调色 + 边缘紫雾**
// 抄袭对象：Calamity Fables 的 CrabulonAmbience 思路（单点采样 + 调色 + 少量叠色），
// 不做多抽样平均 ⇒ 滤镜刚激活抓到空屏时最多局部偏暗，不可能整屏黑。
sampler uImage0 : register(s0);

float2 uTexelSize;      // 保留（C# 会写，这里不用也不影响）
float uBlurRadius;      // 保留但**不使用**（v2 没有模糊）
float3 uTint;
float uTintStrength;
float uVignette;
float uTime;
float2 uScreenRes;
float uOpacity;         // 引擎 CombinedOpacity（激活帧为 0）
float uAmount;          // 本系统自己的强度
float uEdgeWash;        // 保留

float4 PixelShaderFunction(float2 coords : TEXCOORD0) : COLOR0
{
    float3 base = tex2D(uImage0, coords).rgb;
    float strength = saturate(uAmount * uOpacity);

    // 亮度分档调色（暗部更紫、亮部略冷），模仿 LUT 但不是模糊
    float lum = dot(base, float3(0.299f, 0.587f, 0.114f));
    float3 tinted = base * lerp(float3(0.92f, 0.84f, 1.14f), float3(1.04f, 0.98f, 1.12f), lum);
    tinted += uTint * (0.10f + 0.12f * (1.0f - lum)) * saturate(uTintStrength);

    // 边缘紫雾 + 轻微压暗（最多 25%）
    float2 c = coords - 0.5f;
    float r = saturate(length(c) * 1.414f);
    float edge = smoothstep(0.45f, 1.0f, r);
    tinted += uTint * edge * (0.22f * uVignette + uEdgeWash * 0.5f);
    tinted *= 1.0f - 0.25f * edge * saturate(uVignette);

    // 轻噪点（时间哈希，不依赖任何贴图）
    float n = frac(sin(dot(coords * uScreenRes + uTime, float2(12.9898f, 78.233f))) * 43758.5453f);
    tinted += (n - 0.5f) * uBlurRadius * 0.0f;   // uBlurRadius 仅占位（防优化掉）
    tinted += (n - 0.5f) * (uTexelSize.x * 0.0f);

    return float4(lerp(base, tinted, strength), 1.0f);
}

technique Technique1
{
    pass HazePass
    {
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

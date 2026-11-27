// EldritchScreen.fx — 低血量「理智崩坏」叠层（换风格版）
// 不再是噪点，而是：画面波动扭曲 + RGB 色差 + 边缘去色压暗 + 偶发横向故障条 + 暗部染紫
//   uImage0 = 屏幕, uNoise(s1) = EldritchNoise
//   uAmount = 强度, uSeed = 每 0.5 秒换一次（故障条位置/扭曲相位）
sampler uImage0 : register(s0);
sampler uNoise : register(s1);

float uAmount;
float uTime;
float uSeed;
float2 uScreenRes;

float Hash11(float n)
{
    return frac(sin(n * 127.1f + 11.7f) * 43758.5453f);
}

float4 OverlayPass(float2 coords : TEXCOORD0) : COLOR0
{
    float t = uTime;
    float aspect = uScreenRes.x / max(uScreenRes.y, 1.0f);
    float2 uv = coords;

    // ---------- 1) 波动扭曲：两层慢噪声推挤画面 ----------
    float2 q = uv * 3.0f + float2(uSeed * 1.3f, uSeed * 0.7f);
    float2 warp = float2(
        tex2D(uNoise, q + float2(t * 0.010f, 0.0f)).r,
        tex2D(uNoise, q + float2(0.37f, -t * 0.012f)).r) - 0.5f;

    float strength = uAmount;
    float2 duv = uv + warp * (0.004f + 0.016f * strength);

    // ---------- 2) 偶发横向故障条 ----------
    float band = floor(duv.y * 26.0f + uSeed * 9.0f);
    float bandHash = Hash11(band + floor(t * 3.0f) * 0.37f);
    float glitchOn = step(0.90f, bandHash) * smoothstep(0.30f, 0.70f, strength);
    duv.x += (bandHash - 0.5f) * 0.030f * glitchOn;

    // ---------- 3) RGB 色差 ----------
    float ca = 0.0012f + 0.0045f * strength;
    float3 col;
    col.r = tex2D(uImage0, duv + float2(ca, 0.0f)).r;
    col.g = tex2D(uImage0, duv).g;
    col.b = tex2D(uImage0, duv - float2(ca, 0.0f)).b;

    // ---------- 4) 边缘去色 + 压暗，暗部染紫 ----------
    float2 pc = (duv - 0.5f) * float2(aspect, 1.0f);
    float r = saturate(length(pc) * 1.414f);
    float edge = smoothstep(0.40f, 1.0f, r);

    float lum = dot(col, float3(0.299f, 0.587f, 0.114f));
    col = lerp(col, lum * float3(0.80f, 0.60f, 1.00f), edge * strength * 0.65f);
    col *= 1.0f - edge * 0.50f * strength;
    col += float3(0.07f, 0.01f, 0.12f) * strength * (1.0f - lum);

    // ---------- 5) 心跳式脉动 + 极轻抖动 ----------
    col *= 1.0f + (0.02f * sin(t * 5.5f) + 0.012f * sin(t * 23.0f + bandHash * 10.0f)) * strength;

    // 故障条本身提亮一点（像信号错乱）
    col += float3(0.25f, 0.10f, 0.35f) * glitchOn * 0.35f;

    return float4(col, 1.0f);
}

technique Technique1
{
    pass OverlayPass
    {
        PixelShader = compile ps_3_0 OverlayPass();
    }
}

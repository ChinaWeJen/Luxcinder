// WhipSlamFog.fx — 苦恨鞭 · 撞墙撕雾（2026-11-22，DxP 要求「不复用梦魇雾，另做一种形状」）
// 形状不是球形雾团，而是「鞭痕撕开的裂口」：
//   ① 沿 uSlashDir 拉长的主鞭痕（椭圆透镜，随进度变得更长更薄）
//   ② 一道斜向短副鞭痕（交叉裂口）
//   ③ 沿鞭痕轴堆叠的烟团（不是环形铺开，所以轮廓是横向撕开的）
//   ④ 早期径向飞溅短划线（鞭梢甩出的碎雾）
//   ⑤ 中轴白热细芯（鞭子抽出来的热痕），几像素等宽，不随尺寸变粗
// 契约：MatrixTransform / uTime / uProgress / uOpacity / uSeed / uSpriteSize / uSlashDir / uColorMain / uColorSecondary
// 噪声取 s1（LuxNoiseTextures.Soft，RGB 灰度），读 .r。

sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;      // 0 → 1 整条爆发寿命
float uOpacity;       // 整体不透明度（已含淡出）
float uSeed;          // 每次爆发的形状种子（0~1）
float2 uSpriteSize;   // 精灵屏幕像素尺寸（= C# 尺寸 × zoom）
float2 uSlashDir;     // 鞭痕走向（屏幕单位向量，Y 向下）
float3 uColorMain;    // 暗部紫
float3 uColorSecondary; // 亮部紫

struct VS_INPUT {
    float4 color : COLOR0;
    float3 position : POSITION;
    float2 texCoord : TEXCOORD0;
};

struct PS_INPUT {
    float4 position : POSITION;
    float4 color : COLOR0;
    float2 texCoord0 : TEXCOORD0;
};

PS_INPUT VS_Main(VS_INPUT input) {
    PS_INPUT output;
    output.position = mul(float4(input.position, 1.0f), MatrixTransform);
    output.color = input.color;
    output.texCoord0 = input.texCoord;
    return output;
}

// 柔和烟团：中心实、外缘宽羽化（不硬裁）
float Lobe(float2 p, float2 c, float r) {
    float d = length(p - c) / max(r, 0.0001f);
    float body = saturate(1.0f - d);
    return body * body;
}

// 径向飞溅短划线：根部粗、末端收尖
float Streak(float2 p, float ang, float len, float wid, float fade) {
    float2 d = float2(cos(ang), sin(ang));
    float2 n = float2(-d.y, d.x);
    float a = dot(p, d);
    float b = abs(dot(p, n));

    float a01 = saturate(a / max(len, 0.0001f));
    float body = smoothstep(0.02f, 0.22f, a01) * (1.0f - smoothstep(0.62f, 1.0f, a01));
    float across = 1.0f - smoothstep(0.0f, max(wid * (1.0f - a01 * 0.85f), 0.0001f), b);
    return body * across * fade;
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 p = (uv - 0.5f) * 2.0f;
    float t = uTime;
    float pr = saturate(uProgress);
    float seed = uSeed * 6.2831853f;

    // 转到「鞭痕局部系」：x 沿鞭痕，y 垂直鞭痕
    float2 dir = normalize(uSlashDir + float2(0.0001f, 0.0001f));
    float2 nrm = float2(-dir.y, dir.x);
    float2 q = float2(dot(p, dir), dot(p, nrm));

    // 主鞭痕：越到后段越长越薄（被撕开）
    float scarLen = lerp(0.60f, 1.02f, pr);
    float baseHalf = lerp(0.27f, 0.085f, pr);

    // 撕边：用噪声扰动半个宽度，边缘不是光滑椭圆
    float edgeN = tex2D(uNoise, frac(float2(
        q.x * 0.42f + uSeed * 1.31f - t * 0.06f,
        q.y * 1.70f + t * 0.09f))).r;
    float halfW = baseHalf * (0.45f + 1.35f * edgeN);

    float lens = saturate(1.0f - (q.x * q.x) / (scarLen * scarLen) - (q.y * q.y) / (halfW * halfW));
    float scar = pow(lens, 1.25f);

    // 副鞭痕：交叉的短裂口
    float ca = cos(2.35f);
    float sa = sin(2.35f);
    float2 q2 = float2(q.x * ca - q.y * sa, q.x * sa + q.y * ca);
    float scar2Len = scarLen * 0.60f;
    float scar2Half = baseHalf * 0.52f;
    float scar2 = saturate(1.0f - (q2.x * q2.x) / (scar2Len * scar2Len)
                                 - (q2.y * q2.y) / (scar2Half * scar2Half));
    scar2 = pow(scar2, 1.6f) * 0.72f;

    // 烟团：沿鞭痕轴堆叠（不是环绕成球，故轮廓是横向撕开的）
    float lobeR = lerp(0.17f, 0.46f, pr);
    float2 l1 = dir * (-0.40f) + nrm * (0.15f + 0.10f * sin(seed));
    float2 l2 = dir * ( 0.38f) - nrm * (0.17f + 0.08f * cos(seed));
    float2 l3 = nrm * 0.44f + dir * (0.05f * sin(seed * 2.0f));

    float smokeN = tex2D(uNoise, frac(p * float2(0.85f, 1.15f)
        + float2(uSeed * 2.1f - t * 0.05f, t * 0.07f))).r;
    float smokeN2 = tex2D(uNoise, frac(p * 1.9f
        - float2(t * 0.09f, uSeed * 1.7f + t * 0.04f))).r;
    float smokeTex = smoothstep(0.14f, 0.85f, saturate(smokeN * 0.65f + smokeN2 * 0.45f));

    float lobes = Lobe(p, l1, lobeR * (0.85f + 0.25f * sin(seed)))
                + Lobe(p, l2, lobeR * (0.90f + 0.20f * cos(seed * 1.7f)))
                + Lobe(p, l3, lobeR * 0.75f);
    lobes = saturate(lobes) * smokeTex;

    // 早期径向飞溅：鞭梢甩出的碎雾，前 60% 寿命就散完
    float streakFade = saturate(1.0f - pr * 1.7f);
    float streakLen = lerp(0.34f, 0.92f, pr);
    float streakWid = 0.045f * streakFade + 0.004f;
    float streaks = 0.0f;
    streaks += Streak(p, seed,               streakLen,        streakWid, streakFade);
    streaks += Streak(p, seed + 2.39996f,    streakLen * 0.86f, streakWid, streakFade);
    streaks += Streak(p, seed + 4.79993f,    streakLen * 0.94f, streakWid, streakFade);
    streaks += Streak(p, seed + 0.94248f + 3.14159f, streakLen * 0.72f, streakWid, streakFade);
    streaks *= (0.35f + 0.95f * smokeTex) * 0.85f;

    // 中轴白热细芯：用像素量纲算，尺寸再大也只有几像素宽
    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float corePx = q.y * halfPx;
    float core = exp(-(corePx * corePx) / 96.0f);
    core *= saturate(1.0f - pow(abs(q.x) / max(scarLen, 0.0001f), 2.0f));
    core *= saturate(1.0f - pr * 1.35f);

    // 配色：暗紫打底，亮紫描裂口，白热只留芯和飞溅
    float3 col = uColorMain * (scar * 0.85f + lobes * 0.55f);
    col += uColorSecondary * (scar * (0.28f + 0.55f * edgeN)
        + scar2 * 0.80f
        + lobes * (0.30f + 0.50f * smokeN2));
    col += lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.70f)
        * (core * 0.90f + streaks * 0.55f);

    float alpha = saturate(scar * 0.90f + scar2 * 0.50f + lobes * 0.55f
        + streaks * 0.35f + core * 0.90f);
    alpha *= saturate(uOpacity) * input.color.a * (0.90f + 0.10f * sin(pr * 6.2831853f + seed));

    // 精灵边界羽化：四角也不硬裁
    float g = length(p);
    float edge = 1.0f - smoothstep(0.94f, 1.14f, g);
    return float4(col * alpha * edge, 1.0f);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

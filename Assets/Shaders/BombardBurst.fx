// BombardBurst.fx — 腐影轰击爆点：中心白热核 + 两圈「串珠」光点 + 噪声火星
// 契约同 RadialPulse / ManaAftermathBurst（VfxMaterials.TryConfigureSpriteField）：
//   MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 设计参考：圆不是一条线，是一串大小不一、各自呼吸的光珠；中心是一整团纯白热核。
sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;        // 0..1 爆开进度
float2 uSpriteSize;     // 四边形世界尺寸（含 zoom），用来把珠径换算成固定像素
float3 uColorMain;      // 主色（内圈珠/核偏色）
float3 uColorSecondary; // 辅色（外圈珠/光晕）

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

float Hash11(float n)
{
    return frac(sin(n * 127.1f + 11.7f) * 43758.5453f);
}

// 单圈珠环。返回 rgb 累加与 alpha。
float4 BeadRing(float r, float angN, float ringR, float countF, float spin,
    float beadUv, float baseAlpha, float seedOffset)
{
    float cellPos = angN * countF + spin;
    float cellFrac = frac(cellPos);
    float cellIndex = floor(cellPos);

    float h = Hash11(cellIndex + seedOffset);
    float wobble = (h - 0.5f) * 0.05f;
    float size = beadUv * (0.70f + h * 0.75f);
    float pulse = 0.70f + 0.30f * sin(uTime * 11.0f + h * 41.0f);

    float dAng = (cellFrac - 0.5f) * 6.2831853f / countF;
    float arcDist = dAng * max(ringR + wobble, 0.05f);
    float radDist = r - (ringR + wobble);
    float dist = sqrt(arcDist * arcDist + radDist * radDist);

    float bead = saturate(1.0f - dist / max(size, 0.0001f));
    bead = bead * bead * (3.0f - 2.0f * bead);

    float glow = saturate(1.0f - dist / max(size * 2.8f, 0.0001f));
    glow *= glow;

    float a = (bead + glow * 0.45f) * pulse * baseAlpha;

    float3 white = float3(1.0f, 1.0f, 1.0f);
    float3 col = lerp(uColorSecondary, white, saturate(bead * 0.95f)) * (bead * 2.0f)
               + uColorSecondary * (glow * 0.55f);

    return float4(col * a, a);
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 p = (uv - 0.5f) * 2.0f;
    float r = length(p);
    float ang = atan2(p.y, p.x);
    float angN = ang / 6.2831853f + 0.5f;

    float t = saturate(uProgress);
    float ease = 1.0f - pow(1.0f - t, 2.4f);

    // 珠径按像素恒定：四边形半宽 ≈ 半径像素
    float radiusPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float beadUv = 20.0f / max(radiusPx, 24.0f);

    float3 col = 0.0f;
    float a = 0.0f;

    // ---- 中心白热核：三层叠出"实心一团白" ----
    float coreFade = saturate(1.0f - t * 2.4f);
    float coreBig = pow(saturate(1.0f - r / lerp(0.55f, 0.34f, t)), 2.2f);
    float coreSmall = pow(saturate(1.0f - r / lerp(0.26f, 0.16f, t)), 1.6f);
    col += lerp(uColorMain, float3(1.0f, 1.0f, 1.0f), 0.90f) * coreBig * (1.35f * coreFade);
    col += float3(1.0f, 1.0f, 1.0f) * coreSmall * (2.10f * coreFade);
    a += saturate(coreBig * 1.5f + coreSmall * 2.2f) * coreFade;

    // ---- 外圈柔晕 ----
    float halo = pow(saturate(1.0f - r), 3.0f) * (1.0f - t) * 0.55f;
    col += uColorSecondary * halo * 1.4f;
    a += halo;

    // ---- 两圈串珠：内圈密、外圈稀且反向慢旋 ----
    // 注意：所有半径 + 珠径必须留在 r&lt;1 内，否则会被四边形边缘切出直边（硬边）
    float ringR = lerp(0.20f, 0.66f, ease);
    float ringFade = saturate(1.0f - t * 1.05f);
    float4 inner = BeadRing(r, angN, ringR, 40.0f, uTime * 0.9f, beadUv * lerp(1.10f, 0.80f, ease),
        ringFade, 3.0f);
    float4 outer = BeadRing(r, angN, ringR * lerp(1.12f, 1.24f, ease), 26.0f, -uTime * 1.3f,
        beadUv * lerp(0.85f, 0.55f, ease), ringFade * 0.75f, 41.0f);

    // ---- 噪声：让珠光与火星有颗粒感（读 .r，RGB 灰度噪声）----
    float n = tex2D(uNoise, float2(angN * 3.0f + uTime * 0.05f, r * 1.7f - uTime * 0.35f)).r;
    float grain = 0.62f + 0.75f * n;

    // ---- 环外火星短线：沿径向的细碎火花（必须在 r<1 内淡完，否则四边形边缘会切出直边）----
    float sparkMask = step(ringR * 0.92f, r) * saturate((1.0f - r) * 6.0f);
    float sparkCells = frac(angN * 64.0f + uTime * 0.42f);
    float spark = pow(saturate(1.0f - abs(sparkCells - 0.5f) * 6.0f), 5.0f) * sparkMask * (1.0f - t);
    col += lerp(uColorMain, float3(1.0f, 1.0f, 1.0f), 0.7f) * spark * 0.55f;
    a += spark * 0.45f;

    col *= grain;
    a *= grain;

    col += inner.rgb + outer.rgb;
    a += inner.a + outer.a;

    a = saturate(a);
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

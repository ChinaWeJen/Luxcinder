// WarningSector.fx — 360° 预警的「象限扇面」
// 契约同 RadialPulse / ManaAftermathBurst（VfxMaterials.TryConfigureSpriteField）：
//   MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 额外：uQuadrant（0..3）。
// 只画当前象限里**已经扫过**的扇面：前 45° = 重色（真激光会扫），后 45° = 淡色（安全区）。
sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;        // 当前象限内的扫过比例 0..1
float uQuadrant;        // 当前象限 0..3（0 从正上开始，顺时针）
float2 uSpriteSize;
float3 uColorMain;      // 重色（攻击区）
float3 uColorSecondary; // 淡色（安全区）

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
    float r = length(p);

    // 从正上方起、顺时针的角度 0..2π
    float rel = atan2(p.x, -p.y);
    rel = rel < 0.0f ? rel + 6.2831853f : rel;

    float qStart = uQuadrant * 1.5707963f;
    float local = rel - qStart;
    float inside = step(0.0f, local) * step(local, 1.5707963f) * step(r, 1.0f);

    float swept = saturate(uProgress) * 1.5707963f;

    // 把象限切成许多「柱体」（每象限 ColumnCount 根），柱与柱之间留缝
    const float ColumnCount = 14.0f;
    float cellPos = (local / 1.5707963f) * ColumnCount;
    float cellFrac = frac(cellPos);
    float columnGate = step(0.16f, cellFrac) * step(cellFrac, 0.84f);
    float columnCore = 1.0f - saturate(abs(cellFrac - 0.5f) * 2.6f);

    float show = inside * step(local, swept) * columnGate;

    // 前 45° 重色，后 45° 淡色
    float heavy = step(local, 0.7853982f);
    float3 tint = lerp(uColorSecondary, uColorMain, heavy);

    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float edge = (1.0f - smoothstep(0.82f, 1.0f, r)) * smoothstep(0.0f, 0.035f, r);

    float2 nUV = float2(rel * 0.15915494f + uTime * 0.04f, r * 1.8f - uTime * 0.6f);
    float n = tex2D(uNoise, nUV).r;
    float streak = 0.30f + n * 1.10f;

    float alphaBody = show * edge * lerp(0.10f, 0.42f, heavy) * streak * (0.55f + 0.65f * columnCore);

    // 45° 分界线（按像素等宽）
    float boundaryPix = abs(local - 0.7853982f) * r * halfPx;
    float boundary = (1.0f - saturate(boundaryPix / 2.6f)) * edge * inside;

    float3 color = tint * (0.55f + 0.55f * streak);
    color += lerp(tint, float3(1.0f, 1.0f, 1.0f), 0.65f) * boundary * 0.9f;
    color += lerp(tint, float3(1.0f, 1.0f, 1.0f), 0.55f) * columnCore * show * 0.55f;

    float alpha = saturate(alphaBody + boundary * 0.35f) * input.color.a;
    return float4(color * alpha, alpha) * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

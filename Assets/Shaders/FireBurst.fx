// FireBurst.fx — 纵火者火场爆燃（2026-12-14）：橙红火团 + 外扩火环 + 火舌 + 火星。
// 契约同 BombardBurst / ManaAftermathBurst（VfxMaterials.TryConfigureSpriteField）：
//   MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 来源：骨架沿用 BombardBurst.fx 的 sprite-field 结构与「中心团 + 外环 + 火星」节奏，
// 改动：把 0.9/1.0 混白的白热核换成 uColorMain→uColorSecondary 的橙红火团，
//       外环/火星也只用两种暖色，整个爆点不出现纯白（BombardBurst 留给梦魇 Boss 用）。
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
    float r = length(p);
    float ang = atan2(p.y, p.x);
    float angN = ang / 6.2831853f + 0.5f;

    float t = saturate(uProgress);
    float ease = 1.0f - pow(1.0f - t, 2.2f);
    float fade = pow(1.0f - t, 1.15f);
    float radiusPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;

    // 角度 + 半径两层噪声：给火团/火舌啃出不规则边
    float n1 = tex2D(uNoise, float2(angN * 2.6f + uTime * 0.06f, r * 1.35f - uTime * 0.24f)).r;
    float n2 = tex2D(uNoise, float2(angN * 6.5f - uTime * 0.10f, r * 2.70f + 0.37f)).r;
    float n = saturate(n1 * 0.65f + n2 * 0.35f);

    float3 col = 0.0f;
    float a = 0.0f;

    // 1) 火团：中心暖黄橙 -> 边缘赤橙；不混白
    float ballR = lerp(0.18f, 0.58f, ease);
    float wobble = (n - 0.5f) * 0.22f;
    float innerEdge = ballR * 0.45f;
    float outerEdge = max(ballR + wobble, innerEdge + 0.02f);
    float ball = 1.0f - smoothstep(innerEdge, outerEdge, r);
    float ballFade = saturate(1.0f - t * 1.65f);
    float radial = saturate(r / max(ballR, 0.001f));
    float3 ballCol = lerp(uColorMain, uColorSecondary, radial * radial);
    col += ballCol * ball * (1.35f * ballFade);
    a += ball * 0.95f * ballFade;

    // 2) 外扩火环：像素等宽，暖橙
    float ringR = lerp(0.10f, 0.84f, ease);
    float distPix = abs(r - ringR) * radiusPx;
    float rim = 1.0f - saturate(distPix / 3.2f);
    float glow = 1.0f - saturate((distPix - 1.0f) / 22.0f);
    glow *= glow;
    float ringFade = saturate(1.0f - t * 1.05f);
    col += lerp(uColorSecondary, uColorMain, 0.65f) * (rim * 1.4f + glow * 0.55f) * ringFade;
    a += saturate(rim * 1.2f + glow * 0.5f) * ringFade;

    // 3) 火舌：沿角度滚动的噪声放射条纹
    float tongueMask = saturate(1.0f - abs(r - lerp(0.22f, 0.72f, ease)) * 2.6f);
    float tongueN = tex2D(uNoise, float2(angN * 4.2f + uTime * 0.12f, r * 1.1f - uTime * 0.6f)).r;
    float tongue = pow(saturate(tongueN * 1.45f - 0.25f), 1.3f) * tongueMask * fade;
    col += lerp(uColorSecondary, uColorMain, 0.45f) * tongue * 1.2f;
    a += tongue * 0.75f;

    // 4) 环外火星短线：偏主色，不偏白
    float sparkCells = frac(angN * 48.0f + uTime * 0.35f);
    float spark = pow(saturate(1.0f - abs(sparkCells - 0.5f) * 7.0f), 6.0f);
    spark *= step(ringR * 0.95f, r) * saturate((1.0f - r) * 6.0f) * fade;
    col += uColorMain * spark * 1.1f;
    a += spark * 0.8f;

    // 精灵边界淡出，防硬裁切
    float edge = 1.0f - smoothstep(0.90f, 1.0f, r);
    a = saturate(a) * edge;
    return float4(col * edge, a) * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

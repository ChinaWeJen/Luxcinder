// ManaAftermathBurst.fx — 誓约玫瑰 · 魔法外圈「魔力余波」爆炸专用（2026-11-16）
// 独立实现，不复用 IceRiftPortal / PortalOrbit / MuzzleSpark：
//   1) 双段冲击：外扩细亮环（像素等宽）+ 环内余波尘埃填充；
//   2) 噪声按「极角 × 半径」取样 → 沿半径拉成放射状丝，读起来是魔法爆散而不是球体；
//   3) 前 20% 生命周期中心闪光，随后整体淡出，纯 Additive 绘制。

sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;      // 0 → 1（爆炸寿命进度）
float2 uSpriteSize;   // 精灵屏幕像素尺寸（= C# scale × zoom）
float3 uColorMain;    // 暗部主题色
float3 uColorSecondary; // 亮部主题色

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

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 centered = uv - 0.5f;
    float2 p = centered * 2.0f;              // 归一化 [-1,1]（内切圆 = 1）
    float g = length(p);
    float ang = atan2(p.y, p.x);
    float t = saturate(uProgress);

    // 外扩：先快后慢（冲击波手感），环从 0.08 → 0.96
    float ease = 1.0f - pow(1.0f - t, 2.4f);
    float ringR = lerp(0.08f, 0.96f, ease);

    // 像素等宽距离场：精灵被拉成方形时环不会一头粗一头细
    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float distPix = abs(g - ringR) * halfPx;

    // 环 + 外扩柔光
    float rim = 1.0f - saturate(distPix / 3.0f);
    float glow = 1.0f - saturate((distPix - 1.5f) / 18.0f);
    glow *= glow;

    // 生命曲线：中段最亮，末段收掉
    float fade = 1.0f - smoothstep(0.50f, 1.0f, t);
    float rimGain = 0.45f + 1.35f * fade;

    // 放射状噪声丝（极角 × 半径）：余波不是均匀圆
    float2 nUV = float2(ang * 0.31830988f + uTime * 0.07f, g * 2.4f - t * 1.6f);
    float filA = saturate(pow(saturate(tex2D(uNoise, nUV).r), 0.55f) * 1.4f);
    float filB = saturate(pow(saturate(tex2D(uNoise, nUV * 1.9f + float2(0.37f, 0.71f)).g), 1.7f) * 1.6f);

    // 环内余波尘埃（一路推到环边缘，随寿命散去）
    float fill = saturate(1.0f - g / max(ringR, 1e-3f));
    float fillMask = fill * fill * (0.2f + 0.8f * filA) * (1.0f - t);

    // 中心闪光：只有前 20% 寿命
    float core = exp(-g * g * 16.0f) * saturate(1.0f - t * 4.5f);

    float3 col = uColorMain * fillMask * 0.7f;
    col += uColorSecondary * (rim * rimGain + glow * 0.55f * fade);
    col += lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.60f) * (filA * rim + filB * glow * 0.6f) * fade;
    col += lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.85f) * core * 1.8f;

    float alpha = saturate(rim * rimGain + fillMask * 0.55f + core * 0.9f);

    // 精灵边界淡出（防硬裁切）
    float edge = 1.0f - smoothstep(0.86f, 1.0f, g);
    return float4(col, alpha) * edge * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

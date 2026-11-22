// 梦魇核心 · 腐影轰击落点预警环（2026-11-19）
// 契约同 ManaAftermathBurst.fx（由 VfxMaterials.TryConfigureSpriteField 绑定）：
//   MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 与爆炸版相反：环从外缘 0.96 向落点 0.10 收拢，亮度随进度上升（蓄力读条）。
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

    // 收缩：外缘 0.96 → 落点 0.10（先慢后快，最后一刻收紧）
    float ease = pow(t, 1.6f);
    float ringR = lerp(0.96f, 0.10f, ease);

    // 像素等宽：拉成方形时环不会一头粗一头细
    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float distPix = abs(g - ringR) * halfPx;

    float rim = 1.0f - saturate(distPix / 2.6f);
    float glow = 1.0f - saturate((distPix - 1.5f) / 16.0f);
    glow *= glow;

    // 蓄力：越接近落点越亮
    float charge = 0.22f + 0.78f * t;

    // 落点内核：随进度慢慢浮出来
    float fill = saturate(1.0f - g / max(ringR, 1e-3f));
    float fillMask = fill * fill * 0.40f * t;

    // 6 根慢转刻度（提示"在锁定"）
    float ticks = pow(saturate(cos((ang + uTime * 0.9f) * 6.0f)), 24.0f);
    ticks *= 1.0f - saturate(abs(g - 0.84f) * 9.0f);

    // 噪声丝：让预警环不是完美圆
    float2 nUV = float2(ang * 0.31830988f + uTime * 0.05f, g * 2.2f - t * 1.3f);
    float fil = saturate(pow(saturate(tex2D(uNoise, nUV).r), 0.60f) * 1.4f);

    float3 col = uColorMain * fillMask * 0.8f;
    col += uColorSecondary * (rim * charge + glow * 0.45f * charge);
    col += lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.70f) * (ticks * 0.9f + rim * fil * 0.6f) * charge;

    float alpha = saturate(rim * charge + fillMask + ticks * 0.7f);

    // 精灵边界淡出，防硬裁切
    float edge = 1.0f - smoothstep(0.92f, 1.0f, g);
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

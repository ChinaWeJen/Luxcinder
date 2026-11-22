// NightmareDreamFog.fx — 梦魇之核 · 二阶段「永夜之梦」雾爆（2026-11-20）
// 纯粹 procedural 的球形梦魇雾：旋转烟团 + 三条放射气流 + 爆开冲击环 + 中心核闪。
// 契约走 SpriteField 家族（MatrixTransform / uSpriteSize / uColorMain / uColorSecondary），
// 噪声固定取 s1（LuxNoiseTextures.Soft，RGB 灰度），读 .r 才有变化。

sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;      // 0 → 1 整个 180t 序列
float uCharge;        // 0 → 1 爆开前充能
float uBurst;         // 0 → 1 爆开进度（smoothstep 过）
float uOpacity;       // 整体不透明度（已含淡入淡出）
float2 uSpriteSize;   // 精灵屏幕像素尺寸（= C# 尺寸 × zoom）
float3 uColorMain;    // 暗部主题色
float3 uColorSecondary;
float3 uStream0;      // 三条放射气流方向（单位向量，屏幕坐标 Y 向下）
float3 uStream1;
float3 uStream2;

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

// 单条放射气流：越远越宽，根部收尖，末端散掉
float StreamMask(float2 p, float3 dir) {
    float2 d = normalize(dir.xy);
    float along = dot(p, d);
    float across = abs(p.x * d.y - p.y * d.x);
    float halfWidth = 0.055f + max(along, 0.0f) * 0.24f;
    float body = smoothstep(0.02f, 0.16f, along) * (1.0f - smoothstep(0.42f, 1.0f, along));
    float width = 1.0f - smoothstep(halfWidth * 0.45f, halfWidth, across);
    return body * width;
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 p = (uv - 0.5f) * 2.0f;
    float g = length(p);
    float ang = atan2(p.y, p.x);
    float t = uTime;

    // 极角坐标采样：螺旋相位（半径参与角度）→ 漩涡状烟团，而不是三向扇形
    float swirl = (ang + g * 2.2f - t * 0.55f) * 0.15915494f;
    // uStream1/uStream2 只用于轻微相位偏置（保活 uniform，不再画三条对称气流）
    float phaseBias = (uStream1.x + uStream2.y) * 0.07f;
    float nA = tex2D(uNoise, float2(frac(swirl * 3.0f + g * 0.24f - t * 0.052f), frac(g * 1.35f - t * 0.190f))).r;
    float nB = tex2D(uNoise, float2(frac(swirl * 5.0f - g * 0.31f + t * 0.081f + phaseBias), frac(g * 2.10f + t * 0.115f + 0.37f))).r;
    float nC = tex2D(uNoise, float2(frac(swirl * 9.0f + g * 0.52f - t * 0.135f), frac(g * 3.20f - t * 0.093f + 0.71f))).r;

    float smoke = saturate(nA * 0.58f + nB * 0.32f + nC * 0.22f);
    // 宽羽化（Infernum Gas 思路：低对比噪声 × 软遮罩，不做硬阈值）
    smoke = smoothstep(0.16f, 0.90f, smoke);

    // 雾团外形：软遮罩（宽径向衰减），不是硬裁圆
    float cloudRadius = lerp(0.72f, 1.10f, saturate(uBurst));
    float shape = pow(saturate(1.0f - g / cloudRadius), 1.75f);
    float cloud = smoke * shape;

    // 中心核闪
    float core = exp(-g * g * 24.0f);
    float coreBoost = saturate(uCharge * 0.65f + uBurst * 0.85f);

    // 单条不对称气流（不再三条 120° 扇形）
    float wisp = StreamMask(p, uStream0)
        * saturate(nB * 1.35f - 0.10f)
        * saturate(uBurst * 1.5f);

    // 爆开冲击环（像素等宽，方形拉伸也不会一头粗）
    float ringR = lerp(0.06f, 0.98f, saturate(uBurst));
    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float ring = 1.0f - saturate(abs(g - ringR) * halfPx / 6.0f);
    ring *= saturate(1.0f - uBurst * 0.45f);

    float3 col = uColorMain * cloud * 0.80f;
    col += uColorSecondary * (cloud * (0.32f + 0.85f * nB) + core * (0.55f + 0.75f * coreBoost) + ring * 0.95f);
    col += lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.62f) * (core * core * 0.85f + wisp * 0.75f);

    float alpha = saturate(cloud * 0.92f + core * 0.90f + wisp * 0.60f + ring * 0.85f);
    // uProgress 参与呼吸包络（同时保证该 uniform 不被 fxc 优化掉，否则绑定会失效）
    alpha *= saturate(uOpacity) * input.color.a * (0.92f + 0.08f * sin(uProgress * 6.2831853f));

    // 精灵边界羽化：超宽羽化，方形四角也不硬裁
    float edge = 1.0f - smoothstep(0.92f, 1.12f, g);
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

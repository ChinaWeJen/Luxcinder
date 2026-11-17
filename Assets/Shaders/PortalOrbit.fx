// PortalOrbit.fx — 名字轨道专用·IceRiftPortal 去芯版
// 与 IceRiftPortal.fx 的区别：
//   1) 磁盘内部填充（漩涡内容物/白核）全部不画，只保留 rim 亮圈 + 外圈流光 + 柔光；
//   2) 环带宽度按**像素距离**算（SDF 近似），不再按归一化半径 ——
//      椭圆被拉扁时（74×21）上下弧不会细成 2px、两端不会粗成 8px；
//   3) 配色参数化（uColorMain/uColorSecondary），主题色由 C# 传入。
// 勿动 IceRiftPortal.fx（世界传送门共用本体）。

sampler uImage0 : register(s0);
sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;
float2 uSpriteSize;      // 精灵在屏幕上的像素尺寸（= C# 的 scale，因为 1×1 像素被拉伸）
float3 uColorMain;       // 暗部（主题主色，C# 传入）
float3 uColorSecondary;  // 亮部（主题次色，C# 传入）

// 环半径所在的归一化位置（= 1.35 分母的倒数 × ... 与 IceRiftPortal 的 r=length(p)*1.35 对应）
static const float RING_RADIUS = 0.3705f;
static const float RIM_HALF_WIDTH = 1.5f;   // 亮圈半宽（像素）
static const float GLOW_WIDTH = 5.0f;       // 环外柔光宽度（像素）
static const float SPIN_REV_PER_SEC = 2.2f; // 环体自转速度（圈/秒，"高速转动"就靠这个）
static const float SPIN_TAIL_POW = 7.0f;    // 拖尾长度：越大尾巴越短
static const float SPIN_RIM_GAIN = 1.05f;   // 亮弧对 rim 的增益
static const float SPIN_GLOW_GAIN = 1.20f;  // 亮弧对柔光的增益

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
    float2 p = centered * 2.0f;                       // [-1,1]

    // ===== 像素距离场：椭圆（半轴 = uSpriteSize * RING_RADIUS）=====
    float2 radii = max(uSpriteSize * RING_RADIUS, float2(1.0f, 1.0f));
    float2 pix = centered * uSpriteSize;              // 距中心像素偏移
    float2 e = pix / radii;                           // 归一化椭圆坐标（=1 落在 rim 上）
    float g = length(e);
    float2 gradE = e / radii;
    float distPix = abs(g - 1.0f) / max(length(gradE), 1e-4f);  // 到 rim 的近似像素距离

    float progress = saturate(uProgress);

    // ===== 环体高速自转：沿椭圆绕圈飞驰的亮弧 + 拖尾 =====
    // e 已归一化成"圆"，atan2 得到的就是环上的角度参数；除以 2π 换成"第几圈"。
    float ringRev = atan2(e.y, e.x) * 0.15915494f;    // 1/(2π)
    float spinRev = uTime * SPIN_REV_PER_SEC;         // 头部已经转过的圈数
    float head1 = frac(ringRev - spinRev);            // 0 = 弧头，越接近 1 越靠后（拖尾）
    float head2 = frac(ringRev - spinRev + 0.5f);     // 第二道，对侧
    float comet = max(pow(saturate(1.0f - head1), SPIN_TAIL_POW),
                      pow(saturate(1.0f - head2), SPIN_TAIL_POW));

    // ===== 流光噪声（沿用旧版采样，保留换色观感）=====
    float r = g * 1.35f;
    float swirlRotation = r * 14.0f - uTime * 4.0f;
    float sinA = sin(swirlRotation);
    float cosA = sin(swirlRotation + 1.57f);
    float2x2 rotMatrix = float2x2(cosA, -sinA, sinA, cosA);
    float2 swirlUV = mul(p, rotMatrix) * 0.5f + 0.5f;
    float4 swirlNoise = lerp(tex2D(uNoise, swirlUV), tex2D(uNoise, swirlUV * 2.3f + 0.37f), 0.5f);
    float noiseMask = saturate(pow(swirlNoise.r, 0.6f) * 1.2f);

    float4 portal = float4(0.0f, 0.0f, 0.0f, 0.0f);

    // ===== rim：像素等宽的亮圈（亮度带自转调制，才是"看得见在转"）=====
    float rim = 1.0f - saturate(distPix / RIM_HALF_WIDTH);
    float rimBoost = 0.45f + SPIN_RIM_GAIN * comet;
    float3 rimColor = lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.2f + 0.55f * comet);  // 弧头更白
    portal.rgb += rimColor * rim * rimBoost;
    portal.a += rim * rimBoost;

    // ===== 环外柔光 + 流光（只在 rim 外侧，内侧保持空）=====
    float outside = saturate((g - 1.0f) * 40.0f);
    float glow = (1.0f - saturate((distPix - RIM_HALF_WIDTH * 0.5f) / GLOW_WIDTH)) * outside;
    glow *= 0.6f + 0.4f * noiseMask;
    glow *= 0.65f + SPIN_GLOW_GAIN * comet;           // 亮弧拖着光晕一起跑

    portal.rgb += lerp(uColorMain, uColorSecondary, 0.35f) * glow * 0.85f;
    portal.a += glow * 0.35f;

    float streak = tex2D(uNoise, float2(centered.x * 2.4f, centered.y * 6.0f)).b;
    portal.rgb += lerp(uColorSecondary, uColorMain, 0.35f) * streak * streak * glow * 1.3f;
    portal.a += streak * glow * 0.25f;

    // ===== 精灵边界淡出（防裁切硬边）=====
    float borderR = length(p);
    float edgeFade = 1.0f - smoothstep(0.86f, 1.0f, borderR);
    portal.rgb *= edgeFade;
    portal.a *= edgeFade;

    portal.a *= saturate(progress * 3.0f);

    return portal * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

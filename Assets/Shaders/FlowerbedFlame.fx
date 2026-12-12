// FlowerbedFlame.fx — 花丛「紫焰」测试版：噪声驱动的火舌 + 白热底 + 火星
// 契约同 RadialPulse / BombardBurst（VfxMaterials.TryConfigureSpriteField）：
//   MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 说明：uv 的 y=0 是顶部、y=1 是底部（贴图坐标），火焰从底部往上烧。
sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;        // 整体强度（0 = 灭）
float2 uSpriteSize;     // 四边形尺寸（世界像素，含 zoom）
float3 uColorMain;      // 底部亮色（偏白紫）
float3 uColorSecondary; // 顶部暗色（深紫）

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
    return frac(sin(n * 127.1f + 31.7f) * 43758.5453f);
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float t = uTime;
    float strength = saturate(uProgress);

    // 火舌宽度按四边形长宽比修正，避免细长条被拉成一片
    float aspect = clamp(uSpriteSize.x / max(uSpriteSize.y, 1.0f), 0.25f, 4.0f);
    float2 p = float2(uv.x, uv.y);

    // 两层噪声：低频整体起伏 + 高频撕裂
    float n1 = tex2D(uNoise, float2(p.x * (2.2f * aspect) + t * 0.06f, p.y * 1.6f - t * 0.85f)).r;
    float n2 = tex2D(uNoise, float2(p.x * (5.5f * aspect) - t * 0.11f, p.y * 3.4f - t * 1.65f)).r;
    float n = n1 * 0.68f + n2 * 0.32f;

    // 每列独立脉动，火舌才会一簇簇地窜
    float col = Hash11(floor(p.x * (14.0f * aspect)));
    float flicker = 0.80f + 0.20f * sin(t * 6.5f + col * 24.0f);

    // 从底部算起的高度（0 = 底，1 = 顶）
    float fromBase = 1.0f - p.y;
    float height = (0.30f + 0.62f * n) * flicker;

    float flame = saturate((height - fromBase) * 5.5f);
    // 水平边缘羽化，避免两侧出现直边
    flame *= smoothstep(0.0f, 0.10f, p.x) * smoothstep(1.0f, 0.90f, p.x);

    // 白热底芯：底部 40% 高度内最亮
    float core = saturate(1.0f - fromBase / max(height * 0.45f, 0.001f));
    core *= core;

    float3 colTop = uColorSecondary;
    float3 colBottom = lerp(uColorMain, float3(1.0f, 1.0f, 1.0f), 0.55f);
    float3 rgb = lerp(colBottom, colTop, saturate(fromBase * 1.7f));
    rgb = lerp(rgb, float3(1.0f, 1.0f, 1.0f), core * 0.75f);

    // 火星：稀疏亮点随上升抖动
    float sparkCell = Hash11(floor(p.x * (26.0f * aspect)) + floor(t * 9.0f) * 3.1f);
    float spark = step(0.965f, sparkCell) * saturate(1.0f - abs(frac(fromBase * 2.2f - t * 0.6f) - 0.5f) * 3.0f);
    spark *= flame;
    rgb += float3(1.0f, 0.85f, 1.0f) * spark * 1.8f;

    float alpha = saturate(flame * (0.55f + 0.75f * core) + spark * 0.8f) * strength;

    rgb *= 1.35f;
    return float4(rgb, alpha) * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

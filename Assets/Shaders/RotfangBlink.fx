// 腐牙匕首 · 处决闪现的「空间撕裂」（2026-11-23）
// 契约同 RotfangCharge.fx（SpriteFieldMaterial）：MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 用法：一枚拉长的四边形，从起点中点画到终点中点；+X 方向 = 闪现方向。
// 造型：沿 +X 撕开的一道裂缝（先沿程撕开、再愈合），中轴白热带、边缘毛刺、外层紫光。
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
    float2 p = (uv - 0.5f) * 2.0f;      // x = 沿撕裂方向 [-1,1]，y = 横向
    float along = p.x;
    float across = p.y;
    float t = saturate(uProgress);

    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float px = 1.6f / max(halfPx, 1.0f);

    // 撕开 → 撑住 → 愈合
    float open = smoothstep(0.0f, 0.22f, t) * (1.0f - smoothstep(0.52f, 1.0f, t));

    // 沿程"拉开"的前锋：从起点往终点推进
    float reveal = saturate(t / 0.34f);
    float front = lerp(-1.0f, 1.05f, reveal);
    float inside = smoothstep(front + 0.10f, front - 0.04f, along);

    // 两道噪声：低频决定裂纹走向，高频决定毛刺
    float nA = tex2D(uNoise, float2(along * 1.35f + uTime * 0.45f, 0.21f)).r;
    float nB = tex2D(uNoise, float2(along * 4.10f - uTime * 0.90f, 0.63f)).r;

    float center = (nA - 0.5f) * 0.14f;
    float taper = pow(saturate(1.0f - abs(along)), 0.55f);
    float halfW = (0.05f + 0.26f * taper) * (0.55f + 0.75f * nA) * open + px;

    float d = abs(across - center);

    float core = saturate(1.0f - d / max(halfW * 0.30f, 1e-4f));
    float glow = saturate(1.0f - d / max(halfW, 1e-4f));
    glow *= glow;

    // 毛刺：高频噪声往外扎的短线
    float spikeMask = saturate((nB - 0.52f) * 3.2f);
    float spike = saturate(1.0f - d / max(halfW * (1.0f + spikeMask * 2.2f), 1e-4f));

    core *= inside;
    glow *= inside;
    spike *= inside * spikeMask;

    float3 col = 0.0f;
    col += lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.90f) * core * 1.70f;
    col += uColorSecondary * glow * 0.85f;
    col += uColorMain * spike * 0.55f;

    float alpha = saturate(core + glow * 0.60f + spike * 0.35f);

    // 两端收口 + 上下边界淡出，防硬裁切
    float ends = smoothstep(-1.02f, -0.88f, along) * (1.0f - smoothstep(0.88f, 1.02f, along));
    float edge = (1.0f - smoothstep(0.94f, 1.0f, abs(across))) * ends;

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

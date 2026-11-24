// 腐牙匕首 · 藏势「成长之 <」（2026-11-23 四代）
// 契约同 RadialPulse.fx（由 VfxMaterials.TryConfigureSpriteField 绑定）：
//   MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary
// 造型：每层多长出一枚「<」形尖角，越新的越大越亮；底衬旋涡 UV 扭曲的暗雾 + 顶点白热核。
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

// 一个「<」：顶点在 v，两臂朝 +X 张开 halfAngle，臂长 len、根部半厚 thick（尖端收细）
float ChevronMask(float2 p, float2 v, float halfAngle, float len, float thick)
{
    float2 d = p - v;
    float ca = cos(halfAngle);
    float sa = sin(halfAngle);
    float2 u1 = float2(ca, sa);
    float2 u2 = float2(ca, -sa);

    float t1 = dot(d, u1);
    float t2 = dot(d, u2);
    float c1 = abs(d.x * u1.y - d.y * u1.x);
    float c2 = abs(d.x * u2.y - d.y * u2.x);

    bool first = c1 <= c2;
    float along = first ? t1 : t2;
    float across = first ? c1 : c2;

    float taper = saturate(1.0f - along / max(len, 1e-4f));
    float half = thick * (0.28f + 0.72f * taper);

    float body = saturate(1.0f - across / max(half, 1e-4f));
    body *= smoothstep(0.0f, 0.05f * len, along);
    body *= 1.0f - smoothstep(0.86f * len, len, along);
    return body;
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 p = (uv - 0.5f) * 2.0f;
    float g = length(p);
    float t = saturate(uProgress);
    float layers = t * 5.0f;

    float halfPx = max(uSpriteSize.x, uSpriteSize.y) * 0.5f;
    float aa = 1.6f / max(halfPx, 1.0f);     // 像素级抗锯齿，保证笔尖不糊

    float3 col = 0.0f;
    float alpha = 0.0f;

    // ① 底衬：UV 扭曲的暗雾（扭转角随半径倒数增大，只在尖角后面做形状，不抢戏）
    float bend = (0.45f + 1.05f * t) / (0.45f + g);
    float cb = cos(bend);
    float sb = sin(bend);
    float2 rp = float2(p.x * cb - p.y * sb, p.x * sb + p.y * cb);
    float haze = saturate(pow(saturate(tex2D(uNoise, rp * 1.35f + float2(uTime * 0.05f, -uTime * 0.04f)).r * 1.25f), 1.8f));
    float hazeMask = smoothstep(0.10f, 0.34f, g) * (1.0f - smoothstep(0.62f, 0.95f, g));
    col += uColorMain * haze * hazeMask * (0.30f + 0.70f * t) * 0.85f;
    alpha += haze * hazeMask * (0.30f + 0.70f * t) * 0.45f;

    // ② 成长之「<」：每层一枚，逐层点亮（几何镜像到 +X，让 "<" 的尖端顺着匕首指向）
    float2 q = float2(-p.x, p.y);
    [unroll]
    for (int k = 0; k < 5; k++)
    {
        float lk = (float)k;
        float appear = saturate(layers - lk);
        float grow = 0.45f + 0.55f * appear;                    // 出生时从内向外长开

        float2 vertex = float2(-0.06f - lk * 0.135f, 0.0f);
        float len = (0.78f + lk * 0.085f) * grow;
        float thick = (0.075f + lk * 0.010f) * (0.60f + 0.40f * appear) + aa;

        float m = ChevronMask(q, vertex, radians(37.0f), len, thick);

        // 沿臂流动的断口，免得整条死板
        float brk = 0.72f + 0.28f * sin(dot(q, float2(2.9f, 2.1f)) * 7.0f - uTime * 5.0f + lk * 1.7f);
        m *= brk;

        float weight = appear * (0.55f + 0.45f * (lk + 1.0f) / 5.0f);
        col += lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.55f) * m * weight * 1.05f;
        alpha += m * weight * 0.85f;
    }

    // ③ 顶点白热核（握刀那只手的位置）
    float coreR = 0.055f + 0.075f * t;
    float core = pow(saturate(1.0f - length(q - float2(-0.06f - 0.135f * max(layers - 1.0f, 0.0f), 0.0f)) / coreR), 2.2f);
    float full = smoothstep(0.92f, 1.0f, t);
    col += lerp(uColorSecondary, float3(1.0f, 1.0f, 1.0f), 0.88f) * core * (0.75f + 0.55f * full) * 1.25f;
    alpha += core * 0.90f;

    float edge = 1.0f - smoothstep(0.90f, 1.0f, g);
    return float4(col, saturate(alpha)) * edge * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

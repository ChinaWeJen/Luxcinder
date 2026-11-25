// SweepCharge.fx — 梦魇核心 · 120° 扫射前的「长条粒子蓄力」
// 契约同 LaserBeam：uNoise(s1) / uWorldViewProjection / uTime，technique 名 Technique1
// 绘制端用 LuxPrimitiveTrail（顶点 TEXCOORD = (沿长进度, 横截面, 半宽)）
sampler uNoise : register(s1);

matrix uWorldViewProjection;
float uTime;
float uProgress;        // 蓄力进度 0→1
float3 uColdColor;      // 初期冷色（紫）
float3 uHotColor;       // 临近发射的热色（品红）
float3 uCoreColor;      // 中心白热核

struct VertexShaderInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float3 TextureCoordinates : TEXCOORD0;
};

struct VertexShaderOutput
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float3 TextureCoordinates : TEXCOORD0;
};

VertexShaderOutput VertexShaderFunction(in VertexShaderInput input)
{
    VertexShaderOutput output = (VertexShaderOutput)0;
    output.Position = mul(input.Position, uWorldViewProjection);
    output.Color = input.Color;

    float halfWidth = max(abs(input.TextureCoordinates.z), 0.0001);
    float across = (input.TextureCoordinates.y - 0.5) / halfWidth + 0.5;
    output.TextureCoordinates = float3(input.TextureCoordinates.x, across, input.TextureCoordinates.z);
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 uv = input.TextureCoordinates.xy;
    float p = saturate(uProgress);
    float t = uTime;

    // 横截面收边：中心亮、边缘羽化
    float across = abs(uv.y * 2.0 - 1.0);
    float edge = pow(saturate(1.0 - across), 1.7);

    // 两端收尖：原点略亮，远端（tip）渐隐
    float head = smoothstep(0.0, 0.035, uv.x);
    float tail = smoothstep(1.0, 0.72, uv.x);
    float shape = head * tail;

    // 三档粒子：沿长度滚动（越蓄越快），并整体向原点收
    float flow = t * lerp(0.55, 2.4, p);
    float n1 = tex2D(uNoise, float2(frac(uv.x * 7.0 + flow), uv.y * 0.55 + 0.21)).r;
    float n2 = tex2D(uNoise, float2(frac(uv.x * 19.0 + flow * 1.8), uv.y * 1.15 + 0.53)).r;
    float n3 = tex2D(uNoise, float2(frac(uv.x * 43.0 + flow * 3.2), uv.y * 1.80 + 0.81)).r;

    float streak = saturate((n1 - 0.52) * 2.6);   // 主束
    float spark  = saturate((n2 - 0.58) * 2.8);   // 粒子
    float dust   = saturate((n3 - 0.62) * 3.0);   // 细尘

    // 越接近发射，能量越往原点堆
    float gather = pow(saturate(1.0 - uv.x), lerp(0.45, 1.7, p));
    float energy = streak * 0.9 + spark * 0.7 + dust * 0.5;

    // 颜色：冷紫 → 热品红；中心叠白热
    float3 tint = lerp(uColdColor, uHotColor, p);
    float core = pow(saturate(1.0 - across), 7.0) * gather * p;
    float3 rgb = tint * (0.55 + energy * 1.25) * (0.30 + 0.95 * p);
    rgb += lerp(tint, uCoreColor, 0.85) * core * 1.5;

    float alpha = edge * shape * (0.16 + energy * 0.95) * (0.22 + 0.78 * p) * color.a;
    return float4(rgb * alpha, 1.0);
}

technique Technique1
{
    pass TrailPass
    {
        VertexShader = compile vs_2_0 VertexShaderFunction();
        PixelShader = compile ps_2_0 PixelShaderFunction();
    }
}

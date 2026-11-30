// 屏幕碎裂 · 碎片回贴版（2026-11-30，移植自 Phantom 的 ScreenShatterShardShader.fx，去掉 Luminance 依赖）
// 采样槽 s1 = 碎裂前的屏幕快照；每个顶点 NORMAL 三元组当"到三条边的权重"：
//   proximity = min(x,y,z) → 越靠三角形边越小 → 边缘 UV 错位 + 边缘 alpha 柔化
sampler2D uSnapshot : register(s1);

float4x4 uWorldViewProjection;
float uDistortion;

struct VS_INPUT
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float3 TextureCoordinates : TEXCOORD0;
    float3 Normal : NORMAL0;
};

struct VS_OUTPUT
{
    float4 Position : SV_POSITION;
    float4 Color : COLOR0;
    float3 TextureCoordinates : TEXCOORD0;
    float3 Normal : NORMAL0;
};

VS_OUTPUT VS_Main(VS_INPUT input)
{
    VS_OUTPUT output = (VS_OUTPUT)0;
    output.Position = mul(input.Position, uWorldViewProjection);
    output.Color = input.Color;
    output.TextureCoordinates = input.TextureCoordinates;
    output.Normal = input.Normal;
    return output;
}

float4 PS_Main(VS_OUTPUT input) : COLOR0
{
    float4 color = input.Color;
    float2 coords = input.TextureCoordinates.xy;

    float3 triangleCoords = input.Normal;
    float proximityToEdge = min(min(triangleCoords.x, triangleCoords.y), triangleCoords.z);

    // 边缘 UV 错位：玻璃内部的折射错觉，保留。
    float edgeDistortion = smoothstep(0.4, 0.0, proximityToEdge);
    float4 sample = tex2D(uSnapshot, coords - edgeDistortion * uDistortion * 2.0);

    // 碎片边缘：柔化淡出。
    // 贴边 alpha 只留 25%，在 6% 碎片高度内渐变回完全不透明 —— 接缝变成一条软边，
    // 不再给每片勾硬轮廓；同时边缘仍然"有一点不透明"，不会整圈漏成透明。
    float edgeSoft = smoothstep(0.0, 0.06, proximityToEdge);
    sample.a *= lerp(0.25, 1.0, edgeSoft);

    return sample * color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

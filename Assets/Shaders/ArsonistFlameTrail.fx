// ArsonistFlameTrail.fx — 纵火者抛弓的火尾（2026-12-14）
// 契约与 BloodSlashTrail / MuzzleSpark 相同（LuxPrimitiveTrail 裸 primitive）：
//   uWorldViewProjection / uTime / uNoise(s1) / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾 → 1 头），TEXCOORD.y = 按宽度编码的横截面，z = 该点半宽
// 来源：横截面 + 沿轨迹滚动的骨架取自 Calamity ImpFlameTrail.fx
//       （Effects/ImpFlameTrail.fx，pow(sin(πy), lerp(3,10)) 横截面 + 噪声沿轨迹滚动）。
// 为什么要换：ImpFlameTrail 那套把横截面削成一根「弦」，再乘 0.25~1 的噪声当闪动，
//   在这条火尾上观感就是「一根带雪花点的绳子 + 一段一段的空隙」。
// 本文件的改动（按症状对账）：
//   ① 横截面改成柔软粗体 pow(1-|side|, 1.15)，不再削成细弦 → 火带是有厚度的体；
//   ② 噪声只啃两侧（edgeMask），中心保持连续 → 有火舌毛边、但不会断成虚线；
//   ③ 整条火舌按低频噪声横向摆动（尾端摆幅大、头部钉在弓上），带出火苗甩动；
//   ④ 颜色在 shader 内做 ember → flame → 白热芯的渐变，C# 只给基色和强度。
// Additive 是 (SrcAlpha, One)：这里返回 alpha = 1，亮度全部预乘进 rgb，避免被 alpha 二次压暗。
sampler uNoise : register(s1);

matrix uWorldViewProjection;
float uTime;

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
    output.TextureCoordinates = input.TextureCoordinates;
    // 把按宽度编码的横截面还原到 0~1（同 MuzzleSpark / BloodSlashTrail）
    output.TextureCoordinates.y = (output.TextureCoordinates.y - 0.5) / max(abs(input.TextureCoordinates.z), 0.0001) + 0.5;
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float4 tint = input.Color;
    float along = saturate(input.TextureCoordinates.x);
    float across = saturate(input.TextureCoordinates.y);
    float side = across * 2.0 - 1.0;

    // ---- 1) 横向摆动：整条火舌被噪声左右甩动（头端钉住，尾端最活） ----
    float wobbleNoise = tex2D(uNoise, float2(frac(along * 0.9 - uTime * 0.55), 0.17)).r - 0.5;
    float wobble = wobbleNoise * 1.05 * (1.0 - along * 0.75);
    float wobbleAmount = abs(wobble);
    // 既缩窄又横移，保证火体不会被带状几何的边界硬切
    side = side * (1.0 - wobbleAmount) - wobble * 0.9;

    // ---- 2) 两层滚动噪声：慢团块定形状，快噪声出细碎火舌 ----
    float slow = tex2D(uNoise, float2(frac(along * 1.65 - uTime * 1.15), across * 0.65 + 0.10)).r;
    float fast = tex2D(uNoise, float2(frac(along * 4.20 - uTime * 3.10), across * 0.45 + 0.58)).r;

    // ---- 3) 柔软粗横截面（中心实、边缘柔），这是和「细弦」最大的区别 ----
    float body = pow(saturate(1.0 - abs(side)), 1.15) * 1.45;

    // ---- 4) 只在两侧用噪声啃边：火舌毛边，但中心连续，不会一截一截 ----
    float edgeMask = smoothstep(0.15, 0.90, abs(side));
    float bite = (slow - 0.5) * 1.00 + (fast - 0.5) * 0.55;
    body = saturate(body + bite * edgeMask * lerp(0.90, 1.25, along));

    // ---- 5) 沿轨迹的生命曲线：尾端化开，头部收紧 ----
    float tailFade = smoothstep(0.0, 0.10, along) * (0.30 + 0.70 * pow(along, 0.65));
    float heat = smoothstep(0.30, 1.0, along);
    float flicker = 0.72 + 0.55 * slow;

    // ---- 6) 配色：暗红余烬 → 基色火焰 → 中心白热芯（只有芯发白，外体保持橙红） ----
    float3 emberColor = tint.rgb * 0.45;
    float3 flameColor = tint.rgb;
    float3 hotColor = lerp(tint.rgb, float3(1.0, 0.95, 0.84), 0.80);
    float coreBand = pow(saturate(1.0 - abs(side) * 3.20), 2.0);

    float3 rgb = lerp(emberColor, flameColor, saturate(body * 1.25));
    rgb = lerp(rgb, hotColor, heat * coreBand * 0.75);

    float energy = body * tailFade * flicker * tint.a;
    return float4(rgb * energy * 1.35, 1.0);
}

technique Technique1
{
    pass ArsonistFlameTrailPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

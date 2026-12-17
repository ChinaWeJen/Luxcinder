// FlowerbedFlameTrail.fx — 花丛烟雾场（primitive 契约）
//   sampler uNoise(s1) / matrix uWorldViewProjection / float uTime / technique Technique1
// 顶点 TEXCOORD 直接是 **世界坐标 / 420**（C# 端写入）⇒ 二维世界图案，横带竖带一致。
// 2026-12-16：花纹从「精神污染（同心环/螺旋/血管/眼窝）」换成烟雾——
//   参考主菜单版本字烟雾 Assets/Shaders/MenuVersionMist.fx 的 Fog()：
//   coarse/detail 两层云团 + veil 断层 + plume/curl/ribbon 权重（暗烟尘 + 亮烟 + 细丝），
//   纹理换成主菜单烟雾同款软云噪声 SoftNoise（RGB 灰度，读 .r）。
sampler uNoise : register(s1);

matrix uWorldViewProjection;
float uTime;
float3 uAccent;      // 互补色点缀（黄紫配色用）
float uAccentMode;  // 0 = 暗烟压深；1 = 暗烟混入 uAccent
float4 uClearRect;   // 战斗区净空矩形（世界坐标 xy=min, zw=max）：中间是玩家战斗区域，不铺烟
float uClearFade;    // 净空边缘到烟区的柔化宽度（世界像素）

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
    // 原样透传：不能用 z 重算 across，否则世界 Y 会被压成 0..1（竖条纹）
    output.TextureCoordinates = input.TextureCoordinates;
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 wp = input.TextureCoordinates.xy;   // 世界坐标 / 420
    float t = uTime;

    // 主菜单烟雾同款三层：粗云团 / 细云 / 细丝，各自错速漂移
    float coarse = tex2D(uNoise, wp * 0.72 + float2(-t * 0.016, 0.13)).r;
    float detail = tex2D(uNoise, wp * 1.70 + float2(-t * 0.032, 0.47)).r;
    float fiberNoise = tex2D(uNoise, wp * 3.60 + float2(-t * 0.055, 0.71)).r;

    // 阈值再压低 + 权重偏向粗云团 → 烟团更厚更连片。
    // SoftNoise 的亮度分布：中位数 0.48、p25 0.30、p10 只有 0.17——阈值定高一点，低噪声处就整片掉进洞，显得散。
    float veil = smoothstep(0.02, 0.62, coarse * 0.78 + detail * 0.22);
    float plume = smoothstep(0.04, 0.66, coarse * 0.70 + detail * 0.30);
    float core = smoothstep(0.10, 0.70, coarse * 0.72 + fiberNoise * 0.28);
    float wisp = smoothstep(0.68, 0.94, fiberNoise) * veil;

    // 三份权重（对应主菜单 Fog 的 darkMist / litMist / fiber）
    float darkMist = 0.65 * plume * veil + 0.17 * veil * coarse;
    float litMist = 0.31 * core * veil + 0.24 * veil * detail
        + 0.27 * plume * smoothstep(0.20, 0.63, 1.0 - coarse);
    float hotMist = 0.10 * wisp * core;

    // 底层填充：低噪声处也留一层薄烟，烟团之间连成一片，不再散成一块块
    float body = lerp(0.30, 1.0, veil) * (0.55 + 0.45 * plume);
    float fill = 0.40 * body;

    // 边缘柔化：顶点 alpha 先走 smoothstep（0/1 两端斜率为 0），噪声推挤幅度加大并叠第二层，
    // 原版 saturate(color.a + noise*0.45) 在两端会硬截断出一条直线边。
    float edgeNoise = tex2D(uNoise, wp * 1.30 + float2(0.13, -t * 0.026)).r;
    float edgeNoise2 = tex2D(uNoise, wp * 2.70 + float2(-0.08, -t * 0.040)).r;
    float edgeShape = edgeNoise * 0.68 + edgeNoise2 * 0.32;
    float gradBase = saturate(color.a + (edgeShape - 0.5) * 0.70);
    float grad = gradBase * gradBase * (3.0 - 2.0 * gradBase);

    // 配色：暗烟尘 = 顶点色压暗（互补色方案混入 uAccent）/ 亮烟 = 顶点色 / 细丝 = 提亮
    float3 soot = lerp(color.rgb * 0.30, uAccent, uAccentMode > 0.5 ? 0.85 : 0.30);
    float3 hot = lerp(color.rgb, float3(1.0, 1.0, 1.0), 0.42);

    float density = darkMist + litMist + hotMist + fill;
    float3 rgb = soot * (darkMist + fill) + color.rgb * litMist + hot * hotMist;

    // 软饱和（1 - exp）替代 saturate：密度再高也不会出现平板状的边界
    // 2026-12-16：全屏烟幕改为净空框后整片都是满密度叠加，亮度过高 → 降密度系数与颜色乘子
    float alpha = (1.0 - exp(-density * 1.35)) * grad;
    alpha *= 0.94 + 0.06 * sin(t * 2.6 + wp.x * 3.0 + wp.y * 2.0);

    // 战斗区净空：中间矩形内不画烟，矩形外完整铺满（含四角），边缘 uClearFade 柔化
    float2 wworld = wp * 420.0;
    float cdX = max(max(uClearRect.x - wworld.x, wworld.x - uClearRect.z), 0.0);
    float cdY = max(max(uClearRect.y - wworld.y, wworld.y - uClearRect.w), 0.0);
    float cd = max(cdX, cdY);
    float clearMask = saturate(cd / max(uClearFade, 1.0));
    clearMask = clearMask * clearMask * (3.0 - 2.0 * clearMask);
    alpha *= clearMask;

    return float4(rgb * 0.72 * alpha * 1.05, 1.0);
}

technique Technique1
{
    pass TrailPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

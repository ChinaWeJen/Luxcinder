// AlloySlashTrail.fx — 合金撕裂者重剑挥砍拖尾（2026-12-22 按 Infernum 拖尾模式重做：切割亮线 + 内层熔金噪斑）
// 契约同 BloodSlashTrail.fx（LuxPrimitiveTrail 顶点带）：
//   uNoise(s1) / uWorldViewProjection / uTime / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1，z = 半宽。
// 重剑是顺时针扫弧：LuxTrailBridge 的 side 在弧内侧，经 uFlip 还原后 outerness=1 是刀尖侧外缘、0 是握把侧内缘。
// 噪声 = ProceduralNoises.FractalNoise（RGB 灰度，A=255，无缝平铺）：
//   R = fBm（两层错位熔流 / 火舌），G = ridged fBm（合金冷纹 / 拉丝），B = turbulence（翻滚 / 火花 / 噪斑）。
//
// 参考先例（本地 InfernumMode-master/Assets/Effects/Primitives/，见 @infernum-study）：
//   - AresEnergySlashShader.fx：sin 横截面边缘衰减、双纹理错位噪声相乘提亮；
//   - SideStreakTrail.fx：高次幂 cos 切割亮线（越靠头越锐）、噪音驱动的内层不透明亮斑 + 前半段 bloom、沿轨迹幂次收尾。
// 改了什么：把两套骨架映射到我们的 uNoise 三通道与 uFlip 月牙；保留合金撕裂者暗铜→熔金 / 外缘银蓝冷边配色与
//   「内缘熔金热芯 + 外缘切割亮线」身份，接入高次幂切割线与云絮噪斑；为什么：旧版是通用噪声阈值堆叠，
//   缺少重剑应有的锐利切割线与内层沸腾金属层次。
sampler uNoise : register(s1);

matrix uWorldViewProjection;
float uTime;
float uFlip;   // 0 = 朝右劈（顺时针），1 = 朝左镜像劈（逆时针，横截面内外侧互换）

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

VertexShaderOutput VS_Main(in VertexShaderInput input)
{
    VertexShaderOutput output = (VertexShaderOutput)0;
    output.Position = mul(input.Position, uWorldViewProjection);
    output.Color = input.Color;
    output.TextureCoordinates = input.TextureCoordinates;
    // 把横截面坐标按当前宽度还原到 0~1（同 BloodSlashTrail）
    output.TextureCoordinates.y = (input.TextureCoordinates.y - 0.5) / max(abs(input.TextureCoordinates.z), 0.0001) + 0.5;
    return output;
}

float3 ScreenAdd(float3 acc, float3 tint, float amount)
{
    return acc + (1.0 - acc) * tint * saturate(amount);
}

float4 PS_Main(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 coords = input.TextureCoordinates.xy;
    float along = saturate(coords.x);       // 0 = 尾（旧），1 = 头（新）
    float acrossRaw = saturate(coords.y);
    // LuxTrailBridge 的顶点顺序（尾→头、顺时针扫弧）下 across=0 实际在弧外侧（刀尖侧）、
    // across=1 在内侧（握把侧）。翻转成 outerness：1 = 刀尖侧外缘，0 = 握把侧内缘。
    float outerness = lerp(1.0 - acrossRaw, acrossRaw, saturate(uFlip));
    float centerDist = abs(acrossRaw * 2.0 - 1.0); // 0 = 带宽中心，1 = 两侧边缘
    float t = uTime;

    // ---------------------------------------------------------------- Infernum 式噪声场
    // 熔流：R 两层错位滚动；G 冷纹；B 翻滚/点火
    float flowU = along * 1.35 - t * 0.55;
    float flowV = outerness * 1.10 + 0.13;
    float nA = tex2D(uNoise, float2(frac(flowU), frac(flowV))).r;
    float nB = tex2D(uNoise, float2(frac(flowU * 2.30 + 0.37), frac(flowV * 1.70 + 0.41))).r;
    float flow = nA * 0.65 + nB * 0.35;
    float churn = tex2D(uNoise, float2(frac(along * 0.95 - t * 0.42 + 0.19), frac(outerness * 1.45 + 0.27))).b;

    // AresEnergySlash 式双纹理错位噪声：一个正向滚动、一个交换 x/y 扫过，形成沿刀路被撕开的金属蚀纹
    float etchA = tex2D(uNoise, float2(frac(along * 1.55 + outerness * 0.12 - t * 0.48), frac(outerness * 1.25 + t * 0.18))).r;
    float etchB = tex2D(uNoise, float2(frac(outerness * 1.05 + t * 0.33 + 0.41), frac(along * 1.75 - t * 0.52 + 0.17))).b;
    float etch = saturate(etchA * 1.15 - etchB * 0.38 * outerness + 0.12);

    // G 冷纹拉丝
    float veinRaw = tex2D(uNoise, float2(frac(along * 1.70 - t * 0.36 + 0.08), frac(outerness * 0.90 + 0.44))).g;
    float vein = smoothstep(0.18, 0.90, veinRaw);
    float streak = tex2D(uNoise, float2(frac(along * 3.20 + t * 0.85), frac(outerness * 0.65 + 0.20))).g;

    // ---------------------------------------------------------------- 形状与 Infernum 亮线/噪斑
    // 横截面：内缘淡出、外缘收柔；再叠 sin 横截面羽化（AresEnergySlash 的对称 edgeTaper）
    float inner = smoothstep(0.0, 0.40, outerness);
    float outerSoft = 1.0 - smoothstep(0.93, 1.0, outerness);
    float body = inner * outerSoft;
    float crossTaper = pow(saturate(sin(acrossRaw * 3.14159265)), 0.85);
    float bodySoft = body * crossTaper;

    // 沿轨迹收口
    float tail = smoothstep(0.0, 0.20, along);
    float head = 1.0 - smoothstep(0.95, 1.0, along);
    float alongTaper = tail * head;

    // SideStreakTrail：高次幂 cos 切割亮线（峰在 outerness≈0.78，越靠头部越锐利）
    float cutPhase = saturate(cos((outerness - 0.78) * 4.8));
    float cutSharp = 34.0 + pow(along, 4.0) * 260.0;
    float cutLine = pow(cutPhase, cutSharp);

    // SideStreakTrail：内层噪斑 + 前段 bloom（越靠头越亮、噪声越大块）
    float blotchN = saturate(1.0 - sin(outerness * 3.14159265) + flow * 1.55 + churn * 0.55);
    float blotch = pow(max(blotchN, 0.001), 0.20);
    float innerBloom = pow(along, 0.30) * lerp(0.04, 0.52, blotch);
    float headBloom = 1.0 + smoothstep(0.50, 1.0, along) * 1.25;

    // ---------------------------------------------------------------- 配色 / 层次
    float3 hot = color.rgb;                       // 顶点色：暗铜 → 熔金
    float3 cool = float3(0.42, 0.80, 1.00);       // 银蓝合金冷边
    float3 molten = float3(1.00, 0.38, 0.10);     // 内缘熔金火舌
    float3 gold = float3(1.00, 0.58, 0.20);       // 噪斑/热芯暖金（别用偏白的黄，否则叠多了发灰绿）
    float3 starGold = float3(1.00, 0.76, 0.38);   // 火花

    // 用屏幕式叠加逐层上色，避免各层直接相加导致 R 先削顶、G/B 追上来把颜色洗成灰绿
    float3 light = float3(0.0, 0.0, 0.0);

    // 1) 暗铜→熔金主体，蚀纹/熔流给明暗纹理
    float3 warmBody = hot * (0.82 + 0.36 * flow) * (0.84 + 0.46 * etch);
    light = ScreenAdd(light, warmBody, bodySoft * (0.78 + 0.22 * flow));

    // 2) 内缘熔金火舌（宽 smoothstep 软阈值）
    float tongue = smoothstep(0.14, 1.00, flow * 0.85 + churn * 0.65) * 0.65;
    light = ScreenAdd(light, molten, tongue * (1.0 - smoothstep(0.48, 0.88, outerness)) * bodySoft * 0.78);

    // 3) 内层热芯（AresEnergySlash 式内部提亮，往暖金不往白抬）
    float coreMask = smoothstep(0.20, 0.55, outerness) * (1.0 - smoothstep(0.68, 0.88, outerness));
    light = ScreenAdd(light, gold, coreMask * (0.30 + 0.28 * flow) * (0.35 + 0.65 * tongue) * bodySoft * 0.62);

    // 4) 内层沸腾噪斑（SideStreakTrail 的 noisy blotches）
    light = ScreenAdd(light, gold, innerBloom * headBloom * bodySoft * (0.52 + 0.32 * flow));

    // 5) 外缘银蓝冷边（只占最外侧窄带）
    float outerRim = smoothstep(0.74, 0.92, outerness) * (1.0 - smoothstep(0.96, 1.0, outerness));
    light = ScreenAdd(light, cool, outerRim * (0.52 + 0.30 * flow));

    // 6) 切割亮线（冰蓝外刃，SideStreakTrail 高次幂 cos 线）
    float3 cutColor = float3(0.78, 0.94, 1.00);
    light = ScreenAdd(light, cutColor, cutLine * (0.92 + 0.25 * flow));

    // 7) 合金冷纹只铺在外半侧
    light = ScreenAdd(light, cool, vein * bodySoft * smoothstep(0.45, 0.90, outerness) * 0.34);

    // 8) 斜向金属高光带 + 拉丝（暖金）
    float band = pow(saturate(sin((along * 7.5 - t * 2.4) + outerness * 3.2 + flow * 1.8) * 0.5 + 0.5), 6.0);
    light = ScreenAdd(light, gold, band * bodySoft * 0.34 * (0.6 + 0.4 * streak));

    // 9) 稀疏火花：靠外缘（暖金）
    float sparkRaw = tex2D(uNoise, float2(frac(along * 9.0 + t * 1.7), frac(outerness * 2.3 + 0.61))).b;
    float sparkle = smoothstep(0.58, 0.94, sparkRaw) * 0.85;
    light = ScreenAdd(light, starGold, sparkle * smoothstep(0.35, 0.85, outerness) * 0.95);

    float3 rgb = light;

    // 尾部渐收、头部略亮：顶点色 alpha 已含渐变，再叠横截面/亮线调制
    float alpha = color.a * bodySoft * alongTaper * (0.52 + 0.48 * flow) * (0.66 + 0.40 * cutLine + 0.18 * innerBloom);
    return float4(rgb, alpha);
}

technique Technique1
{
    pass AlloySlashTrailPass
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

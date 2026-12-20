// AlloySlashTrail.fx — 合金撕裂者重剑挥砍拖尾（2026-12-14 重做）。
// 契约同 BloodSlashTrail.fx（LuxPrimitiveTrail 顶点带）：
//   uNoise(s1) / uWorldViewProjection / uTime / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1，z = 半宽。
// 重剑是顺时针扫弧：LuxTrailBridge 的 side 在弧内侧，所以 across=0 是握把侧内缘、
// across=1 是刀尖侧外缘。据此做真正的月牙：内缘熔金热芯淡出，外缘银蓝冷边 + 切割亮线。
// 2026-12-20：噪声换成通用分形杂色 FractalNoise（RGB 灰度，A=255，无缝平铺）：
//   R = fBm（两层错位熔流 / 火舌）
//   G = ridged fBm（合金冷纹 / 拉丝细丝）
//   B = turbulence（翻滚火舌 + 稀疏火花）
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

float4 PS_Main(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 uv = input.TextureCoordinates.xy;
    float along = saturate(uv.x);   // 0 = 尾（旧），1 = 头（新）
    // LuxTrailBridge 的顶点顺序（尾→头、顺时针扫弧）下，across=0 实际在弧外侧（刀尖侧）、
    // across=1 在内侧（握把侧）。这里翻转成 outerness：1 = 刀尖侧外缘，0 = 握把侧内缘。
    float across = saturate(uv.y);
    float outerness = lerp(1.0f - across, across, saturate(uFlip));

    // 月牙横截面：内缘淡出、外缘收柔，只在靠近刀尖的一侧保留一线切割亮边
    float inner = smoothstep(0.02, 0.58, outerness);
    float outerSoft = 1.0 - smoothstep(0.86, 1.0, outerness);
    float body = inner * outerSoft;
    float edgeD = (outerness - 0.78f) / 0.11f;
    float edgeBand = exp(-edgeD * edgeD);

    // 沿轨迹：尾部淡出、头部轻收，避免几何两端出现平切
    float tail = smoothstep(0.0, 0.22, along);
    float head = 1.0 - smoothstep(0.96, 1.0, along);

    // 分形熔流：R 通道 fBm 两层错位流动，叠 B 通道 turbulence 做翻滚火舌
    float flowU = frac(along * 1.35 - uTime * 0.55);
    float flowV = outerness * 1.10 + 0.13;
    float nA = tex2D(uNoise, float2(flowU, flowV)).r;
    float nB = tex2D(uNoise, float2(frac(flowU * 2.30 + 0.37), frac(flowV * 1.70 + 0.41))).r;
    float flow = nA * 0.65 + nB * 0.35;
    float churn = tex2D(uNoise, float2(frac(along * 0.95 - uTime * 0.42 + 0.19), frac(outerness * 1.45 + 0.27))).b;
    float tongue = pow(saturate(flow * 0.85 + churn * 0.65 - 0.14), 1.6);

    // 合金冷纹：G 通道 ridged fBm 撕出分叉细丝，沿拖尾向刀尖侧流动
    float vein = tex2D(uNoise, float2(frac(along * 1.70 - uTime * 0.36 + 0.08), frac(outerness * 0.90 + 0.44))).g;
    vein = pow(saturate(vein * 1.25 - 0.18), 2.2);

    // 金属拉丝：横向细纹沿轨迹缓慢流动（G 通道脊线更锐）
    float streak = tex2D(uNoise, float2(frac(along * 3.2 + uTime * 0.85), frac(outerness * 0.65 + 0.20))).g;

    float3 hot = color.rgb;                     // 顶点色：暗铜 → 熔金
    float3 cool = float3(0.62, 0.86, 1.00);     // 银蓝合金冷边

    // 冷热分区：内缘保留熔金，越往外越偏银蓝
    float3 rgb = lerp(hot, cool, smoothstep(0.42, 0.92, outerness) * 0.78);
    rgb *= 0.72 + 0.55 * flow;

    // 切割亮边：窄亮线，靠外缘更冷更白
    float3 edgeColor = lerp(float3(1.00, 0.86, 0.58), float3(0.86, 0.96, 1.00), smoothstep(0.55, 0.90, outerness));
    rgb += edgeColor * edgeBand * (0.38 + 0.34 * tongue);

    // 内缘熔流：金红火舌，只在内半侧
    rgb += float3(1.00, 0.42, 0.12) * tongue * (1.0 - smoothstep(0.55, 0.95, outerness)) * 0.55;

    // 合金冷纹只铺在外半侧，不盖过内缘熔金
    rgb += cool * vein * body * smoothstep(0.35, 0.90, outerness) * 0.26;

    // 轻微斜向金属高光带，给拖尾金属质感，不要压过主体
    float band = pow(saturate(sin((along * 7.5 - uTime * 2.4) + outerness * 3.2 + flow * 1.8) * 0.5 + 0.5), 6.0);
    rgb += cool * band * body * 0.28 * (0.6 + 0.4 * streak);

    // 稀疏火花：靠外缘，不切断月牙主体（B 通道 turbulence 取高阈值）
    float sparkle = pow(saturate(tex2D(uNoise, float2(frac(along * 9.0 + uTime * 1.7), frac(outerness * 2.3 + 0.61))).b * 1.85 - 1.10), 4.0);
    rgb += lerp(float3(1.00, 0.82, 0.45), cool, 0.35) * sparkle * smoothstep(0.35, 0.85, outerness) * 0.80;

    float alpha = color.a * body * tail * head * (0.55 + 0.45 * flow) * (0.72 + 0.38 * edgeBand);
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

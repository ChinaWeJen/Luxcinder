// BloodthirstySlashTrail.fx — 嗜血之刃挥舞拖尾（2026-12-20 外观重做：沸腾血月 · 血潮撕裂）
// 契约同 BloodSlashTrail.fx（LuxPrimitiveTrail 顶点带）：
//   uNoise(s1) / uWorldViewProjection / uTime / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1，z = 半宽。
// 横截面左右对称（两刀来回反扫，内外侧不能写死）。
//
// 视觉设计（彻底换稿）：
//   - 月牙轮廓被 R(fBm) 啃碎、沿刀路局部鼓胀收缩，不再是光滑椭圆截面；
//   - 暗血底潮（R 两层 + B 翻滚）+ B 低频凝结血块压暗；
//   - G(ridged fBm) 拉长成分叉血丝，带更亮的血丝芯；
//   - 两侧血边被噪声撕成一截一截，B 高频在边缘溅出血雾，血珠偏到两侧；
//   - 中央灼热锯齿亮芯带心跳脉动，斜向湿亮反光被 flow 切断。
// 噪声 = ProceduralNoises.FractalNoise（RGB 灰度，A=255，无缝平铺）：
//   R = fBm（血流 / 云絮），G = ridged fBm（血丝），B = turbulence（血块 / 溅射 / 血珠）。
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

VertexShaderOutput VS_Main(in VertexShaderInput input)
{
    VertexShaderOutput output = (VertexShaderOutput)0;
    output.Position = mul(input.Position, uWorldViewProjection);
    output.Color = input.Color;
    output.TextureCoordinates = input.TextureCoordinates;
    // 把横截面坐标按当前宽度还原到 0~1
    output.TextureCoordinates.y = (input.TextureCoordinates.y - 0.5) / max(abs(input.TextureCoordinates.z), 0.0001) + 0.5;
    return output;
}

float4 PS_Main(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 uv = input.TextureCoordinates.xy;
    float along = saturate(uv.x);       // 0 = 尾（旧），1 = 头（新）
    float across = saturate(uv.y);      // 0/1 = 两侧边缘，0.5 = 月牙中心
    float center = abs(across * 2.0 - 1.0); // 0 = 中心线，1 = 两侧边缘

    // ---------------------------------------------------------------- 分形噪声场
    float flowU = along * 1.55 - uTime * 0.82;
    float flowV = across * 1.20 + 0.17;
    float nA = tex2D(uNoise, float2(frac(flowU), frac(flowV))).r;
    float nB = tex2D(uNoise, float2(frac(flowU * 2.25 + 0.37), frac(flowV * 1.80 + 0.53))).r;
    float churn = tex2D(uNoise, float2(frac(along * 0.95 - uTime * 0.44 + 0.29), frac(across * 1.55 + 0.67))).b;
    float flow = nA * 0.58 + nB * 0.28 + churn * 0.14;
    float tongue = pow(saturate(flow * 1.44 - 0.20), 1.65);

    // 分叉血丝：G 通道 ridged fBm 沿轨迹拉长、被 flow 推歪；再取更亮的细芯
    float strandField = tex2D(uNoise, float2(frac(along * 3.60 - uTime * 1.55 + (nA - 0.5) * 0.24),
                                              frac(across * 0.82 + flow * 0.34 + 0.11))).g;
    float strand = pow(saturate(strandField * 1.30 - 0.24), 2.30);
    float strandCore = pow(saturate(strandField * 1.52 - 0.46), 4.2);

    // 凝结血块：B 低频
    float clotField = tex2D(uNoise, float2(frac(along * 2.10 + 0.21), frac(across * 1.60 + uTime * 0.10))).b;
    float clot = smoothstep(0.56, 0.88, clotField);

    // 边缘血雾 / 溅射：B 高频高阈值，只贴近两侧边缘
    float splashField = tex2D(uNoise, float2(frac(along * 2.60 + uTime * 0.30 + 0.43), frac(across * 2.10 + 0.59))).b;
    float splash = pow(saturate(splashField * 1.42 - 0.36), 3.0);

    // ---------------------------------------------------------------- 形状
    // 被 fBm 啃碎的月牙 + 沿刀路局部鼓胀
    float bodyRaw = saturate((1.0 - center) + (nA - 0.5) * 0.40 + (churn - 0.5) * 0.18);
    float body = bodyRaw * bodyRaw * (3.0 - 2.0 * bodyRaw);
    body = saturate(body * (0.80 + 0.30 * nA));

    // 两侧血亮边（被流动噪声撕成一截一截）+ 中央灼热锯齿亮芯（带心跳脉动）
    float edgeD = (center - 0.80) / 0.095;
    float rimBand = exp(-edgeD * edgeD);
    float rim = rimBand * (0.28 + 0.72 * smoothstep(0.24, 0.70, nA * 0.60 + churn * 0.40));
    float spineCenter = center + (nB - 0.5) * 0.12;
    float spine = pow(saturate(1.0 - spineCenter * 2.42), 7.5);
    float heartbeat = 0.74 + 0.26 * sin(uTime * 5.4 + along * 9.0);

    // 湿亮反光：斜向扫过、被 flow 切断的血光带
    float glintPhase = sin((along * 8.6 - uTime * 3.1) + center * 4.4 + flow * 2.0) * 0.5 + 0.5;
    float glint = pow(saturate(glintPhase), 9.0) * (0.34 + 0.66 * smoothstep(0.32, 0.76, flow));

    // 飞溅血珠：B 高阈值取稀疏拉长亮点，偏到两侧
    float seed = tex2D(uNoise, float2(frac(along * 10.5 + uTime * 1.9), frac(across * 3.6 + 0.61))).b;
    float twinkle = 0.68 + 0.32 * sin(uTime * 7.0 + along * 41.0);
    float drops = pow(saturate(seed * 1.96 - 1.15), 4.6) * twinkle * smoothstep(0.18, 0.72, center);

    // ---------------------------------------------------------------- 配色
    float3 hot = color.rgb;                            // 顶点色：暗红 → 亮红
    float3 deep = float3(0.13, 0.008, 0.012);          // 凝结暗血
    float3 crimson = float3(1.00, 0.08, 0.06);         // 血丝亮红
    float3 ember = float3(1.00, 0.50, 0.22);           // 灼热亮芯
    float3 glintCol = float3(1.00, 0.76, 0.62);        // 湿亮反光

    float3 rgb = hot * (0.50 + 0.62 * flow);
    // 凝结暗血块压向深红
    rgb = lerp(rgb, deep + hot * 0.34, clot * 0.50);
    // 分叉血丝 + 血丝亮芯
    rgb += crimson * (strand * (0.30 + 0.26 * tongue) + strandCore * 0.18);
    // 中央灼热亮芯（脉动）
    rgb += ember * spine * heartbeat * (0.22 + 0.22 * tongue);
    // 两侧血边（断开）
    rgb += float3(1.00, 0.16, 0.10) * rim * (0.28 + 0.24 * tongue);
    // 湿亮反光
    rgb += glintCol * glint * body * 0.24;
    // 边缘血雾溅射
    rgb += float3(0.86, 0.10, 0.08) * splash * smoothstep(0.45, 0.95, center) * 0.28;
    // 飞溅血珠
    rgb += float3(1.00, 0.44, 0.30) * drops * (0.35 + 0.55 * body) * 0.78;

    // ---------------------------------------------------------------- 收口
    float tail = smoothstep(0.0, 0.17, along);
    float head = 1.0 - smoothstep(0.95, 1.0, along);
    // 边缘溅射也贡献一点轮廓，让月牙边不是一刀切
    float mask = saturate(body + splash * smoothstep(0.55, 0.98, center) * 0.42);
    float alpha = color.a * mask * tail * head
        * (0.54 + 0.48 * flow) * (0.70 + 0.30 * rim + 0.16 * spine);
    return float4(rgb, alpha);
}

technique Technique1
{
    pass BloodthirstySlashTrailPass
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

// NightmareContractSlashTrail.fx — 噩梦契约挥舞拖尾（2026-12-20 外观重做：深渊裂隙 · 双弧梦魇）
// 契约同 BloodSlashTrail.fx（LuxPrimitiveTrail 顶点带）：
//   uNoise(s1) / uWorldViewProjection / uTime / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1，z = 半宽。
// 横截面左右对称（二段上撩反向扫掠，内外侧不能写死）。
//
// 视觉设计（彻底换稿）：
//   - 轮廓不再是平滑月牙：R(fBm) + B(turbulence) 把两侧边缘啃成云絮缺口；
//   - 中央压出虚空暗腔，一根被噪声推挤的锯齿亮脊从黑里跳出来；
//   - 两侧冷月光边被流动噪声切断成一段段冷焰（不再从头亮到尾）；
//   - G(ridged fBm) 叠两路、被雾流推歪 → 分叉雷纹裂隙，替代原来的单路山脊；
//   - 梦幻潮汐改成细亮环 + 回声环，星屑用 B 高阈值并偏到两侧。
// 噪声 = ProceduralNoises.FractalNoise（RGB 灰度，A=255，无缝平铺）：
//   R = fBm（雾流 / 云絮），G = ridged fBm（雷纹），B = turbulence（翻滚 / 星屑）。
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
    float flowU = along * 1.35 - uTime * 0.42;
    float flowV = across * 0.95 + 0.19;
    float nA = tex2D(uNoise, float2(frac(flowU), frac(flowV))).r;
    float nB = tex2D(uNoise, float2(frac(flowU * 2.10 + 0.31), frac(flowV * 1.75 + 0.47))).r;
    float churn = tex2D(uNoise, float2(frac(along * 0.80 - uTime * 0.33 + 0.41), frac(across * 1.35 + 0.71))).b;
    float flow = nA * 0.60 + nB * 0.28 + churn * 0.12;
    float wisp = pow(saturate(flow * 1.40 - 0.17), 1.55);

    // 两路雷纹裂隙：G 通道 ridged fBm 自带分叉山脊，用 flow 把坐标推歪随雾流扭动
    float ridgeA = tex2D(uNoise, float2(frac(along * 1.55 - uTime * 0.88 + (nA - 0.5) * 0.20 + 0.07),
                                          frac(across * 1.05 + (flow - 0.5) * 0.42 + 0.17))).g;
    float ridgeB = tex2D(uNoise, float2(frac(along * 2.70 + uTime * 0.62 - (flow - 0.5) * 0.16 + 0.37),
                                          frac(across * 1.75 - (churn - 0.5) * 0.30 + 0.61))).g;
    float crackA = pow(saturate(ridgeA * 1.28 - 0.24), 4.4);
    float crackB = pow(saturate(ridgeB * 1.30 - 0.34), 5.2);
    float crack = saturate(crackA + crackB * 0.55);

    // ---------------------------------------------------------------- 形状
    // 被 fBm/turbulence 啃噬的月牙轮廓：中心厚实、两侧碎成缺口
    float bodyRaw = saturate((1.0 - center) + (nA - 0.5) * 0.42 + (churn - 0.5) * 0.18);
    float body = bodyRaw * bodyRaw * (3.0 - 2.0 * bodyRaw);

    // 双弧冷月光边：被流动噪声切成一段段冷焰，不再是一条死亮线
    float edgeD = (center - 0.80) / 0.085;
    float rimBand = exp(-edgeD * edgeD);
    float rimBreak = smoothstep(0.24, 0.68, nA * 0.62 + churn * 0.38);
    float rim = rimBand * (0.30 + 0.70 * rimBreak);

    // 中央虚空暗腔 + 锯齿亮脊（亮脊宽度被噪声推挤）
    float voidMask = pow(saturate(1.0 - center * 1.85), 2.1);
    float spineCenter = center + (nB - 0.5) * 0.13;
    float spine = pow(saturate(1.0 - spineCenter * 2.35), 7.0);

    // 梦境潮汐环：沿刀路扫过的细亮环 + 一道更细的回声环
    float ringPhase = along * 9.0 - uTime * 3.6 + center * 2.8 + flow * 3.2;
    float ring = pow(saturate(sin(ringPhase) * 0.5 + 0.5), 9.0);
    ring += 0.35 * pow(saturate(sin(ringPhase * 2.0 + 1.2) * 0.5 + 0.5), 12.0);

    // 星屑：B 高阈值取稀疏冷光点，避开中央暗腔
    float seed = tex2D(uNoise, float2(frac(along * 11.0 + uTime * 1.30), frac(across * 4.1 + 0.57))).b;
    float twinkle = 0.70 + 0.30 * sin(uTime * 6.5 + along * 37.0);
    float stars = pow(saturate(seed * 1.95 - 1.12), 5.0) * twinkle * smoothstep(0.16, 0.62, center);

    // ---------------------------------------------------------------- 配色
    float3 hot = color.rgb;                           // 顶点色：深靛 → 亮紫
    float3 midnight = float3(0.10, 0.025, 0.28);      // 暗部虚空
    float3 violet = float3(0.62, 0.24, 1.00);         // 亮紫裂隙
    float3 moon = float3(0.70, 0.84, 1.00);           // 冷月光边
    float3 coreCol = float3(0.96, 0.80, 1.00);        // 锯齿亮脊
    float3 magenta = float3(1.00, 0.30, 0.86);        // 潮汐环高光

    float3 rgb = hot * (0.54 + 0.64 * flow);
    // 中央暗腔压成虚空靛蓝，让裂隙和亮脊从黑里跳出来
    rgb = lerp(rgb, midnight + hot * 0.26, voidMask * 0.58);
    // 冷月光碎边
    rgb += moon * rim * (0.28 + 0.24 * crackA);
    // 紫色分叉雷纹
    rgb += violet * crack * (0.28 + 0.26 * wisp) * (0.35 + 0.65 * body);
    // 锯齿亮脊（偏冷白紫）
    rgb += coreCol * spine * (0.24 + 0.20 * flow);
    // 梦幻潮汐
    rgb += magenta * ring * body * 0.18;
    // 星屑
    rgb += float3(0.88, 0.80, 1.00) * stars * 0.76;

    // ---------------------------------------------------------------- 收口
    float tail = smoothstep(0.0, 0.20, along);
    float head = 1.0 - smoothstep(0.95, 1.0, along);
    float alpha = color.a * body * tail * head
        * (0.52 + 0.50 * flow) * (0.72 + 0.24 * rim + 0.14 * spine);
    alpha *= 0.86 + 0.14 * smoothstep(0.35, 0.85, churn);
    return float4(rgb, alpha);
}

technique Technique1
{
    pass NightmareContractSlashTrailPass
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

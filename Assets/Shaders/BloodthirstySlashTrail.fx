// BloodthirstySlashTrail.fx — 嗜血之刃挥舞拖尾（2026-12-14）。
// 契约同 BloodSlashTrail.fx（LuxPrimitiveTrail 顶点带）：
//   uNoise(s1) / uWorldViewProjection / uTime / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1，z = 半宽。
// 嗜血之刃两刀来回反扫，横截面做成左右对称的猩红月牙：
// 两侧带亮红血边、中央一条灼热血芯，内部用 SoftCloudNoise alpha 做流动血纹、
// 血块斑驳、湿亮反光与飞溅血珠；顶点色提供暗红→亮红渐变，不往白里堆。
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

    // 对称月牙：两侧各一条血亮边、中央一条灼热血芯
    float body = pow(saturate(1.0 - center), 0.80);
    float edgeD = (center - 0.84) / 0.11;
    float rim = exp(-edgeD * edgeD);
    float spine = pow(saturate(1.0 - center * 2.25), 6.5);

    // 平滑云噪声（alpha 通道）：血流与血雾
    float flowU = along * 1.65 - uTime * 0.90;
    float flowV = across * 1.30 + 0.17;
    float nA = tex2D(uNoise, float2(frac(flowU), frac(flowV))).a;
    float nB = tex2D(uNoise, float2(frac(flowU * 2.35 + 0.37), frac(flowV * 1.85 + 0.53))).a;
    float flow = nA * 0.62 + nB * 0.38;
    float tongue = pow(saturate(flow * 1.40 - 0.18), 1.60);

    // 拉长血丝：沿轨迹方向的高速条纹，像刀刃甩出的血线
    float streak = tex2D(uNoise, float2(frac(along * 6.8 - uTime * 2.35), frac(across * 1.15 + flow * 0.35))).a;
    float vein = pow(saturate(streak * 1.48 - 0.36), 2.15);

    // 血块斑驳：低频凝结暗块，让主体不是一条死平色带
    float clot = tex2D(uNoise, float2(frac(along * 3.6 + 0.21), frac(across * 2.9 + uTime * 0.12))).a;

    // 湿亮反光：斜向扫过月牙的血光带
    float glint = pow(saturate(sin((along * 8.6 - uTime * 3.1) + center * 4.4 + flow * 2.0) * 0.5 + 0.5), 7.5);

    // 飞溅血珠：靠边缘的稀疏亮点
    float seed = tex2D(uNoise, float2(frac(along * 10.5 + uTime * 2.0), frac(across * 3.8 + 0.61))).a;
    float twinkle = 0.70 + 0.30 * sin(uTime * 7.0 + along * 41.0);
    float drops = pow(saturate(seed * 1.95 - 1.14), 4.5) * twinkle;

    float3 hot = color.rgb;                            // 顶点色：暗红 → 亮红
    float3 deep = float3(0.16, 0.01, 0.015);           // 凝结暗血
    float3 crimson = float3(1.00, 0.11, 0.08);         // 血丝亮红
    float3 ember = float3(1.00, 0.52, 0.26);           // 灼热血芯
    float3 glintCol = float3(1.00, 0.80, 0.68);        // 湿亮反光

    float3 rgb = hot * (0.66 + 0.68 * flow);
    // 暗血块压暗并染深，制造凝结斑驳
    rgb = lerp(rgb, deep + hot * 0.42, smoothstep(0.58, 1.0, clot) * 0.38);
    rgb += crimson * vein * (0.36 + 0.32 * tongue);
    rgb += ember * spine * (0.20 + 0.28 * tongue);
    rgb += float3(1.00, 0.36, 0.28) * rim * (0.30 + 0.30 * tongue);
    rgb += glintCol * glint * body * 0.28;
    rgb += float3(1.00, 0.56, 0.42) * drops * smoothstep(0.22, 0.78, body) * 0.86;

    float tail = smoothstep(0.0, 0.17, along);
    float head = 1.0 - smoothstep(0.95, 1.0, along);
    float alpha = color.a * body * tail * head
        * (0.58 + 0.46 * flow) * (0.72 + 0.36 * rim + 0.24 * spine);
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

// NightmareContractSlashTrail.fx — 噩梦契约挥舞拖尾（2026-12-14）。
// 契约同 BloodSlashTrail.fx（LuxPrimitiveTrail 顶点带）：
//   uNoise(s1) / uWorldViewProjection / uTime / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1，z = 半宽。
// 横截面做成左右对称的梦魇月牙（双刀/上撩会反向扫掠，内外侧不能写死）：
// 两条冷紫亮边 + 中央虚空裂隙，内部用 SoftCloudNoise 的 alpha 做雾流、雷纹裂隙、
// 涟漪与星屑；顶点色提供深靛→亮紫渐变。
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

    // 对称月牙：整体柔和、两侧各一条冷紫亮边、中央一条虚空亮芯
    float body = pow(saturate(1.0 - center), 0.85);
    float edgeD = (center - 0.86) / 0.095;
    float rim = exp(-edgeD * edgeD);
    float spine = pow(saturate(1.0 - center * 2.15), 6.5);

    // 平滑云噪声（alpha 通道）：两层错位形成雾流与烟火舌
    float flowU = along * 1.45 - uTime * 0.55;
    float flowV = across * 1.05 + 0.23;
    float nA = tex2D(uNoise, float2(frac(flowU), frac(flowV))).a;
    float nB = tex2D(uNoise, float2(frac(flowU * 2.25 + 0.31), frac(flowV * 1.95 + 0.47))).a;
    float flow = nA * 0.64 + nB * 0.36;
    float wisp = pow(saturate(flow * 1.35 - 0.16), 1.55);

    // 雷纹裂隙：脊状高频噪声拉成紫色闪电丝，沿刀路流动
    float ridge = 1.0 - abs(tex2D(uNoise, float2(frac(along * 4.4 - uTime * 1.35), frac(across * 2.7 + flow * 0.55 + 0.19))).a * 2.0 - 1.0);
    float rift = pow(saturate(ridge * 1.38 - 0.30), 5.0);

    // 噩梦涟漪：沿轨迹扫过的紫粉潮汐带
    float ripple = pow(saturate(sin((along * 12.5 - uTime * 3.4) + center * 5.2 + flow * 2.3) * 0.5 + 0.5), 6.0);

    // 星屑：边缘附近的稀疏冷光点
    float seed = tex2D(uNoise, float2(frac(along * 9.6 + uTime * 1.25), frac(across * 3.3 + 0.61))).a;
    float twinkle = 0.72 + 0.28 * sin(uTime * 6.0 + along * 37.0);
    float sparks = pow(saturate(seed * 1.92 - 1.10), 4.0) * twinkle;

    float3 hot = color.rgb;                           // 顶点色：深靛 → 亮紫
    float3 midnight = float3(0.13, 0.035, 0.30);      // 暗部虚空
    float3 violet = float3(0.70, 0.26, 1.00);         // 亮紫裂隙
    float3 moon = float3(0.72, 0.82, 1.00);           // 冷月光边
    float3 magenta = float3(1.00, 0.32, 0.86);        // 潮汐高光

    float3 rgb = hot * (0.62 + 0.70 * flow);
    // 暗部压向虚空靛蓝，增加层次而非一整片紫
    rgb = lerp(rgb, midnight + hot * 0.50, smoothstep(0.55, 1.0, flow) * 0.34);
    rgb += violet * rift * (0.34 + 0.36 * wisp);
    rgb += moon * rim * (0.30 + 0.26 * rift);
    rgb += float3(0.95, 0.75, 1.00) * spine * (0.16 + 0.22 * wisp);
    rgb += magenta * ripple * body * 0.24;
    rgb += float3(0.86, 0.78, 1.00) * sparks * smoothstep(0.22, 0.78, body) * 0.85;

    // 两端淡出，避免拖尾平切
    float tail = smoothstep(0.0, 0.20, along);
    float head = 1.0 - smoothstep(0.95, 1.0, along);
    float alpha = color.a * body * tail * head
        * (0.56 + 0.48 * flow) * (0.70 + 0.34 * rim + 0.26 * spine);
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

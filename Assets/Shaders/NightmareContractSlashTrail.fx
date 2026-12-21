// NightmareContractSlashTrail.fx — 噩梦契约挥舞拖尾（2026-12-21 AE 分层烘焙动态着色器 v2：深渊裂隙 · 双弧梦魇）
// 按 Documents/SHADER_CONVENTIONS.md 的 AE 烘焙做法：离线脚本 Tools/Art/GenerateSlashTrailBakedMaps.ps1
// 生成 8 帧分层 art map（Atlas 4x2，256x128/格）。所有数据贴图只把数据放 RGB、alpha 恒为 255
// （FNA/tML 载入 PNG 会做 alpha 预乘，若把遮罩放 alpha 会把 RGB 乘没）。
//   契约：uNoise(s1，FractalNoise，仅轻微脉动) / uWorldViewProjection / uTime / Technique1
//   顶点带：TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1（VS 按半宽还原），z = 半宽。
//   横截面左右对称（二段上撩反向扫掠，内外侧不能写死）。
//   uBed(s2)     R=云絮明暗  G=中央虚空压暗  B=星云密度
//   uStrokes(s3) R=冷月光边(分段)  G=锯齿亮脊  B=分叉雷纹裂隙
//   uFlow(s4)    RG16=沿弧行程时间  B=分股相位（静态，不随帧）
//   uGlow(s5)    R=近晕  G=远晕  B=亮芯泛光（离线预模糊，shader 不实时采样模糊）
//   uMask(s6)    R=月牙覆盖  G=星屑  B=1
//   uHaloPass    1 = 只输出外层柔光裙（宽拖尾叠加用）；0 = 主月牙
// 输出预乘 alpha（AlphaBlend: One, InvSrcAlpha）：rgb = light * opacity，a = coverage * opacity，
// 亮笔画不再被主体覆盖度二次压暗。
sampler uNoise : register(s1);

texture uBed;
sampler Bed : register(s2) = sampler_state
{
    Texture = <uBed>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uStrokes;
sampler Strokes : register(s3) = sampler_state
{
    Texture = <uStrokes>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uFlow;
sampler Flow : register(s4) = sampler_state
{
    Texture = <uFlow>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uGlow;
sampler Glow : register(s5) = sampler_state
{
    Texture = <uGlow>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uMask;
sampler Mask : register(s6) = sampler_state
{
    Texture = <uMask>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

matrix uWorldViewProjection;
float uTime;
float uHaloPass;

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

float3 ScreenAdd(float3 acc, float3 color, float amount)
{
    return acc + (1.0 - acc) * color * saturate(amount);
}

float4 SampleFrame(sampler map, float2 uv, float frame)
{
    float row = floor(frame / 4.0);
    float col = frame - row * 4.0;
    float2 local = clamp(uv, float2(0.5 / 256.0, 0.5 / 128.0), float2(1.0 - 0.5 / 256.0, 1.0 - 0.5 / 128.0));
    float2 atlasUv = (float2(col, row) + local) / float2(4.0, 2.0);
    return tex2Dlod(map, float4(atlasUv, 0.0, 0.0));
}

float4 PS_Main(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 uv = saturate(input.TextureCoordinates.xy);
    float along = uv.x;
    float across = uv.y;
    float center = abs(across * 2.0 - 1.0); // 0 = 中心线，1 = 两侧边缘

    // 8 帧循环（1 秒一轮，8fps），相邻帧线性混合让裂隙/星屑/云絮持续"手绘沸腾"。
    float fpos = frac(uTime) * 8.0;
    float f0 = floor(fpos);
    float f1 = f0 >= 7.5 ? 0.0 : f0 + 1.0;
    float mixF = fpos - f0;

    float4 bed = lerp(SampleFrame(Bed, uv, f0), SampleFrame(Bed, uv, f1), mixF);
    float4 stroke = lerp(SampleFrame(Strokes, uv, f0), SampleFrame(Strokes, uv, f1), mixF);
    float4 mask = lerp(SampleFrame(Mask, uv, f0), SampleFrame(Mask, uv, f1), mixF);
    float4 glow = lerp(SampleFrame(Glow, uv, f0), SampleFrame(Glow, uv, f1), mixF);
    float4 flow = tex2Dlod(Flow, float4(uv, 0.0, 0.0));

    float n1 = tex2D(uNoise, float2(uv.x * 0.70 + uTime * 0.03, uv.y * 0.50 - uTime * 0.02)).r;
    float n2 = tex2D(uNoise, float2(uv.x * 1.30 - uTime * 0.05 + 0.31, uv.y * 0.90 + uTime * 0.03)).g;
    float shimmer = 0.85 + 0.15 * n1;

    // 沿烘焙 flow 的 RG16 行程时间发射两段能量脉冲（速度错开、覆盖遮罩取 mask.r）。
    float pathTime = dot(flow.rg, float2(65280.0, 255.0)) / 65535.0;
    float strand = flow.b;
    float p1 = frac(pathTime * 1.35 - uTime * 0.60 + strand * 0.37 + (n1 - 0.5) * 0.05);
    float p2 = frac(pathTime * 2.25 - uTime * 1.00 + strand * 0.71 + 0.5);
    float packet1 = pow(saturate(sin(p1 * 3.14159265)), 8.0);
    float packet2 = pow(saturate(sin(p2 * 3.14159265)), 13.0);
    float packet = mask.r * (packet1 + 0.45 * packet2) * (0.78 + 0.22 * n2);

    float haloAmount = saturate(glow.r * 0.60 + glow.g * 0.80);

    float3 hot = color.rgb;                        // 顶点色：深靛 → 亮紫
    float3 midnight = float3(0.10, 0.025, 0.28);   // 暗部虚空
    float3 violet = float3(0.62, 0.24, 1.00);      // 亮紫裂隙
    float3 moon = float3(0.72, 0.86, 1.00);        // 冷月光边
    float3 coreCol = float3(0.98, 0.86, 1.00);     // 锯齿亮脊
    float3 starCol = float3(0.97, 0.93, 1.00);     // 星屑
    float3 magenta = float3(1.00, 0.30, 0.86);     // 潮汐环高光

    float tail = smoothstep(0.0, 0.16, along);
    float head = 1.0 - smoothstep(0.96, 1.0, along);
    float opacity = color.a * tail * head;

    float3 light = float3(0.0, 0.0, 0.0);

    if (uHaloPass > 0.5)
    {
        light = ScreenAdd(light, lerp(midnight, violet, 0.55), haloAmount * 0.32 * shimmer);
        light = ScreenAdd(light, violet, glow.r * 0.18);
        float cover = saturate(haloAmount * 0.55 + glow.r * 0.25);
        return float4(saturate(light) * opacity, cover * opacity);
    }

    // 外层泛光（预烘焙 glow）
    light = ScreenAdd(light, lerp(midnight, violet, 0.50), haloAmount * 0.26 * shimmer);
    light = ScreenAdd(light, violet, glow.r * 0.16);

    // 月牙主体：中央虚空压暗成近黑，稀疏星云补丁提亮，明暗对比来自 Bed.R / Bed.B
    float shade = smoothstep(0.15, 0.85, bed.r);
    float bodyShade = 1.0 - bed.g * 0.95;
    float3 bodyCol = lerp(midnight, hot, saturate(0.06 + 0.74 * shade));
    bodyCol = lerp(bodyCol, lerp(violet, hot, 0.70), bed.b * 0.55 * (1.0 - bed.g * 0.60));
    light = ScreenAdd(light, bodyCol, mask.r * bodyShade * (0.20 + 0.30 * shade + 0.12 * bed.b + 0.08 * n1));
    light = ScreenAdd(light, violet, mask.r * bed.b * (1.0 - bed.g * 0.70) * 0.28);

    // 冷月光碎边 / 分叉雷纹裂隙 / 锯齿亮脊（亮笔画拉满，不被主体覆盖度二次压暗）
    light = ScreenAdd(light, moon, stroke.r * (0.72 + 0.20 * packet + 0.10 * haloAmount) * (0.82 + 0.18 * shimmer));
    light = ScreenAdd(light, lerp(violet, magenta, 0.25), stroke.b * (0.78 + 0.30 * packet) * (0.55 + 0.45 * mask.r));
    light = ScreenAdd(light, coreCol, stroke.g * (0.78 + 0.20 * packet + 0.10 * n2));

    // flow 能量脉冲扫过月牙与裂隙
    light = ScreenAdd(light, lerp(moon, magenta, 0.25), packet * (0.45 + 0.30 * stroke.b + 0.15 * mask.r));

    // 星屑（闪烁由 n2 + along 驱动）
    float twinkle = 0.65 + 0.35 * sin(uTime * 7.0 + n2 * 6.2831853 + along * 41.0 + strand * 5.0);
    light = ScreenAdd(light, starCol, mask.g * twinkle * (1.55 + 0.35 * packet));

    // 细亮潮汐环（沿刀路扫过的流动环）
    float ringPhase = along * 9.0 - uTime * 3.6 + center * 3.0 + n1 * 3.2;
    float ring = pow(saturate(sin(ringPhase) * 0.5 + 0.5), 12.0);
    light = ScreenAdd(light, magenta, ring * mask.r * (0.16 + 0.10 * stroke.r));

    // 预乘 alpha 输出：亮色图层只受顶点渐变透明度调制，覆盖度单独决定背景遮罩
    float coverage = saturate(mask.r * 0.92 + stroke.r * 0.50 + stroke.b * 0.40 + stroke.g * 0.42 + mask.g * 0.30
        + haloAmount * 0.28 + packet * 0.15);
    return float4(saturate(light) * opacity, coverage * opacity);
}

technique Technique1
{
    pass NightmareContractSlashTrailPass
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

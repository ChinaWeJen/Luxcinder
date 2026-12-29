// NightmareContractSlashTrail.fx — 噩梦契约挥舞拖尾（2026-12-22 重新设计：蚀月刃 · 星渊墨痕）
// 契约同 BloodSlashTrail.fx（LuxPrimitiveTrail 顶点带，Additive）：
//   uNoise(s1) / uWorldViewProjection / uTime / uFlip / uScale / uNear / uHead / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1，z = 半宽。
//
// 设计参考（Infernum / Calamity 先例，非旧版对称月牙）：
//   - ExobladeSlashShader.fx：非对称截面深浅分布 + 外沿白热切割刃 + 沿轨迹推移的亮带；
//   - SideStreakTrail.fx / HeavenlyGaleTrailShader.fx：极窄锐利亮边 + 指数衰减辉光；
//   - Shadowflame.fx / BloodGeyser.fx：把 fade map 旋转 90°（outer 作 U、along 作 V）滚动，得到横向流动的丝纹。
// 整体：刀尖侧（outer=1）一条冷月白切割刃，向内渐暗成靛紫墨雾；内侧被墨丝撕开成飘散缺口；
// 沿弧有流光扫过 + 少量星屑；不再使用对称双光边/中央亮脊。
//
// 贴图来源：VFExtra by Niels Dewitte（https://www.nielsdewitte.be/VFExtra/ ，CC BY 4.0）
// 由 Tools/Art/GenerateVFExtraTrailPack.ps1 打包为 Assets/Textures/Trails/NightmareVF.png
// （RGB 数据、A=255、1024x1024 无缝平铺；FNA/tML 按 alpha 预乘 RGB，所以数据只放 RGB）：
//   R = SmearNoise/T_SmearNoise005（墨流/云絮）
//   G = SmearNoise/T_SmearVoronoise010（盘旋丝脊 → 横向流动 fade map）
//   B = DisplaceNoise/T_DisplacePatternBlur010（分叉裂纹 → 内侧撕裂墨丝）
//   s2 额外层 = Noise/T_GradientNoise009（飘散雾丝/墨云）
sampler uNoise : register(s1);
sampler uNoise2 : register(s2);

matrix uWorldViewProjection;
float uTime;
float uFlip;   // 0 = 顺时针扫弧（across=0 是外侧），1 = 逆时针扫弧（across=1 是外侧）
float uScale;  // 伪 3D 刀身缩放（Projectile.scale，约 0.70~1.30）
float uNear;   // 伪 3D 归一化深度（0=最远 1=最近，与 DrawBlade 的 depthLight 同源）
float uHead;   // 头部收尖/淡出占 along 的比例（宿主按固定弧长换算，约 0.025~0.20）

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

float Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float4 PS_Main(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 uv = saturate(input.TextureCoordinates.xy);
    float along = uv.x;       // 0 = 尾（旧），1 = 头（新）
    float across = uv.y;      // 0/1 = 几何两侧边缘
    float t = uTime;

    // 物理截面：outerGeo=0 内缘、1 外缘，0.5 = 几何中心线（宿主把拖尾点对齐到底晕刀尖，中心线就是刀尖路径）
    float outerGeo = lerp(1.0 - across, across, saturate(uFlip));
    // 设计截面 outer：把亮刃（设计 outer≈0.79）映射到物理中心线 0.5，让亮刃正好压在刀尖路径上；
    // 外半侧只保留 0.21 宽的细边（原设计外沿占比），多余的外带宽淡出，避免拖尾半径被放大。
    float outer = outerGeo <= 0.5 ? outerGeo * 1.58 : saturate(0.79 + (outerGeo - 0.5));
    float outerTrim = 1.0 - smoothstep(0.71, 0.80, outerGeo);

    // 伪 3D 同步：刀身近大远小，纹理特征大小/边缘宽度/整体亮度跟着 scale/depth 走
    float near = saturate(uNear);
    float scaleMix = saturate((uScale - 0.70) / 0.60);
    float patternZoom = lerp(1.06, 0.94, scaleMix); // 近处纹样略放大，远处略缩小
    float depthFade = lerp(0.70, 1.06, near);

    // 几何边界软收口：以前直接让 across=0/1 落到非零轮廓上，会露出硬切直边
    float edgeSoft = smoothstep(0.0, 0.14, across) * (1.0 - smoothstep(0.86, 1.0, across));
    float tail = smoothstep(0.0, 0.22, along);
    // 头部淡出与几何收尖共用同一个固定短弧长（uHead），不再按整条弧 12% 硬淡；
    // 挥砍扫角很大时，按比例淡出同样会把拖尾拉成吸向刀尖的长针。
    float headRange = clamp(uHead, 0.02, 0.35);
    float head = 1.0 - smoothstep(1.0 - headRange, 1.0, along);

    // ---------------------------------------------------------------- VFExtra 三通道场
    // R 墨流：沿轨迹缓缓漂移，作为主体明暗与墨雾密度
    float inkA = tex2D(uNoise, float2(frac(along * 0.85 * patternZoom - t * 0.25 + 0.11), frac(outer * 0.72 * patternZoom + 0.13))).r;
    float inkB = tex2D(uNoise, float2(frac(along * 1.65 * patternZoom - t * 0.42 + 0.43), frac(outer * 1.28 * patternZoom + 0.57))).r;
    // s2 额外层：独立墨云/雾丝，慢速漂移，补足墨体层次与飘散雾幕
    float mistA = tex2D(uNoise2, float2(frac(along * 0.60 * patternZoom - t * 0.20 + 0.07), frac(outer * 0.50 * patternZoom + 0.27))).r;
    float mistB = tex2D(uNoise2, float2(frac(along * 1.20 * patternZoom - t * 0.34 + 0.51), frac(outer * 0.98 * patternZoom + 0.73))).r;
    float mist = mistA * 0.62 + mistB * 0.38;
    float ink = inkA * 0.52 + inkB * 0.30 + mist * 0.18;

    // G 丝脊：旋转 90° 当 fade map 滚动（outer→U，along→V），形成横向丝纹而不是顺弧平行线
    float filA = tex2D(uNoise, float2(frac(outer * 0.90 * patternZoom + 0.16 + sin(t * 0.6) * 0.02), frac(along * 0.95 * patternZoom - t * 0.55))).g;
    float filB = tex2D(uNoise, float2(frac(outer * 1.70 * patternZoom + 0.47), frac(along * 1.75 * patternZoom - t * 0.95))).g;
    float fil = filA * 0.65 + filB * 0.35;

    // B 分叉纹：只作为墨体内部的细裂纹理（受 fan 内缘收口约束，不再撕破内缘）
    float tearA = tex2D(uNoise, float2(frac(outer * 1.15 * patternZoom + 0.23 + (inkA - 0.5) * 0.10), frac(along * 1.35 * patternZoom - t * 0.50))).b;

    // ---------------------------------------------------------------- 轻量解析星屑
    float2 starUv = float2(along * 14.0 * patternZoom + t * 0.45, outer * 5.5 * patternZoom);
    float2 starCell = floor(starUv);
    float2 starF = frac(starUv) - 0.5;
    float sh = Hash21(starCell);
    float2 starOff = float2(Hash21(starCell + 7.1), Hash21(starCell + 13.7)) - 0.5;
    float starD = length(starF - starOff * 0.7);
    float starSide = smoothstep(0.20, 0.48, outer) * (1.0 - smoothstep(0.72, 0.86, outer));
    float star = smoothstep(0.14, 0.0, starD) * smoothstep(0.68, 0.80, sh)
        * (0.55 + 0.45 * sin(t * 6.5 + sh * 40.0 + along * 9.0)) * starSide;

    // ---------------------------------------------------------------- 形状
    // 扇形墨刃：内缘改成干净平滑的收口（不再让墨流/分叉纹把内缘撕出锯齿缺口），外沿刃保持原样
    float fan = smoothstep(0.10, 0.32, outer);
    float mistVeil = smoothstep(0.32, 0.86, mist) * smoothstep(0.16, 0.55, outer) * fan;

    // 冷月白切割刃：贴着 outer≈0.79 走，轻微被墨流推弯；近处刃更宽更亮
    float edgePos = 0.79 + (inkA - 0.5) * 0.05 + (fil - 0.5) * 0.035;
    float cutWidth = 0.048 * lerp(0.90, 1.10, near);
    float cutD = (outer - edgePos) / cutWidth;
    float cutLine = exp(-cutD * cutD);
    float cutCore = exp(-(cutD * 2.15) * (cutD * 2.15));

    // 沿轨迹从头部向尾部推移的流光带（Exoblade/SideStreak 式扫光）
    float sweepPos = frac(t * 0.72);
    float sweepD = (along - sweepPos) / 0.15;
    float sweep = exp(-sweepD * sweepD);

    // ---------------------------------------------------------------- 配色 / 屏幕式合成
    float3 hot = color.rgb;                           // 顶点色：深靛 → 亮紫
    float3 midnight = float3(0.06, 0.025, 0.20);      // 最暗墨底
    float3 indigo = float3(0.28, 0.20, 0.78);         // 靛蓝墨体
    float3 violet = float3(0.64, 0.38, 1.00);         // 亮紫丝纹
    float3 moon = float3(0.72, 0.86, 1.00);           // 冷月光刃
    float3 pale = float3(0.93, 0.88, 1.00);           // 刃芯/星屑

    float headBias = smoothstep(0.18, 0.92, along);
    float depthMix = saturate(outer * 1.15);

    float3 light = float3(0.0, 0.0, 0.0);
    // 主体：内侧暗、外侧亮（Exoblade 式截面深浅）
    float3 bodyCol = lerp(midnight, lerp(indigo, hot, saturate(0.30 + 0.70 * headBias)), depthMix);
    bodyCol = lerp(bodyCol, violet, (fil * 0.30 + tearA * 0.10 + mist * 0.08) * depthMix);
    float bodyAmt = fan * (0.42 + 0.50 * smoothstep(0.25, 0.78, ink) + 0.08 * mist) * (0.62 + 0.22 * headBias) * lerp(0.90, 1.08, near);
    light = ScreenAdd(light, bodyCol, bodyAmt * 0.80);

    // 细丝能量纹（只在外半侧，软过渡）
    float vein = smoothstep(0.42, 0.92, fil) * smoothstep(0.24, 0.72, outer) * fan;
    light = ScreenAdd(light, violet, vein * 0.40);
    // 额外雾丝层：慢速飘散在墨体上的淡紫雾幕
    light = ScreenAdd(light, lerp(indigo, violet, 0.50), mistVeil * 0.16);

    // 冷月白切割刃 + 刃芯
    float cutPower = cutLine * (0.55 + 0.35 * headBias + 0.30 * sweep);
    light = ScreenAdd(light, moon, cutPower * 0.95);
    light = ScreenAdd(light, pale, cutCore * (0.35 + 0.35 * headBias + 0.35 * sweep) * 0.85);

    // 扫光掠过墨体
    light = ScreenAdd(light, lerp(violet, moon, 0.40), sweep * fan * smoothstep(0.20, 0.75, outer) * 0.34);

    // 星屑
    light = ScreenAdd(light, pale, star * 0.95 * fan);

    float opacity = saturate(color.a * edgeSoft * tail * head * depthFade * outerTrim);
    return float4(light, opacity);
}

technique Technique1
{
    pass NightmareContractSlashTrailPass
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

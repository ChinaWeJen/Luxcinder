// BloodthirstySlashTrail.fx — 嗜血之刃挥舞拖尾（2026-12-22 重新设计：沸血液刃 · 撕裂血潮）
// 契约同 BloodSlashTrail.fx（LuxPrimitiveTrail 顶点带，Additive）：
//   uNoise(s1) / uWorldViewProjection / uTime / uFlip / uScale / uNear / uHead / Technique1
//   TEXCOORD.x = 沿轨迹进度（0 尾旧 → 1 头新），TEXCOORD.y = 横截面 0~1，z = 半宽。
//
// 设计参考（Infernum / Calamity 先例，非旧版对称血月牙）：
//   - ExobladeSlashShader.fx：非对称截面 + 外沿灼热切割边 + 内深外亮的层次；
//   - SideStreakTrail.fx / HeavenlyGaleTrailShader.fx：窄亮芯 + 指数衰减辉光；
//   - Shadowflame.fx / BloodGeyser.fx：fade map 旋转 90°（outer→U，along→V）滚动生成横向液纹；
//   - Calamity FadingSolidTrail.fx：贴图直接当柔边 fade map，不做高次幂硬阈值。
// 整体：刀尖侧一条随波形起伏的灼热液刃边，向内是深红凝血主体与撕裂血丝；
// 外沿甩出拉长血雾与飞溅余烬；有流动湿亮反光与心跳脉动；去掉中央亮脊/对称血边。
//
// 贴图来源：VFExtra by Niels Dewitte（https://www.nielsdewitte.be/VFExtra/ ，CC BY 4.0）
// 由 Tools/Art/GenerateVFExtraTrailPack.ps1 打包为 Assets/Textures/Trails/BloodthirstyVF.png
// （RGB 数据、A=255、1024x1024 无缝平铺；FNA/tML 按 alpha 预乘 RGB，所以数据只放 RGB）：
//   R = SmearNoise/T_SmearNoise002（暗血底潮 / 云絮）
//   G = SmearNoise/T_SmearVoronoise011（盘旋血丝 → 横向滚动 fade map）
//   B = DisplaceNoise/T_DisplaceVoronoiseBlur003（柔团块 → 凝血块/血雾/溅射）
//   s2 额外层 = Noise/T_VoronoiNoise002（血细胞/凝珠团簇）
sampler uNoise : register(s1);
sampler uNoise2 : register(s2);

matrix uWorldViewProjection;
float uTime;
float uFlip;   // 0 = 顺时针扫弧（across=0 是外侧），1 = 逆时针扫弧（across=1 是外侧）
float uScale;  // 伪 3D 刀身缩放（Projectile.scale，约 0.68~1.32）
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

    // 伪 3D 同步：刀身近大远小，纹理特征大小/液刃宽度/整体亮度跟着 scale/depth 走
    float near = saturate(uNear);
    float scaleMix = saturate((uScale - 0.68) / 0.64);
    float patternZoom = lerp(1.06, 0.94, scaleMix); // 近处纹样略放大，远处略缩小
    float depthFade = lerp(0.70, 1.06, near);

    // 几何边界软收口，避免出现硬切直边
    float edgeSoft = smoothstep(0.0, 0.14, across) * (1.0 - smoothstep(0.86, 1.0, across));
    float tail = smoothstep(0.0, 0.20, along);
    // 头部淡出与几何收尖共用同一个固定短弧长（uHead），不再按整条弧 12% 硬淡；
    // 挥砍扫角很大时，按比例淡出同样会把拖尾拉成吸向刀尖的长针。
    float headRange = clamp(uHead, 0.02, 0.35);
    float head = 1.0 - smoothstep(1.0 - headRange, 1.0, along);

    // ---------------------------------------------------------------- VFExtra 三通道场
    // R 暗血底潮：沿轨迹流动
    float flowA = tex2D(uNoise, float2(frac(along * 0.90 * patternZoom - t * 0.32), frac(outer * 0.66 * patternZoom + 0.13))).r;
    float flowB = tex2D(uNoise, float2(frac(along * 1.70 * patternZoom - t * 0.58 + 0.37), frac(outer * 1.16 * patternZoom + 0.53))).r;
    float flow = flowA * 0.60 + flowB * 0.40;

    // G 盘旋血丝：旋转 90° 的滚动 fade map（outer→U，along→V），形成翻涌液纹与撕裂血丝
    float ripA = tex2D(uNoise, float2(frac(outer * 0.86 * patternZoom + 0.16 + sin(t * 0.7) * 0.015), frac(along * 1.05 * patternZoom - t * 0.85))).g;
    float ripB = tex2D(uNoise, float2(frac(outer * 1.62 * patternZoom + 0.47), frac(along * 1.85 * patternZoom - t * 1.35))).g;
    float ripple = ripA * 0.62 + ripB * 0.38;

    // B 柔团块：低频凝血块 + 旋转高阈值拉长的外沿血雾/血珠
    float blob = tex2D(uNoise, float2(frac(along * 1.30 * patternZoom + 0.21), frac(outer * 0.82 * patternZoom + t * 0.06))).b;
    float clot = smoothstep(0.45, 0.90, blob);
    float sprayField = tex2D(uNoise, float2(frac(outer * 1.35 * patternZoom + 0.41 - t * 0.12), frac(along * 2.30 * patternZoom - t * 0.45))).b;

    // s2 额外层：血细胞/凝珠团簇，叠进血体并拉出小血珠反光
    float cellA = tex2D(uNoise2, float2(frac(along * 0.80 * patternZoom - t * 0.24 + 0.19), frac(outer * 0.95 * patternZoom + 0.43))).r;
    float cellB = tex2D(uNoise2, float2(frac(along * 1.55 * patternZoom - t * 0.38 + 0.61), frac(outer * 1.60 * patternZoom + 0.17))).r;
    float cellField = cellA * 0.62 + cellB * 0.38;
    float cells = smoothstep(0.58, 0.92, cellField);

    // ---------------------------------------------------------------- 解析飞溅余烬
    float2 sparkUv = float2(along * 16.0 * patternZoom - t * 0.85, outer * 6.0 * patternZoom + t * 0.10);
    float2 sparkCell = floor(sparkUv);
    float2 sparkF = frac(sparkUv) - 0.5;
    float sh = Hash21(sparkCell);
    float2 sparkOff = float2(Hash21(sparkCell + 5.3), Hash21(sparkCell + 11.9)) - 0.5;
    float sparkD = length(sparkF - sparkOff * 0.7);
    float sparkSide = smoothstep(0.52, 0.76, outer) * (1.0 - smoothstep(0.86, 0.97, outer));
    float spark = smoothstep(0.15, 0.0, sparkD) * smoothstep(0.78, 0.90, sh)
        * (0.50 + 0.50 * sin(t * 8.0 + sh * 35.0 + along * 12.0)) * sparkSide;

    // ---------------------------------------------------------------- 形状
    // 扇形血刃：内缘改成干净平滑的收口（不再让底潮/血丝把内缘撕出锯齿缺口），外沿灼热刃保持原样
    float fan = smoothstep(0.10, 0.32, outer);
    float cellZone = cells * fan * smoothstep(0.28, 0.70, outer) * (1.0 - smoothstep(0.84, 0.97, outer));

    // 灼热液刃边：随波纹起伏的液面弯月线；近处刃更宽更亮
    float edgePos = 0.79 + (flow - 0.5) * 0.045 + (ripple - 0.5) * 0.035
        + 0.016 * sin(along * 13.0 - t * 4.2 + flow * 5.0);
    float cutWidth = 0.052 * lerp(0.90, 1.10, near);
    float cutD = (outer - edgePos) / cutWidth;
    float cutLine = exp(-cutD * cutD);
    float cutCore = exp(-(cutD * 2.10) * (cutD * 2.10));

    // 外沿拉长的血雾/飞溅
    float spray = smoothstep(0.58, 0.94, sprayField) * smoothstep(0.60, 0.82, outer)
        * (1.0 - smoothstep(0.86, 0.97, outer));

    // 湿亮反光带：沿弧斜向扫过，被底潮切断
    float sheenPhase = sin((along * 4.6 - t * 2.2 + outer * 1.8 + flow * 2.2) * 3.14159265) * 0.5 + 0.5;
    float sheen = pow(saturate(sheenPhase), 3.0) * fan * smoothstep(0.25, 0.80, outer);

    float heartbeat = 0.80 + 0.20 * sin(t * 5.4 + along * 6.5);

    // ---------------------------------------------------------------- 配色 / 屏幕式合成
    float3 hot = color.rgb;                            // 顶点色：暗红 → 亮红
    float3 deep = float3(0.10, 0.006, 0.012);          // 暗凝血底
    float3 darkBlood = float3(0.30, 0.02, 0.025);      // 暗血体
    float3 crimson = float3(0.92, 0.07, 0.05);         // 血丝亮红
    float3 hotRed = float3(1.00, 0.26, 0.14);          // 灼热刃边
    float3 ember = float3(1.00, 0.56, 0.24);           // 余烬亮芯
    float3 sheenCol = float3(1.00, 0.72, 0.58);        // 湿亮反光

    float headBias = smoothstep(0.15, 0.92, along);
    float depthMix = saturate(outer * 1.15);

    float3 light = float3(0.0, 0.0, 0.0);
    // 主体：握把侧暗红 → 刀尖侧亮红，被凝血块压暗
    float3 bodyCol = lerp(deep, lerp(darkBlood, hot, saturate(0.25 + 0.75 * headBias)), depthMix);
    bodyCol = lerp(bodyCol, deep + hot * 0.28, clot * 0.42);
    bodyCol = lerp(bodyCol, crimson, (ripple * 0.32 + cellField * 0.10) * depthMix);
    float bodyAmt = fan * (0.48 + 0.38 * flow + 0.12 * cellField) * (0.70 + 0.30 * heartbeat) * lerp(0.90, 1.08, near);
    light = ScreenAdd(light, bodyCol, bodyAmt * 0.92);

    // 横向盘绕血丝（只在外半侧）
    float vein = smoothstep(0.42, 0.90, ripple) * smoothstep(0.22, 0.72, outer) * fan;
    light = ScreenAdd(light, crimson, vein * 0.38);
    // 额外血细胞层：凝珠簇的暗红/余烬高光
    light = ScreenAdd(light, lerp(crimson, ember, 0.35), cellZone * 0.22);

    // 灼热液刃边 + 刃芯
    light = ScreenAdd(light, lerp(crimson, hotRed, 0.65), cutLine * (0.72 + 0.28 * headBias));
    light = ScreenAdd(light, ember, cutCore * (0.42 + 0.32 * headBias) * heartbeat * 0.85);

    // 湿亮反光
    light = ScreenAdd(light, sheenCol, sheen * 0.26);

    // 外沿血雾溅射 + 余烬
    light = ScreenAdd(light, lerp(crimson, ember, 0.55), spray * 0.62);
    light = ScreenAdd(light, ember, spark * 0.90);

    float opacity = saturate(color.a * edgeSoft * tail * head * depthFade * outerTrim);
    return float4(light, opacity);
}

technique Technique1
{
    pass BloodthirstySlashTrailPass
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

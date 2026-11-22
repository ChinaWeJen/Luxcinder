// ScreenShatter.fx — 全屏「碎屏」（tML Filter 后处理，无需屏幕快照 / RenderTarget 抓屏）
// 思路：把屏幕按 Voronoi 细胞切成不规则碎片，每片沿「碎屏焦点 → 碎片中心」方向漂移 + 自旋，
//       片缝压暗并叠裂纹辉光；uOpacity 归零时退化为原画面（屏幕自动"愈合"）。
// 参数由 ScreenShaderData 自动写入：uImage0(s0) / uOpacity / uIntensity / uProgress / uScreenResolution / uColor
// uFocus 由 ScreenShatterSystem 通过 Parameters["uFocus"] 手动写入（屏幕 UV，0~1）。
sampler uImage0 : register(s0);

float4 uColor;
float uOpacity;
float uIntensity;
float uProgress;
float2 uScreenResolution;
float2 uFocus;

float2 Hash22(float2 p)
{
    float3 p3 = frac(float3(p.x, p.y, p.x) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float4 PixelShaderFunction(float4 sampleColor : COLOR0, float2 coords : TEXCOORD0) : COLOR0
{
    float3 original = tex2D(uImage0, coords).rgb;

    float2 res = max(uScreenResolution, float2(64.0, 64.0));
    float2 px = coords * res;
    float2 focusPx = saturate(uFocus) * res;

    // 碎片尺寸（缩放自适应：细胞约 86 个"缩放后像素"）
    const float cellPx = 86.0;
    float2 grid = px / cellPx;
    float2 baseCell = floor(grid);

    // 3x3 邻域最近/次近特征点 → F1/F2（像素距离）
    float f1 = 1e9;
    float f2 = 1e9;
    float2 nearestCell = baseCell;
    float2 nearestRand = float2(0.5, 0.5);

    [unroll]
    for (int j = -1; j <= 1; j++)
    {
        [unroll]
        for (int i = -1; i <= 1; i++)
        {
            float2 cell = baseCell + float2((float)i, (float)j);
            float2 h = Hash22(cell);
            float2 feat = cell + h;
            float2 d = feat - grid;
            float dist = dot(d, d);

            if (dist < f1)
            {
                f2 = f1;
                f1 = dist;
                nearestCell = cell;
                nearestRand = h;
            }
            else if (dist < f2)
            {
                f2 = dist;
            }
        }
    }

    float f1px = sqrt(f1) * cellPx;
    float f2px = sqrt(f2) * cellPx;
    float edge = max(f2px - f1px, 0.0);   // 到碎片边界的像素距离

    // 碎片整体沿"焦点 → 片心"方向漂移 + 自旋
    float2 featurePx = (nearestCell + nearestRand) * cellPx;
    float2 outward = featurePx - focusPx;
    outward /= max(length(outward), 1.0);

    float rand01 = frac(nearestRand.x * 7.13 + nearestRand.y * 3.71);
    float separation = uIntensity * (18.0 + 30.0 * rand01);
    float2 move = outward * separation;

    float angle = (rand01 - 0.5) * 0.85 * saturate(uIntensity);
    float ca = cos(angle);
    float sa = sin(angle);

    float2 q = px - move - featurePx;
    float2 qr = float2(q.x * ca + q.y * sa, -q.x * sa + q.y * ca);
    float2 sampleUv = saturate((featurePx + qr) / res);

    float3 col = tex2D(uImage0, sampleUv).rgb;

    // 玻璃面片明暗差（每片亮度/色温略微不同）
    col *= lerp(0.84, 1.10, rand01);

    // 裂纹：边界压暗 + 外圈辉光
    float crack = 1.0 - saturate(edge / 5.0);
    float halo = 1.0 - saturate(edge / 28.0);
    col *= 1.0 - 0.62 * crack;
    col += uColor.rgb * (crack * 0.85 + halo * halo * 0.32) * uOpacity;

    // 焦点冲击闪：只在前 ~18% 寿命出现
    float focusFlash = saturate(1.0 - uProgress * 5.5);
    float focusDist = length(px - focusPx);
    col += uColor.rgb * focusFlash * exp(-focusDist / (cellPx * 2.1)) * 1.05;

    // 碎片分离后片缝透出暗色（分离越远缝越宽越黑）
    float gap = 1.0 - saturate(edge / (3.0 + separation * 0.45));
    col *= 1.0 - 0.85 * gap * saturate(uIntensity);

    float3 finalCol = lerp(original, col, saturate(uOpacity));
    return float4(saturate(finalCol), 1.0);
}

technique Technique1
{
    pass ScreenShatterPass
    {
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}

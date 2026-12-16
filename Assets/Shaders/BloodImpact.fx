// 血匕首起飞 / 落地冲击（2026-12-13，DxP 方向性双生方案）。
// 一个 effect、两个 pass：pass0 = 蹬地起飞（向下半圈 + 压地暗盘），pass1 = 落地血泊（扩张血泊 + 冠状溅射）。
// 契约：sprite-field material（MatrixTransform / uTime / uProgress / uSpriteSize /
// uColorMain / uColorSecondary，噪声在 s1），technique Technique1。
// quad 由 C# 预先压成贴地椭圆，所以 p 空间里的圆直接映射成地面椭圆。
//
// 混合：本效果用「非预乘 alpha」交给 SpriteBatch(NonPremultiplied)，
// 因为血泊必须能把地面压暗；预乘 + Additive 只能发亮，读不出「一滩血」。
// 因此这里返回 float4(rgb, alpha)，不要乘两次 alpha。

sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;
float2 uSpriteSize;
float3 uColorMain;
float3 uColorSecondary;

struct VS_INPUT
{
    float4 color : COLOR0;
    float3 position : POSITION;
    float2 texCoord : TEXCOORD0;
};

struct PS_INPUT
{
    float4 position : POSITION;
    float4 color : COLOR0;
    float2 texCoord0 : TEXCOORD0;
};

PS_INPUT VS_Main(VS_INPUT input)
{
    PS_INPUT output;
    output.position = mul(float4(input.position, 1.0f), MatrixTransform);
    output.color = input.color;
    output.texCoord0 = input.texCoord;
    return output;
}

// ---------------------------------------------------------------- 起飞：蹬地
// 读法：脚下的地面被「踩下去」压暗（暗盘先大后缩），一圈薄环借着蹬力向外/向下推，
// 下半圈比上半圈强，上半圈几乎不铺，避免和落地混淆。
float4 PS_Launch(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 p = (uv - 0.5f) * 2.0f;
    float r = length(p);
    float ang = atan2(p.y, p.x);
    float turn = ang * 0.15915494f;          // -0.5 .. 0.5 turns

    float t = saturate(uProgress);
    float ease = 1.0f - pow(1.0f - t, 2.4f); // 先快后慢
    float fade = pow(1.0f - t, 0.80f);

    // 压地暗盘：起手一瞬最大，随后收缩、消失
    float pressR = lerp(0.88f, 0.40f, saturate(t * 2.3f));
    float press = 1.0f - smoothstep(pressR - 0.14f, pressR, r);
    press *= 1.0f - smoothstep(0.0f, 0.42f, t);

    // 蹬出去的薄环
    float ringR = lerp(0.10f, 0.80f, ease);
    float2 halfSize = max(uSpriteSize * 0.5f, float2(1.0f, 1.0f));
    // p 空间被预压成椭圆，横向 1 单位比纵向宽；换算成像素再量带宽，
    // 否则同样的 2px 会变成横向 10px、纵向 2px 的粗细不均。
    float pxScale = length(p * halfSize) / max(r, 1e-4);
    float dPx = (r - ringR) * pxScale;
    float front = 1.0f - smoothstep(0.0f, 2.6f + 2.2f * t, abs(dPx));
    float wake = 1.0f - smoothstep(0.0f, 7.0f + 6.0f * t, abs(dPx + 0.06f * pxScale));

    // 方向：只往脚下 / 两侧蹬（p.y > 0 为屏幕下方）
    float side = smoothstep(-0.45f, 0.22f, p.y);
    float lateral = 0.30f + 0.70f * side;

    // 噪声把环打断成不均匀的尘/血点
    float n1 = tex2D(uNoise, float2(turn * 3.0f + uTime * 0.05f, r * 1.40f)).r;
    float n2 = tex2D(uNoise, float2(turn * 7.0f - uTime * 0.09f, r * 2.60f + 0.31f)).r;
    float mask = saturate(n1 * 0.70f + n2 * 0.30f);
    float gap = smoothstep(0.24f, 0.62f, mask);
    float dust = pow(saturate(mask * 1.35f - 0.20f), 1.35f);

    // 下半圈几道短尘刺
    float spikes = pow(saturate(sin(ang * 18.0f + n2 * 6.0f)), 26.0f);
    spikes *= saturate(1.0f - abs(dPx) / 22.0f);

    float3 pressCol = uColorSecondary * 0.60f;
    float3 ringCol = uColorMain * (0.55f + 0.45f * dust);
    ringCol += float3(1.0f, 0.62f, 0.50f) * front * 0.22f;

    float3 rgb = pressCol * press * 0.70f * lateral
               + ringCol * (front * 0.92f + wake * 0.38f * dust + spikes * 0.85f);

    float alpha = saturate(press * 0.58f + (front * 0.88f + wake * 0.36f * dust + spikes * 0.72f) * gap)
                * lateral * fade;
    alpha *= 1.0f - smoothstep(0.95f, 1.0f, r);

    return float4(rgb, alpha) * input.color;
}

// ---------------------------------------------------------------- 落地：血泊
// 读法：落地瞬间白热一闪，血泊向外摊开（不规则边缘），中心暗、边缘亮（湿润反光），
// 前沿带冠状血刺与小液滴；摊开后缓慢收暗，整段明显比起飞更重、更久。
float4 PS_Land(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 p = (uv - 0.5f) * 2.0f;
    float r = length(p);
    float ang = atan2(p.y, p.x);
    float turn = ang * 0.15915494f;

    float t = saturate(uProgress);
    // 摊开在前 55% 完成，后面只收暗不继续长，读作「血滩已经摊定了」
    float expandT = saturate(t / 0.55f);
    float ease = 1.0f - pow(1.0f - expandT, 2.6f);
    float fade = pow(1.0f - t, 0.62f);

    // 不规则边缘：角度上的低频噪声把圆边啃出缺口
    float nEdge = tex2D(uNoise, float2(turn * 2.60f + uTime * 0.04f, r * 0.90f + 0.50f)).r;
    float edgeR = lerp(0.06f, 0.90f, ease) * (0.86f + 0.10f * nEdge);

    float2 halfSize = max(uSpriteSize * 0.5f, float2(1.0f, 1.0f));
    float pxScale = length(p * halfSize) / max(r, 1e-4);
    float dPx = (r - edgeR) * pxScale;
    float wMainPx = 3.0f + 5.0f * t;

    float inside = 1.0f - smoothstep(-wMainPx * 1.5f, wMainPx * 0.6f, dPx);
    float rim = 1.0f - smoothstep(0.0f, wMainPx, abs(dPx));

    // 内部血纹：两层噪声拉丝，像顺着地面流的血
    float veinA = tex2D(uNoise, float2(turn * 4.0f + uTime * 0.02f, r * 2.40f)).r;
    float veinB = tex2D(uNoise, float2(turn * 9.0f - uTime * 0.05f, r * 4.60f + 0.20f)).r;
    float vein = pow(saturate(veinA * 0.78f + veinB * 0.34f - 0.26f), 1.30f);

    // 中心暗红、边缘亮红（湿血反光）
    float radial = saturate(r / max(edgeR, 0.001f));
    float wet = smoothstep(0.35f, 1.0f, radial);
    float3 poolCol = lerp(uColorSecondary * 0.55f, uColorMain, wet * 0.85f + vein * 0.25f);

    // 冠状血刺：只长在前沿外侧，数量少一点，别糊成一圈毛边
    float spikes = pow(saturate(sin(ang * 9.0f + nEdge * 6.0f)), 22.0f);
    spikes *= 1.0f - smoothstep(0.0f, 12.0f, abs(dPx - 4.0f));

    // 前沿外抛出的液滴点
    float drops = pow(saturate(1.0f - abs(dPx - (6.0f + nEdge * 4.0f)) / 12.0f), 7.0f);
    drops *= step(0.60f, nEdge);

    // 落地白热一闪（前 15%）
    float flash = (1.0f - smoothstep(0.0f, 0.15f, t)) * (1.0f - smoothstep(0.0f, 0.50f, r));

    float3 rgb = poolCol * inside * (0.58f + 0.42f * vein)
               + uColorMain * rim * 1.10f
               + lerp(uColorMain, float3(1.0f, 1.0f, 1.0f), 0.45f) * (spikes * 0.80f + drops * 0.95f)
               + float3(1.0f, 0.86f, 0.80f) * flash * 0.85f;

    float alpha = saturate(inside * 0.74f + rim * 0.96f + spikes * 0.62f + drops * 0.82f + flash * 0.70f) * fade;
    alpha *= 1.0f - smoothstep(0.96f, 1.0f, r);

    return float4(rgb, alpha) * input.color;
}

technique Technique1
{
    pass Launch
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Launch();
    }

    pass Land
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Land();
    }
}

// FrostThunderPillar.fx - 冰雷天闪 / 电弧残影（按北巷子的 AE 烘焙 + flow/art map 做法改写，2026-12-18）
// 契约：FrostSkyLightning 绑定 uBed/uFlow/uEnergy/uGlow/uNoise 后，以 1x1 白像素四边形绘制；
// MatrixTransform / uTime / uIntensity / uSeed / uFrame 由 C# 设置。
// 图层：uBed(4 帧白剪影) + uFlow(RG16 行程时间) + uEnergy(R 本体/G 能量脉络/B 落点/A 边缘) + uGlow(R 近晕/G 远晕) + uNoise(SoftNoise)
texture uBed;
sampler Bed : register(s1) = sampler_state
{
    Texture = <uBed>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uFlow;
sampler Flow : register(s2) = sampler_state
{
    Texture = <uFlow>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uEnergy;
sampler Energy : register(s3) = sampler_state
{
    Texture = <uEnergy>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uGlow;
sampler Glow : register(s4) = sampler_state
{
    Texture = <uGlow>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uNoise;
sampler Noise : register(s5) = sampler_state
{
    Texture = <uNoise>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Wrap;
    AddressV = Wrap;
};

float4x4 MatrixTransform;
float uTime;
float uIntensity;
float uSeed;
float uFrame;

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

float3 ScreenAdd(float3 acc, float3 color, float amount)
{
    return acc + (1.0f - acc) * color * saturate(amount);
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 sheetUv = float2((uv.x + uFrame) * 0.25f, uv.y);
    float t = uTime;

    float4 bed = tex2Dlod(Bed, float4(sheetUv, 0, 0));
    float4 energy = tex2Dlod(Energy, float4(sheetUv, 0, 0));
    float4 flow = tex2Dlod(Flow, float4(uv, 0, 0));
    float4 glow = tex2Dlod(Glow, float4(sheetUv, 0, 0));
    float n = tex2Dlod(Noise, float4(uv.x * 0.70f + uSeed, uv.y * 0.32f - t * 0.18f, 0, 0)).r;
    float n2 = tex2Dlod(Noise, float4(uv.x * 1.90f - t * 0.07f + 0.31f + uSeed, uv.y * 0.85f + 0.17f, 0, 0)).g;

    float body = energy.r;
    float vein = energy.g;
    float impact = energy.b;
    float rim = energy.a;

    // RG 16-bit travel time along the baked arc paths (same packing as 北巷子 RiverCoordinates).
    float pathTime = dot(flow.rg, float2(65280.0f, 255.0f)) / 65535.0f;
    float strand = flow.b;
    float bandDown = pow(saturate(sin(frac(pathTime * 2.4f - t * 1.35f + strand * 0.6f + (n - 0.5f) * 0.15f) * 3.14159265f)), 9.0f);
    float bandUp = pow(saturate(sin(frac(pathTime * 1.8f + t * 0.9f + strand * 0.3f + (n2 - 0.5f) * 0.12f) * 3.14159265f)), 16.0f);
    float flowNoise = 0.75f + 0.25f * sin(pathTime * 38.0f - t * 7.0f + strand * 6.283f + n * 2.5f);
    float impactPulse = 0.7f + 0.3f * sin(t * 13.0f + n * 4.0f + 0.5f);

    float3 deep = float3(0.025f, 0.14f, 0.62f);
    float3 ice = float3(0.22f, 0.68f, 1.0f);
    float3 pale = float3(0.80f, 0.95f, 1.0f);

    float3 light = float3(0, 0, 0);
    float halo = saturate(glow.r * 0.55f + glow.g * 0.75f);
    light = ScreenAdd(light, deep, halo * 0.45f);
    light = ScreenAdd(light, ice, glow.r * 0.26f);

    float bodyShade = 0.34f + 0.16f * n + 0.22f * bandDown;
    float bodyMix = saturate(0.18f + 0.26f * flowNoise + 0.34f * bandDown);
    float3 bodyColor = lerp(deep, ice, bodyMix);
    light = ScreenAdd(light, bodyColor, body * bodyShade);

    light = ScreenAdd(light, pale, rim * body * (0.25f + 0.72f * bandDown));

    float veinGlow = vein * (0.30f + 1.9f * bandDown + 0.95f * bandUp) * (0.78f + 0.22f * n2);
    float paleMix = saturate(0.15f + bandDown * 0.70f + bandUp * 0.35f);
    float3 veinColor = lerp(ice, pale, paleMix);
    light = ScreenAdd(light, veinColor, veinGlow);

    float impactGlow = impact * (0.32f + 0.55f * impactPulse + 0.45f * bandUp);
    light = ScreenAdd(light, veinColor, impactGlow * 0.95f);
    light = ScreenAdd(light, ice, glow.g * impact * 0.38f * impactPulse);

    // Premultiplied alpha output (AlphaBlend): colored silhouette stays saturated, halo stays transparent.
    float alpha = saturate(body * 0.88f + halo * 0.50f + rim * 0.18f + vein * 0.15f) * uIntensity;
    return float4(saturate(light) * alpha, alpha);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

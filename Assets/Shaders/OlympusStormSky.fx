texture uSkyCoverage;
sampler CoverageSampler : register(s1) = sampler_state
{
    Texture = <uSkyCoverage>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uSkyNoise;
sampler NoiseSampler : register(s2) = sampler_state
{
    Texture = <uSkyNoise>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Wrap;
    AddressV = Wrap;
};

float4 uSkyArea;
float4 uSkyWorld;
float uSkyOverlap; // Projected water covered by the base of the storm bank.
float4 uSkyWeather; // seconds, night, nearby spout, lightning
float2 uSkyProfile; // UV scale and half-texel offset of the coverage profile

float3 SkyNoise(float2 p)
{
    float2 f = frac(p);
    return tex2D(NoiseSampler, (floor(p) + f * f * (3.0 - 2.0 * f) + 0.5) / 256.0).rgb;
}

float4 CloudBank(float2 p, float bottom, float opacity, float3 shadow, float3 rim)
{
    float3 swell = SkyNoise(p * 0.44);
    float2 curl = p + (swell.rg - 0.5) * float2(2.1, 1.45);
    float broad = SkyNoise(curl).r;
    float folds = SkyNoise(curl * 2.17 + float2(7.8, 13.2)).g;
    float grit = SkyNoise(curl * 5.69 + float2(23.1, 6.4)).b;
    float mass = broad * 0.59 + folds * 0.30 + grit * 0.11;
    float edge = bottom + (swell.r - 0.50) * 0.87 + (mass - 0.50) * 0.66;
    float belly = smoothstep(edge - 0.67, edge + 0.35, p.y);
    float alpha = smoothstep(0.23, 0.74, mass) * belly * opacity;
    float sunward = SkyNoise(curl + float2(-0.19, 0.30)).r;
    float relief = saturate(0.34 + (broad - sunward) * 1.82 + (folds - 0.50) * 0.53);
    float fringe = 1.0 - smoothstep(0.36, 0.78, mass);
    float shade = saturate(smoothstep(0.06, 0.86, relief) * (0.47 + 0.53 * fringe) + 0.24 * fringe);
    return float4(lerp(shadow, rim, shade) * alpha, alpha);
}

float4 RaggedClouds(float2 p, float opacity, float3 shadow, float3 rim)
{
    float3 swell = SkyNoise(p * float2(0.43, 0.59) + float2(11.2, 7.4));
    float2 curl = p + (swell.rg - 0.5) * float2(1.46, 1.18);
    float3 folds = SkyNoise(curl);
    float detail = SkyNoise(curl * 2.64 + float2(8.3, 14.7)).r;
    float density = 0.56 * folds.r + 0.28 * swell.b + 0.16 * detail;
    float waist = (swell.r - 0.5) * 0.95 + (folds.g - 0.5) * 0.42;
    float height = abs(p.y - waist) / (0.70 + folds.b * 0.37);
    float broken = smoothstep(0.44, 0.76, density - height * 0.22);
    float alpha = opacity * broken * (1.0 - smoothstep(0.60, 1.34, height));
    float edgeLight = saturate(0.48 + (folds.g - 0.5) * 0.67 + min(height, 1.0) * 0.26 - broken * 0.39);
    return float4(lerp(shadow, rim, edgeLight) * alpha, alpha);
}

float4 StormSky(float2 uv : TEXCOORD0) : COLOR0
{
    float coverage = tex2D(CoverageSampler, float2(uv.x * uSkyProfile.x + uSkyProfile.y, 0.5)).r;
    float spout = uSkyWeather.z;
    float storm = coverage + spout * (1.0 - coverage);
    if (storm <= 0.003) return 0.0;

    float2 pixel = uSkyArea.xy + uv * uSkyArea.zw;
    float2 world = uSkyWorld.xy + pixel * uSkyWorld.zw;
    float height = -world.y;
    float time = uSkyWeather.x;
    float night = uSkyWeather.y;
    float flash = uSkyWeather.w;
    float horizon = 1.0 - smoothstep(38.0, 380.0, height);
    float enclosed = smoothstep(0.34, 0.84, spout);
    float horizonFade = smoothstep(0.0, lerp(115.0, 70.0, enclosed), height);

    float3 air = lerp(float3(0.34, 0.39, 0.45), float3(0.105, 0.128, 0.175), night);
    air *= lerp(1.0, 0.73, spout);
    air += float3(0.075, 0.082, 0.091) * horizon * lerp(1.0, 0.37, max(night, spout * 0.56));
    air += float3(0.074, 0.104, 0.155) * flash;
    float canopy = enclosed * smoothstep(58.0, 118.0, height);
    float airAlpha = max(lerp(0.75, 0.91, spout) * storm, canopy);
    float4 sky = float4(air * airAlpha, airAlpha);

    float3 shade = lerp(float3(0.18, 0.205, 0.25), float3(0.062, 0.078, 0.105), night);
    shade *= lerp(1.0, 0.72, spout);
    float3 rim = lerp(float3(0.62, 0.65, 0.68), float3(0.215, 0.252, 0.31), night);
    rim *= lerp(1.0, 0.85, spout);
    rim += float3(0.19, 0.27, 0.41) * flash;

    // Thin distant clouds catch more light than the thick rain-bearing bank beneath them.
    float2 farP = float2((world.x - time * 5.0) * 0.0056 + height * 0.0019, height * 0.0104);
    float4 farBank = CloudBank(farP + float2(28.4, 15.6), 16.78, storm * 0.83,
        lerp(shade, rim, 0.42), rim * 1.12);
    sky = farBank + sky * (1.0 - farBank.a);
    float2 middleP = float2((world.x - time * 12.0) * 0.0051 - height * 0.0011, height * 0.0092);
    float4 middleBank = CloudBank(middleP + float2(53.6, 35.8), 38.45 - spout * 0.68, storm * 0.91, shade, rim);
    sky = middleBank + sky * (1.0 - middleBank.a);
    float2 scudP = float2((world.x - time * 23.0) * 0.012 + height * 0.0036,
        (height - lerp(194.0, 132.0, spout)) * 0.017);
    float4 scud = RaggedClouds(scudP, storm * lerp(0.65, 0.88, spout), shade * 0.82, rim * 0.77);
    sky = scud + sky * (1.0 - scud.a);

    if (uSkyOverlap > 0.0)
    {
        // Fade the cloud shapes into wet air while keeping the clear sky occluded.
        float haze = 1.0 - smoothstep(0.0, 106.0, height);
        float opacity = saturate(storm * 0.97);
        sky = lerp(sky, float4(air * opacity, opacity), haze);
        horizonFade = smoothstep(-uSkyOverlap, 0.0, height);
    }
    return sky * horizonFade;
}

technique OlympusStormSky
{
    pass Sky { PixelShader = compile ps_3_0 StormSky(); }
}

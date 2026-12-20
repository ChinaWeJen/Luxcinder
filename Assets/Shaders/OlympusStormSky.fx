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

texture uCloudMass;
sampler CloudMassSampler : register(s3) = sampler_state
{
    Texture = <uCloudMass>;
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
float4 uSpoutCloud; // projected world X, cloud base above the horizon, radius, signed cloud cover
float3 uSpoutLightning; // intensity, position, shape
float4 uSkyProjection; // view-center X, horizon distance (zero in 2D), light direction, moonlight

float3 SkyNoise(float2 p)
{
    float2 f = frac(p);
    float2 uv = (floor(p) + f * f * (3.0 - 2.0 * f) + 0.5) / 256.0;
    return tex2Dlod(NoiseSampler, float4(uv, 0.0, 0.0)).rgb;
}

float4 CloudBank(float2 p, float bottom, float opacity, float3 shadow, float3 rim, float overcast)
{
    float3 swell = SkyNoise(p * 0.44);
    float2 curl = p + (swell.rg - 0.5) * float2(2.1, 1.45);
    float broad = SkyNoise(curl).r;
    float folds = SkyNoise(curl * 2.17 + float2(7.8, 13.2)).g;
    float grit = SkyNoise(curl * 5.69 + float2(23.1, 6.4)).b;
    float mass = broad * 0.59 + folds * 0.30 + grit * 0.11;
    float edge = bottom + (swell.r - 0.50) * 0.87 + (mass - 0.50) * 0.66;
    float belly = smoothstep(edge - 0.67, edge + 0.35, p.y);
    float density = smoothstep(0.23, 0.74, mass);
    float alpha = lerp(density, 0.84 + 0.16 * density, overcast) * belly * opacity;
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

float2 SpoutCloudMotion(float2 local, float cover, float time)
{
    // Compress the vertical axis to show the cloud rotating as seen from below.
    float2 plane = (local - float2(0.0, 0.17)) * float2(1.0, 2.35);
    float radius = length(plane);
    float influence = (1.0 - smoothstep(0.08, 1.0, radius)) * cover;
    float angle = sign(uSpoutCloud.w) * influence * (0.46 + 0.17 * sin(time * 0.57 - radius * 4.8));
    float s, c;
    sincos(angle, s, c);
    float2 turned = float2(c * plane.x - s * plane.y, s * plane.x + c * plane.y);
    return (turned - plane) * float2(1.0, 1.0 / 2.35) * uSpoutCloud.z;
}

float4 SpoutCloudLightning(float2 local, float alpha, float cover)
{
    if (uSpoutLightning.x <= 0.003 || cover <= 0.003) return 0.0;

    float across = (uSpoutLightning.y - 0.5) * 0.68;
    float progress = saturate((0.63 - local.y) / 0.63);
    float seed = uSpoutLightning.z;
    float zigzag = abs(frac(progress * 6.3 + seed) - 0.5) - 0.25;
    float trunk = across + (progress - 0.37) * 0.12 + 0.034 * sin(progress * 18.0 + seed * 6.2832) + 0.062 * zigzag;
    float2 halo = float2((local.x - trunk) * 4.5, (local.y - 0.30) * 3.8);
    float scatter = exp(-dot(halo, halo)) * alpha;
    float width = 1.45 / max(1.0, uSpoutCloud.z);
    float fork = trunk - max(0.0, progress - 0.46) * 0.32;
    float core = 1.0 - smoothstep(width * 0.80, width * 2.55, abs(local.x - trunk));
    float branch = (1.0 - smoothstep(width * 0.40, width * 1.6, abs(local.x - fork))) *
        smoothstep(0.45, 0.5, progress) * (1.0 - smoothstep(0.76, 0.94, progress));
    float lengthMask = smoothstep(0.05, 0.20, progress) * (1.0 - smoothstep(0.82, 1.0, progress));
    float bolt = (core + 0.66 * branch) * lengthMask * lerp(0.82, 0.36, alpha);
    float strength = uSpoutLightning.x * cover;
    return float4((float3(0.42, 0.51, 0.68) * scatter + float3(0.67, 0.80, 1.0) * bolt) * strength,
        bolt * strength * 0.38);
}

float CloudMass(float2 uv)
{
    return tex2Dlod(CloudMassSampler, float4(uv, 0.0, 0.0)).a;
}

// A ray through the pixel meets each cloud sheet at a different distance above the same sea horizon.
float3 ProjectedCloud(float2 sky, float altitude, float2 wind, float time, float seed)
{
    float range = altitude / max(21.0, sky.y);
    float2 plane = float2(uSkyProjection.x + (sky.x - uSkyProjection.x) * range,
        uSkyProjection.y * 1.59 * range);
    float2 uv = (plane - wind * time) / float2(2820.0, 2150.0) + float2(seed, seed * 0.73);
    [branch]
    if (range >= 5.2)
        return float3(0.4 * CloudMass(uv) + 0.24, 0.48, 1.0);

    float distant = smoothstep(1.5, 5.2, range);
    float2 warp = SkyNoise(uv * 11.0 + float2(7.5, 3.2)).rg - 0.5;
    uv += warp * (0.043 * (1.0 - distant));
    float large = CloudMass(uv);
    float2 detailUv = uv * 2.57 + float2(0.36, 0.18);
    float folds = CloudMass(detailUv);
    float fine = CloudMass(uv * 5.36 + float2(0.19, 0.67));
    float mass = lerp(large * 0.56 + folds * 0.32 + fine * 0.12, 0.4 * large + 0.24, distant);
    float2 lightOffset = float2(uSkyProjection.z * 0.028, -0.025);
    float broadLight = CloudMass(uv + lightOffset);
    float foldLight = CloudMass(detailUv + lightOffset * 1.44);
    float relief = saturate(0.46 + (large - broadLight) * 1.55 + (folds - foldLight) * 0.68);
    return float3(mass, lerp(relief, 0.48, distant), distant);
}

float4 ProjectedStorm(float2 sky, float coverage, bool drawAir, bool drawClouds)
{
    float time = uSkyWeather.x;
    float night = uSkyWeather.y;
    float flash = uSkyWeather.w;
    float overcast = abs(uSpoutCloud.w);
    float storm = lerp(coverage, 1.0, overcast);
    [branch]
    if (storm <= 0.003) return 0.0;

    float3 horizon = lerp(lerp(float3(0.43, 0.63, 0.82), float3(0.36, 0.46, 0.56), coverage),
        float3(0.11, 0.165, 0.24) * (0.66 + uSkyProjection.w * 0.34), night);
    horizon += flash * coverage * 0.12;
    float altitude = smoothstep(0.0, 270.0, sky.y);
    float3 air = lerp(horizon, lerp(float3(0.27, 0.35, 0.43), float3(0.046, 0.066, 0.103), night), altitude);
    float airAlpha = storm * lerp(0.88, 1.0, overcast);
    float4 result = 0.0;

    float3 shadow = lerp(float3(0.205, 0.246, 0.291), float3(0.049, 0.068, 0.096), night);
    float3 lit = lerp(float3(0.52, 0.57, 0.62), float3(0.16, 0.202, 0.261), night);
    lit += float3(0.17, 0.23, 0.35) * flash;

    if (drawAir)
    {
        float3 high = ProjectedCloud(sky, 405.0, float2(7.0, 3.0), time, 0.13);
        float density = smoothstep(0.24, 0.69, high.x);
        float3 color = lerp(horizon, lerp(shadow, lit, 0.20 + 0.55 * high.y), 1.0 - high.z * 0.69);
        float fill = lerp(density * 0.68, 0.58 + 0.39 * density, overcast);
        float3 skyColor = lerp(air, color, fill * smoothstep(14.0, 92.0, sky.y));
        float rainVeil = smoothstep(22.0, 78.0, sky.y) * (1.0 - smoothstep(91.0, 171.0, sky.y));
        skyColor = lerp(skyColor, lerp(shadow, horizon, 0.65), rainVeil * storm * (0.23 + density * 0.27));
        result = float4(skyColor * airAlpha, airAlpha);
    }

    if (drawClouds)
    {
        float2 local = (sky - uSpoutCloud.xy) / max(1.0, uSpoutCloud.z);
        float2 curl = SpoutCloudMotion(local, overcast, time);
        float2 bankRay = sky + curl;
        float3 bank = ProjectedCloud(bankRay, 248.0, float2(12.0, 5.0), time, 0.48);
        float density = smoothstep(0.26, 0.67, bank.x);
        float join = (1.0 - smoothstep(0.12, 0.95, abs(local.x))) * overcast;
        float base = lerp(79.0, uSpoutCloud.y - 19.0, join);
        float edge = base + (bank.x - 0.45) * lerp(66.0, 34.0, join);
        float belly = smoothstep(edge - 34.0, edge + 36.0, sky.y);
        float alpha = (0.39 + 0.59 * density) * belly * storm;
        float rim = 0.11 * (1.0 - density) * belly;
        float3 color = lerp(shadow, lit, 0.12 + 0.70 * bank.y * (1.0 - density * 0.32) + rim);
        color = lerp(color, horizon, bank.z * 0.68);
        float4 layer = float4(color * alpha, alpha);
        result = layer + result * (1.0 - alpha);

        float3 scud = ProjectedCloud(sky + curl * 0.64, 142.0, float2(19.0, 7.0), time, 0.72);
        float wisps = smoothstep(0.47, 0.74, scud.x) * (1.0 - scud.z) * smoothstep(69.0, 128.0, sky.y);
        float falloff = 1.0 - smoothstep(33.0, 119.0, abs(bankRay.y - edge));
        float scudAlpha = wisps * falloff * storm * (0.57 - join * 0.19);
        float3 scudColor = lerp(shadow * 0.90, lit * 0.82, scud.y * 0.83);
        result = float4(scudColor * scudAlpha, scudAlpha) + result * (1.0 - scudAlpha);
        float4 lightning = SpoutCloudLightning(local, result.a, overcast);
        result = lightning + result * (1.0 - lightning.a);
    }

    return result * smoothstep(-uSkyOverlap, 0.0, sky.y);
}

float CloudCoverage(float2 uv)
{
    return tex2D(CoverageSampler, float2(uv.x * uSkyProfile.x + uSkyProfile.y, 0.5)).r;
}

float2 SkyPosition(float2 uv)
{
    float2 pixel = uSkyArea.xy + uv * uSkyArea.zw;
    return (uSkyWorld.xy + pixel * uSkyWorld.zw) * float2(1.0, -1.0);
}

float4 StormSkyLayers(float2 uv, bool drawAir, bool drawClouds)
{
    float coverage = CloudCoverage(uv);
    float overcast = abs(uSpoutCloud.w);
    float spout = max(uSkyWeather.z, overcast * 0.44);
    float storm = lerp(coverage, 1.0, overcast);
    if (storm <= 0.003) return 0.0;

    float2 world = SkyPosition(uv);
    float height = world.y;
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
    float4 sky = drawAir ? float4(air * airAlpha, airAlpha) : 0.0;

    float3 shade = lerp(float3(0.18, 0.205, 0.25), float3(0.062, 0.078, 0.105), night);
    shade *= lerp(1.0, 0.72, spout);
    float3 rim = lerp(float3(0.62, 0.65, 0.68), float3(0.215, 0.252, 0.31), night);
    rim *= lerp(1.0, 0.85, spout);
    rim += float3(0.19, 0.27, 0.41) * flash;

    // Thin distant clouds catch more light than the thick rain-bearing bank beneath them.
    float2 farP = float2((world.x - time * 5.0) * 0.0056 + height * 0.0019, height * 0.0104);
    float4 farBank = CloudBank(farP + float2(28.4, 15.6), 16.78, storm * 0.83,
        lerp(shade, rim, 0.42), rim * 1.12, 0.0);
    if (drawClouds) sky = farBank + sky * (1.0 - farBank.a);
    float2 local = (float2(world.x, height) - uSpoutCloud.xy) / max(1.0, uSpoutCloud.z);
    float2 motion = SpoutCloudMotion(local, overcast, time);
    float2 middleP = float2((world.x - time * 12.0) * 0.0051 - height * 0.0011, height * 0.0092);
    middleP += motion * float2(0.0085, 0.0104);
    // Match the cloud base to the height used to feather out the column.
    float cloudBase = lerp(38.45, 35.8 + 105.0 * 0.0092, overcast);
    float join = (1.0 - smoothstep(0.12, 0.92, abs(local.x))) * overcast;
    cloudBase = lerp(cloudBase, 35.8 + (uSpoutCloud.y - 32.0) * 0.0092, join);
    float4 middleBank = CloudBank(middleP + float2(53.6, 35.8), cloudBase, storm * lerp(0.91, 1.0, overcast),
        shade, rim, overcast);
    if (drawClouds) sky = middleBank + sky * (1.0 - middleBank.a);
    float2 scudP = float2((world.x - time * 23.0) * 0.012 + height * 0.0036,
        (height - lerp(194.0, 132.0, spout)) * 0.017);
    scudP += motion * float2(0.010, 0.013);
    float4 scud = RaggedClouds(scudP, storm * lerp(0.65, 0.88, spout), shade * 0.82, rim * 0.77);
    if (drawClouds) sky = scud + sky * (1.0 - scud.a);
    if (drawClouds)
    {
        float4 lightning = SpoutCloudLightning(local, max(middleBank.a, scud.a), overcast);
        sky = lightning + sky * (1.0 - lightning.a);
    }

    if (uSkyOverlap > 0.0)
    {
        // Fade the cloud shapes into wet air while keeping the clear sky occluded.
        float haze = 1.0 - smoothstep(0.0, 106.0, height);
        float opacity = saturate(storm * 0.97);
        sky = lerp(sky, drawAir ? float4(air * opacity, opacity) : 0.0, haze);
        horizonFade = smoothstep(-uSkyOverlap, 0.0, height);
    }
    return sky * horizonFade;
}

float4 StormSky(float2 uv : TEXCOORD0) : COLOR0 { return StormSkyLayers(uv, true, true); }
float4 Air(float2 uv : TEXCOORD0) : COLOR0 { return StormSkyLayers(uv, true, false); }
float4 Clouds(float2 uv : TEXCOORD0) : COLOR0 { return StormSkyLayers(uv, false, true); }
float4 ProjectedSky(float2 uv : TEXCOORD0) : COLOR0 { return ProjectedStorm(SkyPosition(uv), CloudCoverage(uv), true, true); }
float4 ProjectedAir(float2 uv : TEXCOORD0) : COLOR0 { return ProjectedStorm(SkyPosition(uv), CloudCoverage(uv), true, false); }
float4 ProjectedClouds(float2 uv : TEXCOORD0) : COLOR0 { return ProjectedStorm(SkyPosition(uv), CloudCoverage(uv), false, true); }

technique OlympusStormSky
{
    pass Sky { PixelShader = compile ps_3_0 StormSky(); }
}

technique StormAir
{
    pass AirLayer { PixelShader = compile ps_3_0 Air(); }
}

technique StormClouds
{
    pass CloudLayer { PixelShader = compile ps_3_0 Clouds(); }
}

technique ProjectedStormSky
{
    pass Sky { PixelShader = compile ps_3_0 ProjectedSky(); }
}

technique ProjectedStormAir
{
    pass AirLayer { PixelShader = compile ps_3_0 ProjectedAir(); }
}

technique ProjectedStormClouds
{
    pass CloudLayer { PixelShader = compile ps_3_0 ProjectedClouds(); }
}

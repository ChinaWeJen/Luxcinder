sampler Scene : register(s0);
sampler WaterMask : register(s1);
sampler TileMask : register(s2);
sampler FlowNoise : register(s3);
float2 uSceneSize;
float4 uWaterUV;
float4 uTileUV;
// x: waterline on screen, y: world zoom, z: night blend, w: time in seconds
float4 uReflection;
// Wind, lightning after accessibility scaling, and mask availability.
float3 uConditions;
float uTransmissionReach;
float uLiquidFadeDepth;
float2 uWorldX;
float4 uStormRange;
float3 uTyphoonCoverage;
float2 uTyphoonRange;
float3 uWaveFrequency;
float3 uWaveHeight;
float3 uWavePhase;
float3 uWaveShape;
float4 uBoatWaveBreak;
float4 uSpoutVortex; // projected center, radius, strength, signed incident seconds
float uSpoutVortexReach;

float StormAt(float worldX)
{
    float ordinary = smoothstep(uStormRange.x, uStormRange.y, worldX) *
        (1.0 - smoothstep(uStormRange.z, uStormRange.w, worldX));
    float range = 1.0 - smoothstep(uTyphoonRange.x, uTyphoonRange.y, abs(worldX - uTyphoonCoverage.x));
    return lerp(ordinary, uTyphoonCoverage.z, uTyphoonCoverage.y * range);
}

float SwellHeight(float3 phase, float storm, out float slope)
{
    // The CPU buoyancy samples the same phase compression.
    float2 phaseCos = cos(phase.xy);
    float2 phaseShift = phase.xy + storm * phaseCos * (-uWaveShape.x + uWaveShape.yz * phaseCos);
    float2 swell = sin(phaseShift);
    float chopPhase = phase.z + swell.x * 0.9;
    float3 ridge = 0.5 + 0.5 * float3(swell, sin(chopPhase));
    float2 stretch = 1.0 + storm * sin(phase.xy) * (uWaveShape.x - 2.0 * uWaveShape.yz * phaseCos);
    float2 swellSlope = cos(phaseShift) * uWaveFrequency.xy * stretch;
    float chopSlope = cos(chopPhase) * (uWaveFrequency.z + 0.9 * swellSlope.x);
    slope = dot(uWaveHeight * (0.275 + 0.45 * ridge), float3(swellSlope, chopSlope));
    return dot(uWaveHeight, ridge * (0.55 + 0.45 * ridge));
}

float3 TransmittedLight(float2 uv, float3 original, float worldX, float depth, float water, float storm, float3 wavePhase)
{
    float night = uReflection.z;
    float time = uReflection.w;
    float drift = (9.0 + 4.0 * uConditions.x) * time;
    float bend = tex2D(FlowNoise, float2((worldX - drift) / 675.0, depth / 480.0)).a;
    float plume = tex2D(FlowNoise, float2((worldX - depth * 0.17 + (bend - 0.5) * 63.0 + drift * 0.61) / 254.0,
        depth / 936.0 + 0.38)).a;
    float detail = tex2D(FlowNoise, float2((worldX + depth * 0.31 - drift * 1.15) / 138.0, depth / 483.0 + bend * 0.23)).a;
    float focus = smoothstep(0.37, 0.83, plume * 0.70 + bend * 0.30);
    focus *= lerp(0.37, 1.0, smoothstep(0.32, 0.84, detail));

    float falloff = exp2(-depth * 0.007) * (1.0 - smoothstep(uTransmissionReach * 0.61, uTransmissionReach, depth));
    float entry = smoothstep(3.0, 22.0, depth);
    float amount = water * falloff * entry;
    // The deeper return flow cuts across the advancing surface swell.
    float current = sin(wavePhase.y * 0.72 - depth * 0.043 + bend * 3.4);
    float shear = sin(wavePhase.x * 0.51 + depth * 0.027 + current * 0.94);
    float2 refraction = (float2(plume - 0.50, detail - 0.50) * (2.0 + 1.2 * storm) +
        float2(current * 3.1, shear * 1.2) * storm) * amount * uReflection.y;
    float3 displaced = tex2D(Scene, saturate(uv + refraction / uSceneSize)).rgb;
    // The surface contact rings stay sharp as the light moves through the water beneath them.
    float3 sea = lerp(original, displaced, smoothstep(38.0, 115.0, depth) * water * 0.79);
    float light = lerp(0.10, 0.054, storm) * (1.0 - night * 0.82) + uConditions.y * storm * 0.024;
    float3 spectrum = lerp(float3(0.53, 0.78, 0.80), float3(0.41, 0.61, 0.78), night);
    sea += spectrum * (light * amount * focus);
    sea *= 1.0 - 0.075 * amount * (1.0 - focus);
    sea *= 1.0 - storm * amount * 0.12 * smoothstep(0.15, 0.98, shear + (plume - 0.5) * 0.56);
    return sea;
}

float2 VortexRandom(float2 cell)
{
    float3 hash = frac(cell.xyx * float3(0.1031, 0.1030, 0.0973));
    hash += dot(hash, hash.yzx + 33.33);
    return frac((hash.xx + hash.yz) * hash.zy);
}

float VortexNoise(float2 at)
{
    float2 cell = floor(at);
    float2 f = frac(at);
    f = f * f * (3.0 - 2.0 * f);
    float a = VortexRandom(cell).x;
    float b = VortexRandom(cell + float2(1.0, 0.0)).x;
    float c = VortexRandom(cell + float2(0.0, 1.0)).x;
    float d = VortexRandom(cell + 1.0).x;
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

float3 SubmergedVortex(float3 sea, float worldX, float depth, float water)
{
    if (uSpoutVortex.z <= 0.0 || depth >= uSpoutVortexReach) return sea;
    float radius = max(1.0, uSpoutVortex.y);
    float x = (worldX - uSpoutVortex.x) / radius;
    if (abs(x) >= 1.55) return sea;

    float d = depth / uSpoutVortexReach;
    float time = abs(uSpoutVortex.w);
    float side = sign(uSpoutVortex.w);
    float drift = d * (side * 0.24 + sin(d * 7.0 - time * 0.75) * 0.15);
    float broad = VortexNoise(float2(x * 6.3 + d * side * 3.2 - time * side * 1.3, d * 7.2 + time * 1.5));
    float eddies = VortexNoise(float2(x * 14.7 - time * side * 1.7 + broad, d * 24.8 + time * 3.0));
    float taper = lerp(0.94, 0.14, pow(d, 0.64));
    float profile = (x - drift + (broad - 0.5) * (0.20 - 0.11 * d)) / taper;
    float envelope = (1.0 - smoothstep(0.76, 1.0, d)) * smoothstep(0.0, 8.0, depth);
    float core = 1.0 - smoothstep(0.12, 1.05, abs(profile));
    float turbulence = (1.0 - smoothstep(0.48, 1.52, abs(profile))) * smoothstep(0.18, 0.88, broad);

    // Suspended air catches light near the surface. The deeper turns read mostly through extinction.
    float angle = asin(clamp(profile, -1.0, 1.0));
    float rotation = time * 2.65 + d * 18.2 + broad * 2.15;
    float nearBand = smoothstep(0.23, 0.96, sin(rotation + side * angle));
    float farBand = smoothstep(0.41, 0.98, sin(rotation - side * angle + 3.14)) * 0.34;
    float shoulder = (1.0 - smoothstep(0.87, 1.42, abs(profile))) * smoothstep(0.19, 0.68, abs(profile));
    float plume = (nearBand + farBand) * shoulder * smoothstep(0.25, 0.80, broad * 0.55 + eddies * 0.45);
    float air = 1.0 - smoothstep(0.05, 0.63, d);
    float bubbles = 0.0;
    if (air > 0.001)
    {
        float2 bubbleGrid = float2((worldX - uSpoutVortex.x) * 0.112 - time * side * 1.8 + d * side * 11.1,
            depth * 0.116 + time * 4.85) + float2(eddies, broad) * 0.71;
        float2 seed = VortexRandom(floor(bubbleGrid) + 17.0);
        float2 fromBubble = frac(bubbleGrid) - lerp(0.19, 0.81, seed);
        float bubbleSize = lerp(0.055, 0.164, seed.y);
        bubbles = (1.0 - smoothstep(0.26 * bubbleSize, bubbleSize, length(fromBubble))) *
            smoothstep(0.64, 0.97, seed.x) * shoulder * smoothstep(0.25, 0.82, eddies);
    }
    float seam = turbulence * exp2(-d * 16.0) * smoothstep(0.29, 0.86, eddies);

    float strength = water * envelope * uSpoutVortex.z;
    float depthShade = smoothstep(0.03, 0.85, d);
    float shadow = core * (0.75 + 0.11 * (1.0 - nearBand) + 0.09 * broad) + 0.15 * turbulence;
    float3 absorption = lerp(float3(0.50, 0.68, 0.87), float3(0.24, 0.45, 0.64), depthShade);
    sea = lerp(sea, sea * absorption, strength * saturate(shadow) * lerp(0.79, 0.96, depthShade));
    float light = 0.78 - 0.40 * uReflection.z + 0.12 * uConditions.y;
    float suspended = strength * ((0.17 + 0.21 * air) * plume + 0.29 * air * bubbles + 0.17 * seam) * light;
    return sea + (1.0 - sea) * float3(0.25, 0.48, 0.53) * suspended;
}

float4 ReflectSea(float2 uv : TEXCOORD0) : COLOR0
{
    float4 scene = tex2D(Scene, uv);
    float2 pixel = uv * uSceneSize;
    float flatDepth = (pixel.y - uReflection.x) / uReflection.y;
    if (uConditions.z <= 0.0 || flatDepth < -dot(uWaveHeight, float3(1.0, 1.0, 1.0)) ||
        flatDepth > max(uTransmissionReach, uSpoutVortexReach))
        return scene;

    float worldX = pixel.x * uWorldX.x + uWorldX.y;
    float storm = StormAt(worldX);
    float3 wavePhase = worldX * uWaveFrequency + uWavePhase;
    float swellSlope;
    float swellHeight = SwellHeight(wavePhase, storm, swellSlope);
    float lift = swellHeight * storm;
    float breakDistance = (worldX - uBoatWaveBreak.x) * uBoatWaveBreak.w / max(1.0, uBoatWaveBreak.y);
    float span = lerp(0.75, 1.13, step(0.0, breakDistance));
    float collapse = 1.0 - smoothstep(0.0, span, abs(breakDistance));
    float lip = smoothstep(0.50, 1.04, breakDistance) * (1.0 - smoothstep(1.04, 1.60, breakDistance));
    float cut = uBoatWaveBreak.z * step(0.0001, lift);
    lift = clamp(lift + cut * (0.22 * lip - collapse), 0.0, dot(uWaveHeight, float3(1.0, 1.0, 1.0)));
    float surfaceDepth = flatDepth + lift;
    if (surfaceDepth < 0.0)
        return scene;

    float2 waterUV = pixel * uWaterUV.xy + uWaterUV.zw;
    if (any(waterUV < 0.0) || any(waterUV > 1.0))
        return scene;

    float2 tileUV = pixel * uTileUV.xy + uTileUV.zw;
    if (any(tileUV < 0.0) || any(tileUV > 1.0))
        return scene;

    float liquid = tex2D(WaterMask, waterUV).a;
    // The visible liquid texture fades out near the flat tile waterline. Use the full water below it for coverage.
    if (flatDepth < uLiquidFadeDepth)
    {
        float2 openWaterUV = waterUV;
        openWaterUV.y += (uLiquidFadeDepth + 4.0 - flatDepth) * uReflection.y * uWaterUV.y;
        float shallow = 1.0 - smoothstep(uLiquidFadeDepth * 0.75, uLiquidFadeDepth, flatDepth);
        liquid = max(liquid, tex2D(WaterMask, openWaterUV).a * shallow * step(openWaterUV.y, 1.0));
    }
    float water = smoothstep(0.04, 0.23, liquid);
    water *= 1.0 - tex2D(TileMask, tileUV).a;
    if (water <= 0.0)
        return scene;

    float projectedDepth = flatDepth + lift * (1.0 - smoothstep(0.0, 152.0, flatDepth));
    float3 sea = scene.rgb;
    if (flatDepth <= uTransmissionReach)
        sea = TransmittedLight(uv, sea, worldX, projectedDepth, water, storm, wavePhase);
    sea = SubmergedVortex(sea, worldX, surfaceDepth, water);
    if (surfaceDepth > 96.0)
        return float4(sea, scene.a);

    float time = uReflection.w;
    float night = uReflection.z;
    float travel = time * (0.64 + uConditions.x * 0.27);
    float rippleNoise = tex2D(FlowNoise, float2(worldX / 442.0 - time * 0.019, surfaceDepth / 102.0)).a;
    float perspective = 5.4 * log2(1.0 + surfaceDepth * 0.036) + (rippleNoise - 0.5) * 2.3;
    float longRipple = sin(worldX * 0.025 + perspective - travel);
    float fineRipple = sin(worldX * 0.079 - perspective * 1.69 + travel * 1.92 + longRipple * 0.64);
    float ripple = 0.65 * longRipple + 0.35 * fineRipple;
    float stormSlope = clamp(swellSlope * 2.4, -1.0, 1.0);
    float rippleGrowth = smoothstep(0.0, 26.0, surfaceDepth);
    float distortion = ripple * lerp(0.65, 3.0, rippleGrowth) + stormSlope * storm * (2.4 + 6.0 * rippleGrowth);
    float sampleDepth = max(0.8, surfaceDepth * (0.94 + surfaceDepth * 0.018));
    float2 mirror = float2(pixel.x + distortion * uReflection.y,
        uReflection.x - (sampleDepth + lift) * uReflection.y) / uSceneSize;

    float mirrorFade = smoothstep(0.0, 0.085, mirror.y);
    float spread = (2.7 + (4.2 + storm * 3.3) * rippleGrowth) * uReflection.y / uSceneSize.x;
    mirror = saturate(mirror);
    float3 reflected = tex2D(Scene, mirror).rgb * 0.66
        + (tex2D(Scene, saturate(mirror + float2(spread, 0.0))).rgb
        + tex2D(Scene, saturate(mirror - float2(spread, 0.0))).rgb) * 0.17;
    float luminance = dot(reflected, float3(0.24, 0.63, 0.13));
    float3 sky = lerp(luminance * float3(0.81, 0.95, 1.0), reflected, 0.26);
    float depthFade = exp2(-surfaceDepth * 0.035) * (1.0 - smoothstep(58.0, 96.0, surfaceDepth));
    float shimmer = smoothstep(-0.36, 0.85, ripple);
    float face = smoothstep(-0.56, 0.62, stormSlope);
    sea *= 1.0 - water * depthFade * lerp(0.08, 0.13 + face * 0.20, storm);
    float fresnel = water * depthFade * mirrorFade * lerp(0.23 + 0.07 * shimmer, 0.12 + 0.14 * (1.0 - face), storm);
    sea = lerp(sea, sky, fresnel * (1.0 - night * 0.57));

    float glint = smoothstep(0.46, 0.91, ripple) * smoothstep(0.27, 0.73, rippleNoise);
    float sunGlint = 0.041 * (1.0 - night * 0.77) + luminance * 0.038 * mirrorFade;
    sea += float3(0.75, 0.88, 0.94) * (water * depthFade * glint * sunGlint * lerp(1.0, 0.45, storm));

    // The compressed leading edge carries most of the white water.
    float aeration = (lip + 0.29 * collapse) * saturate(cut / 12.0);
    float foam = aeration * smoothstep(0.20, 0.81, rippleNoise) * 0.82 * exp2(-surfaceDepth * 0.27);
    float foamLight = 0.24 - night * 0.13 + uConditions.y * 0.08;
    sea += float3(0.72, 0.85, 0.88) * (foam * storm * water * foamLight);
    return float4(sea, scene.a);
}

technique OlympusSeaReflection
{
    pass ReflectionPass { PixelShader = compile ps_3_0 ReflectSea(); }
}

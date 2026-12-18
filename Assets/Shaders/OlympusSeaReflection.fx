#include "OlympusLanternLight.fxh"

sampler Scene : register(s0);
sampler WaterMask : register(s1);
sampler TileMask : register(s2);
sampler FlowNoise : register(s3);
sampler SeaProfile : register(s4);
texture uMoonDisc;
sampler MoonDisc : register(s6) = sampler_state
{
    Texture = <uMoonDisc>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uFarWaterMask;
sampler FarWaterMask : register(s1) = sampler_state
{
    Texture = <uFarWaterMask>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uFarWaterNoise;
sampler FarWaterNoise : register(s2) = sampler_state
{
    Texture = <uFarWaterNoise>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Wrap;
    AddressV = Wrap;
};
float2 uSceneSize;
float4 uWaterUV;
float4 uTileUV;
// Waterline on screen, world zoom, and night blend.
float3 uReflection;
// Wind strength, lightning after accessibility scaling, and mask availability.
float3 uConditions;
// Preview storm floor and local downpour.
float3 uRain;
// Two wrapped noise offsets followed by two ripple phases in radians.
float4 uSurfaceFlow;
// Wrapped offsets for the moving surface lenses.
float2 uTransmissionFlow;
float uMoonlight;
float4 uMoonWater; // World X, altitude above the sea datum, disc diameter and phase illuminance.
float4 uMoonFrame; // Cosine and sine of the sky rotation, atlas row offset and row span.
float3 uMoonTint;
float uTransmissionReach;
float uLiquidFadeDepth;
float2 uWorldX;
float4 uStormRange;
float2 uTyphoonEye;
float2 uTyphoonEyeRange;
float3 uWaveFrequency;
float3 uWaveHeight;
float3 uWavePhase;
float3 uWaveShape;
float4 uBoatWaveBreak;
float4 uSeaProfile; // First world X, inverse texture span, inverse sample count, native coast flag.
float4 uSeaLight; // Light direction, twilight warmth, passage X offset, signed wind.
float4 uSpoutVortex; // projected center, radius, strength, signed incident seconds
float uSpoutVortexReach;
float4 uFarWaterWorld; // Upper-left world X, height relative to contact, and world span.
float2 uSeaView; // View center X and projected distance to the horizon.
float3 uSurfaceColor; // First texel of the current water column.
static const float TransmissionLensSpacing = 156.0;
static const float ProjectedSurfaceReach = 168.0;

float StormAt(float worldX)
{
    float ordinary = smoothstep(uStormRange.x, uStormRange.y, worldX) *
        (1.0 - smoothstep(uStormRange.z, uStormRange.w, worldX));
    float eye = 1.0 - smoothstep(uTyphoonEyeRange.x, uTyphoonEyeRange.y, abs(worldX - uTyphoonEye.x));
    return max(ordinary * uRain.z, uRain.x) * (1.0 - 0.90 * uTyphoonEye.y * eye);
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

// Each surface patch acts as a lens over a small range of outgoing angles.
float SurfaceLens(float cell, float projectedX, float depth, float night)
{
    float3 seed = frac((cell + 53.17) * float3(0.1031, 0.11369, 0.13787));
    seed += dot(seed, seed.yzx + 31.32);
    seed = frac((seed.xxy + seed.yzz) * seed.zyx);
    float origin = (cell + lerp(0.10, 0.90, seed.x)) * TransmissionLensSpacing;
    float ripple = tex2D(FlowNoise, float2(origin / 1100.0, 0.22) + uTransmissionFlow).a;
    float lensX = origin + (ripple - 0.5) * 13.0;
    float slope = lerp(-0.105, 0.11, seed.y) + (ripple - 0.5) * 0.052;
    float offset = projectedX - lensX;
    float distance = offset - slope * depth;

    // Integrate a soft fan around the chief ray. The footprint widens as the light travels.
    float aperture = lerp(9.0, 42.0, seed.z) * lerp(1.0, 0.78, night);
    float width = aperture + depth * lerp(0.040, 0.071, seed.z);
    float shoulder = distance / width;
    float fan = exp2(-2.45 * shoulder * shoulder) * sqrt(aperture / width);
    float focus = (distance - (seed.x - 0.5) * (aperture * 0.8 + depth * 0.10)) /
        (3.3 + aperture * 0.23 + depth * 0.023);
    float caustic = exp2(-3.0 * focus * focus - depth * 0.017);
    float energy = smoothstep(0.08, 0.82, ripple) * lerp(0.49, 1.0, seed.z);
    float reach = exp2(-depth * lerp(0.001, 0.0043, seed.x));
    // A compact footprint lets neighboring cells blend without a boundary seam.
    float coverage = 1.0 - smoothstep(TransmissionLensSpacing * 0.71, TransmissionLensSpacing, abs(offset) + 8.0);
    return energy * reach * coverage * (fan + 0.62 * caustic);
}

float3 TransmittedLight(float3 sea, float worldX, float depth, float water, float storm)
{
    float night = uReflection.z;
    float spread = depth / (depth + 175.0);
    float projectedX = worldX - depth * lerp(0.26, 0.37, night);
    float cell = floor(projectedX / TransmissionLensSpacing);
    float shafts = SurfaceLens(cell - 1.0, projectedX, depth, night)
        + SurfaceLens(cell, projectedX, depth, night)
        + SurfaceLens(cell + 1.0, projectedX, depth, night);
    float veil = tex2D(FlowNoise, float2(worldX / 1870.0, depth / 1420.0) - uTransmissionFlow * 2.0).a;
    float visibility = smoothstep(0.0, 18.0, depth) *
        (1.0 - smoothstep(uTransmissionReach * 0.50, uTransmissionReach, depth));
    float extinction = exp2(-depth * lerp(0.0035, 0.0055, night));

    float mixedLayer = smoothstep(25.0, 77.0, depth) * (1.0 - smoothstep(250.0, 510.0, depth));
    float blue = max(0.0, sea.b - sea.g) * storm * water * mixedLayer;
    sea += blue * float3(0.05, 0.12, -0.39);

    float moon = lerp(0.037, 0.16, uMoonlight);
    float direct = lerp(0.28, moon, night) * lerp(1.0, 0.33, storm);
    float diffuse = lerp(0.025, 0.014, night) * lerp(1.0, 0.64, storm) + uConditions.y * storm * 0.025;
    float light = (direct * shafts + diffuse * (0.65 + 0.35 * veil)) * extinction;
    float3 surfaceTint = lerp(float3(0.76, 0.96, 0.91), float3(0.54, 0.75, 0.98), night);
    float3 waterTint = lerp(surfaceTint, float3(0.23, 0.63, 0.97), spread);
    return sea + (1.0 - sea) * waterTint * (water * visibility * light);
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

// The real contact is at zero. Local lift tapers out before the vanishing line.
// Limit the far compression so unresolved small waves can fade into sky reflection.
float3 SeaPlane(float worldX, float depth, float lift)
{
    float d = depth - lift * smoothstep(0.0, uSeaView.y - dot(uWaveHeight, float3(1.0, 1.0, 1.0)), -depth);
    float focal = uSeaView.y * (d < 0.0 ? 1.59 : 1.0);
    float scale = focal / max(1.0, focal + d);
    float x = worldX + uSeaLight.z + (worldX - uSeaView.x) * smoothstep(0.0, uSeaView.y, -d) * 0.86;
    return float3(x, d * scale, uReflection.y / (scale * scale));
}

float4 SurfaceGrain(sampler noise, float2 plane)
{
    float patches = tex2D(noise, plane / float2(416.0, 158.0) + float2(uSurfaceFlow.x, 0.0)).a;
    float grain = tex2D(noise, plane / float2(153.0, 79.0) +
        float2(uSurfaceFlow.y + plane.y * 0.0025, patches * 0.16)).a;
    // Large moving wind patches bend and interrupt the short reflections.
    float2 gustUV = plane / float2(1620.0, 715.0) + float2(uSurfaceFlow.x, -uSurfaceFlow.y);
    float gust = tex2D(noise, gustUV).a;
    float fleck = tex2D(noise, plane / float2(276.0, 38.0) + float2(-uSurfaceFlow.y, uSurfaceFlow.x)
        + float2(grain, gust) * 0.093).a;
    return float4(patches, grain, gust, fleck);
}

float4 ProjectedSurface(float3 plane, float depth, float storm, float4 grain, float swellSlope)
{
    float x = plane.x;
    float z = plane.y;
    float near = smoothstep(-67.0, 90.0, depth);
    float detail = smoothstep(0.22, 0.79, plane.z);
    float group = sin(x * 0.0041 - uWavePhase.y + z * 0.019);
    float longPhase = x * 0.0084 + z * 0.057 + uSurfaceFlow.z + group * 0.61;
    float offshore = smoothstep(0.0, 94.0, -depth);
    float warp = (grain.z - 0.5) * lerp(2.23, 0.93, near) + sin(longPhase) * 0.49
        + offshore * (grain.x - 0.5) * 0.84;
    float primary = x * 0.014 + z * 0.116 + group * 0.89 + uWavePhase.x + warp;
    float cross = x * 0.028 - z * 0.092 + uWavePhase.y - warp * 0.55;
    float packet = smoothstep(0.12, 0.87, 0.74 * grain.z + 0.26 * (0.5 + 0.5 * group));
    float weight = 0.34 + packet * 0.28 + near * 0.09;
    float height = sin(primary - 0.28 * cos(primary)) * weight +
        sin(cross) * 0.23 + sin(longPhase) * (0.77 - weight);
    // Compression is strongest on the forward faces. The contact itself stays pinned.
    float fold = smoothstep(0.0, 72.0, abs(depth)) * (0.34 + 0.66 * near);
    float offset = height * fold * lerp(4.6, 9.7, storm) * (0.88 + 0.12 * group);
    primary += offset * 0.116;
    cross += -offset * 0.092 + sin(primary) * 0.47;
    float shortWave = x * 0.073 + (z + offset) * (0.245 + uSeaLight.w * 0.044) +
        uWavePhase.z + sin(cross) * 0.78 + (grain.y - 0.5) * 2.0;
    float steep = primary - 0.26 * cos(primary);
    float mainSlope = cos(steep) * weight + cos(longPhase) * (0.77 - weight);
    float crossSlope = cos(cross) * 0.23;
    float shortSlope = cos(shortWave) * detail * (0.035 + 0.072 * grain.x);
    // A sheltered patch keeps its broad swell as the smaller facets lose contrast.
    float exposure = smoothstep(0.21, 0.83, grain.z * 0.67 + grain.x * 0.33);
    float scale = lerp(0.58, 1.16, storm) * (0.81 + 0.19 * group)
        * lerp(1.0, 0.52 + 0.61 * exposure, offshore);
    float lateral = (mainSlope * 0.68 + crossSlope + shortSlope) * scale;
    float shoulder = (mainSlope * 0.84 - crossSlope + shortSlope) * scale;
    float slope = clamp(swellSlope * 1.75, -0.80, 0.80) * (1.0 - smoothstep(12.0, 108.0, abs(depth)));
    float ridge = sin(steep) * weight + sin(cross) * 0.23 + sin(longPhase) * (0.77 - weight);
    float crest = smoothstep(0.12, 0.92, ridge);
    float shadow = smoothstep(-0.21, 0.66, -mainSlope) * smoothstep(-0.53, 0.75, ridge) *
        (0.30 + 0.70 * near);
    return float4(lateral + slope, shoulder, crest, shadow);
}

// The background owns a narrow apron below the waterline so rounded tile columns
// cannot peek through. Both passes use the same coverage at every point on it.
float BackCoverage(float depth)
{
    return 1.0 - smoothstep(2.0, 18.0, depth);
}

// Shading is continuous across the hull. Scene reflection and foam are added in front.
float3 ShadeSurface(float3 sea, float3 plane, float depth, float storm, float4 wave, float4 grain,
    out float3 transmission, out float sheen, out float grains)
{
    float night = uReflection.z;
    float detail = smoothstep(0.13, 0.65, plane.z);
    float normal = wave.y * 0.87 + wave.x * uSeaLight.x * 0.68 + (grain.w - 0.5) * 0.10 * detail;
    float shade = smoothstep(-0.35, 0.56, -normal) * (0.54 + 0.46 * wave.z);
    sheen = smoothstep(-0.22, 0.72, normal + 0.12 * wave.z);
    grains = smoothstep(0.31, 0.76, grain.y * 0.68 + grain.x * 0.32);
    float shadow = shade * lerp(0.24, 0.41, storm) + wave.w * lerp(0.15, 0.26, storm);
    // Blue skylight dominates the surface film. Release it as the real liquid becomes opaque.
    float film = 1.0 - smoothstep(13.0, 68.0, depth);
    transmission = lerp(float3(1.0, 1.0, 1.0), float3(0.48, 0.63, 0.94), film * (1.0 - uSeaProfile.w));
    transmission *= 1.0 - shadow;
    float3 sky = lerp(lerp(float3(0.46, 0.70, 0.97), float3(0.39, 0.55, 0.67), storm),
        float3(0.10, 0.185, 0.30) * (0.63 + uMoonlight * 0.37), night);
    sky *= lerp(float3(1.0, 1.0, 1.0), float3(1.21, 0.93, 0.78), uSeaLight.y);
    float energy = lerp(0.238, lerp(0.032, 0.16, uMoonlight), night) + uConditions.y * storm * 0.135;
    float reflection = (0.065 + 0.28 * sheen) * (0.78 + 0.22 * grains) * (1.0 - storm * 0.24);
    transmission *= 1.0 - reflection;
    sea = sea * transmission + sky * reflection;
    float backlit = sheen * (0.24 + 0.76 * wave.z) * (0.26 + 0.74 * grains);
    float3 shoulderTint = lerp(float3(0.44, 0.74, 0.74), float3(0.45, 0.64, 0.86), night);
    float raisedLip = smoothstep(0.43, 0.97, wave.z) * smoothstep(-0.21, 0.37, wave.y);
    float nearFace = smoothstep(-87.0, 70.0, depth) * lerp(0.43, 1.0, storm);
    float lipBreakup = smoothstep(0.29, 0.77, grain.y * 0.57 + grain.x * 0.43);
    float lip = nearFace * raisedLip * (0.15 + 0.60 * lipBreakup);
    float ribbons = smoothstep(0.60, 0.90, wave.z * 0.65 + grains * 0.35) * raisedLip;
    float spill = smoothstep(0.55, 0.94, storm) * nearFace * ribbons * 0.18;
    float fleck = smoothstep(0.53, 0.94, grain.w * 0.65 + grain.y * 0.35) * smoothstep(0.16, 0.80, sheen + wave.z * 0.27);
    sea += shoulderTint * energy * (backlit * 0.84 + lip * 0.82 + detail * fleck * 0.48);
    sea += float3(0.70, 0.81, 0.82) * spill * lerp(0.39, 0.20, night);
    return sea;
}

float3 MoonOnWater(float worldX, float depth, float slope, float ripple, float4 grain,
    float storm, float rain, bool projectedSea)
{
    [branch]
    if (uMoonWater.w < 0.001 || dot(uMoonTint, float3(0.25, 0.55, 0.20)) < 0.001)
        return 0.0;

    float across = worldX - uMoonWater.x;
    float fromHorizon = projectedSea ? saturate((depth + uSeaView.y) / (uSeaView.y + 86.0)) :
        smoothstep(0.0, 96.0, depth);
    float altitude = saturate((uMoonWater.y + 48.0) / 500.0);
    float roughness = saturate(0.18 + 0.26 * uConditions.x + 0.54 * storm + 0.26 * rain);
    float width = max(9.0, uMoonWater.z * (0.28 + 1.50 * fromHorizon + 0.70 * roughness));
    [branch]
    if (abs(across) > width * 2.85 + 18.0)
        return 0.0;

    // Tilting facets displace and break the narrow path widening from the horizon.
    float lateral = across + (slope * 13.0 + ripple * 10.0 + (grain.x - 0.5) * 17.0) *
        (0.35 + 1.28 * roughness) * lerp(0.45, 1.0, fromHorizon);
    float path = exp2(-2.1 * lateral * lateral / (width * width));
    float streak = smoothstep(0.46, 0.83, grain.w * 0.48 + grain.y * 0.37 + ripple * 0.15 + 0.06);
    float facet = smoothstep(0.12, 0.78, 1.0 - abs(slope * 1.05 - lerp(0.12, 0.44, altitude)));
    float distance = projectedSea ? smoothstep(0.0, 0.25, fromHorizon) *
        (1.0 - smoothstep(0.72, 1.0, fromHorizon)) :
        smoothstep(0.0, 7.0, depth) * (1.0 - smoothstep(67.0, 96.0, depth));
    float strength = uMoonWater.w * (1.0 - 0.52 * storm) * (1.0 - 0.38 * rain);
    float3 silver = lerp(float3(0.62, 0.79, 1.0), uMoonTint, 0.40);
    float exposure = saturate(dot(uMoonTint, float3(0.25, 0.55, 0.20)) * 1.5);
    float3 light = silver * (strength * exposure * path * distance * (0.046 + 0.52 * streak * facet));

    float discDepth = projectedSea ? -uSeaView.y * lerp(0.38, 0.76, altitude) : lerp(22.0, 57.0, altitude);
    float discWidth = max(18.0, uMoonWater.z) * (0.86 + roughness * 0.21);
    float discHeight = discWidth * (projectedSea ? 0.52 : 0.70);
    float2 disc = float2(lateral / discWidth, -(depth - discDepth + ripple * (0.8 + roughness * 3.0)) / discHeight);
    [branch]
    if (dot(disc, disc) < 0.27)
    {
        float2 atlas = float2(dot(disc, uMoonFrame.xy),
            dot(disc, float2(-uMoonFrame.y, uMoonFrame.x))) + 0.5;
        float inside = step(0.0, min(atlas.x, atlas.y)) * step(max(atlas.x, atlas.y), 1.0);
        float4 reflectedDisc = tex2Dlod(MoonDisc, float4(saturate(atlas.x), uMoonFrame.z + saturate(atlas.y) * uMoonFrame.w, 0.0, 0.0));
        light += inside * reflectedDisc.rgb * uMoonTint *
            (strength * (0.24 + 0.53 * streak) * (1.0 - 0.58 * roughness));
    }
    return light;
}

float3 LanternOnWater(float worldX, float lift, float depth, float slope, float grain, float storm)
{
    float light = 0.0;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        [branch]
        if (i < uBoatLanternCount)
        {
            float4 lamp = uBoatLanterns[i];
            // Near and distant facets see slightly different points along the waterline.
            float2 incident = float2(worldX + slope * (4.0 + abs(depth) * 0.10), -lift) - lamp.xy;
            float distanceSquared = dot(incident, incident);
            [branch]
            if (distanceSquared < lamp.w * lamp.w)
            {
                float across = incident.x + slope * lerp(8.0, 22.0, storm);
                float spread = 18.0 + abs(depth) * 0.37 + storm * 19.0;
                float image = exp2(-1.9 * across * across / (spread * spread));
                float viewSlope = across / max(12.0, abs(incident.y) + abs(depth) * 0.58);
                float facet = exp2(-2.4 * abs(viewSlope - slope * 0.75));
                float streak = smoothstep(0.38, 0.87, grain);
                float attenuation = exp2(-abs(depth - 6.0) * lerp(0.017, 0.028, storm)) *
                    (1.0 - smoothstep(60.0, 94.0, depth));
                float penumbra = 3.0 + abs(depth) * 0.12;
                float visibility = BoatLightVisibility(incident, lamp.w, i) * 0.4 +
                    (BoatLightVisibility(incident + float2(penumbra, 0.0), lamp.w, i) +
                    BoatLightVisibility(incident - float2(penumbra, 0.0), lamp.w, i)) * 0.3;
                float above = smoothstep(-5.0, 12.0, incident.y);
                light += lamp.z * BoatLightFalloff(distanceSquared, lamp.w) * visibility * above *
                    (0.064 + image * (0.19 + 0.75 * facet * streak)) * attenuation;
            }
        }
    }
    return float3(1.0, 0.55, 0.21) * light;
}

float4 ReflectSea(float2 uv : TEXCOORD0) : COLOR0
{
    float4 scene = tex2D(Scene, uv);
    float2 pixel = uv * uSceneSize;
    float flatDepth = (pixel.y - uReflection.x) / uReflection.y;
    float reach = uSeaProfile.w > 0.0 ? ProjectedSurfaceReach : max(uTransmissionReach, uSpoutVortexReach);
    float maxLift = dot(uWaveHeight, float3(1.0, 1.0, 1.0));
    if (uConditions.z <= 0.0 || flatDepth < -maxLift ||
        flatDepth > reach)
        return scene;

    float worldX = pixel.x * uWorldX.x + uWorldX.y;
    bool sampledSurface = uSeaProfile.z > 0.0 && flatDepth < ProjectedSurfaceReach;
    float4 profile = 0.0;
    float slopeFromProfile = 0.0;
    if (sampledSurface)
    {
        float sampleU = (worldX - uSeaProfile.x) * uSeaProfile.y + 0.5 * uSeaProfile.z;
        profile = tex2D(SeaProfile, float2(sampleU, 0.5));
        slopeFromProfile = ddx(profile.r * maxLift) * uReflection.y;
    }
    if (uSeaProfile.w > 0.0 && profile.b <= 0.0)
        return scene;

    float breakDistance = (worldX - uBoatWaveBreak.x) * uBoatWaveBreak.w / max(1.0, uBoatWaveBreak.y);
    float span = lerp(0.75, 1.13, step(0.0, breakDistance));
    float collapse = 1.0 - smoothstep(0.0, span, abs(breakDistance));
    float lip = smoothstep(0.50, 1.04, breakDistance) * (1.0 - smoothstep(1.04, 1.60, breakDistance));
    float storm, swellSlope, lift, cut;
    // The captured crossing waterline samples the same CPU motion as the hull, rain and ruins.
    if (sampledSurface)
    {
        storm = profile.g;
        lift = profile.r * maxLift;
        swellSlope = slopeFromProfile / max(0.27, storm);
        cut = uBoatWaveBreak.z * step(0.0001, storm);
    }
    else
    {
        storm = StormAt(worldX);
        lift = SwellHeight(worldX * uWaveFrequency + uWavePhase, storm, swellSlope) * storm;
        cut = uBoatWaveBreak.z * step(0.0001, lift);
        lift = clamp(lift + cut * (0.22 * lip - collapse), 0.0, maxLift);
    }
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
    if (flatDepth < uLiquidFadeDepth && uSeaProfile.w == 0.0)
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

    float3 sea = scene.rgb;
    if (surfaceDepth > 0.0 && flatDepth < uTransmissionReach && uSeaProfile.w == 0.0)
    {
        // Follow raised crests near the interface and merge into the flat water column below them.
        float lightDepth = flatDepth + lift * (1.0 - smoothstep(0.0, 146.0, flatDepth));
        sea = TransmittedLight(sea, worldX, lightDepth, water, storm);
    }
    if (uSeaProfile.w == 0.0)
        sea = SubmergedVortex(sea, worldX, surfaceDepth, water);
    float surfaceReach = uSeaProfile.z > 0.0 ? ProjectedSurfaceReach : 96.0;
    if (surfaceDepth >= surfaceReach)
        return float4(lerp(scene.rgb, sea, uConditions.z), scene.a);

    float night = uReflection.z;
    float layered = profile.b * (1.0 - smoothstep(96.0, ProjectedSurfaceReach, surfaceDepth));
    float3 plane = SeaPlane(worldX, surfaceDepth, lift);
    // Fade the shading, never the coordinates. Blending projected and unprojected
    // positions over the last wave stretches the noise and can reverse its motion.
    float2 texturePlane = uSeaProfile.z > 0.0 ? plane.xy : float2(worldX, surfaceDepth);
    float4 textureGrain = SurfaceGrain(FlowNoise, texturePlane);
    float rippleNoise = textureGrain.x;
    float grain = textureGrain.y;
    float perspective = 5.4 * log2(1.0 + surfaceDepth * 0.036);
    float longRipple = sin(worldX * 0.019 + perspective + (rippleNoise - 0.5) * 3.1 - uSurfaceFlow.z);
    float fineRipple = sin(worldX * 0.061 - perspective * 1.52 + uSurfaceFlow.w + longRipple * 0.83 + (grain - 0.5) * 2.6);
    float ripple = lerp(longRipple, fineRipple, 0.29 + 0.12 * uConditions.x);
    float stormSlope = clamp(swellSlope * 2.4, -1.0, 1.0);
    float rippleGrowth = smoothstep(0.0, 26.0, surfaceDepth);
    float distortion = ripple * lerp(0.65, 3.0, rippleGrowth) + stormSlope * storm * (2.4 + 6.0 * rippleGrowth);
    float4 projected = 0.0;
    if (layered > 0.0)
    {
        projected = ProjectedSurface(plane, surfaceDepth, storm, textureGrain, slopeFromProfile);
        distortion = lerp(distortion, (projected.x * 19.0 + projected.y * 11.0) * lerp(0.42, 1.0, rippleGrowth), layered);
    }
    float sampleDepth = max(0.8, surfaceDepth * (0.94 + surfaceDepth * 0.018));
    float2 mirror = float2(pixel.x + distortion * uReflection.y,
        uReflection.x - (sampleDepth + lift) * uReflection.y) / uSceneSize;

    float mirrorFade = smoothstep(0.0, 0.07, mirror.y) *
        smoothstep(0.0, 0.025, min(mirror.x, 1.0 - mirror.x));
    float2 spread = float2(1.2 + (2.4 + storm * 4.2) * rippleGrowth, (0.45 + storm * 1.8) * rippleGrowth) *
        uReflection.y / uSceneSize;
    float3 reflected = tex2D(Scene, saturate(mirror)).rgb * 0.56
        + (tex2D(Scene, saturate(mirror + spread)).rgb + tex2D(Scene, saturate(mirror - spread)).rgb) * 0.22;
    float luminance = dot(reflected, float3(0.24, 0.63, 0.13));
    float3 skyTint = lerp(float3(0.81, 0.95, 1.0), float3(0.70, 0.87, 1.0), night);
    float3 sky = lerp(luminance * skyTint, reflected, 0.26);
    float depthFade = exp2(-surfaceDepth * 0.035) * (1.0 - smoothstep(58.0, 96.0, surfaceDepth));
    float shimmer = smoothstep(-0.46, 0.77, ripple);
    float trough = smoothstep(0.15, 0.89, -longRipple + (grain - 0.5) * 0.38);
    float face = smoothstep(-0.56, 0.62, stormSlope);
    float materialDepth = exp2(-surfaceDepth * lerp(0.0024, 0.0067, night));
    float material = water * layered * materialDepth;
    float shadow = water * depthFade * (lerp(0.06, 0.10 + face * 0.20, storm) + 0.095 * trough);
    float sheen = 0.0;
    float grains = 0.0;
    if (layered > 0.0)
    {
        float3 transmission;
        float3 surface = ShadeSurface(sea, plane, surfaceDepth, storm, projected, textureGrain, transmission, sheen, grains);
        // The background already applied part of this affine lighting transform.
        // Solve for the remaining fraction instead of darkening the overlap twice.
        float behind = BackCoverage(surfaceDepth) * profile.b * (1.0 - uSeaProfile.w);
        float3 remaining = (1.0 - behind) / lerp(1.0, transmission, behind);
        sea = lerp(sea, surface, material * remaining);
    }
    sea *= 1.0 - shadow * (1.0 - layered);
    float fresnel = water * depthFade * mirrorFade *
        lerp(0.23 + 0.19 * shimmer, 0.12 + 0.14 * (1.0 - face) + 0.08 * shimmer, storm);
    float rain = storm * lerp(0.56, 1.0, uRain.y);
    fresnel *= 1.0 - rain * (0.16 + 0.12 * rippleGrowth);
    float nightReflect = lerp(1.0, 0.61 + 0.24 * exp2(-surfaceDepth * 0.12), night);
    float3 reflectedSky = sky * lerp(float3(1.0, 1.0, 1.0), float3(1.10, 0.91, 0.75), uSeaLight.y * 0.49);
    float reflectedLight = fresnel * (1.0 - layered) +
        material * (0.062 + 0.29 * sheen) * mirrorFade * (1.0 - rain * 0.30) * smoothstep(0.0, 12.0, surfaceDepth);
    sea = lerp(sea, reflectedSky, reflectedLight * nightReflect);

    float crestSheen = smoothstep(0.22, 0.84, longRipple);
    float glint = smoothstep(0.35, 0.94, fineRipple) * smoothstep(0.30, 0.75, 0.56 * grain + 0.44 * rippleNoise);
    float sunGlint = 0.058 * (1.0 - night * 0.77) + luminance * 0.04 * mirrorFade;
    sea += float3(0.75, 0.88, 0.94) * (water * depthFade * crestSheen * glint * sunGlint * lerp(1.0, 0.52, storm) * (1.0 - layered));
    float foamReach = exp2(-surfaceDepth * 0.105) * smoothstep(0.5, 2.8, surfaceDepth);
    sea += float3(0.70, 0.81, 0.82) * material *
        (profile.a * foamReach * projected.z * grains) * lerp(0.39, 0.20, night);
    float lightSlope = lerp(fineRipple * 0.36 + stormSlope * storm * 0.67, projected.y, layered);
    float3 moon = MoonOnWater(worldX, surfaceDepth, lightSlope, fineRipple, textureGrain,
        storm, rain, uSeaProfile.z > 0.0 && uSeaProfile.w == 0.0);
    float3 lantern = LanternOnWater(worldX, lift, surfaceDepth, lightSlope,
        lerp(glint * 0.62 + grain * 0.38, grains, layered), storm);
    float uncovered = 1.0 - BackCoverage(surfaceDepth) * profile.b * (1.0 - uSeaProfile.w);
    sea += (1.0 - sea) * saturate((moon + lantern) * water * uncovered);

    if (rain > 0.01)
    {
        // Rain breaks the reflected light into short patches that compress at the far edge.
        float2 rainUV = float2(worldX / 86.0 + perspective * 0.052, perspective * 0.26) + uSurfaceFlow.xy;
        rainUV += (float2(rippleNoise, grain) - 0.5) * float2(0.12, 0.23);
        float flecks = tex2D(FlowNoise, rainUV).a;
        float light = smoothstep(0.44, 0.82, flecks * 0.78 + grain * 0.22) - 0.24;
        float scatter = rain * water * smoothstep(0.0, 4.0, surfaceDepth) *
            (1.0 - smoothstep(23.0, 93.0, surfaceDepth));
        sea += float3(0.73, 0.84, 0.91) * (light * scatter * (0.066 - night * 0.035 + uConditions.y * 0.024));
    }

    // The compressed leading edge carries most of the white water.
    float aeration = (lip + 0.29 * collapse) * saturate(cut / 12.0);
    float foam = aeration * smoothstep(0.20, 0.81, rippleNoise) * 0.82 * exp2(-surfaceDepth * 0.27);
    float foamLight = 0.24 - night * 0.13 + uConditions.y * 0.08;
    sea += float3(0.72, 0.85, 0.88) * (foam * storm * water * foamLight);
    float coverage = uSeaProfile.w > 0.0 ? layered : uConditions.z;
    return float4(lerp(scene.rgb, sea, coverage), scene.a);
}

technique OlympusSeaReflection
{
    pass ReflectionPass { PixelShader = compile ps_3_0 ReflectSea(); }
}

float4 FarSea(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = uFarWaterWorld.xy + uv * uFarWaterWorld.zw;
    float u = (p.x - uSeaProfile.x) * uSeaProfile.y + 0.5 * uSeaProfile.z;
    float4 profile = tex2D(FarWaterMask, float2(u, 0.5));
    float maxLift = dot(uWaveHeight, float3(1.0, 1.0, 1.0));
    float lift = profile.r * maxLift;
    float slope = ddx(lift) * uReflection.y;
    float depth = p.y + lift;
    float horizon = p.y + uSeaView.y;
    if (profile.b <= 0.0 || depth > 18.0 || horizon < -6.0)
        return 0.0;

    float3 plane = SeaPlane(p.x, depth, lift);
    float4 grain = SurfaceGrain(FarWaterNoise, plane.xy);
    float4 wave = ProjectedSurface(plane, depth, profile.g, grain, slope);
    float sheen, grains;
    float3 transmission;
    float3 water = ShadeSurface(uSurfaceColor, plane, depth, profile.g, wave, grain, transmission, sheen, grains);

    // Resolve individual crests only while their projected width covers several pixels.
    float storm = profile.g;
    float night = uReflection.z;
    float3 air = lerp(lerp(float3(0.43, 0.63, 0.82), float3(0.36, 0.46, 0.56), storm),
        float3(0.11, 0.165, 0.24) * (0.66 + uMoonlight * 0.34), night);
    air += uConditions.y * storm * 0.12;
    float range = saturate(horizon / uSeaView.y);
    float grazing = 1.0 - smoothstep(0.0, 0.91, range);
    float haze = (1.0 - range) * (1.0 - range) * 0.87 + 0.09 * grazing;
    // Distant glints collect in wind streaks. Only low frequencies survive at the horizon.
    float streak = (grain.x - 0.5) * 0.16 + (grain.z - 0.5) * 0.095;
    air *= 0.79 + 0.21 * exp2(-range * 8.0) + streak * smoothstep(0.02, 0.37, range);
    water = lerp(water, air, haze);
    float rain = storm * lerp(0.56, 1.0, uRain.y);
    float3 moon = MoonOnWater(p.x, depth, wave.y, wave.x, grain, storm, rain, true);
    float3 lantern = LanternOnWater(p.x, lift, depth, wave.y, grains, storm);
    water += (1.0 - water) * saturate(moon + lantern);
    float edge = horizon + sin(p.x * 0.047 + uWavePhase.y) * (0.35 + storm * 0.55);
    float alpha = profile.b * smoothstep(-4.0, 4.0 + storm * 5.0, edge) * BackCoverage(depth);
    return float4(water * alpha, alpha);
}

technique OlympusFarSea
{
    pass BehindHullPass { PixelShader = compile ps_3_0 FarSea(); }
}

// Orthographic extinction and single scattering through a rotating water-vapor column.
texture uNoise;
sampler VolumeSampler : register(s1) = sampler_state
{
    Texture = <uNoise>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uSurfaceProfile;
sampler SurfaceSampler : register(s2) = sampler_state
{
    Texture = <uSurfaceProfile>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

#include "OlympusLanternLight.fxh"

float4 uBoatFogArea; // world XY relative to the sea datum, width, height
float4 uFlow;      // seconds, rotation sign, condensation, sample count
float4 uShape;     // lower tip, upper tip, haze, large spout
float4 uWeather;   // breakup, proximity, column height / cloud layer, cloud opacity
float2 uCloudJoin; // height inside the cloud belly and feather width, normalized to column height
float4 uLightning; // bolt position, flash energy, bolt shape, bolt width in cloud UVs
float4 uWaterline; // maximum wave lift, projected offshore depth, offshore height, inverse sample count
float4 uBreakers;  // bounds above and below foot, spray rise, intensity
float3 uAmbient;
float4 uScatter;   // tint, horizontal light direction
float2 uAtmosphere; // distance haze, opacity of this column pass

float VolumeNoise(float3 p)
{
    // R and G hold two neighboring depth planes. The border wraps XY under bilinear filtering.
    float3 q = frac(p / 32.0) * 32.0;
    float slice = floor(q.z);
    float2 tile = float2(fmod(slice, 8.0), floor(slice / 8.0));
    float2 uv = (tile * 34.0 + q.xy + 1.5) / float2(272.0, 136.0);
    float2 planes = tex2Dlod(VolumeSampler, float4(uv, 0.0, 0.0)).rg;
    return lerp(planes.x, planes.y, frac(q.z));
}

float2 Rotate(float2 v, float s, float c)
{
    return float2(c * v.x - s * v.y, s * v.x + c * v.y);
}

float4 SurfaceAt(float u)
{
    float at = lerp(0.5 * uWaterline.w, 1.0 - 0.5 * uWaterline.w, u);
    float4 surface = tex2Dlod(SurfaceSampler, float4(at, 0.5, 0.0, 0.0));
    surface.xw *= uWaterline.x;
    return surface;
}

float3 CloudShadow()
{
    return uAmbient * float3(0.84, 0.81, 0.77) + uScatter.rgb * 0.093;
}

float4 Waterspout(float2 uv : TEXCOORD0) : COLOR0
{
    float baseHeight = lerp(1.08, -0.14, uv.y);
    float h = baseHeight;
    float open = 1.0;
    float breaking = 0.0;
    if (baseHeight < 0.27)
    {
        float4 water = SurfaceAt(uv.x);
        float waveLift = water.w * water.z;
        h -= waveLift / uWeather.z * (1.0 - smoothstep(0.02, 0.27, baseHeight));
        open = water.z;
        breaking = water.y;
    }
    float x = uv.x * 2.0 - 1.0;
    float t = uFlow.x;
    float side = uFlow.y;
    float big = uShape.w;
    float aboveWater = max(h, 0.0);
    float breakup = uWeather.x;
    float near = uWeather.y;
    float distanceHaze = uAtmosphere.x;
    float bendMask = smoothstep(0.19, 0.66, aboveWater) * (1.0 - 0.44 * smoothstep(0.82, 1.06, aboveWater));
    float kink = bendMask * (0.17 * sin(aboveWater * 10.2 + t * 0.54) +
        0.066 * sin(aboveWater * 17.3 - t * 0.34));
    float broadBend = 0.059 * sin(aboveWater * 7.0 + t * 0.78) * sin(aboveWater * 2.7);
    float center = side * (aboveWater * lerp(0.21, 0.13, big) + lerp(kink, broadBend, big) +
        breakup * (0.25 + 0.38 * aboveWater) * aboveWater);
    float cloud = smoothstep(0.72, 1.08, h);
    float thin = 0.094 + 0.145 * pow(aboveWater, 2.1) + 0.305 * cloud;
    float wedge = 0.295 + 0.254 * smoothstep(0.025, 0.57, aboveWater) +
        0.220 * cloud + near * 0.119;
    float radius = lerp(thin, wedge, big);
    float curl = VolumeNoise(float3(13.7 + side, h * 9.6 - t * 0.50, t * 0.49 + 7.9));
    radius *= (0.84 + 0.30 * curl) * (1.0 - breakup * lerp(0.56, 0.31, big));

    float tip = smoothstep(uShape.x - 0.12, uShape.x + 0.14, h);
    float top = 1.0 - smoothstep(uShape.y - 0.10, uShape.y + 0.015, h);
    float inCloud = smoothstep(uCloudJoin.x - uCloudJoin.y, uCloudJoin.x + 0.025, h) *
        uWeather.w * step(0.001, uCloudJoin.y);
    float heightMask = tip * top * smoothstep(-0.04, 0.037, h) * uFlow.z * (1.0 - inCloud);
    float sprayMask = smoothstep(-10.0, 4.0, h * uWeather.z) *
        (1.0 - smoothstep(0.009, lerp(0.123, 0.155, big), h)) * uShape.z * open;
    float intake = big * uShape.z * smoothstep(0.12, 0.76, uFlow.z) * open;
    intake *= smoothstep(-5.0, 27.0, h * uWeather.z) * (1.0 - smoothstep(0.22, 0.49, h));
    intake *= lerp(0.67 + 0.33 * breaking, 1.0, smoothstep(0.03, 0.16, h));

    if (breakup > 0.30)
    {
        float breach = VolumeNoise(float3(x * 5.1 + t * side * 0.22, h * 13.7 + x * 2.9, t * 0.19 + 17.2));
        heightMask *= 1.0 - smoothstep(0.30, 0.83, breakup) *
            (1.0 - smoothstep(0.31, 0.66, breach)) * 0.94;
    }

    float dx = x - center;
    float reach = radius * 1.43 * step(0.002, max(heightMask, intake));
    float sprayR = lerp(0.31, 0.46 + near * 0.20, big) + 0.07 * (1.0 - saturate(h * 8.0));
    float plumeDx = x - side * max(h, 0.0) * 0.28;
    float sprayReach = sprayR * step(0.002, sprayMask);
    float zBody = sqrt(max(0.0, reach * reach - dx * dx));
    float zSpray = sqrt(max(0.0, sprayReach * sprayReach - plumeDx * plumeDx));
    float extent = max(zBody, zSpray);
    if (extent < 0.001)
        return 0.0;

    float spin = side * (t * lerp(3.1, 2.1, big) - h * lerp(4.0, 5.7, big));
    float s1, c1, s2, c2;
    sincos(spin, s1, c1);
    sincos(spin * 1.44 - h * 0.83, s2, c2);
    // A turning shell of water climbs the outside of the funnel. The ray march puts it in front of
    // the vapor on the near side and behind it on the far side of each turn.
    float coilAngle = side * (t * 3.02 - h * 23.2 + 0.29 * sin(h * 31.2 - t * 0.85));
    float coilSin, coilCos;
    sincos(coilAngle, coilSin, coilCos);
    float coilRadius = lerp(1.20, 0.97, smoothstep(0.008, 0.20, h));
    float stepSize = (2.0 * extent) / uFlow.w;
    float z = -extent + stepSize * 0.5;
    float transmittance = 1.0;
    float3 outLight = 0.0;
    float3 lamp = BoatLanternScatter(uBoatFogArea.xy + uv * uBoatFogArea.zw, 26.0 + distanceHaze * 290.0);

    [loop]
    for (int i = 0; i < (int)uFlow.w; i++)
    {
        float2 p = float2(dx, z);
        float2 advection = Rotate(p, s1, c1);
        float2 eddies = Rotate(p, s2, c2);
        float angularScale = lerp(15.2, 8.8, big);
        float broad = VolumeNoise(float3(advection.x * angularScale + 2.7, h * 14.3 - t * 2.08,
            advection.y * angularScale + 16.2));
        float detail = VolumeNoise(float3(eddies.x * angularScale * 2.49 + 8.1, h * 31.1 - t * 4.37,
            eddies.y * angularScale * 2.49 + 7.6));
        float turbulent = lerp(broad * 0.66 + detail * 0.34, broad, distanceHaze * 0.62);
        float radial = length(p) / max(0.035, radius);
        float edge = 1.0 - smoothstep(lerp(0.49, 0.33, distanceHaze), 1.17,
            radial + (turbulent - 0.54) * 0.99);
        float filament = smoothstep(0.26, 0.78, turbulent);
        float torn = 1.0 - breakup * (1.0 - smoothstep(0.37 + breakup * 0.18, 0.72, turbulent + cloud * 0.09));
        float core = heightMask * edge * (0.13 + 1.20 * filament) * torn *
            (0.78 + 0.22 * smoothstep(0.05, 0.72, radial));

        float plumeRadius = length(float2(plumeDx, z)) / sprayR;
        float expanding = (1.0 - smoothstep(0.19, 0.94, plumeRadius + (detail - 0.53) * 0.39));
        float spray = sprayMask * expanding * smoothstep(0.18, 0.88, broad + detail * 0.25) * 0.66;
        float coil = 0.0;
        if (intake > 0.002)
        {
            float2 wrapped = Rotate(p, coilSin, coilCos) / max(radius * radial, 0.001);
            float mainRibbon = smoothstep(0.74, 0.984, wrapped.x);
            float trailingRibbon = smoothstep(0.79, 0.994, dot(wrapped, float2(-0.64, 0.768))) * 0.67;
            float rimWidth = lerp(0.29, 0.20, smoothstep(0.04, 0.30, h));
            float shell = 1.0 - smoothstep(0.036, rimWidth,
                abs(radial - coilRadius + (turbulent - 0.5) * 0.24));
            coil = intake * shell * max(mainRibbon, trailingRibbon) * smoothstep(0.17, 0.79, turbulent) * 18.2;
        }
        float fogDensity = core * lerp(15.8, 9.75 + near * 3.25, big) + spray * 9.5;
        float extinction = (fogDensity + coil) * stepSize;
        float absorb = 1.0 - exp(-extinction);
        // Approximate the light path from this sample to the windward upper shoulder.
        float normalizedDepth = z / radius;
        float lightDistance = max(0.0, sqrt(saturate(1.0 - normalizedDepth * normalizedDepth)) -
            (dx / radius) * uScatter.a);
        float shadow = exp(-lightDistance * (0.60 + 1.94 * broad) * (1.0 + 0.43 * cloud));
        float rim = smoothstep(0.43, 1.02, radial) * (0.17 + 0.83 * detail);
        float3 light = uAmbient + uScatter.rgb * (0.05 + 0.61 * shadow + 0.29 * rim);
        light *= (1.0 - 0.36 * cloud) * (1.0 - 0.12 * near * big);
        light += uScatter.rgb * 0.24 * saturate(spray / (core + 0.12));
        float3 waterLight = uAmbient * 0.75 + uScatter.rgb * float3(0.94, 1.10, 1.17) * (0.55 + 0.64 * detail);
        light = lerp(light, waterLight, coil / (fogDensity + coil + 0.001));
        light = lerp(light, uAmbient * (0.86 + 0.16 * shadow), distanceHaze * 0.77);
        light = lerp(light, CloudShadow(), inCloud * 0.75);
        light += float3(0.18, 0.26, 0.42) * uLightning.y * smoothstep(0.14, 0.98, h) *
            lerp(1.0, 0.50, distanceHaze);
        light += lamp * (0.70 + 0.40 * rim) * lerp(0.82, 0.49, saturate(abs(z) / extent));
        outLight += transmittance * absorb * light;
        transmittance *= 1.0 - absorb;
        z += stepSize;
        if (transmittance < 0.018) break;
    }

    float edgeFade = smoothstep(0.0, 0.035, uv.x) * (1.0 - smoothstep(0.965, 1.0, uv.x));
    // Sea spray is spread into a thin layer at eye level.
    float seaLayer = 1.0 - smoothstep(28.0, 133.0, h * uWeather.z);
    float passage = 1.0 - 0.46 * seaLayer * smoothstep(0.18, 0.84, near);
    float aerialPerspective = 1.0 - distanceHaze * lerp(0.52, 0.21, smoothstep(0.0, 0.48, h));
    return float4(outLight, 1.0 - transmittance) * (edgeFade * passage * aerialPerspective * uAtmosphere.y);
}

float4 Breakers(float2 uv : TEXCOORD0) : COLOR0
{
    float4 wave = SurfaceAt(uv.x);
    float depth = uWaterline.y;
    float baseY = lerp(-uBreakers.x, uBreakers.y, uv.y);
    float y = (baseY + wave.w) / uBreakers.z;
    float x = uv.x * 2.0 - 1.0;
    float t = uFlow.x;
    float wind = uFlow.y;
    float big = uShape.w;
    // The visible part of an offshore footprint sits behind the foreground swell.
    float foreground = baseY - uWaterline.z + wave.x;
    float open = wave.z * (1.0 - smoothstep(0.0, 1.5, depth * max(0.0, foreground)));
    float width = lerp(0.61, 0.88, big) * lerp(0.67, 1.0, uBreakers.w);
    float river = (x - wind * (0.055 + 0.15 * saturate(-y))) / width;
    float across = abs(river);
    float edge = (1.0 - smoothstep(0.48, 1.0, across)) * (1.0 - smoothstep(0.94, 1.0, abs(x)));
    if (open * edge < 0.001 || abs(y) > 1.0) return 0.0;

    float load = saturate(0.26 + 0.67 * wave.y + 0.49 * wave.x / uWaterline.x);
    float n = VolumeNoise(float3(river * 8.8 - t * wind * 1.50, y * 10.4 + t * 1.25, 4.2));
    float fine = VolumeNoise(float3(river * 37.3 - t * wind * 4.2, y * 34.4 + t * 4.55, 18.6));
    float whorl = VolumeNoise(float3(river * 5.1 - wind * y * 4.0, y * 4.8 + t * 1.47, t * 0.75 + 23.7));

    // An advancing sheet of dark water rolls over into torn streaks of foam.
    float reach = length(float2(river, (y - 0.022) * 1.35));
    float front = frac(reach * 3.65 - t * lerp(1.84, 1.28, big) + (n - 0.5) * 0.54);
    float lip = smoothstep(0.02, 0.15, front) * (1.0 - smoothstep(0.18, 0.48, front));
    float crestHeight = (0.08 + 0.40 * whorl * load) * (1.0 - 0.72 * across);
    crestHeight *= lerp(0.38, 1.0, lip) * lerp(0.56, 1.21, big);
    float sheet = smoothstep(-crestHeight - 0.035, -crestHeight + 0.042, y) * (1.0 - smoothstep(0.06, 0.73, y));
    float surge = edge * sheet * (0.36 + 0.64 * whorl);
    float torn = smoothstep(0.28, 0.70, n * 0.57 + fine * 0.43);
    float cap = 1.0 - smoothstep(0.027, 0.16, abs(y + crestHeight));
    float foam = edge * cap * torn * (0.37 + 1.02 * lip) * (0.69 + 0.31 * load);
    float wake = surge * smoothstep(0.40, 0.77, n * 0.41 + fine * 0.59) * (0.25 + 0.75 * lip);

    // The inner edge of the breaking sheet feeds gust-driven fans and rising spindrift.
    float lift = max(0.0, -y);
    float root = 1.0 - smoothstep(0.20, 0.93, across + lift * 0.37);
    float sprayHeight = (0.18 + 0.78 * whorl * load) * root * lerp(0.76, 1.15, big);
    float air = (1.0 - smoothstep(0.04, sprayHeight + 0.09, lift)) *
        (1.0 - smoothstep(-0.05, 0.15, y)) * (1.0 - smoothstep(0.81, 1.0, lift));
    float spray = air * root * smoothstep(0.30, 0.79, n * 0.49 + fine * 0.51);
    float drops = air * edge * smoothstep(0.68, 0.94, fine) * smoothstep(0.31, 0.64, n);

    float dark = surge * (0.54 + 0.29 * lip);
    float white = saturate(foam + 0.84 * wake + 0.59 * spray + 0.68 * drops);
    float fade = open * uBreakers.w;
    float3 waterColor = uAmbient * float3(0.27, 0.40, 0.49) + uScatter.rgb * (0.09 + 0.20 * n);
    float3 foamColor = uAmbient * 0.78 + uScatter.rgb * (0.91 + 0.49 * fine) +
        float3(0.23, 0.30, 0.44) * uLightning.y * 0.42;
    foamColor += BoatLanternScatter(uBoatFogArea.xy + uv * uBoatFogArea.zw, 14.0 + depth * 290.0) * 0.82;
    float under = dark * (1.0 - white);
    return float4(foamColor * white + waterColor * under, white + under) * fade;
}

float4 CloudVolume(float3 center, float envelope, float interior, float bulk)
{
    if (envelope < 0.003) return 0.0;

    int samples = (int)clamp(floor(uFlow.w * 0.27 + 0.5), 2.0, 6.0);
    float radius = (0.37 + 1.11 * sqrt(envelope)) * lerp(0.73, 1.30, bulk);
    float stride = 2.0 * radius / samples;
    float3 p = center + float3(0.0, 0.0, 0.5 * stride - radius);
    float3 sunward = float3(uScatter.a * 0.72, -0.64, -0.43);
    float3 fill = CloudShadow() * lerp(1.0, 0.84, bulk);
    float3 directLight = uScatter.rgb * float3(1.08, 1.04, 1.0);
    float transmission = 1.0;
    float3 light = 0.0;

    [loop]
    for (int i = 0; i < samples; i++)
    {
        float broad = VolumeNoise(p);
        float detail = VolumeNoise(p * float3(1.87, 2.14, 1.33) + float3(9.2, 2.1, 4.2));
        float billow = smoothstep(0.24, 0.74, broad * 0.73 + detail * 0.27);
        float depth = (i + 0.5) / samples;
        float chord = 1.0 - smoothstep(0.49, 1.0, abs(depth * 2.0 - 1.0));
        float extinction = (0.33 + 1.64 * billow) * chord * envelope * stride;
        float absorbed = 1.0 - exp(-extinction);

        float blocker = VolumeNoise(p + sunward);
        float lightDepth = (0.27 + 1.46 * smoothstep(0.21, 0.78, blocker) + 0.23 * billow) *
            lerp(0.54, 1.04, depth) * lerp(0.38, 1.0, interior * envelope) * lerp(0.71, 1.25, bulk);
        // A second, shallower extinction curve approximates light scattered inside the cloud.
        float towardSun = smoothstep(-0.20, 0.28, broad - blocker);
        float illumination = (0.66 * exp(-2.1 * lightDepth) + 0.38 * exp(-0.70 * lightDepth)) *
            lerp(0.86, 1.16, towardSun);
        light += transmission * absorbed * (fill + directLight * illumination);
        transmission *= 1.0 - absorbed;
        p.z += stride;
        if (transmission < 0.023) break;
    }

    return float4(light, 1.0 - transmission);
}

float4 CloudWall(float2 uv : TEXCOORD0) : COLOR0
{
    float y = uv.y;
    float x = (uv.x - 0.5) * 2.0;
    float t = uFlow.x;
    float layer = uWeather.z;
    float wind = t * uFlow.y * lerp(1.0, 0.54, uAtmosphere.x);
    float proximity = smoothstep(0.06, 0.91, uWeather.y);
    float span = lerp(12.4, 39.0, proximity) * lerp(1.0, 0.82, layer);
    float3 p = float3((uv.x - 0.5) * span + 6.2 - wind * lerp(0.34, 0.16, layer),
        y * 6.6 + 3.7, 14.9 + layer * 6.3 + t * 0.13);
    float swell = VolumeNoise(float3(p.x * 0.35 + 11.2, layer * 5.6 + 2.8, p.z));
    float3 curl = p + float3((y - 0.5) * uFlow.y * 1.7, (swell - 0.5) * 2.4, 0.0);
    float broad = VolumeNoise(curl);
    float billow = VolumeNoise(curl * float3(1.84, 2.12, 1.19) + float3(9.2, 2.1, 4.2));
    float scud = VolumeNoise(float3(p.x * 3.1 - wind * 0.32, y * 8.7 + broad * 1.4, p.z + 11.2));

    float density = broad * 0.66 + billow * 0.34;
    float crown = 0.095 + 0.22 * x * x + 0.26 * (swell - 0.5) + 0.19 * (density - 0.5);
    float throat = 1.0 - smoothstep(0.06, 0.33, abs(x + 0.08 * uFlow.y));
    float base = 0.89 - 0.25 * pow(abs(x), 1.42) + 0.19 * (swell - 0.5) + 0.22 * (density - 0.5) +
        0.047 * throat * (1.0 - layer);
    float side = 1.0 - smoothstep(0.54, 0.99, abs(x) + (swell - 0.5) * 0.18);
    float body = smoothstep(crown - 0.07, crown + 0.10, y) *
        (1.0 - smoothstep(base - 0.10, base + 0.045, y));
    float tatters = smoothstep(base - 0.16, base + 0.01, y) *
        (1.0 - smoothstep(base + 0.03, base + 0.17, y)) * smoothstep(0.38, 0.74, scud);
    float border = smoothstep(0.0, 0.055, y) * (1.0 - smoothstep(0.93, 1.0, y)) *
        (1.0 - smoothstep(0.97, 1.0, abs(x)));
    float envelope = body * side;
    float opaqueCore = smoothstep(0.56, 0.79, envelope);
    float interior = smoothstep(crown + 0.08, base - 0.07, y);
    float3 fill = CloudShadow();

    // The distant anvil uses a lit density sheet. The leading wall integrates depth and self-shadowing.
    float3 cloudColor;
    float thickness;
    if (layer > 0.5)
    {
        float relief = saturate(0.5 + (broad - VolumeNoise(curl + float3(uScatter.a * 0.72, -0.64, -0.43))) * 1.7);
        cloudColor = fill + uScatter.rgb * (0.24 + 0.32 * relief + (1.0 - interior) * 0.13);
        thickness = 1.0 - exp(-envelope * (0.78 + 1.24 * density));
    }
    else
    {
        float bulk = smoothstep(0.27, 0.73, density);
        float4 volume = CloudVolume(curl, envelope, interior, bulk);
        cloudColor = volume.rgb / max(0.001, volume.a);
        thickness = volume.a;
        cloudColor = lerp(cloudColor, fill + uScatter.rgb * 0.15,
            throat * interior * smoothstep(0.46, 0.78, density) * 0.41);
    }

    float cloudAlpha = lerp(thickness, 1.0, opaqueCore) * border;
    float fringe = (1.0 - exp(-tatters * 0.76)) * side * border * (1.0 - cloudAlpha);
    float3 mist = fill + uScatter.rgb * (0.21 + 0.23 * scud);
    float alpha = cloudAlpha + fringe;
    float3 light = cloudColor * cloudAlpha + mist * fringe;

    float bolt = 0.0;
    if (uLightning.y > 0.003)
    {
        float seed = uLightning.z * 6.2832;
        float progress = saturate((y - 0.19) / 0.62);
        float zigzag = abs(frac(progress * 6.3 + uLightning.z) - 0.5) - 0.25;
        float trunk = uLightning.x + (progress - 0.37) * 0.115 +
            0.022 * sin(progress * 18.0 + seed) + 0.026 * zigzag;
        float2 halo = float2((uv.x - trunk) * 7.4, (y - 0.51) * 2.15);
        float scatter = exp(-dot(halo, halo) * 1.4) * (0.39 + 0.83 * billow);
        light += float3(0.40, 0.53, 0.84) * scatter * uLightning.y * (uLightning.w > 0.0 ? 1.0 : 0.39) * alpha;
        if (uLightning.w > 0.0)
        {
            float fork = trunk - max(0.0, progress - 0.46) * 0.22 + 0.007 * sin(progress * 34.0);
            float width = uLightning.w;
            float core = 1.0 - smoothstep(width * 0.80, width * 2.55, abs(uv.x - trunk));
            float branch = (1.0 - smoothstep(width * 0.40, width * 1.6, abs(uv.x - fork))) *
                smoothstep(0.45, 0.5, progress) * (1.0 - smoothstep(0.76, 0.94, progress));
            float lengthMask = smoothstep(0.05, 0.20, progress) * (1.0 - smoothstep(0.82, 1.0, progress));
            float cloudCover = lerp(1.0, 0.44, smoothstep(0.48, 0.83, billow));
            bolt = (core + branch * 0.66) * lengthMask * uLightning.y * side * uWeather.w * cloudCover;
        }
    }

    return float4(light * uWeather.w + float3(0.67, 0.80, 1.0) * bolt * 0.87,
        saturate(alpha * uWeather.w + bolt * 0.38));
}

technique CloudCeiling
{
    pass Wall { PixelShader = compile ps_3_0 CloudWall(); }
}
technique Column
{
    pass Fog { PixelShader = compile ps_3_0 Waterspout(); }
}

technique BreakingWater
{
    pass Whitewater { PixelShader = compile ps_3_0 Breakers(); }
}

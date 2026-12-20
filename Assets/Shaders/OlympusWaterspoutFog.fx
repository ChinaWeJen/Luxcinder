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

#include "OlympusSeaSurfaceLighting.fxh"

float4 uBoatFogArea; // world XY relative to the sea datum, width, height
float4 uFlow;      // seconds, rotation sign, condensation, sample count
float4 uShape;     // lower tip, upper tip, haze, large spout
float4 uWeather;   // breakup, proximity, column height, cloud opacity
float2 uCloudJoin; // height inside the cloud belly and feather width, normalized to column height
float4 uLightning; // flash energy in Y
float4 uWaterline; // maximum wave lift, projected offshore depth, offshore height, inverse sample count
float4 uBreakers;  // bounds above and below foot, spray rise, intensity
float3 uAmbient;
float4 uScatter;   // tint, horizontal light direction
float uDistanceHaze;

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

float3 VaporLight(float illumination)
{
    return uAmbient * 0.88 + uScatter.rgb * (0.08 + illumination);
}

static const float3 LightningTint = float3(0.42, 0.51, 0.68);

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
    float distanceHaze = uDistanceHaze;
    float bendMask = smoothstep(0.19, 0.66, aboveWater) * (1.0 - 0.44 * smoothstep(0.82, 1.06, aboveWater));
    float curlingBend = 0.11 * sin(aboveWater * 7.8 + t * 0.36) +
        0.032 * sin(aboveWater * 15.2 - t * 0.28);
    float broadBend = 0.083 * sin(aboveWater * 5.4 + t * 0.31);
    float swing = bendMask * lerp(curlingBend, broadBend, big) * lerp(0.76, 1.24, near);
    float center = side * (aboveWater * lerp(0.21, 0.13, big) + swing +
        breakup * (0.25 + 0.38 * aboveWater) * aboveWater);
    float cloud = smoothstep(0.72, 1.08, h);
    float cloudShoulder = smoothstep(uCloudJoin.x - uCloudJoin.y * 1.35, uCloudJoin.x, h) * uWeather.w;
    float thin = 0.094 + 0.145 * pow(aboveWater, 2.1) + 0.305 * cloud + 0.11 * cloudShoulder + near * 0.024;
    float wedge = 0.295 + 0.254 * smoothstep(0.025, 0.57, aboveWater) +
        0.220 * cloud + near * 0.119;
    float radius = lerp(thin, wedge, big);
    float curl = VolumeNoise(float3(13.7 + side, h * 9.6 - t * 0.50, t * 0.49 + 7.9));
    radius *= (0.91 + 0.16 * curl) * (1.0 - breakup * lerp(0.56, 0.31, big));

    float tip = smoothstep(uShape.x - 0.12, uShape.x + 0.14, h);
    float top = 1.0 - smoothstep(uShape.y - 0.10, uShape.y + 0.015, h);
    float inCloud = smoothstep(uCloudJoin.x - uCloudJoin.y * 0.45, uCloudJoin.x + uCloudJoin.y * 0.40, h) *
        uWeather.w;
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
    float3 lamp = SeaLightScatter(uBoatFogArea.xy + uv * uBoatFogArea.zw, 26.0 + distanceHaze * 290.0);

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
        float edge = 1.0 - smoothstep(lerp(0.40, 0.30, distanceHaze), 1.21,
            radial + (turbulent - 0.54) * 0.76);
        float filament = smoothstep(0.26, 0.78, turbulent);
        float torn = 1.0 - breakup * (1.0 - smoothstep(0.37 + breakup * 0.18, 0.72, turbulent + cloud * 0.09));
        float core = heightMask * edge * (0.13 + 1.20 * filament) * torn *
            (0.91 + 0.09 * smoothstep(0.05, 0.72, radial));

        float plumeRadius = length(float2(plumeDx, z)) / sprayR;
        float expanding = (1.0 - smoothstep(0.19, 0.94, plumeRadius + (detail - 0.53) * 0.39));
        float spray = sprayMask * expanding * smoothstep(0.18, 0.88, broad + detail * 0.25) * 0.66;
        float coil = 0.0;
        if (intake > 0.002)
        {
            float2 wrapped = Rotate(p, coilSin, coilCos) / max(radius * radial, 0.001);
            float mainRibbon = smoothstep(0.67, 0.984, wrapped.x);
            float trailingRibbon = smoothstep(0.74, 0.994, dot(wrapped, float2(-0.64, 0.768))) * 0.57;
            float rimWidth = lerp(0.29, 0.20, smoothstep(0.04, 0.30, h));
            float shell = 1.0 - smoothstep(0.036, rimWidth,
                abs(radial - coilRadius + (turbulent - 0.5) * 0.24));
            coil = intake * shell * max(mainRibbon, trailingRibbon) * smoothstep(0.28, 0.81, turbulent) * 16.0;
        }
        float fogDensity = core * lerp(15.8 + near * 1.8, 10.75 + near * 4.5, big) + spray * 9.5;
        float extinction = (fogDensity + coil) * stepSize;
        float absorb = 1.0 - exp(-extinction);
        // Approximate the light path from this sample to the windward upper shoulder.
        float normalizedDepth = z / radius;
        float lightDistance = max(0.0, sqrt(saturate(1.0 - normalizedDepth * normalizedDepth)) -
            (dx / radius) * uScatter.a);
        float shadow = exp(-lightDistance * (0.60 + 1.94 * broad) * (1.0 + 0.43 * cloud));
        float rim = smoothstep(0.43, 1.02, radial) * (0.17 + 0.83 * detail);
        float bodyLight = (0.04 + 0.54 * shadow + 0.19 * rim) * (1.0 - 0.12 * near * big);
        float shoulderLight = 0.11 + 0.31 * shadow + 0.10 * rim;
        float illumination = lerp(bodyLight, shoulderLight, cloudShoulder);
        illumination += 0.18 * saturate(spray / (core + 0.12));
        illumination = lerp(illumination, 0.30 + 0.48 * detail, 0.82 * coil / (fogDensity + coil + 0.001));
        float3 light = VaporLight(lerp(illumination, 0.08 + 0.14 * shadow, distanceHaze * 0.66));
        light += LightningTint * (0.56 * uLightning.y * smoothstep(0.14, 0.98, h) *
            lerp(1.0, 0.50, distanceHaze));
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
    float aerialPerspective = 1.0 - distanceHaze * lerp(0.34, 0.22, smoothstep(0.0, 0.48, h));
    float opacity = 1.0 - transmittance;
    outLight = lerp(outLight, VaporLight(0.0) * opacity, distanceHaze * 0.46);
    return float4(outLight, opacity) * (edgeFade * passage * aerialPerspective);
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
    float width = lerp(0.68, 0.96, big) * lerp(0.86, 1.0, uBreakers.w);
    float river = (x - wind * (0.055 + 0.15 * saturate(-y))) / width;
    float across = abs(river);
    float edge = (1.0 - smoothstep(0.48, 1.0, across)) * (1.0 - smoothstep(0.94, 1.0, abs(x)));
    if (open * edge < 0.001 || abs(y) > 1.0) return 0.0;

    float load = saturate(0.37 + 0.58 * wave.y + 0.42 * wave.x / uWaterline.x);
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
    float cap = 1.0 - smoothstep(0.027, lerp(0.16, 0.23, depth), abs(y + crestHeight));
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

    // Broad rings survive the projection at the horizon, where individual droplets are unresolved.
    float ringRadius = length(float2(river, (y - 0.085) * lerp(2.5, 4.6, depth)));
    float frontPhase = frac(ringRadius * 2.25 - t * 0.88 + (whorl - 0.5) * 0.14);
    float ripple = smoothstep(0.08, 0.25, frontPhase) * (1.0 - smoothstep(0.29, 0.56, frontPhase));
    float brokenArc = lerp(0.24 + 0.76 * smoothstep(0.32, 0.72, 0.66 * whorl + 0.34 * n), 0.92, depth);
    float ring = ripple * edge * brokenArc * smoothstep(0.17, 0.30, ringRadius) *
        (1.0 - smoothstep(0.65, 0.98, ringRadius)) * (0.18 + 0.36 * n);
    float dark = surge * (0.54 + 0.29 * lip) + ring * 0.23;
    float white = saturate(foam + 0.84 * wake + 0.59 * spray + 0.68 * drops * (1.0 - depth) + ring);
    float fade = open * uBreakers.w;
    float3 waterColor = uAmbient * float3(0.27, 0.40, 0.49) + uScatter.rgb * (0.09 + 0.20 * n);
    float3 foamColor = uAmbient * 0.78 + uScatter.rgb * lerp(0.91 + 0.49 * fine, 1.37, depth) +
        float3(0.23, 0.30, 0.44) * uLightning.y * 0.42;
    foamColor += SeaLightScatter(uBoatFogArea.xy + uv * uBoatFogArea.zw, 14.0 + depth * 290.0) * 0.82;
    float under = dark * (1.0 - white);
    return float4(foamColor * white + waterColor * under, white + under) * fade;
}

technique Column
{
    pass Fog { PixelShader = compile ps_3_0 Waterspout(); }
}

technique BreakingWater
{
    pass Whitewater { PixelShader = compile ps_3_0 Breakers(); }
}

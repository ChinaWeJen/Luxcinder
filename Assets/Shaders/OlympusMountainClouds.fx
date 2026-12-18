#include "WindowMist.fxh"

// Screen UV to world position. uViewY.w is the ratio of range width to height.
float4 uViewX;
float4 uViewY;
// x: layer opacity, y: profile half texel, z: elevation scale, w: overcast
float4 uCloud;
// xy: altitude limits for the world-space layers
float2 uBand;
// x: signed wind travel, y: elapsed seconds, z: gust, w: horizontal light direction
float4 uWeather;
// xy: viewer in screen pixels, z: visibility radius, w: signed wind speed
float4 uSight;
float2 uViewport;
float3 uShadow;
float3 uLight;
// x: local profile offset, y: local profile span, z: scan origin above sea, w: mountain relief in tiles
float4 uTerrain;
float3 uScreenWindSeed;
// xyz: local blizzard intensity, integrated travel, signed wind speed
float3 uBlizzard;
// xy: glyph mask texel size, z: elapsed seconds, w: condensation (-1 to 0) or dispersal (0 to 1)
float4 uTitle;
float2 uTitleInkSize;
sampler TitleGlyph : register(s0);
texture uSurfaceProfile;
sampler SurfaceProfile : register(s1) = sampler_state
{
    Texture = <uSurfaceProfile>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uNoise;
sampler AirNoise : register(s2) = sampler_state
{
    Texture = <uNoise>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Wrap;
    AddressV = Wrap;
};

texture uTileSurface;
sampler TileSurface : register(s3) = sampler_state
{
    Texture = <uTileSurface>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float2 MountainPosition(float2 uv)
{
    float3 screen = float3(1.0, uv);
    return float2(dot(screen, uViewX.xyz), dot(screen, uViewY.xyz));
}

float4 MountainProfile(float x)
{
    float4 profile = tex2D(SurfaceProfile, float2(lerp(uCloud.y, 1.0 - uCloud.y, x), 0.5));
    return float4(profile.rgb * uCloud.z, profile.a);
}

float MountainEnvelope(float2 mountain)
{
    float edge = smoothstep(0.0, uViewX.w, min(mountain.x, 1.0 - mountain.x));
    return edge * smoothstep(uBand.x, uBand.x + 0.065, mountain.y) *
        (1.0 - smoothstep(uBand.y - 0.06, uBand.y, mountain.y));
}

float Noise(float2 p)
{
    return tex2D(AirNoise, p).r;
}

float2 AirPosition(float2 mountain)
{
    return float2(mountain.x * uViewY.w, mountain.y);
}

float2 ParallaxAir(float2 mountain, float parallax)
{
    float2 camera = MountainPosition(float2(0.5, 0.5)) - float2(0.5, 1.0);
    return AirPosition(mountain - camera * (1.0 - parallax));
}

float ScreenClearance(float2 uv)
{
    float2 offset = (uv * uViewport - uSight.xy) / uSight.z * float2(0.84, 1.10);
    return smoothstep(0.30, 1.88, length(offset));
}

float4 Over(float4 front, float4 back)
{
    return front + back * (1.0 - front.a);
}

float4 MountainBackground(float2 uv : TEXCOORD0) : COLOR0
{
    float2 mountain = MountainPosition(uv);
    float mask = MountainEnvelope(mountain) * uCloud.x;
    [branch]
    if (mask <= 0.001)
        return 0;

    float4 profile = MountainProfile(mountain.x);
    float2 p = ParallaxAir(mountain, 0.52);
    // Broad stacks cross the distant shoulders and leave open gaps near the summits.
    float broad = Noise(p * float2(0.58, 2.75) + float2(0.37 - uWeather.x * 0.009, 0.84));
    float2 flow = p * float2(1.58, 7.4) + float2(-uWeather.x * 0.023, (broad - 0.5) * 0.20);
    float rolls = Noise(flow);
    float folds = Noise(flow * float2(2.07, 2.29) + 0.71);
    float body = smoothstep(0.30, 0.76, rolls * 0.55 + broad * 0.27 + folds * 0.18);
    float belt = lerp(profile.x, profile.y, 0.51) + (broad - 0.5) * 0.14;
    float bank = 1.0 - smoothstep(0.022, 0.17, abs(mountain.y - belt + (rolls - 0.5) * 0.081));
    float drift = Noise(ParallaxAir(mountain, 0.34) * float2(0.87, 4.62) +
        float2(0.52 - uWeather.x * 0.010, broad * 0.31));
    float crown = profile.y - 0.105 + (broad - 0.52) * 0.14;
    float highCloud = smoothstep(0.35, 0.81, drift * 0.73 + folds * 0.27) *
        (1.0 - smoothstep(0.016, 0.10, abs(mountain.y - crown)));
    float sunward = Noise(flow + float2(uWeather.w * 0.038, 0.089)) - rolls;
    float scatter = saturate(0.41 + sunward * 1.52 + body * 0.37 - uCloud.w * 0.13);
    float3 tint = lerp(uShadow, uLight, scatter);
    float alpha = mask * bank * (0.044 + body * (0.56 + uCloud.w * 0.13));
    float higher = mask * highCloud * 0.49;
    float4 banks = Over(float4(tint * alpha, alpha), float4(lerp(uShadow, uLight, 0.73) * higher, higher));
    [branch]
    if (uBlizzard.x > 0.001)
    {
        float2 shelfUv = float2(p.x * 0.81 - uBlizzard.y * 0.022, p.y * 2.9 + broad * 0.34);
        float shelf = tex2Dlod(AirNoise, float4(shelfUv, 0, 0)).r;
        float core = smoothstep(0.26, 0.74, shelf * 0.57 + body * 0.43);
        float apron = 1.0 - smoothstep(0.012, 0.31, abs(mountain.y - crown + (shelf - 0.5) * 0.23));
        float stormCloud = mask * uBlizzard.x * apron * (0.24 + core * 0.60);
        float3 overcast = lerp(uShadow, uLight, 0.18 + core * 0.51);
        banks = Over(float4(overcast * stormCloud, stormCloud), banks);
    }
    return banks;
}

float TileHeight(float3 sample)
{
    // Red and green hold half-tile steps. Interpolation stays linear across byte boundaries.
    return dot(sample.rg, float2(32640.0, 127.5));
}

float4 MountainClouds(float2 uv : TEXCOORD0) : COLOR0
{
    float2 mountain = MountainPosition(uv);
    float mask = MountainEnvelope(mountain) * uCloud.x;
    [branch]
    if (mask <= 0.001)
        return 0;

    float column = uTerrain.x + mountain.x * uTerrain.y;
    float3 surface = tex2D(TileSurface, float2(column, 0.5)).rgb;
    float fogHeight = mountain.y * uTerrain.w - uTerrain.z + TileHeight(surface);
    [branch]
    float ceiling = 12.0 + uBlizzard.x * 13.0;
    if (fogHeight < -0.9 || fogHeight > ceiling || surface.b < 0.01)
        return 0;

    float2 p = AirPosition(mountain);
    float windReach = 8.0 * uSight.w / max(1.0, uTerrain.w * uViewY.w);
    float3 upwind = tex2D(TileSurface, float2(column - windReach * uTerrain.y, 0.5)).rgb;
    float lift = smoothstep(0.6, 5.5, TileHeight(upwind) - TileHeight(surface)) * upwind.b;
    float squall = uBlizzard.y;
    float swell = Noise(float2(p.x * 6.4 - uWeather.x * 0.23 - squall * 0.13, p.y * 19.4 + 0.164));
    float2 flow = float2(p.x * 10.5 - uWeather.x * 0.40 - squall * 0.24, p.y * 38.6 + (swell - 0.5) * 0.60);
    float ribbons = Noise(flow);
    float edges = Noise(flow * float2(1.59, 1.77) + float2(0.43, 0.27));
    float density = smoothstep(0.38, 0.79, ribbons * 0.58 + swell * 0.32 + edges * 0.10);
    float cleanRock = smoothstep(-0.85, 0.72, fogHeight);
    float pooled = (1.0 - smoothstep(1.0, 3.6 + swell * 3.5, fogHeight)) * density * 0.65;
    float trail = 2.9 + swell * (3.3 + uBlizzard.x * 5.8) + lift * (0.9 + uWeather.z * 2.4 + uBlizzard.x * 4.0);
    float lifted = (1.0 - smoothstep(0.16, 2.3 + lift, abs(fogHeight - trail))) *
        smoothstep(0.53, 0.88, swell * 0.59 + ribbons * 0.41) * (0.21 + lift * 0.27);
    float strength = smoothstep(0.35, 0.66, mountain.y);
    float spindrift = uBlizzard.x * (1.0 - smoothstep(2.0 + lift * 4.0, 12.0 + swell * 9.0, fogHeight)) *
        (0.20 + density * 0.52);
    float bank = 1.0 - (1.0 - saturate(pooled + lifted)) * (1.0 - spindrift);
    float fog = mask * surface.b * strength * cleanRock * bank *
        (1.0 - smoothstep(ceiling - 3.0, ceiling, fogHeight)) * lerp(0.67, 1.0, ScreenClearance(uv));
    float rim = Noise(flow + float2(uWeather.w * 0.062, 0.112)) - ribbons;
    float3 frost = lerp(uShadow, uLight, saturate(0.60 + density * 0.24 + rim * 1.12));
    return float4(frost * fog, fog);
}

float4 WindHash(float4 x, float4 y, float z)
{
    x = frac(x * 0.1031);
    y = frac(y * 0.11369);
    z = frac(z * 0.13787);
    float4 scramble = x * (y + 31.32) + y * (z + 31.32) + z * (x + 31.32);
    return frac((x + y + 2.0 * scramble) * (z + scramble));
}

float WindNoise(float3 p)
{
    float3 cell = floor(p);
    float3 f = p - cell;
    f = f * f * (3.0 - 2.0 * f);
    float4 x = cell.x + float4(0.0, 1.0, 0.0, 1.0);
    float4 y = cell.y + float4(0.0, 0.0, 1.0, 1.0);
    float4 n = lerp(WindHash(x, y, cell.z), WindHash(x, y, cell.z + 1.0), f.z);
    return lerp(lerp(n.x, n.y, f.x), lerp(n.z, n.w, f.x), f.y);
}

float4 MountainScreenWind(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = float2((uv.x - 0.5) * uViewport.x / uViewport.y, 0.5 - uv.y);
    float drift = uWeather.x;
    float time = uWeather.y;
    float speed = uSight.w;
    float clearance = lerp(0.19, 1.0, ScreenClearance(uv));
    float2 air = p - float2(drift * 0.72, 0.0);

    // The density and the shear move through independent slices of a 3D field.
    // Vertical stretch and local bending leave uneven, disconnected gusts across the frame.
    float billow = WindNoise(float3(air * float2(2.26, 4.83), time * 0.22) + uScreenWindSeed);
    float eddy = WindNoise(float3(air * float2(3.94, 4.57), time * 0.38) + uScreenWindSeed.yzx + 19.21);
    float bend = p.x * (0.045 + speed * 0.13) + (billow - 0.5) * 0.17 + (eddy - 0.5) * 0.11;
    float2 flow = float2(p.x - drift * 1.08, p.y - bend);
    float sheet = WindNoise(float3(flow * float2(3.62, 13.1), time * 0.28) + uScreenWindSeed.zxy + 6.57);
    float fibers = WindNoise(float3(flow * float2(7.38, 32.7) + float2(eddy, billow) * 1.22,
        time * 0.41) + uScreenWindSeed + 38.72);
    float mass = smoothstep(0.37, 0.80, billow * 0.48 + eddy * 0.52);
    float pressure = smoothstep(0.48, 0.87, sheet * 0.57 + fibers * 0.43) * mass;
    float broad = smoothstep(0.53, 0.88, billow * 0.69 + sheet * 0.31);
    float highlights = smoothstep(0.48, 0.86, fibers * 0.74 + sheet * 0.26);
    float alpha = uCloud.x * clearance *
        (pressure * (0.16 + uWeather.z * 0.31) + broad * (0.030 + uWeather.z * 0.046));
    float3 tint = lerp(uShadow, uLight, 0.60 + highlights * 0.34);
    float4 wind = float4(tint * alpha, alpha);
    [branch]
    if (uBlizzard.x <= 0.001)
        return wind;

    // A nearby opening remains readable through moving bands of ice and blowing snow.
    float2 stormFlow = float2(p.x - uBlizzard.y * 0.51, p.y + p.x * uBlizzard.z * 0.10);
    float roll = WindNoise(float3(stormFlow * float2(2.3, 4.9), time * 0.26) + uScreenWindSeed.zxy + 4.63);
    float fold = WindNoise(float3(stormFlow * float2(3.5, 13.7) + float2(-uBlizzard.y * 0.38, roll * 0.89),
        time * 0.47) + uScreenWindSeed.yxz + 21.93);
    float streaks = WindNoise(float3(stormFlow * float2(5.7, 26.1) + float2(-uBlizzard.y * 0.71, fold * 0.63),
        time * 0.61) + uScreenWindSeed + 17.41);
    float depth = smoothstep(0.24, 0.84, roll * 0.49 + fold * 0.41 + streaks * 0.10);
    float spray = smoothstep(0.52, 0.89, fold * 0.62 + streaks * 0.38);
    float2 relative = (uv * uViewport - uSight.xy) / uSight.z;
    relative.x *= 0.97;
    relative.y = relative.y * 1.26 - relative.x * uBlizzard.z * 0.12;
    float distance = length(relative);
    float visibility = smoothstep(0.32, 2.45 + (roll - 0.5) * 0.48, distance);
    float opticalDepth = (0.095 + visibility * (1.44 + depth * 2.05 + spray * 0.67)) * uBlizzard.x;
    float opacity = 1.0 - exp2(-opticalDepth);
    float3 ice = lerp(uShadow, uLight, 0.46 + depth * 0.22 + spray * 0.25);
    float daylight = smoothstep(0.20, 0.52, uLight.g);
    ice *= lerp(float3(0.89, 0.91, 0.96), float3(0.70, 0.74, 0.81), daylight);
    return Over(float4(ice * opacity, opacity), wind);
}

float4 MountainWindSnow(float2 uv : TEXCOORD0, float4 tint : COLOR0) : COLOR0
{
    float2 local = uv * 2.0 - 1.0;
    float body = 1.0 - smoothstep(0.12, 1.0, length(local * float2(1.0, 1.33)));
    float glint = 1.0 - smoothstep(0.06, 0.73, length((local - float2(0.26, 0.0)) * float2(1.4, 1.6)));
    return tint * saturate(body * 0.76 + glint * 0.24);
}

float4 MountainLightSnow(float2 uv : TEXCOORD0, float4 tint : COLOR0) : COLOR0
{
    float2 local = uv * 2.0 - 1.0;
    float body = 1.0 - smoothstep(0.14, 0.91, length(local * float2(1.08, 0.93)));
    float crystal = 1.0 - smoothstep(0.10, 0.49, length((local + float2(0.17, 0.21)) * float2(0.91, 1.29)));
    float lobe = 1.0 - smoothstep(0.04, 0.47, length((local - float2(0.30, 0.15)) * float2(1.12, 0.81)));
    return tint * saturate(body * 0.67 + crystal * 0.23 + lobe * 0.10);
}

float IceVapor(float2 pixel, float time, float drift, float spread)
{
    // Advect a continuous density field around the centered line of text.
    float2 flow = pixel - float2(drift * 0.49, -drift);
    float billows = Noise(flow * float2(0.010, 0.024) + float2(0.27 - time * 0.101, 0.66 + time * 0.032));
    float curls = Noise(flow * float2(0.025, 0.037) + float2(0.62 - time * 0.065, 0.32));
    flow.y += (billows - 0.5) * (7.0 + spread * 0.38);
    float height = max(9.0, uTitleInkSize.y * 0.29) + spread;
    float reach = uTitleInkSize.x * 0.5 + 9.0 + spread * 0.60;
    float2 normal = flow / float2(reach, height);
    float envelope = (1.0 - smoothstep(0.60, 1.0, abs(normal.x))) *
        (1.0 - smoothstep(0.12, 1.0, abs(normal.y)));
    return envelope * lerp(0.21, 1.0, smoothstep(0.23, 0.76, billows * 0.68 + curls * 0.32));
}

float4 MountainTitle(float2 uv : TEXCOORD0) : COLOR0
{
    float phase = uTitle.w;
    float t = uTitle.z;
    float2 texel = uTitle.xy;
    float2 pixel = (uv - 0.5) / texel;
    float2 p = (uv - 0.5) * float2(texel.y / texel.x, 1.0);
    float current = Noise(p * float2(0.44, 1.20) + float2(0.31 - t * 0.11, 0.64));
    float eddy = Noise(p * float2(0.89, 2.40) + float2(0.62 - t * 0.16, 0.27 + t * 0.037));
    // Bend the whole glyph field together so strokes move without separating into pieces.
    float2 refraction = float2((current - 0.5) * 2.15 + sin(p.x * 5.1 - p.y * 6.3 - t * 1.9) * 0.51,
        sin(p.x * 5.2 + t * 1.8) * 0.68 + (eddy - 0.5) * 1.2);
    float2 glyphUV = uv + refraction * texel;
    float letters = tex2D(TitleGlyph, glyphUV).a;
    float lowerEdge = tex2D(TitleGlyph, glyphUV - float2(0.38, 0.84) * texel).a;
    float rim = saturate(letters - lowerEdge);
    float sheen = smoothstep(0.30, 0.75, current + (0.5 - uv.y) * 0.36);
    float3 ice = lerp(float3(0.59, 0.76, 0.93), float3(0.93, 0.98, 1.0), sheen);
    ice = lerp(ice, float3(0.97, 0.99, 1.0), rim * 0.65);
    float ink = letters * lerp(0.93, 0.99, sheen);
    float solid = 1.0;
    float drift = 2.0;
    float spread = 4.0;
    float fogStrength = 0.23;

    [branch]
    if (phase != 0.0)
    {
        float facets = tex2Dlod(AirNoise, float4(p * float2(7.1, 13.8) + float2(0.18, 0.71), 0.0, 0.0)).r;
        float clusters = tex2Dlod(AirNoise, float4(p * float2(2.4, 4.5) + float2(0.78, 0.29), 0.0, 0.0)).r;
        [branch]
        if (phase < 0.0)
        {
            float freeze = 1.0 + phase;
            float nucleation = 0.49 * uv.x + 0.32 * clusters + 0.19 * facets;
            // Ice grows across each stroke from the condensation front.
            float front = lerp(-0.32, 1.14, freeze);
            solid = smoothstep(nucleation - 0.10, nucleation + 0.09, front);
            float crystallineEdge = 1.0 - smoothstep(0.025, 0.14, abs(front - nucleation));
            ice = lerp(ice, float3(0.88, 0.98, 1.0), crystallineEdge * (0.33 + 0.60 * facets));
            drift = lerp(-16.0, 2.0, freeze);
            spread = lerp(12.0, 4.0, freeze);
            fogStrength = smoothstep(0.0, 0.21, freeze) * lerp(0.57, 0.23, smoothstep(0.48, 0.98, freeze));
        }
        else
        {
            float fracture = saturate(0.42 * uv.y + 0.22 * (1.0 - uv.x) + 0.24 * facets +
                0.12 * clusters - 0.13 * rim);
            float front = lerp(-0.26, 1.11, phase);
            solid = smoothstep(front - 0.095, front + 0.10, fracture);
            float frozenEdge = 1.0 - smoothstep(0.01, 0.09, abs(front - fracture));
            ice = lerp(ice, float3(0.78, 0.94, 1.0), frozenEdge * 0.65);
            drift = lerp(2.0, 26.0, phase);
            spread = lerp(4.0, 16.0, phase);
            fogStrength = lerp(0.23, 0.59, smoothstep(0.0, 0.36, phase)) *
                (1.0 - smoothstep(0.58, 1.0, phase));
        }
    }

    ink *= solid;
    float2 edge = 1.0 - smoothstep(0.84, 0.99, abs(uv * 2.0 - 1.0));
    float vapor = IceVapor(pixel, t, drift, spread) * fogStrength * edge.x * edge.y;
    float3 mistColor = lerp(float3(0.25, 0.45, 0.63), float3(0.50, 0.70, 0.86), saturate(vapor * 2.0));
    return Over(float4(ice * ink, ink), float4(mistColor * vapor, vapor));
}

technique OlympusMountainClouds
{
    pass DrawClouds { PixelShader = compile ps_3_0 MountainClouds(); }
}

technique OlympusCloudBackground
{
    pass DrawBackground { PixelShader = compile ps_3_0 MountainBackground(); }
}

technique OlympusScreenWind
{
    pass DrawWind { PixelShader = compile ps_3_0 MountainScreenWind(); }
}

technique OlympusWindSnow
{
    pass DrawSnow { PixelShader = compile ps_3_0 MountainWindSnow(); }
}

technique OlympusLightSnow
{
    pass DrawSnow { PixelShader = compile ps_3_0 MountainLightSnow(); }
}

technique OlympusTitle
{
    pass DrawTitle { PixelShader = compile ps_3_0 MountainTitle(); }
}

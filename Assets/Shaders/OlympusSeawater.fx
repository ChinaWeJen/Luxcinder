float4x4 MatrixTransform;
// xy: world coordinate at the batch origin, z: waterline, w: crossing width
float4 uSea;
float4 uPhases;
float uBackground;
// x: night blend, y: visibility range in world pixels, z: vanilla layer opacity
float3 uVisibility;
// x: warm dusk, y: cool dawn, z: solar height, w: atmospheric warmth
float4 uAtmosphere;
sampler2D WaterAtlas : register(s0);

struct WaterVertex
{
    float4 Position : POSITION0;
    float4 Light : COLOR0;
    float2 UV : TEXCOORD0;
};

struct WaterPixel
{
    float4 Position : POSITION0;
    float4 Light : COLOR0;
    float2 UV : TEXCOORD0;
    float2 World : TEXCOORD1;
};

WaterPixel SeaVertex(WaterVertex v)
{
    WaterPixel o;
    o.Position = mul(v.Position, MatrixTransform);
    o.Light = v.Light;
    o.UV = v.UV;
    o.World = v.Position.xy + uSea.xy;
    return o;
}

float4 SeaPixel(WaterPixel p) : COLOR0
{
    float depth = max(0.0, p.World.y - uSea.z);
    float night = uVisibility.x;
    float dusk = uAtmosphere.x;
    float dawn = uAtmosphere.y;
    float warm = max(dusk, uAtmosphere.w * dusk);
    float coast = min(p.World.x, uSea.w - p.World.x);
    float offshore = smoothstep(680.0, 2280.0, coast);
    float range = uVisibility.y * lerp(1.0, 0.78, offshore);
    float lightPath = range / (range + depth);
    float visible = lightPath * lightPath * lightPath;

    float3 shore = lerp(float3(0.232, 0.484, 0.468), float3(0.229, 0.412, 0.510), offshore);
    float3 duskWater = lerp(float3(0.39, 0.31, 0.36), float3(0.30, 0.25, 0.36), offshore);
    float3 dawnWater = lerp(float3(0.34, 0.46, 0.49), float3(0.26, 0.38, 0.49), offshore);
    float3 nightWater = float3(0.129, 0.088, 0.210);
    float3 abyss = lerp(float3(0.009, 0.014, 0.028), float3(0.019, 0.010, 0.035), night);
    float3 sea = lerp(shore, duskWater, dusk * 0.82);
    sea = lerp(sea, dawnWater, dawn * 0.82);
    sea = lerp(sea, nightWater, night);

    // Two traveling swell systems, short wind chop and their analytic slope
    // form broken crests instead of equally spaced animated stripes.
    float a = p.World.x * 0.031 - depth * 0.129 - uPhases.x;
    float b = p.World.x * 0.018 + depth * 0.167 + uPhases.y;
    float c = p.World.x * 0.086 + depth * 0.271 - uPhases.z;
    float swellA = sin(a);
    float swellB = sin(b);
    float chop = sin(c);
    float field = 0.55 * swellA + 0.30 * swellB + 0.15 * chop;
    float slope = 0.55 * cos(a) * 0.72 - 0.30 * cos(b) * 0.94 + 0.15 * cos(c) * 1.38;
    float foamBreak = sin(p.World.x * 0.013 - depth * 0.052 + uPhases.w);
    float crest = smoothstep(0.12, 0.83, field + slope * 0.20);
    crest *= smoothstep(-0.26, 0.60, foamBreak + chop * 0.28);
    float surface = exp2(-depth * 0.052);
    float swellBody = field * exp2(-depth * 0.013);
    sea += lerp(float3(0.039, 0.067, 0.077),
                float3(0.052, 0.030, 0.073), night) * swellBody;
    sea = lerp(sea, float3(0.73, 0.87, 0.84), crest * surface * 0.22);

    float3 sunsetGold = float3(0.96, 0.55, 0.29);
    float3 dawnSilver = float3(0.66, 0.84, 0.91);
    float3 moonSilver = float3(0.32, 0.26, 0.51);
    float3 glint = lerp(float3(0.73, 0.87, 0.84), sunsetGold, dusk * 0.78);
    glint = lerp(glint, dawnSilver, dawn * 0.72);
    glint = lerp(glint, moonSilver, night);
    float glintStrength = crest * surface * lerp(0.42, 0.25, night);
    sea = lerp(sea, glint, glintStrength);

    float solarGlitter = smoothstep(0.58, 0.97, field + slope * 0.28);
    float sunTrack = exp(-abs(p.World.x - uSea.w * 0.5) * 0.0022);
    float twilight = max(dusk, dawn);
    sea += lerp(float3(0.11, 0.052, 0.022), float3(0.041, 0.087, 0.12), dawn)
        * solarGlitter * sunTrack * surface * twilight * 0.67;
    sea += sunsetGold * solarGlitter * sunTrack * surface * warm * 0.23;

    // Shallow caustics break into moving patches, then dissolve towards the abyss.
    float causticNoise = sin(p.World.x * 0.067 - depth * 0.051
        + 0.68 * swellB - uPhases.w);
    float caustic = smoothstep(0.63, 0.99, causticNoise)
        * smoothstep(-0.18, 0.60, foamBreak);
    caustic *= smoothstep(8.0, 26.0, depth) * exp2(-depth * 0.022)
        * (1.0 - offshore) * (1.0 - night);
    sea += float3(0.058, 0.099, 0.087) * caustic;

    float wavelet = 0.86 * swellA + 0.52 * chop;
    float rim = 1.0 - smoothstep(0.1, 2.8, abs(depth - (2.0 + wavelet)));
    rim *= smoothstep(0.10, 0.77, 0.50 + 0.30 * swellB + 0.20 * foamBreak);
    sea = lerp(sea, glint, rim * lerp(0.49, 0.36, offshore));

    float coverage = saturate(tex2D(WaterAtlas, p.UV).a * 2.6);
    float nearOpacity = lerp(0.36, 0.88, night);
    nearOpacity = lerp(nearOpacity, lerp(0.74, 0.98, night), uBackground);
    float opacity = lerp(1.0, nearOpacity, visible * (1.0 - rim * 0.11));
    float alpha = coverage * opacity * saturate(p.Light.a / uVisibility.z);
    float3 localLight = saturate(p.Light.rgb / max(p.Light.a, 0.001));
    float3 litSurface = sea * lerp(0.33, 1.0, localLight);
    float3 color = lerp(abyss, litSurface, visible);
    color += float3(0.030, 0.019, 0.064) * night * rim * exp2(-depth * 0.24);
    return float4(color * alpha, alpha);
}

technique OlympusSeawater
{
    pass DrawSea
    {
        VertexShader = compile vs_3_0 SeaVertex();
        PixelShader = compile ps_3_0 SeaPixel();
    }
}

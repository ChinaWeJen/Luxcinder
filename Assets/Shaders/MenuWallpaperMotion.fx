sampler Source : register(s0);
#define MAP(Name, Slot) texture u##Name; sampler Name : register(Slot) = sampler_state { Texture = <u##Name>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };

MAP(RiverBed, s1)
MAP(RiverCoordinates1, s2)
MAP(RiverCoordinates2, s3)
MAP(RiverCoordinates3, s4)
MAP(RiverWeights, s5)
MAP(RiverStrokes, s6)
MAP(Fissure, s7)
MAP(MountainStarMotion, s8)
MAP(MountainLayerMask, s9)
MAP(MountainLightMotion, s11)
texture uMountainMistNoise;
sampler MountainMistNoise : register(s10) = sampler_state
{
    Texture = <uMountainMistNoise>;
    MinFilter = Linear; MagFilter = Linear; MipFilter = None;
    AddressU = Wrap; AddressV = Wrap;
};

MAP(FleckBackplate, s1)
MAP(Stems, s2)
MAP(CoralBed, s3)
MAP(CoralBranches, s4)
MAP(CoralMask, s5)
MAP(RippleBed, s6)
MAP(RippleStrokes, s7)
MAP(RippleMask, s8)
MAP(Gem, s9)

float uTime;
float2 uPulse;
float uMountainMistPhase;

static const float2 ReferenceSize = float2(960, 540);
static const float Tau = 6.283185307;

float3 Read(sampler map, float2 uv)
{
    return tex2Dlod(map, float4(uv, 0, 0)).rgb;
}

bool Inside(float2 uv)
{
    return all(uv >= 0.0) && all(uv <= 1.0);
}

float3 Current(float2 artPixel)
{
    return Read(Source, artPixel / ReferenceSize);
}

float3 RiverBand(float3 coordinates, float drift, float offset, float speed, float row)
{
    // The red and green channels encode the path travel time as a 16-bit value.
    float pathTime = dot(coordinates.rg, float2(65280, 255)) * (18.0 / 65535.0) - 2.0;
    float phase = frac((pathTime - uTime * speed + offset
        + drift * sin(uTime * (Tau / 8.0) + pathTime * 0.29)) / 8.0);
    float2 stroke = float2(phase * 864 + 2.5, row * 132 + coordinates.b * 127 + 2.5);
    return Read(RiverStrokes, stroke / float2(868, 396));
}

float MountainMist(float2 uv, float height, float stretch, float drift, float width)
{
    float x = uv.x * stretch - drift;
    float swell = Read(MountainMistNoise, float2(x, 0.17 + height)).r;
    float edge = uv.y - height + (swell - 0.5) * width * 1.12;
    float2 foldUv = float2(x, uv.y * 4.4 + swell * 0.16);
    float folds = Read(MountainMistNoise, foldUv).r;
    float detail = Read(MountainMistNoise, foldUv * float2(2.0, 1.85) + 0.41).r;
    float shape = 1.0 - smoothstep(width * 0.16, width, abs(edge));
    return shape * smoothstep(0.21, 0.85, folds * 0.75 + detail * 0.25);
}

float3 PaintedLight(float2 artPixel, float layer)
{
    float2 uv = saturate(artPixel / float2(632, 292));
    float row = clamp(uv.y * 0.5, 0.5 / 1168.0, 0.5 - 0.5 / 1168.0);
    return Read(MountainLightMotion, float2(uv.x, row + layer * 0.5));
}

float3 MountainLightChange(float2 artPixel, float phase)
{
    float2 sun = artPixel - float2(481, 163);
    float radius = length(sun);
    float3 sunChange = 0;
    [branch]
    if (radius < 145)
    {
        // Keep the disc anchored. The original coronal brushwork travels outward.
        float travel = 7.5 * smoothstep(47, 87, radius) * (1 - smoothstep(111, 145, radius));
        float crest = 4 * phase - radius * 0.157 + sun.x * 0.027;
        float shift = (0.48 + 0.52 * sin(crest)) * travel;
        float2 coronaAt = artPixel - sun * shift / max(radius, 1);
        float intensity = 1 + 0.08 * sin(phase * 2) + 0.23 * smoothstep(39, 89, radius) * sin(crest);
        float3 moved = PaintedLight(coronaAt, 1) - 128.0 / 255.0;
        float3 still = PaintedLight(artPixel, 1) - 128.0 / 255.0;
        sunChange = 2 * (moved * intensity - still);
    }

    // The ray launches beside the summit and opens toward the upper left.
    // Split travel along the beam from the small change across its width.
    float2 beamAxis = float2(-0.931, -0.365);
    float2 beamNormal = float2(-beamAxis.y, beamAxis.x);
    float2 launchOffset = artPixel - float2(453, 171);
    float distance = max(0, dot(launchOffset, beamAxis));
    float width = dot(launchOffset, beamNormal);
    float packet = phase * 5 - distance * 0.068;
    float echo = phase * 3 - distance * 0.039 + 0.84;
    float front = pow(0.5 + 0.5 * cos(packet), 2.5);
    float spill = 0.5 + 0.5 * cos(echo);
    float clearance = smoothstep(34, 56, length(artPixel - float2(268, 91)));
    float travelMask = clearance * smoothstep(6, 46, distance);
    float splay = smoothstep(13, 162, distance) * (0.045 + 0.085 * spill);
    float2 travel = beamAxis * (9.5 * front + 2.1 * spill);
    travel += beamNormal * (width * splay + 0.46 * sin(echo + width * 0.14));
    float3 stillGold = PaintedLight(artPixel, 0);
    float3 movedGold = PaintedLight(artPixel - travel * travelMask, 0);
    // The center carries the leading highlight. The broader painted light follows it.
    float focus = 1 - smoothstep(3, 16, abs(width));
    float gain = 0.82 + 0.58 * front * (0.68 + 0.32 * focus) + 0.11 * spill;
    return sunChange + movedGold * gain - stillGold;
}

float4 MountainPS(float2 uv : TEXCOORD0) : COLOR0
{
    float2 artPixel = uv * ReferenceSize;
    float3 scene = Read(Source, uv);
    // Each channel stores visible coverage from the original art. Read within each
    // half of the atlas so linear filtering never mixes the two rows.
    float maskY = clamp(uv.y * 0.5, 0.5 / 1440.0, 0.5 - 0.5 / 1440.0);
    float3 foreground = Read(MountainLayerMask, float2(uv.x, maskY));
    float2 terrain = Read(MountainLayerMask, float2(uv.x, 0.5 + maskY)).rg;
    float behindRightBank = saturate(1 - foreground.g - foreground.b);
    float behindBothBanks = saturate(behindRightBank - foreground.r);
    float skyCoverage = saturate(behindBothBanks - terrain.r - terrain.g);
    float phase = uTime * (Tau / 16.0);
    if (artPixel.x < 632 && artPixel.y < 292 && skyCoverage > 0)
        scene += skyCoverage * MountainLightChange(artPixel, phase);

    float2 sky = artPixel / float2(960, 220);
    [branch]
    if (sky.y < 1 && skyCoverage > 0)
    {
        float3 star = Read(MountainStarMotion, sky);
        float angle = phase * round(star.b * 10.0) + Tau * star.g;
        float flash = pow(0.5 + 0.5 * cos(angle), 2.35);
        scene += skyCoverage * normalize(scene + 0.001) * star.r * (-0.36 + flash * 1.62);
    }
    float2 fissureUv = (artPixel - float2(285, 199)) / float2(180, 163);
    [branch]
    if (Inside(fissureUv) && terrain.g > 0)
    {
        float3 mask = Read(Fissure, fissureUv);
        float swell = 0.60 * cos(phase * 3 - mask.b * 3.8 + 0.1)
                    + 0.40 * cos(phase * 4 + mask.b * 7.3 - 0.9);
        float crest = max(0, sin(phase * 4 - mask.b * 8.7 + 0.46));
        scene *= 1 - terrain.g * mask.r * 0.30 * max(0, -swell);
        float3 light = float3(0.702, 0.424, 0.976) * mask.r * (0.26 * max(0, swell) + 0.065 * crest * crest * crest)
                     + float3(0.439, 0.220, 0.882) * (mask.g * 0.052 * max(0, swell));
        scene += terrain.g * (1 - scene) * light;
    }
    float2 riverUv = (artPixel - float2(0, 368)) / float2(646, 172);
    [branch]
    if (Inside(riverUv))
    {
        float3 weight = Read(RiverWeights, riverUv);
        float3 flow = RiverBand(Read(RiverCoordinates1, riverUv), 0, 0, 1, 0) * weight.r * 1.01
            + RiverBand(Read(RiverCoordinates2, riverUv), 0.43, 2.44, 0.5, 1) * weight.g * 0.64
            + RiverBand(Read(RiverCoordinates3, riverUv), 0.31, 4.18, 1, 2) * weight.b * 0.64;
        float3 bed = Read(RiverBed, riverUv);
        scene = lerp(scene, bed, 0.72);
        scene += 0.72 * terrain.r * flow * (1 - bed * 0.18);
    }

    // Composite the valley haze first, then the closer bank of fog. At a soft
    // boundary only the fraction of the pixel behind each fog layer is tinted.
    [branch]
    if (uv.y > 0.47 && behindRightBank > 0)
    {
        float farHeight = 0.641 + 0.034 * sin(uv.x * 5.2);
        float far = 0.39 * MountainMist(uv, farHeight, 1.39, uMountainMistPhase, 0.107);
        float middleHeight = 0.797 - uv.x * 0.143;
        float2 middleUv = uv + float2(0.33, 0.0);
        float middle = 0.47 * MountainMist(middleUv, middleHeight, 1.11, 2 * uMountainMistPhase, 0.099);
        float farBlend = behindBothBanks * far * (1 - middle);
        float middleBlend = behindRightBank * middle;
        scene = scene * (1 - farBlend - middleBlend)
            + float3(0.39, 0.47, 0.62) * farBlend + float3(0.48, 0.60, 0.73) * middleBlend;
    }
    return float4(saturate(scene), 1);
}

float3 MovingRipple(float2 waterUv, float2 radial, float r, float age)
{
    float distance = 43.6 * age * (1 - 0.075 * age);
    float2 at = waterUv - radial * distance / (max(r + 1, 1) * float2(326, 91));
    float edge = smoothstep(4 + distance, 16 + distance, r);
    float fade = smoothstep(-0.08, 0.25, age) * (1 - smoothstep(0.83, 2.72, age));
    return Read(RippleStrokes, at) * edge * fade * Inside(at);
}

float4 RuinsPS(float2 uv : TEXCOORD0) : COLOR0
{
    float2 artPixel = uv * ReferenceSize;
    float3 scene = Read(Source, uv);
    float2 flecksUv = (artPixel - float2(480, 0)) / float2(303, 442);
    [branch]
    if (Inside(flecksUv))
        scene = Read(FleckBackplate, flecksUv);

    float phase = uTime * (Tau / 16.0);
    [branch]
    if (artPixel.y < 396)
    {
        float2 stem = Read(Stems, artPixel / float2(960, 396)).rg;
        [branch]
        if (stem.r > 0)
        {
            float sway = 0.78 * sin(phase * 3 + stem.g * Tau + artPixel.x * 0.015 - artPixel.y * 0.010)
                       + 0.22 * sin(phase * 5 + stem.g * Tau * 0.7 + artPixel.y * 0.024);
            scene = Current(artPixel + float2(1, 0.088) * (stem.r * 10.0 * sway));
        }
    }
    float2 coralUv = (artPixel - float2(0, 367)) / float2(238, 173);
    [branch]
    if (Inside(coralUv))
    {
        float oscillator = artPixel.x * 0.022 + artPixel.y * 0.014;
        float sway = 0.77 * sin(phase * 3 + oscillator) + 0.23 * sin(phase * 5 - oscillator * 0.83);
        float fade = 1 - smoothstep(405 + artPixel.x * 0.20, 516 + artPixel.x * 0.06, artPixel.y);
        float d = fade * min(1, 0.3 + artPixel.x / 63) * 3.8 * sway;
        float2 bent = coralUv + float2(1, 0.18) * d / float2(238, 173);
        scene = Read(CoralBed, coralUv) * (1 - Read(CoralMask, bent).r) + Read(CoralBranches, bent);
    }
    float2 waterUv = (artPixel - float2(431, 430)) / float2(326, 91);
    [branch]
    if (Inside(waterUv))
    {
        float3 bed = Read(RippleBed, waterUv);
        float3 mask = Read(RippleMask, waterUv);
        float2 radial = artPixel - float2(474, 453);
        float r = length(radial * float2(1, 5.55));
        float age = frac((uTime - 0.96) / 4.0) * 4.0;
        float echoAge = frac((uTime - 1.40) / 4.0) * 4.0;
        float3 ripple = MovingRipple(waterUv, radial, r, age)
            + MovingRipple(waterUv, radial, r, echoAge) * 0.54;
        scene = bed + (Read(RippleStrokes, waterUv) * 0.27 + ripple * (1.44 * mask.r)) * (1 - bed * 0.19);
        float shimmer = max(0, sin(artPixel.y * 0.80 - Tau * uTime / 2));
        scene += (1 - scene) * float3(0.376, 0.725, 0.996) * (mask.g * uPulse.y * (0.055 + 0.083 * shimmer * shimmer));
    }
    float2 gemUv = (artPixel - float2(437, 412)) / float2(75, 52);
    [branch]
    if (Inside(gemUv))
    {
        float3 gem = Read(Gem, gemUv);
        scene *= 1 - gem.r * 0.225 * (1 - saturate(uPulse.x));
        float3 light = float3(0.600, 0.839, 1) * (gem.r * (0.23 + 0.06 * gem.b))
                     + float3(0.247, 0.569, 0.976) * (gem.g * 0.105);
        scene += (1 - scene) * (uPulse.x * light);
    }
    return float4(saturate(scene), 1);
}

technique Mountain { pass Art { PixelShader = compile ps_3_0 MountainPS(); } }
technique Ruins { pass Art { PixelShader = compile ps_3_0 RuinsPS(); } }



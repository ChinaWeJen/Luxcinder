sampler LetterMask : register(s0);

float2 uCanvasSize;
float2 uTextureStep;
float4 uTear;      // edge position, direction, elapsed time, distortion
float3 uMist;     // center, strength, material time

static const float3 Gold = float3(255, 222, 148) / 255.0;
static const float3 DarkGold = float3(205, 129, 55) / 255.0;
static const float3 HotGold = float3(255, 237, 179) / 255.0;
static const float3 Soot = float3(21, 15, 17) / 255.0;
static const float3 SmokeGold = float3(187, 135, 75) / 255.0;
static const float3 Shadow = float3(15, 10, 16) / 255.0;

float Hash(float2 coord)
{
    float3 p = frac(float3(coord.xyx) * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float Noise(float2 coord)
{
    float2 i = floor(coord);
    float2 f = frac(coord);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
}

float4 Fog(float2 pos, float2 uv)
{
    float offset = (pos.x - uMist.x) * uTear.y;
    float drift = pos.x - uTear.y * uTear.z * 16.0;
    float curlNoise = Noise(float2(drift * 0.029 + 12.0, pos.y * 0.081 + uTear.z * 0.43));
    float flowY = pos.y + (curlNoise - 0.5) * 10.0 + 0.085 * offset;
    float coarse = Noise(float2(drift * 0.051, flowY * 0.122 + uTear.z * 0.83));
    float detail = Noise(float2(drift * 0.151 + 29.0, flowY * 0.24 + uTear.z * 1.35));
    float veil = smoothstep(0.18, 0.87, coarse * 0.71 + detail * 0.29);

    float core = flowY + 0.1 * offset + 2.4 * sin(offset * 0.12 - uTear.z * 3.0);
    float plumeX = offset - 9.0;
    float plume = exp(-(core * core / 126.0 + plumeX * plumeX / 1140.0));
    float upper = flowY + 10.0 + 0.135 * offset + (detail - 0.5) * 2.9;
    float curlX = offset - 21.0;
    float curl = exp(-(upper * upper / 14.0 + curlX * curlX / 630.0));
    float lower = flowY - 6.0 - 5.2 * sin(offset * 0.076 + uTear.z * 1.5);
    float ribbonX = offset - 13.0;
    float ribbon = exp(-(lower * lower / 21.0 + ribbonX * ribbonX / 1040.0));
    float darkMist = 0.65 * plume * veil + 0.17 * ribbon * coarse;
    float litMist = 0.31 * curl * veil + 0.24 * ribbon * detail
        + 0.27 * plume * smoothstep(0.20, 0.63, 1.0 - coarse);

    float fiber = smoothstep(0.68, 0.92, Noise(float2(drift * 0.14, flowY * 1.12)));
    float fiberX = offset - 13.0;
    fiber *= 0.18 * abs(uTear.w) * exp(-(flowY * flowY / 81.0 + fiberX * fiberX / 360.0));
    float bounds = (1.0 - smoothstep(0.37, 0.50, abs(uv.x - 0.5)))
        * (1.0 - smoothstep(0.33, 0.50, abs(uv.y - 0.5)));
    return float4(Soot * darkMist + SmokeGold * litMist + HotGold * fiber,
        darkMist + litMist + fiber) * (uMist.y * bounds);
}

float4 Lettering(float2 pos, float2 uv)
{
    [branch]
    if (uTear.w < 0.0 || abs(pos.y) > 13.0)
        return 0;

    float cover = 1.0;
    float edgeLight = 0.0;
    [branch]
    if (uTear.w > 0.0)
    {
        float bend = sin(pos.y * 0.30 + uTear.z * 2.3) * 4.1;
        float fault = (Noise(float2(pos.y * 0.48, uTear.z * 1.7)) - 0.5) * 10.0;
        float seam = uTear.x - pos.y * 0.91 + bend + fault;
        float split = (Noise(float2(pos.x * 0.36 + 50.0, pos.y * 0.47 - uTear.z)) - 0.5) * 9.2;
        float cut = uTear.y * (seam - pos.x) + split;
        cover = smoothstep(-1.4, 3.65, cut);
        float fringe = saturate(1.0 - abs(cut) / 13.0);
        float stripe = Noise(float2(pos.y * 1.04, uTear.z * 1.45)) - 0.5;
        float2 displacement = float2(stripe * 11.0, sin(pos.x * 0.48 + uTear.z * 3.2) * 1.4);
        uv -= displacement * fringe / uCanvasSize;
        edgeLight = fringe * smoothstep(-0.2, 1.2, cut) * 0.68;
    }

    float2 mask = tex2D(LetterMask, uv).rg;
    float backing = mask.g * 0.46 * (1.0 - mask.r);
    [branch]
    if (cover * (mask.r + backing) < 0.004)
        return 0;

    float perimeter = 1.0 - min(
        min(tex2D(LetterMask, uv + float2(uTextureStep.x, 0)).r, tex2D(LetterMask, uv - float2(uTextureStep.x, 0)).r),
        min(tex2D(LetterMask, uv + float2(0, uTextureStep.y)).r, tex2D(LetterMask, uv - float2(0, uTextureStep.y)).r));
    float veinY = pos.y + 6.5 * (Noise(float2(pos.x * 0.068 + uMist.z * 0.077, pos.y * 0.15)) - 0.5);
    float grain = Noise(float2(pos.x * 0.55 + 38.0, pos.y * 0.63));
    float veins = Noise(float2(pos.x * 0.18 + veinY * 0.17 - uMist.z * 0.12, veinY * 0.34 + 4.0));
    float dark = smoothstep(0.49, 0.65, veins * 0.89 + grain * 0.11);
    float sootAmount = dark * (1.0 - perimeter * 0.61) * (1.0 - edgeLight * 0.75);
    float shade = saturate(smoothstep(-7.0, 8.0, pos.y) * 0.56 + (1.0 - veins) * 0.30 + 0.18 * (1.0 - grain));
    float3 metal = lerp(lerp(Gold, DarkGold, shade), HotGold, edgeLight + perimeter * (1.0 - edgeLight) * 0.27);
    float3 tint = lerp(metal, Soot, sootAmount);
    return float4(tint * mask.r + Shadow * backing, mask.r + backing) * cover;
}

float4 VersionPS(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float2 pos = (uv - 0.5) * uCanvasSize;
    float4 fog = Fog(pos, uv);
    float4 glyph = Lettering(pos, uv);
    return (glyph + fog * (1.0 - glyph.a)) * float4(color.rgb, 1.0) * color.a;
}

technique VersionMist
{
    pass P0
    {
        PixelShader = compile ps_3_0 VersionPS();
    }
}

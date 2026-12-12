#include "WindowMist.fxh"

sampler CurrentScene : register(s0);
texture uIncomingScene;
sampler IncomingScene : register(s1) = sampler_state
{
    Texture = <uIncomingScene>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float2 uCurrentCover;
float2 uIncomingCover;
float uThemeBlend;
float2 uScreenSize;
float2 uMistDrift;
float4 uDropRect;
float4 uDropShape;
float4 uDropOptics;
float uSceneDepth;
float uRibbonHeight;
float3 uAirTint;
float2 uLogoTexel;
float2 uLogoLight;
float3 uLogoLitColor;
float3 uLogoShadeColor;
float uLogoFocus;
float2 uLogoInteraction;

float3 Wallpaper(float2 uv)
{
    float3 current = tex2Dlod(CurrentScene, float4((uv - 0.5) * uCurrentCover + 0.5, 0, 0)).rgb;
    [branch]
    if (uThemeBlend > 0.0)
    {
        float3 incoming = tex2Dlod(IncomingScene, float4((uv - 0.5) * uIncomingCover + 0.5, 0, 0)).rgb;
        return lerp(current, incoming, uThemeBlend);
    }
    return current;
}

float3 FrostColor(float3 scene, float mist)
{
    return lerp(scene, float3(0.61, 0.70, 0.80), mist);
}

float4 FogPS(float2 uv : TEXCOORD0) : COLOR0
{
    float3 scene = Wallpaper(uv);
    float mist = saturate(Mist(uv, uMistDrift) + CrossingMist(uv, uMistDrift, uRibbonHeight) * uSceneDepth * 0.38);
    [branch]
    if (mist > 0.018)
    {
        float2 offset = (1.0 + mist * 28.0) / uScreenSize;
        float3 scattered = (Wallpaper(uv + offset * float2(0.92, 0.40)) +
                            Wallpaper(uv + offset * float2(-0.38, 0.97)) +
                            Wallpaper(uv - offset * float2(0.76, 0.83))) / 3.0;
        scene = lerp(scene, scattered, saturate(mist * 3.4));
    }
    return float4(FrostColor(scene, mist), 1.0);
}

float4 FrontVeilPS(float2 uv : TEXCOORD0) : COLOR0
{
    float ribbon = CrossingMist(uv, uMistDrift, uRibbonHeight);
    float coast = Mist(uv, uMistDrift) * smoothstep(0.39, 0.79, uv.y);
    // The cool vapor softens ink and dark silhouettes while preserving the letter cores.
    float opacity = saturate(ribbon * 0.84 + coast * 0.23);
    return float4(uAirTint * opacity, opacity);
}

float4 LogoReliefPS(float4 tint : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float4 ink = tex2D(CurrentScene, uv);
    float2 lightStep = uLogoLight * uLogoTexel;
    float2 sideStep = float2(uLogoLight.y, -uLogoLight.x) * uLogoTexel;
    float lightAlpha = tex2D(CurrentScene, uv + lightStep).a;
    float darkAlpha = tex2D(CurrentScene, uv - lightStep).a;
    float depthShadow = tex2D(CurrentScene, uv + lightStep * 2.3).a;
    float bloom = (tex2D(CurrentScene, uv + lightStep * 3.2).a +
        tex2D(CurrentScene, uv - lightStep * 3.2).a +
        tex2D(CurrentScene, uv + sideStep * 3.2).a +
        tex2D(CurrentScene, uv - sideStep * 3.2).a) * 0.25;
    float3 source = ink.rgb;
    float luma = dot(source, float3(0.22, 0.60, 0.18));
    float edge = saturate((ink.a - lightAlpha) * 1.5);
    float darkEdge = saturate((ink.a - darkAlpha) * 1.35);
    float incidence = saturate(0.57 + dot(uv - 0.5, uLogoLight) * 0.61);
    float scatter = smoothstep(0.025, 0.76, luma) * incidence;
    float3 material = source * (0.96 + incidence * 0.12 - darkEdge * 0.06);
    material += uLogoShadeColor * 0.025 * (1.0 - incidence);
    material += uLogoLitColor * ((0.05 + scatter * 0.07) * edge + scatter * 0.055);
    material += uLogoFocus * (0.11 + source * 0.20) * (1.0 - uLogoInteraction.x * 0.62);
    float flareTime = uLogoInteraction.y;
    float sweep = 1.0 - smoothstep(0.024, 0.17, abs(uv.x + 0.22 * uv.y - lerp(-0.16, 1.39, flareTime)));
    float flare = sweep * (1.0 - smoothstep(0.70, 1.0, flareTime));
    float response = (1.0 - smoothstep(0.0, 0.34, flareTime)) * 0.065;
    material += uLogoLitColor * (flare * (0.22 + 0.14 * edge) + response);
    float halo = bloom * (0.014 + incidence * 0.024 + flare * 0.08);
    float shadow = depthShadow * 0.16;
    float air = (shadow + halo * (1.0 - shadow)) * (1.0 - ink.a);
    float3 color = saturate(material) * ink.a + (uLogoShadeColor * shadow * 0.21 + uLogoLitColor * halo) * (1.0 - ink.a);
    return float4(color, ink.a + air) * tint.a;
}

float4 WaterPS(float2 uv : TEXCOORD0) : COLOR0
{
    float2 screen = (uDropRect.xy + uv * uDropRect.zw) / uScreenSize;
    // Coordinates in units of the bead radius. The quad extends upwards for the wet track.
    float2 p = (uv - uDropShape.xy) * uDropRect.zw / uDropShape.z;
    float stretch = uDropShape.w;
    float skew = uDropOptics.x;
    float wetness = uDropOptics.y;
    float track = uDropOptics.z;
    float bevel = uDropOptics.w;
    float2 q = float2((p.x + p.y * skew * 0.19) * (1.0 - p.y * 0.11), p.y / stretch);
    q.y -= 0.08 * q.x * q.x;
    float r = length(q);
    float feather = max(0.027, 0.82 / uDropShape.z);
    float outline = 1.0 - smoothstep(1.0 - feather, 1.0 + feather, r);
    float trail = (1.0 - smoothstep(0.025, 0.12, abs(p.x + skew * 0.20 * p.y))) *
                  smoothstep(0.52, 1.0, -p.y) * (1.0 - smoothstep(track * 0.2, track, -p.y));
    trail *= smoothstep(0.8, 1.8, track);
    float coverage = max(outline, trail * 0.38) * wetness;
    [branch]
    if (coverage < 0.003)
        return 0;

    float2 normal = q / max(r, 0.001);
    float bulge = r * (1.85 - 0.85 * saturate(r));
    float2 lens = -normal * (bulge * outline * 0.61);
    lens.x += trail * sign(p.x) * 0.16;
    float2 bent = screen + lens * (uDropShape.z / uScreenSize);
    // Refraction bends the wallpaper, with a brighter reflection toward the top left.
    float3 scene = FrostColor(Wallpaper(bent), Mist(bent, uMistDrift));
    float facing = dot(normal, float2(-0.63, -0.78));
    float rim = smoothstep(0.66, 0.94, r);
    float glint = rim * smoothstep(0.65, 0.985, facing) * 0.47;
    float innerGlint = (1.0 - smoothstep(0.08, 0.28, length((q - float2(-0.34, -0.46)) * float2(1.25, 2.05)))) * 0.41;
    float darkEdge = rim * smoothstep(0.0, 0.85, -facing) * 0.32;
    float returnLight = rim * smoothstep(0.80, 1.0, -facing) * 0.19;
    float reflection = (glint + innerGlint + returnLight) * bevel * outline + trail * 0.25;
    scene *= 1.0 - (0.10 + darkEdge) * outline * bevel;
    scene += (1.0 - scene) * float3(0.68, 0.81, 0.96) * reflection;
    return float4(saturate(scene) * coverage, coverage);
}

technique GlassFog
{
    pass DrawFog { PixelShader = compile ps_3_0 FogPS(); }
}

technique FrontVeil
{
    pass DrawVeil { PixelShader = compile ps_3_0 FrontVeilPS(); }
}

technique LogoRelief
{
    pass DrawLogo { PixelShader = compile ps_3_0 LogoReliefPS(); }
}

technique Meltwater
{
    pass DrawWater { PixelShader = compile ps_3_0 WaterPS(); }
}

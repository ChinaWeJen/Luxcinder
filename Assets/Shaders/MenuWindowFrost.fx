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
texture uRuinsTitle;
sampler RuinsTitle : register(s2) = sampler_state
{
    Texture = <uRuinsTitle>;
    MinFilter = Point;
    MagFilter = Point;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uRuinsPillarMask;
sampler RuinsPillar : register(s3) = sampler_state
{
    Texture = <uRuinsPillarMask>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

texture uCavePassage;
sampler CavePassage : register(s4) = sampler_state
{
    Texture = <uCavePassage>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uCaveForeground;
sampler CaveForeground : register(s5) = sampler_state
{
    Texture = <uCaveForeground>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float2 uCurrentCover;
float3 uCaveTravel; // camera distance, vertical direction, elapsed fraction
float2 uCaveShake;
float uMountainWeather;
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
float2 uRuinsTitleOpacity;
float4 uRuinsTitleRect;
float4 uRuinsPillarRect;
float3 uRuinsTitleResponse;

float3 RuinsTitleOver(float3 scene, float2 wallUv, float opacity)
{
    float2 inkUv = (wallUv - uRuinsTitleRect.xy) / uRuinsTitleRect.zw;
    [branch]
    if (any(inkUv < 0.0) || any(inkUv >= 1.0))
        return scene;

    float4 ink = tex2Dlod(RuinsTitle, float4(inkUv, 0, 0));
    [branch]
    if (ink.a <= 0.0)
        return scene;

    // The pillar matte is fixed in wallpaper space while both letter groups drift together.
    float2 pillarUv = (wallUv - uRuinsPillarRect.xy) / uRuinsPillarRect.zw;
    float cover = 0.0;
    if (all(pillarUv >= 0.0) && all(pillarUv < 1.0))
        cover = tex2Dlod(RuinsPillar, float4(pillarUv, 0, 0)).a;

    float reflectedLight = smoothstep(0.43, 0.68, wallUv.y) * (1.0 - smoothstep(0.48, 0.67, wallUv.x));
    float focus = uRuinsTitleResponse.x * (1.0 - uRuinsTitleResponse.y * 0.60);
    float flareTime = uRuinsTitleResponse.z;
    float flare = (1.0 - smoothstep(0.04, 0.17, abs(inkUv.x + 0.18 * inkUv.y - lerp(-0.15, 1.38, flareTime)))) *
        (1.0 - smoothstep(0.62, 1.0, flareTime));
    float3 letter = ink.rgb * (0.98 + 0.12 * focus + 0.28 * flare);
    letter += float3(0.045, 0.12, 0.17) * (reflectedLight * 0.38 + focus * 0.38 + flare * 0.46);
    return lerp(scene, saturate(letter), opacity * (1.0 - cover) * ink.a);
}

float3 Wallpaper(float2 uv)
{
    float2 currentUv = (uv - 0.5) * uCurrentCover + 0.5;
    float3 current = tex2Dlod(CurrentScene, float4(currentUv, 0, 0)).rgb;
    [branch]
    if (uRuinsTitleOpacity.x > 0.0)
        current = RuinsTitleOver(current, currentUv, uRuinsTitleOpacity.x);
    return current;
}

float3 FrostColor(float3 scene, float mist)
{
    return lerp(scene, float3(0.61, 0.70, 0.80), mist);
}

float CaveZoom(float depth)
{
    return 1.0 - 0.035 * sin(depth * 3.141593) - length(uCaveShake) * 2.43;
}

float SnowCoverage(float2 uv)
{
    if (uCaveTravel.y == 0.0)
        return uMountainWeather;

    float depth = uCaveTravel.y > 0.0 ? uCaveTravel.x : 1.0 - uCaveTravel.x;
    if (depth <= 0.0)
        return 1.0;

    const float ruinsTop = 1.0 + 2060.0 / 720.0;
    float y = (uv.y - 0.5) * uCurrentCover.y * CaveZoom(depth) + 0.5 + uCaveShake.y + depth * ruinsTop;
    return (1.0 - smoothstep(0.88, 1.0, y)) * smoothstep(0.0, 0.20, 1.0 - depth * ruinsTop);
}

float3 CaveWallpaper(float2 uv)
{
    // The passage is 2060 pixels tall relative to a 720-pixel wallpaper.
    const float caveHeight = 2060.0 / 720.0;
    const float ruinsTop = 1.0 + caveHeight;
    bool descending = uCaveTravel.y > 0.0;
    float travel = uCaveTravel.x;
    float depth = descending ? travel : 1.0 - travel;
    float2 cover = uCurrentCover;
    float zoom = CaveZoom(depth);
    float2 shake = uCaveShake * float2(uScreenSize.y / uScreenSize.x, 1.0);
    float2 wall = (uv - 0.5) * cover * zoom + 0.5 + shake;
    float y = wall.y + depth * ruinsTop;
    float3 scene;

    [branch]
    if (y <= 1.0)
    {
        float2 at = float2(wall.x, y);
        scene = descending ? tex2Dlod(CurrentScene, float4(at, 0, 0)).rgb :
            tex2Dlod(IncomingScene, float4(at, 0, 0)).rgb;
    }
    else if (y < ruinsTop)
    {
        float2 at = float2(wall.x, (y - 1.0) / caveHeight);
        scene = tex2Dlod(CavePassage, float4(at, 0, 0)).rgb;
        [branch]
        if (y < 1.32)
        {
            // Carry the live river and snow bank through the soft join using the same wallpaper frame.
            float lip = y - 1.0;
            float bank = smoothstep(0.40, 0.67, wall.x);
            float bend = sin(lip * 2.1) * lerp(0.23, 0.08, bank);
            float2 runoff = float2(wall.x + bend, 1.0 - lip * 0.39);
            float3 edge = descending ? tex2Dlod(CurrentScene, float4(runoff, 0, 0)).rgb :
                tex2Dlod(IncomingScene, float4(runoff, 0, 0)).rgb;
            scene = lerp(scene, edge * (1.0 - 0.18 * smoothstep(0.0, 0.32, lip)),
                1.0 - smoothstep(0.0, 0.32, lip));
        }

        float frontY = at.y + (depth - 0.5) * 0.23;
        float4 rubble = tex2Dlod(CaveForeground, float4(wall.x, frontY, 0, 0));
        float parallaxFade = smoothstep(0.05, 0.18, at.y) * (1.0 - smoothstep(0.81, 0.99, at.y));
        scene = lerp(scene, rubble.rgb, rubble.a * parallaxFade);

        [branch]
        if (ruinsTop - y < 0.065)
        {
            float2 edgeAt = float2(wall.x, 0.0);
            float3 edge = descending ? tex2Dlod(IncomingScene, float4(edgeAt, 0, 0)).rgb :
                tex2Dlod(CurrentScene, float4(edgeAt, 0, 0)).rgb;
            scene = lerp(scene, edge, 1.0 - smoothstep(0.0, 0.065, ruinsTop - y));
        }
    }
    else
    {
        float2 at = float2(wall.x, y - ruinsTop);
        scene = descending ? tex2Dlod(IncomingScene, float4(at, 0, 0)).rgb :
            tex2Dlod(CurrentScene, float4(at, 0, 0)).rgb;
        float title = descending ? uRuinsTitleOpacity.y : uRuinsTitleOpacity.x;
        [branch]
        if (title > 0.0)
            scene = RuinsTitleOver(scene, at, title);
        return scene;
    }

    // Passage vapor clears at the exit into the rainy ruins.
    float time = uCaveTravel.z;
    float arriving = smoothstep(0.38, 0.54, time) * (1.0 - smoothstep(0.70, 0.98, time));
    float dividingLine = (descending ? ruinsTop : 1.0) - depth * ruinsTop - shake.y;
    float mouth = (dividingLine - 0.5) / max(cover.y * zoom, 0.01) + 0.5;
    float height = lerp(descending ? 0.88 : 0.12, saturate(mouth - uCaveTravel.y * 0.27),
        smoothstep(0.45, 0.69, time));
    float2 air = uv * float2(4.0, 5.4) - uMistDrift * float2(3.4, 1.1);
    float folds = MistNoise(air);
    float wisps = MistNoise(air * float2(1.7, 1.3) + 13.6);
    float thickness = smoothstep(0.18, 0.86, folds * 0.72 + wisps * 0.28);
    float gap = uv.y - height + (folds - 0.5) * 0.23;
    float plume = 1.0 - smoothstep(0.03, 0.38, abs(gap));
    float seamMist = (1.0 - smoothstep(0.01, 0.19, abs(y - 1.0))) * 0.14
        * smoothstep(0.0, 0.075, depth);
    float passageEdge = 1.0 - smoothstep(ruinsTop - 0.18, ruinsTop, y);
    float fog = (plume * (0.09 + thickness * 0.49) * arriving * passageEdge + seamMist * thickness)
        * (1.0 - smoothstep(0.67, 0.87, depth));
    float3 vapor = descending ? float3(0.25, 0.35, 0.45) : float3(0.37, 0.46, 0.58);
    return lerp(scene, vapor, fog);
}

float4 FogPS(float2 uv : TEXCOORD0) : COLOR0
{
    float glassMist = 0.0;
    float snow = SnowCoverage(uv);
    [branch]
    if (snow > 0.0)
        glassMist = saturate(Mist(uv, uMistDrift) +
            CrossingMist(uv, uMistDrift, uRibbonHeight) * uSceneDepth * 0.38) * snow;
    [branch]
    if (uCaveTravel.y != 0.0)
    {
        float time = uCaveTravel.z;
        float mist = glassMist;
        float3 moving = CaveWallpaper(uv);
        float softEdge = (1.0 - smoothstep(0.0, 0.08, time)) + smoothstep(0.94, 1.0, time);
        [branch]
        if (softEdge > 0.0 && mist > 0.018)
        {
            float2 offset = (1.0 + mist * 28.0) / uScreenSize;
            float3 scattered = (CaveWallpaper(uv + offset * float2(0.92, 0.40)) +
                                CaveWallpaper(uv + offset * float2(-0.38, 0.97)) +
                                CaveWallpaper(uv - offset * float2(0.76, 0.83))) / 3.0;
            moving = lerp(moving, scattered, saturate(mist * 3.4) * softEdge);
        }
        return float4(FrostColor(moving, mist), 1.0);
    }

    float3 scene = Wallpaper(uv);
    float mist = glassMist;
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
    float opacity = saturate(ribbon * 0.84 + coast * 0.23) * SnowCoverage(uv);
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
    float3 sampleColor;
    [branch]
    if (uCaveTravel.y != 0.0)
        sampleColor = CaveWallpaper(bent);
    else
        sampleColor = Wallpaper(bent);
    float3 scene = sampleColor;
    float snow = SnowCoverage(bent);
    [branch]
    if (snow > 0.0)
        scene = FrostColor(scene, Mist(bent, uMistDrift) * snow);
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

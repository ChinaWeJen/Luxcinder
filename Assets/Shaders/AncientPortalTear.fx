// Rebuild with Tools/fxc/rebuild-xnb.ps1 -NoPreshaders (/Op). Uniform lifecycle
// branches must execute in the pixel shader, not the FNA effect preshader path.
float4x4 MatrixTransform;
float2 uSize;
float2 uPadding;
float2 uTextureSize;
float2 uTextureCenter;
float uTime;
float uTick;
float uReveal;
float uFormation;
float uSteady;
float uRimStrength;
float uNightFactor; // 0 in daylight, 1 at deep night.
float4 uLightBeats; // Cut, liquid fusion, full opening, ejection.
float4 uFieldLayout; // Padding XY, baked field dimensions ZW.
float4 uRevealLayout; // Padding XY, logical distance-field dimensions ZW.
float4 uDrops[28]; // Plane-space center XY, growing radius Z, fusion distance W.
float2 uView; // Cos/sin of the artwork's shallow yaw toward screen-left.
float2 uEdgeState; // X: diffuse boundary blend; Y: remaining cross energy.
float4 uCrossJoin; // Settling, four-arm growth, gathering power, point intro enabled.
float4 uCrossSource; // Aperture-center offset XY (zero for point intro), unused Z, core width W.
float4 uStageA;
float4 uStageB;
float4 uCharacter;
float4 uRebound; // Contact XY in the aperture, compression, release age + 1 (zero when inactive).
float4 uCollapseWave; // Crystal position, shock radius and delayed dissolve progress.
float4 uStoneSources[16]; // Actual stone/void contact XY and inward plane normal ZW.
float4 uStoneColors[16]; // Stone face color sampled behind the atlas outlines.

sampler uImage0 : register(s0);
sampler uRevealField : register(s1);
sampler uVolume : register(s2);
sampler uBoundary : register(s4);
sampler uSurface : register(s5);
sampler uArchitecture : register(s6);

struct VSInput { float4 Color : COLOR0; float3 Position : POSITION0; float2 UV : TEXCOORD0; };
struct PSInput { float4 Position : POSITION0; float2 Pixel : TEXCOORD0; };
PSInput VSMain(VSInput input)
{
    PSInput output;
    output.Position = mul(float4(input.Position, 1), MatrixTransform);
    output.Pixel = input.Position.xy;
    return output;
}

// Packed value-noise lattice: G(x,y) = R(x+37,y+17). One filtered lookup
// interpolates two adjacent Z planes, independent of sprite alpha conventions.
float N3(float3 p)
{
    float3 cell = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    float2 uv = (cell.xy + float2(37, 17) * cell.z + f.xy + 0.5) / 256;
    float2 n = tex2Dlod(uVolume, float4(uv, 0, 0)).rg;
    return lerp(n.r, n.g, f.z);
}
float Fbm(float3 p)
{
    return N3(p) * 0.53 + N3(p * 2.03 + 19.1) * 0.27 +
        N3(p * 4.11 - 7.3) * 0.13 + N3(p * 8.23 + 3.7) * 0.07;
}
float2 Hash22(float2 p)
{
    return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)))) * 43758.5453);
}
float Ease(float t) { t = saturate(t); return t * t * (3 - 2 * t); }
float Impulse(float tick, float start, float duration)
{
    return step(start, tick) * pow(saturate(1 - (tick - start) / duration), 3);
}
float Activity()
{
    return Ease((uTick - uStageA.z) / 36) * (1 - Ease((uReveal - 0.58) / 0.38));
}
float2 Local(PSInput input) { return input.Pixel - uPadding - uSize * 0.5; }
float2 FieldUV(float2 pixel) { return (pixel + uFieldLayout.xy) / uFieldLayout.zw; }
float3 BoundaryField(float2 pixel) { return tex2Dlod(uBoundary, float4(FieldUV(pixel), 0, 0)).rgb; }
float InnerDistance(float2 pixel) { return (BoundaryField(pixel).r - 0.5) * 64; }
float CollapsePower()
{
    return 1 - Ease(uCollapseWave.w);
}

float2 CollapseMotion(float2 pixel)
{
    float t = uCollapseWave.w;
    float2 q = pixel - uSize * 0.5;
    float2 p = pixel / float2(51, 68);
    float2 eddies = float2(N3(float3(p + float2(t * 1.2, 0), 2.8)),
        N3(float3(p + float2(9.5, -t * 1.55), 6.3))) - 0.5;
    float2 turn = float2(-q.y, q.x) / (80 + length(q));
    return (eddies * 52 + turn * 16) * Ease(t / 0.42);
}

float4 CollapseClip(PSInput input) : COLOR0
{
    float t = uCollapseWave.w;
    if (t >= 1) return 0;
    float2 pixel = input.Pixel - uPadding;
    float2 q = pixel + CollapseMotion(pixel);
    float broad = N3(float3(q / float2(54, 69), 3.7));
    float detail = N3(float3(q / float2(22, 31), 11.2));
    float grain = N3(float3(q / float2(9, 14) + float2(0, t), 5.1));
    float field = saturate(0.5 + (broad * 0.66 + detail * 0.25 + grain * 0.09 - 0.5) * 1.5);
    float threshold = lerp(-0.08, 1.08, t * (1.22 - 0.22 * t));
    float coverage = smoothstep(threshold - 0.08, threshold + 0.08, field);
    return float4(0, 0, 0, coverage * (1 - Ease((t - 0.68) / 0.32)));
}
float EdgeDistance(float2 q)
{
    float2 uv = (q + uSize * 0.5 + uRevealLayout.xy) / uRevealLayout.zw;
    float d = tex2Dlod(uRevealField, float4(uv, 0, 0)).r;
    // Clamp sampling only beyond the padded field, then extrapolate distance.
    return d + length((uv - saturate(uv)) * uRevealLayout.zw);
}
float SmoothUnion(float a, float b, float radius)
{
    float h = saturate(0.5 + 0.5 * (b - a) / radius);
    return lerp(b, a, h) - radius * h * (1 - h);
}

// Evaluated once into a local 2x floating-point target. Every subsequent pass
// samples the same field instead of reevaluating the liquid for each layer.
float4 RevealField(PSInput input) : COLOR0
{
    if (uTick <= uStageA.z) return float4(512, 0, 0, 1);
    if (uTick >= uStageB.y) return float4(-64, 0, 0, 1);
    float2 q = Local(input) / float2(uView.x, 1);
    // Fixed domain distortion makes rounded lobes irregular without ever
    // retracting an exposed pixel. Only the surface light rolls with time.
    q += float2(N3(float3(q / 18, 4.7)), N3(float3(q / 23 + 7.2, 13.1))) * 8 - 4;
    float cut = Ease((uTick - uStageA.z) / (uStageA.w - uStageA.z));
    float2 extent = max(float2(uSize.x / uView.x * 0.62, uSize.y * 0.48) * cut, 0.01);
    float vertical = max(abs(q.x) - (2 + 9 * (1 - saturate(abs(q.y) / extent.y))) * cut,
        abs(q.y) - extent.y);
    float horizontal = max(abs(q.y) - (2 + 12 * (1 - saturate(abs(q.x) / extent.x))) * cut,
        abs(q.x) - extent.x);
    float d = SmoothUnion(vertical, horizontal, 2.5);
    [loop] for (int i = 0; i < 28; i++)
        d = SmoothUnion(d, length(q - uDrops[i].xy) - uDrops[i].z, uDrops[i].w);
    return float4(d, 0, 0, 1);
}

float3 Twinkles(float2 pixel)
{
    float2 grid = float2(5, 7);
    float2 uv = pixel / uSize * grid;
    float2 seed = Hash22(floor(uv) + 19);
    float2 local = (frac(uv) - (0.18 + seed * 0.64)) * uSize / grid;
    float pulse = pow(saturate(sin(uTime * (0.7 + seed.y) + seed.x * 19)), 8);
    float center = exp(-dot(local, local) * 1.4);
    float rays = exp(-abs(local.x) * 3 - abs(local.y) * 0.8) + exp(-abs(local.y) * 3 - abs(local.x) * 0.8);
    return float3(0.61, 0.30, 0.88) * (center + rays * 0.30) * pulse * uReveal * 0.6;
}

float2 RotateSpace(float2 p, float angle)
{
    float s, c;
    sincos(angle, s, c);
    return float2(p.x * c - p.y * s, p.x * s + p.y * c);
}

float2 WarpSpace(float2 p, float depth)
{
    float2 center = float2(sin(uTime * 0.13) * 0.055, cos(uTime * 0.17) * 0.035);
    float2 relative = p - center;
    float curl = N3(float3(relative * 4.7 + depth * 1.4, uTime * 0.09)) - 0.5;
    float twist = (0.10 * sin(uTime * 0.21 + depth * 1.8) + curl * 0.30) *
        exp(-dot(relative, relative) * 2.4);
    return center + RotateSpace(relative, twist);
}

float2 IdleSpaceFlow(float2 p)
{
    float2 upper = float2(-0.10, -0.20) + float2(sin(uTime * 0.69), cos(uTime * 0.53)) * float2(0.13, 0.09);
    float2 lower = float2(0.09, 0.21) + float2(cos(uTime * 0.57), sin(uTime * 0.77)) * float2(0.12, 0.08);

    // Add the two displacements in the same domain so their shear does not compound.
    float2 first = p - upper;
    float2 second = p - lower;
    float spinA = (0.88 + 0.24 * sin(uTime * 1.19)) * exp(-dot(first, first) * 9.0);
    float spinB = (0.95 + 0.22 * cos(uTime * 0.91)) * exp(-dot(second, second) * 8.2);
    float2 swirl = (RotateSpace(first, spinA) - first) + (RotateSpace(second, -spinB) - second);
    float3 eddies = float3(p * 7.0 + uTime * float2(0.27, -0.21), uTime * 0.36);
    float2 drift = float2(N3(eddies), N3(eddies + float3(9.2, 4.7, 5.8))) - 0.5;
    return swirl * 0.51 + drift * 0.043;
}

float2 InwardEdgeFlow(float2 pixel, float2 planeScale)
{
    float2 offset = (pixel - uSize * 0.5) / planeScale;
    float2 radial = offset / max(length(offset), 1);
    float left = 1 - smoothstep(-0.22, 0.22, radial.x);
    float inset = -InnerDistance(pixel);
    float width = lerp(9, 28, left);
    float falloff = smoothstep(0, 3, inset) * (1 - smoothstep(4, width, inset));
    float angle = atan2(radial.y, radial.x);
    float phase = angle * 5 - uTime * 1.35 + inset * 0.14;
    float packet = 0.55 + 0.45 * sin(phase);
    float pull = lerp(1.7, 6.5, left) * (0.65 + 0.35 * packet);
    float curl = lerp(2.8, 10.5, left) * packet;
    float2 tangent = float2(-radial.y, radial.x);
    // Sampling outward moves the visible texture inward while the mask stays fixed.
    return (radial * pull + tangent * curl) * planeScale * falloff;
}

float4 Depth(PSInput input) : COLOR0
{
    float2 planeScale = float2(uView.x, 1);
    float2 membraneDelta = (input.Pixel - uRebound.xy) / planeScale;
    float contactRadius = length(membraneDelta);
    float releaseAge = max(uRebound.w - 1, 0);
    float released = step(0.5, uRebound.w);
    float charge = max(uRebound.z, released * (1 - smoothstep(0, 13, releaseAge)));
    float depression = exp(-dot(membraneDelta, membraneDelta) / 5100) * charge;
    // Keep the compression continuous at release, then send a broad refraction wave across the aperture.
    float waveLife = released * smoothstep(0, 6, releaseAge) * (1 - smoothstep(17, 58, releaseAge));
    float waveFront = contactRadius - (12 + releaseAge * 4.0);
    float band = exp(-pow(waveFront / (20 + releaseAge * 0.32), 2)) * waveLife;
    float wave = sin(waveFront * 0.105) * band;
    float2 radial = membraneDelta / max(14, contactRadius);
    float2 displaced = input.Pixel + planeScale * (membraneDelta * depression * 0.94 + radial * wave * 17);
    if (uCollapseWave.z >= 0)
    {
        float2 fromCrystal = input.Pixel - uCollapseWave.xy;
        float distance = length(fromCrystal);
        float front = (distance - uCollapseWave.z) / 11;
        displaced += fromCrystal / max(1, distance) * (9 * exp(-front * front));
    }
    if (uCollapseWave.w > 0)
        displaced += CollapseMotion(input.Pixel);
    float2 pixelsPerUnit = uSize.y * planeScale;
    float2 samplePixel = displaced;
    float chaos = uTick < 0 ? 1 : smoothstep(uStageB.z + 16, uStageB.z + 90, uTick);
    if (chaos > 0)
    {
        float2 domain = (displaced - uSize * 0.5) / pixelsPerUnit;
        float contactDamping = 1 - 0.50 * max(depression, band);
        float edgeDamping = 1 - 0.80 * smoothstep(0.37, 0.55, abs(domain.y));
        float2 interiorFlow = IdleSpaceFlow(domain) * pixelsPerUnit * edgeDamping;
        float2 edgeFlow = InwardEdgeFlow(input.Pixel, planeScale);
        samplePixel += (interiorFlow + edgeFlow) * (chaos * contactDamping);
    }
    float2 p = (samplePixel - uTextureCenter) / pixelsPerUnit;
    float2 artUV = (samplePixel - uTextureCenter) / uTextureSize + 0.5;
    float2 drift = float2(uTime * 0.06, -uTime * 0.085);
    float warp = Fbm(float3(p * 3 + drift, uTime * 0.12));
    float3 accum = 0;
    float transmittance = 1;
    [loop] for (int i = 0; i < 8; i++)
    {
        float z = i * 0.19;
        float2 perspective = WarpSpace(p, z) * (1 + z * 1.3) + float2(z * uView.y * 0.14, 0);
        float3 samplePoint = float3(perspective * 6 + drift + (warp - 0.5) * 1.8, z * 3 - uTime * 0.24);
        float field = Fbm(samplePoint);
        float density = smoothstep(0.35, 0.74, field) * 0.20;
        float filament = pow(saturate(1 - abs(field - 0.56) * 19), 4);
        float hollow = smoothstep(0.025, 0.25, length(perspective) + (warp - 0.5) * 0.06);
        float3 light = lerp(float3(0.12, 0.018, 0.30), float3(0.58, 0.045, 0.64), field);
        light += float3(0.12, 0.13, 0.45) * filament * 0.42;
        accum += transmittance * density * light * hollow;
        transmittance *= 1 - density;
    }
    float maturity = smoothstep(0.50, 0.98, uReveal);
    float2 refraction = float2(warp - 0.5, N3(float3(p * 4 - drift, uTime * 0.16)) - 0.5) * 0.011;
    float2 artTwist = (WarpSpace(p, 0.85) - p) * pixelsPerUnit / uTextureSize;
    float2 artSample = artUV + artTwist * 0.85 + refraction * planeScale;
    // A reflected overrun keeps strong bends from pinning to the texture's outermost texels.
    if (chaos > 0) artSample = 1 - abs(frac(artSample * 0.5) * 2 - 1);
    float3 art = tex2D(uImage0, artSample).rgb;
    art = art * float3(0.74, 0.86, 0.94) + art.b * float3(0.0, 0.07, 0.0);
    float3 tear = float3(0.004, 0.003, 0.021) + accum * 2.2;
    tear += art * (0.05 + maturity * 0.65);
    tear = lerp(tear, art, maturity * 0.52);
    float well = exp(-dot(p * float2(4.4, 3.1), p * float2(4.4, 3.1)));
    // A brief deepening of the center at full opening, followed by soft relief.
    // Only the material changes; character coverage never contracts.
    tear *= 1 - well * uLightBeats.z * 0.48;
    tear *= 1 - depression * 0.31;
    tear += float3(0.075, 0.095, 0.21) * band * (0.28 + 0.72 * abs(wave));
    float2 starPixel = lerp(displaced, samplePixel, 0.35) - (uTextureCenter - uSize * 0.5) * 0.35;
    float vaporFade = 1 - 0.48 * Ease((uCollapseWave.w - 0.18) / 0.68);
    return float4((tear + Twinkles(starPixel)) * vaporFade, 1);
}

float4 CharacterLight(PSInput input) : COLOR0
{
    float2 d = input.Pixel - uCharacter.xy;
    float radius = max(uCharacter.w, 1);
    float core = exp(-dot(d, d) / 2.0);
    float halo = exp(-dot(d, d) / (radius * radius * 0.22));
    float rays = exp(-abs(d.x) * 2.1 - abs(d.y) / radius * 4) + exp(-abs(d.y) * 2.1 - abs(d.x) / radius * 4);
    float3 color = float3(0.65, 0.87, 1) * core + float3(0.12, 0.27, 0.75) * halo * 0.24;
    color += float3(0.35, 0.60, 1) * rays * 0.5;
    return float4((1 - exp(-color)) * uCharacter.z, 0);
}

// Broad layered illumination behind the structure. The aperture itself stays
// masked by masonry; only this soft field is allowed to travel into the night.
float4 NightGlow(PSInput input) : COLOR0
{
    if (uFormation < 0.001 || uReveal < 0.001) return 0;
    float2 q = Local(input);
    float2 projected = float2((q.x + 15 * uView.y) / uView.x, q.y);
    float intensity = max(uLightBeats.x, max(uLightBeats.y * 0.6, max(uLightBeats.z * 0.8, uLightBeats.w)));
    float scale = 0.82 + uNightFactor * 0.18 + intensity * 0.09;
    float2 broadP = projected / (float2(250, 305) * scale);
    float2 nearP = projected / (float2(144, 211) * scale);
    float broad = exp(-dot(broadP, broadP) * 1.8);
    float near = exp(-dot(nearP, nearP) * 1.8);
    float noise = Fbm(float3(projected / 84, uTime * 0.11));
    float2 canvas = uSize + uPadding * 2;
    float2 canvasBorder = min(input.Pixel, canvas - input.Pixel);
    float canvasFeather = smoothstep(0, 72, min(canvasBorder.x, canvasBorder.y));
    float outerFade = 1 - smoothstep(0.72, 1.30, length(broadP));
    float breathing = 0.94 + 0.06 * sin(uTime * 1.1 + noise * 2);
    float angular = atan2(projected.y, projected.x);
    float fan = pow(saturate(0.5 + 0.5 * sin(angular * 5 - uTime * 0.2 + noise * 4)), 6);
    float radius = length(projected * float2(1, 0.86));
    float fusionAge = (uTick - uStageB.x) / 110;
    float openingAge = (uTick - uStageB.y) / 100;
    float waveA = exp(-pow((radius - (25 + saturate(fusionAge) * 205)) / 18, 2)) * uLightBeats.y;
    float waveB = exp(-pow((radius - (20 + saturate(openingAge) * 250)) / 24, 2)) * uLightBeats.z;
    float ripple = (waveA + waveB) * smoothstep(0.28, 0.70, noise) * (0.2 + fan * 0.8);
    float2 groundP = (projected - float2(-20, uSize.y * 0.5 + 56)) / float2(190, 32);
    float ground = exp(-dot(groundP, groundP) * 1.8);
    float3 color = float3(0.075, 0.026, 0.18) * broad + float3(0.14, 0.035, 0.27) * near;
    color += float3(0.04, 0.04, 0.13) * fan * broad * (0.18 + intensity * 0.60);
    color += float3(0.11, 0.075, 0.29) * ripple * 0.80;
    color += float3(0.10, 0.025, 0.18) * ground * (0.55 + noise * 0.3);
    color *= (0.80 + noise * 0.3) * (0.04 + uNightFactor * 0.96) * uFormation *
        breathing * (0.85 + intensity * 0.65) * canvasFeather * outerFade;
    // Additive radiance avoids tinting empty space with an opaque purple fog.
    return float4(1 - exp(-color), 0) * CollapsePower();
}

float4 ApertureClip(PSInput input) : COLOR0
{
    float d = EdgeDistance(Local(input));
    // The fixed, inward feather preserves monotonic coverage, including NPCs.
    float coverage = saturate(-d / 1.5);
    return float4(0, 0, 0, coverage);
}

float4 Rim(PSInput input) : COLOR0
{
    float2 pixel = input.Pixel - uPadding;
    float2 q = Local(input);
    float signedDistance = EdgeDistance(q);
    float d = abs(signedDistance);
    float opening = 1 - smoothstep(0, 3, InnerDistance(pixel));
    if (d > 28 || opening < 0.001) return 0;
    float2 uv = pixel / uSize;
    float grain = N3(float3(pixel / 5, uTime * 6));
    float pulse = 0.68 + grain * 0.38;
    float core = exp(-d * d * 3.5);
    float sheath = exp(-d * d * 0.28);
    float halo = exp(-d * 0.16);
    float branchField = Fbm(float3(uv * float2(29, 45), uTime * 1.2));
    float branch = pow(saturate(1 - abs(branchField - 0.51) * 25), 4) * exp(-d * 0.12);
    float3 color = float3(0.10, 0.22, 0.85) * halo * 0.25;
    color += float3(0.13, 0.44, 1) * sheath * pulse;
    color += float3(0.76, 0.93, 1) * core * (0.85 + grain * 0.5);
    color += float3(0.16, 0.39, 0.92) * branch * 0.45;
    float3 electric = 1 - exp(-color * (1.4 + uNightFactor * 0.35));
    // Shade the fused silhouette, never each seed circle. A dark inner lip,
    // projected normal and broken grazing light give the liquid real thickness.
    float2 gradient = float2(EdgeDistance(q + float2(1, 0)) - EdgeDistance(q - float2(1, 0)),
        EdgeDistance(q + float2(0, 1)) - EdgeDistance(q - float2(0, 1)));
    float2 normal = normalize(gradient + 0.0001);
    float grazing = saturate(dot(normal, normalize(float2(-0.65, -0.76))) * 0.5 + 0.5);
    float3 p = float3(pixel / 23, uTime * 0.25);
    float billow = Fbm(p);
    float width = 3.5 + billow * 5;
    float softBank = exp(-pow((signedDistance - 0.6) / width, 2));
    float brokenLight = smoothstep(0.29, 0.68, billow) * (0.22 + grazing * 0.78);
    float3 diffuse = float3(0.25, 0.085, 0.47) * softBank * (0.10 + brokenLight * 0.82);
    diffuse += float3(0.14, 0.065, 0.30) * exp(-d * 0.13) * brokenLight * 0.28;
    float lip = exp(-pow((signedDistance + 3.2) / 3.7, 2)) * uEdgeState.x * 0.66;
    float fade = opening * uRimStrength;
    float nightBoost = 1 + uNightFactor * 0.32;
    return float4((lerp(electric, diffuse, uEdgeState.x) + float3(0.009, 0.002, 0.020) * lip) * fade * nightBoost, lip * fade);
}

float4 AtmosphereLayer(PSInput input, bool foreground)
{
    float activity = max(Activity(), max(uSteady * uNightFactor * 0.16,
        uLightBeats.y * 0.12 + uLightBeats.z * 0.24));
    float softActivity = uEdgeState.x * (1 - Ease((uReveal - 0.80) / 0.20));
    if (activity + softActivity < 0.001) return 0;
    float escape = 1;
    if (foreground)
    {
        float inner = InnerDistance(input.Pixel - uPadding);
        escape = smoothstep(-2, 8, inner) * (1 - smoothstep(21, 32, inner));
        if (escape * activity < 0.001) return 0;
    }
    float2 q = Local(input);
    float2 horizontal = q / float2(185, 83);
    float2 vertical = q / float2(82, 205);
    float envelope = max(exp(-dot(horizontal, horizontal) * 2.0), exp(-dot(vertical, vertical) * 2.0));
    float edge = EdgeDistance(q);
    float exterior = smoothstep(-8, 15, edge);
    float diffuseEdge = exp(-abs(edge) * 0.115) * softActivity;
    if (envelope * exterior + diffuseEdge < 0.008) return 0;
    float3 accum = 0;
    float transmittance = 1;
    float3 drift = float3(uTime * 0.12, uTime * 0.27, -uTime * 0.13);
    float2 basePoint = q / (55 * float2(uView.x, 1));
    float warp = Fbm(float3(basePoint * 0.7, uTime * 0.11));
    [loop] for (int i = 0; i < 12; i++)
    {
        float z = (i + 0.5) / 12.0 * 2 - 1;
        float3 p = float3(basePoint + float2(warp - 0.5 + z * uView.y * 0.55, 0.5 - warp) * 1.3, z * 1.8) + drift;
        float field = Fbm(p * 1.65);
        float curl = N3(p * 5.2 + field * 1.9);
        float density = smoothstep(0.37, 0.68, field + curl * 0.065);
        density *= envelope * exterior * exp(-z * z * 2.2) * 0.19;
        float litDensity = Fbm(p * 1.65 + float3(-0.11, -0.16, 0.16));
        float silver = saturate((field - litDensity) * 5 + 0.16);
        float illumination = exp(-max(edge, 0) * 0.025) * (0.45 + silver);
        float3 light = float3(0.045, 0.052, 0.075) + float3(0.16, 0.26, 0.50) * illumination;
        light += float3(0.14, 0.04, 0.17) * (0.25 + field * 0.4);
        accum += transmittance * density * light;
        transmittance *= 1 - density;
    }
    float2 canvas = uSize + uPadding * 2;
    float2 border = min(input.Pixel, canvas - input.Pixel);
    float feather = smoothstep(0, 22, min(border.x, border.y));
    float opacity = (1 - transmittance) * activity * feather;
    float breakup = smoothstep(0.23, 0.76, Fbm(float3(q / 27, uTime * 0.23)));
    float3 softLight = float3(0.25, 0.06, 0.45) * diffuseEdge * (0.25 + breakup * 0.75);
    if (foreground)
    {
        // Only wisps which have escaped the aperture pass over the masonry.
        // The cut's own halo is deliberately absent from the foreground layer.
        float wisps = smoothstep(0.36, 0.68, breakup) * escape * 0.48;
        return float4(accum * activity * 1.55 * feather * wisps, opacity * 0.85 * wisps);
    }
    return float4((accum * activity * 1.55 + softLight) * feather, opacity * 0.85);
}
float4 Atmosphere(PSInput input) : COLOR0 { return AtmosphereLayer(input, false) * CollapsePower(); }
float4 AtmosphereOutside(PSInput input) : COLOR0 { return AtmosphereLayer(input, true) * CollapsePower(); }

float4 Architecture(PSInput input) : COLOR0
{
    if (uFormation < 0.001) return 0;
    float2 pixel = input.Pixel - uPadding;
    float2 uv = FieldUV(pixel);
    float4 albedo = tex2Dlod(uArchitecture, float4(uv, 0, 0));
    float3 field = BoundaryField(pixel);
    float inner = (field.r - 0.5) * 64, outer = (field.g - 0.5) * 80;
    float arcCap = smoothstep(0.01, 0.07, field.b) * (1 - smoothstep(0.93, 0.99, field.b));
    float nearOpening = exp(-pow(max(inner, 0) / (10 + uNightFactor * 7), 2));
    float range = max(nearOpening, (1 - smoothstep(16, 36, abs(outer))) * arcCap * 0.50);
    if (albedo.a * range < 0.001) return 0;
    float3 surface = tex2Dlod(uSurface, float4(uv, 0, 0)).rgb;
    float2 normalXY = surface.rg * 2 - 1;
    float3 normal = normalize(float3(normalXY, sqrt(max(0.03, 1 - dot(normalXY, normalXY)))));
    float2 q = (pixel - uSize * 0.5) / float2(uView.x, 1);
    float3 light = normalize(float3(-q, 42));
    float diffuse = saturate(dot(normal, light));
    float3 viewNormal = float3(normal.x * uView.x - normal.z * uView.y, normal.y,
        normal.x * uView.y + normal.z * uView.x);
    float key = saturate(dot(viewNormal, normalize(float3(-0.42, -0.62, 0.72))));
    float grain = N3(float3(q * 0.033, uTime * 0.12));
    float irradiance = nearOpening * (0.75 + grain * 0.25) + arcCap * exp(-abs(outer) * 0.23) * 0.035;
    float luminance = dot(albedo.rgb, float3(0.21, 0.72, 0.07));
    float shadow = albedo.a * range * (0.06 + (1 - key) * 0.20 + (1 - surface.b) * 0.08);
    float3 emission = float3(0.13, 0.025, 0.22) * (0.22 + diffuse * 0.78) * irradiance *
        (0.26 + luminance * 0.72) * albedo.a;
    float3 halfway = normalize(light + float3(uView.y, 0, uView.x));
    float specular = pow(saturate(dot(normal, halfway)), 18) * irradiance * albedo.a;
    emission += float3(0.53, 0.24, 0.77) * specular * 0.065;
    float illumination = 1 + uNightFactor * 0.50 + uLightBeats.y * 0.22 + uLightBeats.z * 0.30;
    return float4(emission * uFormation * illumination, shadow * uFormation) * CollapsePower();
}

float4 BoundaryLayer(PSInput input, bool foreground)
{
    if (uFormation < 0.001) return 0;
    float2 pixel = input.Pixel - uPadding;
    float2 q = pixel - uSize * 0.5;
    float3 field = BoundaryField(pixel);
    float inner = (field.r - 0.5) * 64, outer = (field.g - 0.5) * 80;
    float t = field.b;
    float arcCap = smoothstep(0.01, 0.06, t) * (1 - smoothstep(0.94, 0.99, t));
    float packet = pow(0.5 + 0.5 * sin(t * 12.56637 - uTime * 0.62), 4);
    float glint = pow(0.5 + 0.5 * cos(t * 31.41593 + uTime * 0.9), 16);
    float fieldNoise = Fbm(float3(q * float2(0.045 / uView.x, 0.045), uTime * 0.27));
    float patches = smoothstep(0.34, 0.68, N3(float3(t * 31, uTime * 0.15, 37)));
    float charge = (0.045 + packet * 0.90 + glint * 0.35) * (0.26 + patches * 0.74);
    float displacedEdge = outer + (fieldNoise - 0.5) * 1.5;
    float core = exp(-displacedEdge * displacedEdge / 1.4);
    float bloom = exp(-abs(outer) * 0.17);
    float curlPhase = t * 67 - uTime * 1.6;
    float reach = (2 + packet * 17) * pow(0.5 + 0.5 * sin(curlPhase), 2);
    float curl = exp(-pow((outer - reach) / 1.15, 2)) * smoothstep(-1, 2, outer);
    curl *= (1 - smoothstep(19, 31, outer)) * (0.12 + packet * 0.66);
    float curlWindow = pow(saturate(1 - abs(frac(t * 31 - uTime * 0.03) - 0.5) * 4), 2);
    curl *= curlWindow * patches;
    // A second plasma sheet leaves the plane along its left-facing normal.
    float3 pulledField = BoundaryField(pixel + float2(8 * uView.y, 1));
    float pulledDistance = (pulledField.g - 0.5) * 80;
    float pulled = exp(-pow((pulledDistance - reach * 0.52) / 2.3, 2)) * packet * curlWindow * 0.11;
    float3 color = float3(0.40, 0.11, 0.72) * (core * charge * 0.63 + bloom * charge * 0.22);
    color += float3(0.57, 0.23, 0.88) * (curl * 0.75 + pulled);
    color *= arcCap * uFormation;

    float2 border = min(input.Pixel, uSize + uPadding * 2 - input.Pixel);
    float feather = smoothstep(0, 16, min(border.x, border.y));
    if (foreground) return float4(color * feather * (1 + uNightFactor * 0.58), 0);
    color = 0;

    float theta = atan2(q.y, q.x / uView.x);
    float nearSide = 0.5 + 0.5 * cos(theta);
    float wave = theta * 12 - uTime * 1.05 + inner * 0.18;
    float intrusion = 2 + lerp(10, 4, nearSide) * pow(0.5 + 0.5 * sin(wave), 2);
    float ribbon = exp(-pow((inner + intrusion) / lerp(3.0, 1.5, nearSide), 2));
    float meniscusGlow = exp(-abs(inner + 3) * 0.14);
    float innerPresence = smoothstep(0.58, 0.96, uReveal) * uFormation;
    float sheen = 0.25 + smoothstep(0.34, 0.72, fieldNoise) * 0.75;
    // Vines and the near jamb interrupt the membrane instead of receiving a
    // line through their foreground silhouettes.
    float openingVisibility = 1 - tex2Dlod(uArchitecture, float4(FieldUV(pixel), 0, 0)).a * 0.92;
    color += (float3(0.36, 0.055, 0.67) * ribbon * (0.18 + nearSide * 0.16) +
        float3(0.21, 0.035, 0.39) * meniscusGlow * 0.12) * innerPresence * sheen * openingVisibility;
    // Slow plasma eddies bend into the far inner wall; their dark underside
    // reads as a folded sheet, while a thin violet lip catches the portal light.
    float shadowBand = exp(-pow((inner + intrusion * 0.72) / 3.7, 2)) *
        pow(0.5 + 0.5 * sin(theta * 7 + uTime * 0.43), 3);
    float shadow = shadowBand * innerPresence * openingVisibility * 0.30;
    return float4((color + float3(0.008, 0.002, 0.018) * shadow) * feather, shadow * feather);
}
float4 Boundary(PSInput input) : COLOR0 { return BoundaryLayer(input, false) * CollapsePower(); }
float4 BoundaryOutside(PSInput input) : COLOR0 { return BoundaryLayer(input, true) * CollapsePower(); }

float3 Filament(float2 q, float2 direction, float first, float last, float seed, float power, float width)
{
    float along = dot(q, direction);
    float across = dot(q, float2(-direction.y, direction.x));
    float range = max(last - first, 0.001);
    float t = saturate((along - first) / range);
    float envelope = sin(t * 3.14159265);
    float jitter = (N3(float3(along * 0.095, seed, uTime * 8)) - 0.5) * 3.3;
    jitter += (N3(float3(along * 0.31, seed + 7, uTime * 11)) - 0.5) * 1.1;
    jitter *= .30 + .70 * uCrossJoin.x;
    float d = abs(across - jitter * envelope);
    float cap = smoothstep(first - 1, first + 5, along) * (1 - smoothstep(last - 5, last + 1, along));
    float aa = max(fwidth(across) * 0.6, 0.3);
    float core = exp(-pow(d / (width + aa), 2));
    float glow = exp(-d * 0.38);
    float farGlow = exp(-d * 0.095);
    float3 coreTint=lerp(float3(.53,.80,.86),float3(.7,.91,1),uCrossJoin.x);
    float3 glowTint=lerp(float3(.14,.34,.42),float3(.10,.36,.95),uCrossJoin.x);
    return (coreTint * core * 1.5 + glowTint * glow * 0.40 +
        float3(0.06, 0.13, 0.5) * farGlow * 0.12) * cap * (0.22 + envelope * 0.78) * power;
}

float4 Energy(PSInput input) : COLOR0
{
    float2 q = Local(input);
    // A fixed central spark extends into all four arms after the quiet pause.
    q -= uCrossSource.xy * (1-uCrossJoin.x);
    float tick = uTick;
    float needle = Ease((tick - uStageA.x) / 36);
    float cross = Ease((tick - uStageA.y) / 32);
    if(uCrossJoin.w>.5){needle=1;cross=uCrossJoin.y;}
    float axisFade = uEdgeState.y;
    float cutFlash = Impulse(tick, uStageA.z, 24) * 0.30;
    float tearFlash = Impulse(tick, uStageA.w, 48) * 0.62;
    float exitFlash = Impulse(tick, uStageB.z, 38);
    float flash = max(cutFlash, max(tearFlash, exitFlash));
    float activity = Activity();
    float horizontalPower=lerp(1,uCrossJoin.z,uCrossJoin.w);
    float verticalPower=lerp(1,uCrossJoin.z*(.35+.65*uCrossJoin.y),uCrossJoin.w);
    float width=lerp(uCrossSource.w,.40,uCrossJoin.x);
    float3 color = 0;
    if(uCrossJoin.w>.5)
    {
        float radius=lerp(1.1,2.1,uCrossJoin.z);
        float seedCore=exp(-dot(q,q)/(radius*radius));
        float halo=exp(-dot(q,q)/(radius*radius*25));
        float gather=uCrossJoin.z*(1-smoothstep(.20,.70,uCrossJoin.y));
        color+=(float3(.65,.85,1)*seedCore*1.7+float3(.06,.15,.45)*halo*.20)*gather;
    }
    if (axisFade > 0.001 && (uCrossJoin.w<.5 || uCrossJoin.y>.001))
    {
        float first = -uSize.y * 0.50, last = lerp(first, uSize.y * 0.45, needle);
        first*=lerp(1,uCrossJoin.y,uCrossJoin.w);
        last*=lerp(1,uCrossJoin.y,uCrossJoin.w);
        float2 verticalAxis = normalize(float2(0.031*uCrossJoin.x, 1));
        float2 horizontalAxis = normalize(float2(1, -0.065*uCrossJoin.x));
        float extentH = uSize.x * 0.58 * cross;
        color += Filament(q, verticalAxis, first, last, 11, needle * axisFade * verticalPower, width);
        if (cross > 0.001)
            color += Filament(q, horizontalAxis, -extentH, extentH, 23, axisFade * horizontalPower, width);
        float nodesV = pow(saturate(N3(float3(q.y * 0.061, 8, uTime * 0.65)) * 1.6 - 0.45), 10);
        float nodesH = pow(saturate(N3(float3(q.x * 0.058, 13, uTime * 0.7)) * 1.6 - 0.45), 10);
        float alongV = dot(q, verticalAxis), acrossV = dot(q, float2(-verticalAxis.y, verticalAxis.x));
        float alongH = dot(q, horizontalAxis), acrossH = dot(q, float2(-horizontalAxis.y, horizontalAxis.x));
        float capV = smoothstep(first, first + 8, alongV) * (1 - smoothstep(last - 8, last, alongV));
        float capH = (1 - smoothstep(max(extentH - 10, 0), max(extentH, 0.001), abs(alongH))) * cross;
        color += float3(0.34, 0.70, 1) * (exp(-acrossV * acrossV * 0.075) * nodesV * capV * verticalPower +
            exp(-acrossH * acrossH * 0.075) * nodesH * capH * horizontalPower) * axisFade * 0.80;
    }
    color *= 1 - smoothstep(2, 18, InnerDistance(input.Pixel - uPadding));
    if (activity > 0.001)
    {
        float edge = EdgeDistance(q);
        float outer = smoothstep(-2, 4, edge) * (1 - smoothstep(8, 42, edge));
        float field = Fbm(float3(q * float2(0.09, 0.14), uTime * 2.2));
        float cracks = pow(saturate(1 - abs(field - 0.52) * 31), 5);
        float flicker = 0.35 + N3(float3(q.y * 0.08, uTime * 9, 17)) * 0.8;
        float hotEdge = pow(1 - uEdgeState.x, 2);
        color += float3(0.25, 0.55, 1) * cracks * outer * activity * flicker * 0.90 * hotEdge;
        color += float3(0.07, 0.16, 0.60) * cracks * outer * activity * 0.28 * hotEdge;
    }
    float groundY = uSize.y * 0.61;
    float ground = exp(-pow((q.y - groundY) / 1.0, 2)) * exp(-q.x * q.x / 3600);
    float groundHalo = exp(-pow((q.y - groundY) / 5, 2)) * exp(-q.x * q.x / 6400);
    color += (float3(0.42, 0.67, 1) * ground + float3(0.06, 0.15, 0.55) * groundHalo) *
        needle * (axisFade * 0.035 + flash * 0.35 + activity * (1 - uEdgeState.x) * 0.10) *
        lerp(1,smoothstep(.65,1,uCrossJoin.y),uCrossJoin.w);
    float center = exp(-dot(q, q) / 95);
    float streak = exp(-q.y * q.y / 3) * exp(-q.x * q.x / 4200);
    color += (float3(0.4, 0.68, 1) * center + float3(0.16, 0.36, 0.9) * streak) * flash;
    float2 border = min(input.Pixel, uSize + uPadding * 2 - input.Pixel);
    color *= smoothstep(0, 16, min(border.x, border.y));
    return float4(1 - exp(-color), 0);
}

float SegmentDistance(float2 p, float2 a, float2 b)
{
    float2 ab = b - a;
    float t = saturate(dot(p - a, ab) / max(dot(ab, ab), 0.0001));
    return length(p - a - ab * t);
}

// Limestone is a separate inward population. It is born at actual stone/void
// contacts, first falls under gravity, then recedes and disappears into depth.
float4 Stonefall(PSInput input) : COLOR0
{
    if (uFormation < 0.01 || uReveal < 0.01) return 0;
    float2 q = Local(input);
    float4 accum = 0;
    [loop] for (int i = 0; i < 48; i++)
    {
        int sourceIndex = i % 16;
        float4 source = uStoneSources[sourceIndex];
        float2 cadence = Hash22(float2(sourceIndex + 207, 53));
        // Each contact releases a small stone/powder cluster with slight delays.
        float period = 3.2 + cadence.x * 2.0;
        float clock = (uTime - floor(i / 16.0) * 0.08) / period + cadence.y;
        float generation = floor(clock);
        float2 seed = Hash22(float2(i * 3.7 + generation * 13.1, 119));
        float duration = 2.1 + seed.y * 0.8;
        float age = frac(clock) * period / duration;
        if (age >= 1) continue;
        float2 origin = source.xy - uSize * 0.5;
        float revealed = saturate(-EdgeDistance(origin + source.zw * 3) / 5);
        if (revealed < 0.001) continue;
        float depth = Ease((age - 0.30) / 0.70) * 1.65;
        float projection = 1 / (1 + depth * 0.90);
        float2 normal = source.zw / float2(uView.x, 1);
        float2 planeOrigin = origin / float2(uView.x, 1);
        float2 gravity = float2((seed.x - 0.5) * age * 8, age * 16 + age * age * 15);
        float2 planePosition = (planeOrigin + normal * (1.2 + age * 22) + gravity) * projection;
        float2 position = planePosition * float2(uView.x, 1) + float2(depth * 19 * uView.y, -depth * 3);
        bool stone = i < 16;
        float size = (stone ? 1.35 + seed.x * 1.8 : 0.55 + seed.x * 0.65) * projection;
        float2 local = q - position;
        float cloudRadius = (2.5 + age * 4.5) * projection;
        if (max(abs(local.x), abs(local.y)) > cloudRadius * 2.5 + 3) continue;
        float angle = seed.x * 6.2831853 + age * (3 + cadence.x * 5);
        float2 rotated = float2(dot(local, float2(cos(angle), sin(angle))),
            dot(local, float2(-sin(angle), cos(angle))));
        float faceted = max(abs(rotated.x) * (0.8 + seed.x * 0.4),
            max(dot(rotated, float2(0.53, 0.85)), dot(rotated, float2(-0.60, -0.80))));
        float shape = stone ? faceted - size : length(local) - size;
        float coverage = 1 - smoothstep(-0.5, 0.7, shape);
        float life = Ease(age / 0.08) * (1 - Ease((age - 0.72) / 0.28));
        float fog = N3(float3(position / 34, uTime * 0.12 + depth));
        float transmission = exp(-depth * (0.45 + fog * 0.35));
        float opacity = coverage * life * transmission * revealed * uFormation * (stone ? 0.92 : 0.46);
        float3 material = lerp(uStoneColors[sourceIndex].rgb, float3(0.47, 0.45, 0.49), stone ? 0.25 : 0.62);
        float facetLight = saturate(0.65 - rotated.x / max(size, 0.3) * 0.14 - rotated.y / max(size, 0.3) * 0.18);
        material *= (stone ? 0.95 : 1.10) * facetLight;
        material += float3(0.045, 0.012, 0.075) * (0.4 + facetLight * 0.6);
        material = lerp(material, float3(0.075, 0.028, 0.13), saturate(depth * 0.60));
        // The powder is neutral near its source, then purple-lit
        // and veiled by intervening fog. It never becomes an emissive orb.
        float cloud = exp(-dot(local / float2(cloudRadius, cloudRadius * 1.45),
            local / float2(cloudRadius, cloudRadius * 1.45)) * 2);
        float powder = stone ? 0 : cloud * life * transmission * revealed * uFormation * 0.12;
        opacity = saturate(opacity + powder);
        accum.rgb = material * opacity + accum.rgb * (1 - opacity);
        accum.a = opacity + accum.a * (1 - opacity);
    }
    return accum;
}

float4 Sparks(PSInput input) : COLOR0
{
    float activity = Activity();
    float tick = uTick;
    float flash = max(Impulse(tick, uStageA.w, 48) * 0.55, Impulse(tick, uStageB.z, 38));
    float travel = saturate((tick - (tick >= uStageB.z ? uStageB.z : uStageA.w)) / 42);
    if (activity + flash < 0.001) return 0;
    float2 q = Local(input);
    float3 color = 0;
    [loop] for (int i = 0; i < 24; i++)
    {
        float2 seed = Hash22(float2(i, 19));
        float angle = seed.x * 6.2831853;
        float2 direction = float2(cos(angle), sin(angle));
        float age = frac(uTime * (0.55 + seed.y * 0.65) + seed.x);
        float2 position = direction * float2(uSize.x * (0.25 + age * 0.78), uSize.y * (0.20 + age * 0.43));
        float d = SegmentDistance(q, position, position + direction * (1 + age * 3.5));
        float visible = sin(age * 3.14159265) * activity;
        float3 tint = lerp(float3(0.22, 0.65, 1), float3(0.68, 0.13, 0.84), step(0.82, seed.y));
        color += tint * (exp(-d * d * 3) + exp(-d * 0.9) * 0.16) * visible * 0.7;
        float2 a = direction * (20 + travel * 105);
        float2 b = a + direction * (14 + seed.y * 65) * (0.5 + travel);
        float ray = SegmentDistance(q, a, b);
        color += float3(0.25, 0.48, 1) * exp(-ray * ray * 4) * flash * 0.5;
    }
    return float4(1 - exp(-color), 0);
}

// Shared trajectories on both sides of the surface. Negative Z is rendered
// behind the character and clipped; positive Z becomes local world foreground.
// RGB is premultiplied by coverage, allowing black matter to occlude light.
float4 Debris(PSInput input, bool foreground)
{
    float tick = uTick;
    if ((tick < uStageA.z + 12 || tick >= uStageB.y + 48) && uSteady < 0.001) return 0;
    float2 q = Local(input);
    float4 accum = 0;
    [loop] for (int i = 0; i < 56; i++)
    {
        bool ambient = i >= 44;
        if (ambient ? uSteady < 0.001 : (tick < uStageA.z + 12 || tick >= uStageB.y + 48)) continue;
        float2 cadence = Hash22(float2(i + 71, 39));
        float duration = (82 + cadence.y * 43) * (ambient ? 2.9 : 1);
        float first = ambient ? cadence.x * 180 : uStageA.z + 12 + cadence.x * 95;
        float clock = ((ambient ? uTime * 60 : tick) - first) / duration;
        if (clock < 0) continue;
        float generation = floor(clock);
        float birth = first + generation * duration;
        if (!ambient && birth > uStageB.y - 92) continue;
        float age = frac(clock);
        float2 seed = Hash22(float2(i * 1.7 + generation * 13.3, 91));
        float crossing = 0.38 + cadence.y * 0.12;
        float z = (age - crossing) * 2.1;
        if (foreground ? z < 0 : z >= 0) continue;
        float maturity = ambient ? 1 : Ease((birth - uStageB.x) / 200);
        float2 origin = (seed - 0.5) * float2(4 + maturity * 52, 16 + maturity * 116);
        float angle = (cadence.x + seed.y) * 6.2831853;
        float2 direction = float2(cos(angle), sin(angle));
        float travel = saturate((age - crossing) / (1 - crossing));
        float2 planeOrigin = origin / float2(uView.x, 1);
        float projection = 1 / (1 - z * 0.42 - planeOrigin.x * uView.y / 400);
        float2 radial = direction * float2(uView.x, 1) * (travel * 24 + travel * travel * 40);
        float2 position = (origin + radial - float2(z * 72 * uView.y, 0)) * projection;
        position.y += travel * travel * 15;
        float shard = (i < 20 || (ambient && i < 48)) ? 1 : 0;
        float size = lerp(0.35 + seed.x * 0.85, 2.3 + seed.x * 3.4, shard) * projection;
        float2 local = (q - position) / float2(uView.x, 1);
        if (max(abs(local.x), abs(local.y)) > size * 2.5 + 2) continue;
        float spin = angle + age * (3 + cadence.y * 8);
        float2 rotated = float2(dot(local, float2(cos(spin), sin(spin))),
            dot(local, float2(-sin(spin), cos(spin)))) / size;
        // Tumble in depth; thin silhouettes briefly catch a purple edge light.
        rotated.x /= 0.22 + 0.78 * abs(cos(age * 7 + seed.y * 6));
        rotated.y /= 0.7 + cadence.x * 0.9;
        float polygon = max(dot(rotated, float2(0.78, 0.62)), dot(rotated, float2(-0.86, 0.47)));
        polygon = max(polygon, max(dot(rotated, float2(-0.35, -0.94)), dot(rotated, float2(0.92, -0.39))));
        float sdf = lerp(length(rotated), polygon, shard) - 0.8;
        float aa = max(0.65 / size, 0.035);
        float opacity = 1 - smoothstep(-aa, aa, sdf);
        if (opacity < 0.001) continue;
        float life = Ease(age / 0.12) * (1 - Ease((age - 0.74) / 0.26));
        float distanceFade = smoothstep(-1.05, 0.05, z);
        opacity *= life * lerp(0.32, 0.92, distanceFade);
        opacity *= ambient ? uSteady * 0.50 : 1;
        float facet = saturate(0.46 + rotated.x * 0.24 - rotated.y * 0.31);
        float purple = smoothstep(0.37, 0.83, seed.y);
        float3 material = lerp(float3(0.006, 0.004, 0.013), float3(0.14, 0.018, 0.25), purple);
        material *= 0.5 + facet * 0.8;
        float rim = 1 - smoothstep(0.02, 0.25, -sdf);
        float grain = N3(float3(rotated * 2.5 + seed * 17, i));
        material += float3(0.20, 0.035, 0.34) * rim * facet * (0.25 + grain * 0.6);
        material = lerp(float3(0.035, 0.018, 0.075), material, distanceFade);
        accum.rgb = material * opacity + accum.rgb * (1 - opacity);
        accum.a = opacity + accum.a * (1 - opacity);
    }
    // Keep the local surface boundary invisible even during a fast trajectory.
    float2 border = min(input.Pixel, uSize + uPadding * 2 - input.Pixel);
    return accum * smoothstep(0, 10, min(border.x, border.y));
}
float4 DebrisInside(PSInput input) : COLOR0 { return Debris(input, false); }
float4 DebrisOutside(PSInput input) : COLOR0 { return Debris(input, true) * CollapsePower(); }

technique PortalDepth { pass DepthPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 Depth(); } }
technique PortalArchitecture { pass ArchitecturePass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 Architecture(); } }
technique PortalStonefall { pass StonefallPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 Stonefall(); } }
technique PortalBoundary { pass BoundaryPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 Boundary(); } }
technique PortalRevealField { pass FieldPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 RevealField(); } }
technique PortalClip { pass ClipPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 ApertureClip(); } }
technique PortalCollapseClip { pass CollapseClipPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 CollapseClip(); } }
technique PortalCharacterLight { pass CharacterLightPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 CharacterLight(); } }
technique PortalRim { pass RimPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 Rim(); } }
technique PortalNightGlow { pass NightGlowPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 NightGlow(); } }
technique PortalAtmosphere { pass AtmospherePass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 Atmosphere(); } }
technique PortalAtmosphereOutside { pass MistPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 AtmosphereOutside(); } }
technique PortalBoundaryOutside { pass PlasmaPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 BoundaryOutside(); } }
technique PortalEnergy { pass EnergyPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 Energy(); } }
technique PortalSparks { pass SparksPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 Sparks(); } }
technique PortalDebrisInside { pass DebrisInsidePass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 DebrisInside(); } }
technique PortalDebrisOutside { pass DebrisOutsidePass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 DebrisOutside(); } }

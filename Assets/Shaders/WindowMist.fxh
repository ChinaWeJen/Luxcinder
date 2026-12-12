float Hash(float2 coord)
{
    float3 p = frac(float3(coord.xyx) * 0.1031);
    p += dot(p, p.yzx + 33.33);
    return frac((p.x + p.y) * p.z);
}

float MistNoise(float2 coord)
{
    float2 f = frac(coord);
    float2 i = floor(coord);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
}

float Mist(float2 uv, float2 mistDrift)
{
    float side = 1.0 - smoothstep(0.015, 0.255, min(uv.x, 1.0 - uv.x));
    float low = smoothstep(0.51, 0.77, uv.y);
    float sideReach = side * smoothstep(0.24, 0.72, uv.y);
    [branch]
    if (max(low, sideReach) < 0.004)
        return 0;

    // A rolling bank rises from the bottom corners. Thinner veils move across it
    // at different speeds so the mist has visible gaps and a changing silhouette.
    float2 flow = uv - mistDrift * float2(1.0, 0.20);
    float swell = MistNoise(float2(flow.x * 5.6, 3.67));
    float bankTop = 0.79 + swell * 0.112 - side * 0.235;
    float bank = smoothstep(bankTop - 0.105, bankTop + 0.125, uv.y);
    float folds = MistNoise(float2(flow.x * 6.1, (flow.y + swell * 0.069) * 13.5));
    float drift = MistNoise(uv * float2(7.2, 11.4) + mistDrift * float2(5.6, 1.4) + 7.21);
    float thickness = smoothstep(0.24, 0.81, folds * 0.69 + drift * 0.31);
    float bankDensity = bank * low * (0.13 + thickness * 0.42);

    float streamY = 0.838 - side * 0.128 + (swell - 0.5) * 0.19;
    float stream = 1.0 - smoothstep(0.012, 0.115, abs(uv.y - streamY));
    float streamDensity = stream * smoothstep(0.27, 0.80, drift) * 0.29;
    float edgeDensity = sideReach * (0.042 + 0.132 * thickness);
    return 1.0 - (1.0 - bankDensity) * (1.0 - streamDensity) * (1.0 - edgeDensity);
}

float CrossingMist(float2 uv, float2 mistDrift, float ribbonHeight)
{
    float delta = uv.y - ribbonHeight;
    [branch]
    if (abs(delta) > 0.24)
        return 0;

    float2 p = uv - mistDrift * float2(1.55, 0.58);
    float eddy = MistNoise(float2(p.x * 5.2, p.y * 4.1) + 9.4);
    float curl = MistNoise(float2(p.x * 13.4, p.y * 15.0) - eddy * 0.92);
    float tendril = delta + (eddy - 0.5) * 0.143 + (curl - 0.5) * 0.043;
    float envelope = 1.0 - smoothstep(0.052, 0.194, abs(delta));
    float veil = (1.0 - smoothstep(0.013, 0.079, abs(tendril))) *
        smoothstep(0.27, 0.81, eddy * 0.54 + curl * 0.46);
    float fiber = (1.0 - smoothstep(0.006, 0.036, abs(tendril + 0.056))) * smoothstep(0.50, 0.89, curl);
    return envelope * (veil * 0.285 + fiber * 0.14);
}


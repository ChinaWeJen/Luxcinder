sampler uImage0 : register(s0);
float2 uScreenResolution;
float uOpacity;
float uTime;

float Hash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), f.x), f.y);
}

float4 PressureShade(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float4 scene = tex2D(uImage0, uv);
    float pressure = saturate(uOpacity);
    float2 p = (uv * 2.0 - 1.0) / float2(0.90, 0.85);
    float distance = length(p);
    if (distance <= 1.0) return scene; // This ellipse accounts for 60% of the viewport.

    float2 edge = p / distance;
    float phase = uTime * (6.2831853 / 3600.0);
    // Two slow currents deform the shadow independently. Pressure gathers below first.
    float drift = sin(141.0 * phase);
    float bank = Noise(edge * float2(3.1, 2.5) + float2(drift * 0.71, -0.9));
    float split = Noise(edge * float2(5.6, 3.8) + float2(4.7, sin(167.0 * phase + 1.5) * 0.75));
    float rise = lerp(0.52, 0.0, pressure);
    float bottom = smoothstep(-0.30, 0.92, edge.y);
    float surge = sin(389.0 * phase - edge.x * 1.8 + edge.y) * 0.041;
    float apron = distance - 1.0 - rise * (1.05 - bottom * 0.31);

    float broad = smoothstep(-0.016, 0.32, apron + (bank - 0.52) * 0.30 + surge);
    float dense = smoothstep(0.01, 0.21, apron + (bank - 0.54) * 0.26
        + (split - 0.57) * 0.18 + bottom * 0.06);
    float limit = smoothstep(0.0, 0.13, distance - 1.0);
    float weight = pressure * limit;
    float shade = weight * (0.60 * broad + 0.40 * dense);

    // Scatter a little blue light through the oblique silt folds between the two masses of water.
    float2 advection = float2(p.x * 3.1 + p.y * 2.7 - drift * 1.4,
        p.y * 17.0 - p.x * 2.8 + bank * 2.7 + sin(113.0 * phase) * 0.8);
    float fold = Noise(advection);
    float filament = Noise(advection * float2(1.6, 2.1) + 9.2);
    float silt = smoothstep(0.43, 0.84, fold * 0.78 + filament * 0.22);
    float scatter = silt * smoothstep(0.20, 0.78, split) * broad * (1.0 - dense * 0.82) * weight;
    float3 scatterColor = lerp(float3(0.055, 0.13, 0.158), float3(0.042, 0.092, 0.19), bottom);

    float2 texel = 1.0 / max(uScreenResolution, float2(1.0, 1.0));
    float2 blur = (2.9 * shade) * texel;
    float3 soft = tex2D(uImage0, saturate(uv + float2(blur.x, blur.y * 0.7))).rgb
        + tex2D(uImage0, saturate(uv - float2(blur.x, blur.y * 0.7))).rgb
        + tex2D(uImage0, saturate(uv + float2(-blur.x * 0.6, blur.y))).rgb
        + tex2D(uImage0, saturate(uv + float2(blur.x * 0.6, -blur.y))).rgb;
    float3 water = lerp(scene.rgb, soft * 0.25, shade * 0.72);
    float3 absorption = 1.0 - shade * float3(0.98, 0.97, 0.93);
    return float4(water * absorption + scatterColor * scatter, scene.a);
}

technique Technique1
{
    pass OlympusDarkSeaPressurePass
    {
        PixelShader = compile ps_3_0 PressureShade();
    }
}

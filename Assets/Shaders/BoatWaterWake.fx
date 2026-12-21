sampler Flow : register(s0);
texture uFoamLace;
sampler Lace : register(s1) = sampler_state
{
    Texture = <uFoamLace>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Wrap;
    AddressV = Wrap;
};

// Seconds, distance traveled, night tint, storm chop.
float4 uWater;
float uOpacity;
float uLayered;
float uHullCenterLift;
float4 uSternLift;
float4 uBowLift;
float2 uHullContact;
float2 uBowFootprint;
// Impact age in ticks, strength, and whether the bow broke a crest.
float3 uImpact;
float3 uImpactLevel;
// Forward and upward ejection speeds, followed by the current along the impact heading.
float3 uImpactVelocity;

float Band(float distance, float width)
{
    return 1.0 - smoothstep(width * 0.26, width, abs(distance));
}

float4 ShadeWater(float body, float foam, float spray)
{
    float night = uWater.z;
    float3 water = lerp(float3(0.16, 0.55, 0.66), float3(0.09, 0.18, 0.32), night);
    float3 light = lerp(float3(0.93, 0.99, 1.0), float3(0.58, 0.72, 0.85), night);
    float whitewater = saturate(foam + spray);
    float alpha = (body + (1.0 - body) * whitewater) * uOpacity;
    float3 color = lerp(water, light, whitewater / max(0.001, body + whitewater));
    return float4(color * alpha, alpha);
}

// The forward tip of the hull is at +78 pixels and its stern is at -78.
// The wave folds back from the bow into the visible face of the water.
float4 HullWash(float2 uv : TEXCOORD0, float4 motion : COLOR0) : COLOR0
{
    float2 p = uv * float2(320.0, 188.0) - float2(160.0, 128.0);
    float4 lifts = p.x < 0.0 ? uSternLift : uBowLift;
    float span = abs(p.x) / 40.0;
    p.y += uHullCenterLift * saturate(1.0 - span) +
        dot(lifts, saturate(1.0 - abs(span - float4(1.0, 2.0, 3.0, 4.0))));
    float speed = motion.r;
    float surge = motion.g;
    float fast = smoothstep(0.60, 1.0, speed);
    float impact = saturate(speed * 0.83 + surge * 0.34);
    float2 advect = p + float2(uWater.y * 0.4, uWater.x * 8.0);
    float swell = tex2D(Flow, advect / float2(360.0, 100.0)).a;
    float lace = tex2D(Lace, (advect + (swell - 0.5) * float2(14.0, 3.5)) / float2(240.0, 120.0)).a;
    float breakup = smoothstep(0.31, 0.84, lace);

    float forward = p.x - uBowFootprint.x;
    float reach = uBowFootprint.y;
    float curl = saturate((forward + 33.0) / 52.0);
    float crestY = 3.5 - curl * curl * (5.0 + 13.0 * impact);
    crestY += (swell - 0.5) * (2.4 + 5.0 * uWater.w + 3.0 * impact);
    crestY = lerp(crestY, 3.0, smoothstep(8.0, reach, forward));
    float bowEnvelope = smoothstep(-35.0, -12.0, forward) * (1.0 - smoothstep(4.0, reach, forward)) * uHullContact.y;
    float lip = Band(p.y - crestY, 1.5 + 1.7 * impact) * bowEnvelope;
    float face = Band(p.y - crestY - 3.0, 4.0 + 5.0 * impact) * bowEnvelope;
    float rippleTurn = smoothstep(-23.0, 16.0, forward);
    float nearRipple = Band(p.y - 4.0 - rippleTurn * (5.5 + 10.0 * impact), 1.5 + impact);
    float farRipple = Band(p.y + 2.0 + rippleTurn * (4.0 + 12.0 * impact), 1.45) * uLayered;
    float ripple = (nearRipple * 0.7 + farRipple * 0.52) * bowEnvelope;

    float aft = -p.x - 67.0;
    float sternEnvelope = smoothstep(-15.0, 2.0, aft) * (1.0 - smoothstep(27.0, 90.0, aft)) * uHullContact.x;
    float sternY = p.y - 3.0 - aft * 0.033 + (swell - 0.5) * (4.0 + 7.0 * fast);
    float churn = Band(sternY, 4.7 + impact * 4.8 + fast * 6.0) * sternEnvelope;
    float sternFoam = Band(sternY - 1.2, 1.9 + surge * 2.2 + fast * 3.5) * sternEnvelope;

    float droplets = tex2D(Lace, advect / float2(120.0, 80.0) + float2(0.37, 0.19)).a;
    float sprayHeight = crestY - p.y;
    float sprayMask = smoothstep(1.0, 6.0, sprayHeight) * (1.0 - smoothstep(9.0, 16.0 + impact * 20.0, sprayHeight));
    float spray = smoothstep(0.70, 0.94, droplets) * sprayMask * bowEnvelope *
        smoothstep(0.35, 0.85, impact) * (0.24 * speed + 0.54 * surge);
    float sternSpray = Band(sternY + 7.0 + 0.12 * max(0.0, aft), 5.0 + fast * 5.0);
    spray += sternSpray * sternEnvelope * fast * smoothstep(0.68, 0.93, droplets) * 0.40;
    spray *= smoothstep(0.0, 0.15, uv.y);

    float body = max(face * 0.39 + ripple * 0.24, churn * 0.42) * impact;
    float foam = (lip * lerp(0.22, 0.84, breakup) + face * breakup * (0.13 + 0.27 * surge) +
        ripple * lerp(0.18, 0.53, breakup)) * impact;
    foam = max(foam, (sternFoam * breakup * (0.78 + fast * 0.40) + churn * breakup * (0.24 + fast * 0.18)) * impact);
    return ShadeWater(body, foam, spray);
}

// Each stamp ages in place. The curved foam ridges separate as the wash spreads.
float4 Wake(float2 uv : TEXCOORD0, float4 motion : COLOR0) : COLOR0
{
    float2 p = uv * 2.0 - 1.0;
    float age = motion.b;
    float variation = motion.a;
    float fast = smoothstep(0.60, 1.0, motion.r);
    float power = saturate(motion.r * 0.9 + motion.g * 0.52);
    float2 flow = uv + float2(age * 0.23, -age * 0.17);
    float swell = tex2D(Flow, flow * float2(0.29, 0.40) + float2(0.32 + variation, 0.11)).a;
    float2 wash = float2(flow.x * 0.46 + (swell - 0.5) * 0.06, flow.y * 0.31 + p.x * 0.08);
    float lace = tex2D(Lace, wash + float2(0.21, 0.43 + variation)).a;
    float flecks = tex2D(Lace, wash * 1.7 + float2(0.47 - variation, 0.09)).a;
    float envelope = (1.0 - smoothstep(0.32, 1.0, abs(p.x))) * (1.0 - smoothstep(0.52, 1.0, abs(p.y)));
    float spread = 0.15 + age * 0.40;
    float y = p.y + (swell - 0.5) * (0.16 + 0.23 * fast);
    float near = Band(y - spread + p.x * (0.06 + age * 0.17), 0.13 + age * 0.04 + 0.04 * fast);
    float far = Band(y + spread * 0.86 - p.x * (0.08 + age * 0.13), 0.13 + 0.04 * fast);
    float eddies = Band(y + p.x * 0.15, 0.34) * (1.0 - age) * 0.54;
    float ridges = near * 0.62 + far * lerp(0.18, 0.55, uLayered) + eddies;
    float opening = smoothstep(0.0, 0.12, age);
    float decay = (1.0 - smoothstep(0.22, 1.0, age)) * lerp(0.34, 1.0, opening);
    float body = envelope * power * decay * (0.13 + 0.15 * swell);
    float foam = envelope * power * decay * (ridges * smoothstep(0.30, 0.79, lace) *
        (0.92 + motion.g * 0.52 + fast * 0.48) + (0.32 + fast * 0.31) * smoothstep(0.63, 0.93, flecks));
    return ShadeWater(body, foam, 0.0);
}

float4 ImpactWash(float2 uv : TEXCOORD0) : COLOR0
{
    float2 p = uv * float2(480.0, 176.0) - float2(240.0, 134.0);
    float age = uImpact.x;
    float strength = uImpact.y;
    float crest = uImpact.z;
    float level = lerp(uImpactLevel.y, lerp(uImpactLevel.x, uImpactLevel.z, step(0.0, p.x)),
        saturate(abs(p.x) / 156.0));
    float aboveWater = level - p.y;

    // Back-trace into the fan of launch velocities. Faster water spreads farther and lower.
    float travel = age / (1.0 + age * 0.019);
    float x = p.x - uImpactVelocity.z * age * 0.42;
    float front = 16.0 + uImpactVelocity.x * travel * 1.48;
    float along = (x + 10.0) / front;
    float speed = 0.80 + 0.30 * smoothstep(0.0, 0.30, along) - 0.52 * smoothstep(0.43, 1.05, along);
    float ballisticY = age * (uImpactVelocity.y * speed - 0.14 * age);
    float2 pathUv = float2(along * 0.86 - age * 0.011, (p.y + ballisticY - x * 0.17) / 87.0);
    float flow = tex2D(Flow, pathUv).a;
    float tear = tex2D(Lace, pathUv * float2(0.72, 0.83) + (flow - 0.5) * 0.075).a;
    float bubbles = tex2D(Lace, pathUv * float2(2.21, 1.97) + float2(0.17, 0.42)).a;
    float raisedLip = ballisticY + (flow - 0.5) * (9.0 + crest * 9.0) * saturate(along + 0.3);
    float fromLip = -p.y - raisedLip;

    float opening = smoothstep(0.0, 3.0, age);
    float timing = opening * (1.0 - smoothstep(15.0, 39.0, age)) * strength;
    float fan = smoothstep(-0.08, 0.15, along) * (1.0 - smoothstep(0.80, 1.10, along));
    float exposed = smoothstep(-2.0, 4.0, aboveWater);
    float torn = smoothstep(0.18, 0.78, tear + (flow - 0.5) * 0.30);
    float sheet = Band(fromLip + 6.0, 12.0 + 9.0 * strength) * fan * timing * exposed;
    float rim = Band(fromLip, 2.8 + 1.6 * crest) * fan * timing * exposed;

    // Low backwash stays at the point of impact. Most of the surface foam goes forward.
    float foamFront = 21.0 + travel * (1.8 + uImpactVelocity.x * 1.12);
    float leading = smoothstep(-16.0, 11.0, x) * (1.0 - smoothstep(0.63, 1.08, x / foamFront));
    float backwash = (1.0 - smoothstep(3.0, 25.0 + age * 0.33, abs(x + age * 0.42))) * 0.30;
    float foamLife = opening * (1.0 - smoothstep(23.0, 50.0, age)) * strength;
    float wash = max(leading, backwash) * Band(aboveWater + (flow - 0.5) * 7.0, 5.0 + 3.2 * crest);
    float white = saturate(rim * (0.20 + torn * 1.58) + sheet * bubbles * torn * 0.96 +
        wash * foamLife * (0.25 + torn * 0.96));
    float body = saturate(sheet * (0.31 + flow * 0.29) + wash * foamLife * 0.13);
    float alpha = saturate(body + white * (1.0 - body));
    float3 backlitWater = lerp(float3(0.31, 0.60, 0.66), float3(0.17, 0.31, 0.41), uWater.z);
    float3 crestLight = lerp(float3(0.99, 1.0, 1.0), float3(0.81, 0.90, 0.95), uWater.z);
    float3 color = lerp(backlitWater, crestLight, saturate(white / max(0.001, alpha)));
    return float4(color * alpha, alpha);
}

float4 BreakDrops(float2 uv : TEXCOORD0, float4 motion : COLOR0) : COLOR0
{
    float2 p = uv * 2.0 - 1.0;
    p.y -= p.x * (motion.r - 0.5) * 0.22;
    float core = 1.0 - smoothstep(0.13, 0.98, length(float2(p.x, p.y * 1.18)));
    float glint = 1.0 - smoothstep(0.06, 0.48, length((p - float2(0.30, -0.11)) * float2(0.90, 1.42)));
    float alpha = saturate(core * 0.72 + glint * 0.70) * motion.a;
    float3 color = lerp(float3(0.74, 0.86, 0.91), float3(0.99, 1.0, 1.0), glint * 0.70 + (1.0 - uWater.z) * 0.28);
    return float4(color * alpha, alpha);
}

technique Hull
{
    pass Draw { PixelShader = compile ps_3_0 HullWash(); }
}

technique Trail
{
    pass Draw { PixelShader = compile ps_3_0 Wake(); }
}

technique Impact
{
    pass Draw { PixelShader = compile ps_3_0 ImpactWash(); }
}

technique ImpactDrops
{
    pass Draw { PixelShader = compile ps_3_0 BreakDrops(); }
}

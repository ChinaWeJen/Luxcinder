float uBoatLanternCount;
float4 uBoatLanterns[4]; // world X, height below the sea datum, intensity, radius
texture uBoatOcclusion;
sampler BoatOcclusion : register(s5) = sampler_state
{
    Texture = <uBoatOcclusion>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float BoatLightVisibility(float2 offset, float radius, float lampIndex)
{
    // Each row stores 32 swept distances, with the first repeated at the seam.
    float turn = frac(atan2(offset.y, offset.x + 0.0001) * 0.15915494);
    float blocker = tex2Dlod(BoatOcclusion, float4((turn * 32.0 + 0.5) / 33.0, (lampIndex + 0.5) / 4.0, 0.0, 0.0)).r;
    return lerp(1.0, 0.10, smoothstep(-5.0, 13.0, length(offset) - blocker * radius));
}

float BoatLightFalloff(float distanceSquared, float radius)
{
    float edge = saturate(1.0 - distanceSquared / max(1.0, radius * radius));
    return edge * edge / (1.0 + distanceSquared / 5500.0);
}

float3 BoatLanternScatter(float2 position, float depth)
{
    float light = 0.0;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        [branch]
        if (i < uBoatLanternCount)
        {
            float4 lamp = uBoatLanterns[i];
            float2 offset = position - lamp.xy;
            float distanceSquared = dot(offset, offset) + depth * depth;
            [branch]
            if (distanceSquared < lamp.w * lamp.w)
                light += lamp.z * BoatLightFalloff(distanceSquared, lamp.w) * BoatLightVisibility(offset, lamp.w, i);
        }
    }
    return float3(1.0, 0.53, 0.19) * light;
}

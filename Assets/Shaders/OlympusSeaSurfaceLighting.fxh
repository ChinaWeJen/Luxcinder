float uSeaLampCount;
float4 uSeaLamps[4]; // world X, height below the sea datum, intensity, radius
float3 uSeaLampTints[4];
texture uSeaLightOcclusion;
sampler SeaLightOcclusion : register(s5) = sampler_state
{
    Texture = <uSeaLightOcclusion>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float SeaLightVisibility(float2 offset, float radius, float lampIndex)
{
    // Each row stores 32 swept distances, with the first repeated at the seam.
    float turn = frac(atan2(offset.y, offset.x + 0.0001) * 0.15915494);
    float blocker = tex2Dlod(SeaLightOcclusion, float4((turn * 32.0 + 0.5) / 33.0, (lampIndex + 0.5) / 4.0, 0.0, 0.0)).r;
    return lerp(1.0, 0.10, smoothstep(-5.0, 13.0, length(offset) - blocker * radius));
}

float SeaLightFalloff(float distanceSquared, float radius)
{
    float edge = saturate(1.0 - distanceSquared / max(1.0, radius * radius));
    return edge * edge / (1.0 + distanceSquared / 5500.0);
}

float3 SeaLightScatter(float2 position, float depth)
{
    float3 light = 0.0;
    [unroll]
    for (int i = 0; i < 4; i++)
    {
        [branch]
        if (i < uSeaLampCount)
        {
            float4 lamp = uSeaLamps[i];
            float2 offset = position - lamp.xy;
            float distanceSquared = dot(offset, offset) + depth * depth;
            [branch]
            if (distanceSquared < lamp.w * lamp.w)
                light += uSeaLampTints[i] * lamp.z * SeaLightFalloff(distanceSquared, lamp.w) * SeaLightVisibility(offset, lamp.w, i);
        }
    }
    return float3(1.0, 0.53, 0.19) * light;
}

#ifndef LUXCINDER_AQUARIUS_ENERGY
#define LUXCINDER_AQUARIUS_ENERGY
float AquariusHash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float AquariusNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(AquariusHash(i), AquariusHash(i + float2(1, 0)), f.x),
        lerp(AquariusHash(i + float2(0, 1)), AquariusHash(i + 1), f.x), f.y);
}
float AquariusGaussian(float distance, float width)
{
    float x = distance / max(width, 0.35);
    return exp(-x * x);
}
// Compress energy before additive blending, preserving the hue of overlapping layers.
float3 AquariusRadiance(float3 color)
{
    return color / (1.0 + max(color.r, max(color.g, color.b)));
}
#endif

#include "AquariusEnergy.fxh"
float4x4 MatrixTransform;
float2 uCenter;
float uRadius;
float uScale;
float2 uSize;
float uTime;
float uProgress;
float uOpacity;
float uCharge;
float uBrightness;
struct VSInput { float4 Color : COLOR0; float3 Position : POSITION0; float2 UV : TEXCOORD0; };
struct PSInput { float4 Position : POSITION0; float2 Pixel : TEXCOORD0; };
PSInput VSMain(VSInput input)
{
    PSInput output;
    output.Position = mul(float4(input.Position, 1.0), MatrixTransform);
    output.Pixel = input.Position.xy;
    return output;
}
float4 PSMain(PSInput input) : COLOR0
{
    float2 delta = (input.Pixel - uCenter) / (uScale > 0 ? uScale : 1);
    float r = length(delta), a = atan2(delta.y, delta.x);
    float legacyRadius = max(max(length(uCenter), length(uSize - uCenter)),
        max(length(float2(uSize.x, 0) - uCenter), length(float2(0, uSize.y) - uCenter))) + 90;
    float radius = saturate(uProgress) * (uRadius > 0 ? uRadius : legacyRadius);
    float n = AquariusNoise(float2(cos(a) * 9 + uTime * 0.7, sin(a) * 9 - r * 0.018 + uTime * 3));
    float warp = (n - 0.5) * 18;
    float front = r - radius + warp;
    float wave = AquariusGaussian(front, 15);
    float core = AquariusGaussian(front, 1.5);
    float secondary = AquariusGaussian(r - radius + 25 - warp * 0.6, 11) * smoothstep(12, 65, radius);
    // Keep the wake close to the front instead of tinting the entire arena.
    float cloud = AquariusGaussian(front + 32, 48) * (0.3 + n * 0.7);
    float lightning = pow(saturate(sin(a * 29 + r * 0.04 + AquariusNoise(delta * 0.014) * 7 - uTime * 8)), 20) * wave;
    float3 color = uOpacity * (float3(0.005, 0.025, 0.13) * cloud
        + float3(0.02, 0.18, 0.85) * wave + float3(0.15, 0.05, 0.44) * secondary
        + float3(0.40, 0.76, 1) * core * 1.2 + float3(0.25, 0.56, 1) * lightning);
    float chargeRing = AquariusGaussian(r - (48 - saturate(uCharge) * 30), 3);
    color += uCharge * (float3(0.04, 0.25, 0.95) * chargeRing + float3(0.60, 0.85, 1) * exp(-r * r / 22));
    return float4(AquariusRadiance(color) * uBrightness, 1);
}
technique AquariusAbyssShockwave
{
    pass WavePass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 PSMain(); }
}

#include "AquariusEnergy.fxh"
float4x4 MatrixTransform;
float2 uFrom;
float2 uTo;
float uTime;
float uBeam;
float uOrb;
float uScale;
float uMode;
float uOpacity;

struct VSInput { float4 Color : COLOR0; float3 Position : POSITION0; float2 UV : TEXCOORD0; };
struct PSInput { float4 Position : POSITION0; float4 Color : COLOR0; float2 Pixel : TEXCOORD0; };
PSInput VSMain(VSInput input)
{
    PSInput output;
    output.Position = mul(float4(input.Position, 1.0), MatrixTransform);
    output.Pixel = input.Position.xy;
    output.Color = input.Color;
    return output;
}
float3 AnchorColor(float2 delta)
{
    float r = length(delta);
    float angle = atan2(delta.y, delta.x);
    float ring = AquariusGaussian(r - 18.0, 1.2);
    float brokenRing = AquariusGaussian(r - 23.0, 0.7) * pow(saturate(sin(angle * 3.0 + uTime)), 2);
    return float3(0.25, 0.49, 1.0) * (ring + brokenRing * 0.5)
        + float3(0.06, 0.14, 0.36) * exp(-r * r / 350.0);
}
float4 AnchorMain(PSInput input) : COLOR0
{
    return float4(AquariusRadiance(AnchorColor((input.Pixel - uTo) / max(0.5, uScale))) * uOpacity, 1);
}
float4 PSMain(PSInput input) : COLOR0
{
    float2 p = input.Pixel;
    float scale = max(0.5, uScale);
    float2 delta = (p - uTo) / scale;
    float r = length(delta);
    float2 direction = uTo - uFrom;
    float beamLength = length(direction);
    direction /= max(beamLength, 0.001);
    float2 local = p - uFrom;
    float x = dot(local, direction) / scale;
    float y = dot(local, float2(-direction.y, direction.x)) / scale;
    float lengthScaled = beamLength / scale;
    float mask = smoothstep(0, 3, x) * (1 - smoothstep(lengthScaled - 2, lengthScaled + 2, x))
        * smoothstep(0, 6, lengthScaled);
    // A narrow, slightly curved brush tip grows into the full ribbon behind the moving orb.
    float tipLength = min(52.0, max(8.0, lengthScaled * 0.4));
    float taper = 0.025 + 0.975 * smoothstep(0, tipLength, x);
    float tipBend = (1 - taper) * sin(x * 0.09 + uTime * 3) * 1.5;
    y -= tipBend;
    float turbulence = AquariusNoise(float2(x * 0.035 - uTime * 4.2, y * 0.13 + uTime));
    float flow = AquariusNoise(float2(x * 0.045 - uTime * 7, y * 0.21));
    float width = (3.6 + turbulence * 3.2) * taper;
    float whiteCore = AquariusGaussian(y, 0.85 * taper);
    float ribbon = AquariusGaussian(y + sin(x * 0.025 - uTime * 9) * 2 * taper, width);
    float otherRibbon = AquariusGaussian(y - sin(x * 0.04 + uTime * 6) * 3 * taper, 1.6 * taper);
    float filament = AquariusGaussian(y + sin(x * 0.055 - uTime * 11) * 4 * taper, 0.6 * taper);
    float3 color = uBeam * mask * (float3(0.76, 0.88, 1.0) * whiteCore * 1.5
        + float3(0.14, 0.32, 1.0) * ribbon * (0.7 + flow)
        + float3(0.52, 0.18, 0.92) * otherRibbon * 0.65
        + float3(0.26, 0.65, 1.0) * filament * (0.2 + flow * 0.5)
        + float3(0.08, 0.12, 0.40) * AquariusGaussian(y, 15 * taper));
    float pulse = 0.9 + sin(uTime * 5) * 0.1;
    color += uOrb * (float3(0.16, 0.29, 0.95) * exp(-r * r / 320.0) * pulse
        + float3(0.38, 0.63, 1.0) * exp(-r * r / 55.0)
        + float3(0.82, 0.93, 1.0) * exp(-r * r / 7.0) * 2.0);
    // Keep the mode uniform compatible with development reloads of the previous renderer.
    color = lerp(color, AnchorColor(delta), saturate(uMode));
    return float4(AquariusRadiance(color) * uOpacity, 1);
}
technique AquariusPrismBeam
{
    pass BeamPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 PSMain(); }
}
technique AquariusPrismAnchors
{
    pass AnchorPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 AnchorMain(); }
}

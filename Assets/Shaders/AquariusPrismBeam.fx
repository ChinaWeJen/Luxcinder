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
float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
}
float3 AnchorColor(float2 delta)
{
    float r = length(delta);
    float angle = atan2(delta.y, delta.x);
    float ring = exp(-pow((r - 18.0) / 1.2, 2));
    float brokenRing = exp(-pow((r - 23.0) / 0.7, 2)) * pow(saturate(sin(angle * 3.0 + uTime)), 2);
    return float3(0.25, 0.49, 1.0) * (ring + brokenRing * 0.5)
        + float3(0.06, 0.14, 0.36) * exp(-r * r / 350.0);
}
float4 AnchorMain(PSInput input) : COLOR0
{
    return float4(AnchorColor((input.Pixel - uTo) / max(0.5, uScale)) * uOpacity, 1);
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
    float mask = smoothstep(0, 3, x) * (1 - smoothstep(lengthScaled - 2, lengthScaled + 2, x));
    // A narrow, slightly curved brush tip grows into the full ribbon behind the moving orb.
    float tipLength = min(52.0, max(8.0, lengthScaled * 0.4));
    float taper = 0.025 + 0.975 * smoothstep(0, tipLength, x);
    float tipBend = (1 - taper) * sin(x * 0.09 + uTime * 3) * 1.5;
    y -= tipBend;
    float turbulence = Noise(float2(x * 0.035 - uTime * 4.2, y * 0.13 + uTime));
    float flow = Noise(float2(x * 0.045 - uTime * 7, y * 0.21));
    float width = (3.8 + turbulence * 4.0) * taper;
    float whiteCore = exp(-y * y / (2.4 * taper * taper));
    float ribbon = exp(-pow((y + sin(x * 0.025 - uTime * 9) * 2 * taper) / width, 2));
    float otherRibbon = exp(-pow((y - sin(x * 0.04 + uTime * 6) * 3 * taper) / (2.0 * taper), 2));
    float3 color = uBeam * mask * (float3(1.0, 0.99, 1.0) * whiteCore * 2.4
        + float3(0.18, 0.29, 1.0) * ribbon * (0.6 + flow)
        + float3(0.45, 0.20, 0.85) * otherRibbon * 0.7
        + float3(0.12, 0.11, 0.38) * exp(-y * y / (300.0 * taper * taper)));
    float pulse = 0.9 + sin(uTime * 5) * 0.1;
    color += uOrb * (float3(0.16, 0.29, 0.95) * exp(-r * r / 320.0) * pulse
        + float3(0.56, 0.68, 1.0) * exp(-r * r / 55.0)
        + float3(1.0, 0.99, 1.0) * exp(-r * r / 11.0) * 2.4);
    // Keep the mode uniform compatible with development reloads of the previous renderer.
    color = lerp(color, AnchorColor(delta), saturate(uMode));
    return float4(color * uOpacity, 1);
}
technique AquariusPrismBeam
{
    pass BeamPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 PSMain(); }
}
technique AquariusPrismAnchors
{
    pass AnchorPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 AnchorMain(); }
}

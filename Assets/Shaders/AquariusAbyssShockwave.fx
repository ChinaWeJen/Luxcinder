float4x4 MatrixTransform;
float2 uCenter;
float uRadius;
float uScale;
float2 uSize;
float uTime;
float uProgress;
float uOpacity;
float uCharge;
struct VSInput { float4 Color : COLOR0; float3 Position : POSITION0; float2 UV : TEXCOORD0; };
struct PSInput { float4 Position : POSITION0; float2 Pixel : TEXCOORD0; };
PSInput VSMain(VSInput input)
{
    PSInput output;
    output.Position = mul(float4(input.Position, 1.0), MatrixTransform);
    output.Pixel = input.Position.xy;
    return output;
}
float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
}
float4 PSMain(PSInput input) : COLOR0
{
    float2 delta = (input.Pixel - uCenter) / (uScale > 0 ? uScale : 1);
    float r = length(delta), a = atan2(delta.y, delta.x);
    float legacyRadius = max(max(length(uCenter), length(uSize - uCenter)),
        max(length(float2(uSize.x, 0) - uCenter), length(float2(0, uSize.y) - uCenter))) + 90;
    float radius = saturate(uProgress) * (uRadius > 0 ? uRadius : legacyRadius);
    float n = Noise(float2(cos(a) * 9 + uTime * 0.7, sin(a) * 9 - r * 0.018 + uTime * 3));
    float warp = (n - 0.5) * 35;
    float wave = exp(-pow((r - radius + warp) / 17, 2));
    float core = exp(-pow((r - radius + warp) / 2.0, 2));
    float secondary = exp(-pow((r - radius * 0.87 - warp * 0.6) / 21, 2));
    float cloud = (1 - smoothstep(radius - 110, radius + 5, r)) * (0.3 + n * 0.7);
    float lightning = pow(saturate(sin(a * 29 + r * 0.04 + Noise(delta * 0.014) * 7 - uTime * 8)), 20) * wave;
    float3 color = uOpacity * (float3(0.005, 0.02, 0.10) * cloud
        + float3(0.02, 0.10, 0.62) * wave * 1.4 + float3(0.06, 0.04, 0.36) * secondary
        + float3(0.35, 0.67, 1) * core + float3(0.36, 0.49, 1) * lightning * 1.8);
    float chargeRing = exp(-pow((r - (48 - uCharge * 30)) / 5, 2));
    color += uCharge * (float3(0.04, 0.15, 0.8) * chargeRing + float3(0.8, 0.91, 1) * exp(-r * r / 28));
    return float4(color, 1);
}
technique AquariusAbyssShockwave
{
    pass WavePass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 PSMain(); }
}

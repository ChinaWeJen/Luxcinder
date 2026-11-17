float4x4 MatrixTransform;
float4 uBounds;
float uTime;
float uScale;
float uBlur;
float uCrack;
float uOpacity;
float uSeed;
float2 uShardCenter;
float4 uShardTransform;

struct VSInput { float4 Color : COLOR0; float3 Position : POSITION0; float2 UV : TEXCOORD0; };
struct PSInput { float4 Position : POSITION0; float2 Pixel : TEXCOORD0; };
PSInput VSMain(VSInput input)
{
    PSInput output;
    output.Position = mul(float4(input.Position, 1), MatrixTransform);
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
float4 ShardMain(PSInput input) : COLOR0
{
    float3 blue = float3(0.24, 0.63, 0.9);
    // Irregular translucent mirror splinters; each quad is thrown outward by the wave.
    // Derive local coordinates from the projected quad, independent of the pixel texture's UVs.
    float2 delta = input.Pixel - uShardCenter;
    float2 p = float2(dot(delta, uShardTransform.xy),
        dot(delta, float2(-uShardTransform.y, uShardTransform.x))) * uShardTransform.zw;
    float slant = sin(uSeed) * 0.35;
    float edge = max(abs(p.x) + abs(p.y) * 0.34 - 0.47, abs(p.y + p.x * slant) - 0.43);
    float mask = 1 - smoothstep(-0.03, 0.015, edge);
    float rim = exp(-abs(edge) * 95);
    float streak = pow(saturate(sin((p.x + p.y * 0.5) * 34 + uSeed)), 20);
    float3 color = blue * (0.14 + streak * 0.18) + float3(0.65, 0.86, 1) * rim * 0.85;
    return float4(color * mask * uOpacity, 1);
}
float4 PSMain(PSInput input) : COLOR0
{
    float3 blue = float3(0.24, 0.63, 0.9);
    float scale = max(uScale, 0.25);
    float2 p = input.Pixel / scale;
    float4 bounds = uBounds / scale;
    float2 center = (bounds.xy + bounds.zw) * 0.5;
    float2 halfSize = max((bounds.zw - bounds.xy) * 0.5, 0.1);
    float2 q = abs(p - center) - halfSize;
    float sdf = length(max(q, 0)) + min(max(q.x, q.y), 0);
    float d = abs(sdf);
    float noise = Noise(p * 0.045 + float2(uTime * 0.6, -uTime * 0.9));
    float width = 7 + uBlur * 24;
    float plane = exp(-d * d / (width * width)) * (0.22 + noise * 0.18);
    float core = exp(-d * d / (1.2 + uBlur * 22)) * (1 - uBlur * 0.7);
    float fringe = exp(-d * d / (430 + uBlur * 600)) * 0.065;
    float flow = 0.75 + 0.25 * sin(p.y * 0.085 + p.x * 0.035 - uTime * 4);
    float cells = Noise(p * 0.075 + uSeed);
    float cracks = exp(-abs(cells - 0.48) * 170) * uCrack;
    float3 color = blue * (plane * flow + fringe) + float3(0.6, 0.87, 1) * (core * 0.6 + cracks * plane * 2.5);
    return float4(color * uOpacity, 1);
}
technique AquariusLightWalls
{
    pass WallPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 PSMain(); }
}
technique AquariusLightShards
{
    pass ShardPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 ShardMain(); }
}

float4x4 MatrixTransform;
float4 uBuilding;
float2 uAtlasSize;
float2 uTileCount;
float uTime;
float uOpacity;
float uSeed;
float2 uRepairOrigin;
float uRepairProgress;
sampler RuinSampler : register(s0);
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
float4 PSMain(PSInput input) : COLOR0
{
    float2 p = input.Pixel - uBuilding.xy;
    float2 local = p / uBuilding.zw;
    float2 flow = float2(p.x * 0.022 + uSeed, p.y * 0.018 + uTime * 0.65);
    float2 away = p - uRepairOrigin;
    float2 wind = away / max(length(away), 1);
    float repair = max(0, uRepairProgress);
    flow -= wind * repair * repair * 5;
    float turbulence = Noise(flow + Noise(flow * 0.57) * 2.3);
    float detail = Noise(flow * 2.6 + float2(0, uTime));
    // Quantize before adding the texel-center offset. Sampling p + 0.5 directly
    // would put every cell's last row/column in the atlas's two-pixel gutter.
    float2 cell = floor(clamp(p, 0, uTileCount * 16 - 1));
    float2 atlas = (floor(cell / 16) * 18 + fmod(cell, 16) + 0.5) / uAtlasSize;
    float inside = step(0, local.x) * step(local.x, 1) * step(0, local.y) * step(local.y, 1);
    float silhouette = tex2D(RuinSampler, atlas).a * inside;
    float center = abs(p.x - uBuilding.z * 0.5) / (uBuilding.z * 0.5 + 80);
    float sides = 1 - smoothstep(0.72, 1, center + (turbulence - 0.5) * 0.18);
    float top = smoothstep(-130, -30, p.y + turbulence * 65) * smoothstep(-140, -112, p.y);
    float bottom = 1 - smoothstep(uBuilding.w - 4, uBuilding.w + 28, p.y);
    float smoke = smoothstep(0.34, 0.82, turbulence * 0.7 + detail * 0.3) * sides * top * bottom;
    float tongues = Noise(float2(p.x * 0.055 + uSeed, p.y * 0.012 + uTime * 1.8));
    float flame = smoothstep(0.42, 0.75, tongues + turbulence * 0.22) * sides * bottom;
    flame *= smoothstep(-45, 25, p.y + tongues * 80);
    // One continuous black silhouette handles both the locked and restoring phases.
    float vapor = saturate(smoke * 0.78 + flame * 0.55);
    float alpha = 1 - (1 - silhouette) * (1 - vapor);
    if (uRepairProgress >= 0)
    {
        // Expand from the repairing player's captured position, with a turbulent soft front.
        float2 farthest = max(abs(uRepairOrigin), abs(uBuilding.zw - uRepairOrigin));
        float reach = length(farthest) + 240;
        float front = lerp(-120, reach, smoothstep(0, 1, repair));
        float raggedDistance = length(away) + (turbulence - 0.5) * 65;
        alpha *= smoothstep(front - 65, front + 65, raggedDistance);
    }
    // Premultiplied alpha: pure black absorbs the scene instead of adding light.
    return float4(0, 0, 0, alpha * uOpacity);
}
technique RuinsCorruption
{
    pass CorruptionPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 PSMain(); }
}

sampler uNoise : register(s1);

matrix uWorldViewProjection;
float uTime;

struct VertexShaderInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float3 TextureCoordinates : TEXCOORD0;
};

struct VertexShaderOutput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float3 TextureCoordinates : TEXCOORD0;
};

VertexShaderOutput VertexShaderFunction(in VertexShaderInput input)
{
    VertexShaderOutput output = (VertexShaderOutput)0;
    output.Position = mul(input.Position, uWorldViewProjection);
    output.Color = input.Color;
    output.TextureCoordinates = input.TextureCoordinates;
    output.TextureCoordinates.y = (output.TextureCoordinates.y - 0.5) / max(abs(input.TextureCoordinates.z), 0.0001) + 0.5;
    return output;
}

float4 PixelShaderFunction(VertexShaderOutput input) : COLOR0
{
    float4 color = input.Color;
    float2 coords = input.TextureCoordinates.xy;

    float thread = pow(saturate(sin(saturate(coords.y) * 3.14159)), 2.0);

    float2 noiseUV = float2(frac(coords.x * 2.3 - uTime * 1.9), frac(coords.y * 0.5 + 0.25));
    float spike = tex2D(uNoise, noiseUV).r;
    float flicker = pow(spike, 3.0);

    float baseBoom = pow(saturate(1.0 - coords.x), 1.3);

    return color * thread * lerp(0.25, 1.0, flicker) * (0.4 + baseBoom * 1.8) * 3.0;
}

technique Technique1
{
    pass SparkPass
    {
        VertexShader = compile vs_3_0 VertexShaderFunction();
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}
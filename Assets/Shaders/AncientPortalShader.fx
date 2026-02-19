sampler uImage0 : register(s0);
sampler uImage1 : register(s1);

float4x4 MatrixTransform;

struct VS_INPUT {
    float4 color : COLOR0;
    float3 position : POSITION;
    float2 texCoord : TEXCOORD0;
};

struct PS_INPUT {
    float4 position : POSITION;
    float4 color : COLOR0;
    float2 texCoord0 : TEXCOORD0;
    float2 texCoord1: TEXCOORD1;
};

PS_INPUT VS_Main(VS_INPUT input) {
    PS_INPUT output;
    output.position = mul(float4(input.position, 1.0f), MatrixTransform);
    output.color = input.color;
    output.texCoord0 = input.texCoord;
    output.texCoord1 = output.position.xy;
    return output;
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float4 color = tex2D(uImage0, input.texCoord0);
    float4 portalColor = tex2D(uImage1, input.texCoord1.xy * 0.5 + 0.5);

    if(color.g > 0.9 && color.r < 0.1 && color.b < 0.1) {
        return portalColor;
    } else {
        return color * input.color;
    }
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_2_0 VS_Main();
        PixelShader = compile ps_2_0 PS_Main();
    }
}
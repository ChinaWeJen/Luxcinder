sampler uArt : register(s0);
sampler uLight : register(s1);
sampler uCavity : register(s2);
float4x4 MatrixTransform;
struct VI { float4 color:COLOR0; float3 position:POSITION; float2 uv:TEXCOORD0; };
struct PI { float4 position:POSITION; float4 color:COLOR0; float2 uv:TEXCOORD0; };
PI VS_Main(VI i) { PI o; o.position=mul(float4(i.position,1),MatrixTransform); o.color=i.color; o.uv=i.uv; return o; }
float4 PS_Main(PI i):COLOR0
{
    float4 art=tex2D(uArt,i.uv);
    float3 light=tex2D(uLight,i.uv).rgb;
    float cavity=tex2D(uCavity,i.uv).a;
    // No minimum brightness, additive glow or emissive bypass, including vascular pulses and floor mist.
    return float4(art.rgb*light,art.a)*cavity;
}
technique Environment { pass EnvironmentPass { VertexShader=compile vs_3_0 VS_Main(); PixelShader=compile ps_3_0 PS_Main(); } }

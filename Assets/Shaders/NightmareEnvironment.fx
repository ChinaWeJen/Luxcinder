sampler uArt : register(s0);
sampler uLight : register(s1);
sampler uCavity : register(s2);
sampler uFog : register(s3);
float4x4 MatrixTransform;
float uFogOpacity;
float uBeamGain;
struct VI { float4 color:COLOR0; float3 position:POSITION; float2 uv:TEXCOORD0; };
struct PI { float4 position:POSITION; float4 color:COLOR0; float2 uv:TEXCOORD0; };
PI VS_Main(VI i) { PI o; o.position=mul(float4(i.position,1),MatrixTransform); o.color=i.color; o.uv=i.uv; return o; }
float4 PS_Main(PI i):COLOR0
{
    float4 art=tex2D(uArt,i.uv);
    float4 light=tex2D(uLight,i.uv);
    float cavity=tex2D(uCavity,i.uv).a;
    float4 fog=tex2D(uFog,i.uv);
    float depth=fog.a;
    float folds=saturate((fog.b/max(depth,.008)-.14)*4.0);
    // Dense fog softens its own highlights; ambient lights keep their color.
    float exposed=depth*(1-.63*depth);
    float3 fogLit=(fog.rgb+exposed*(.35+folds*.65)*float3(.11,.085,.16))*light.rgb;
    float beam=light.a*uBeamGain*exposed*(.56+.91*folds);
    fogLit+=beam*float3(.71,.25,1);
    float4 litFog=float4(min(fogLit,depth),depth)*uFogOpacity;
    return (litFog+float4(art.rgb*light.rgb,art.a)*(1-litFog.a))*cavity;
}
technique Environment { pass EnvironmentPass { VertexShader=compile vs_3_0 VS_Main(); PixelShader=compile ps_3_0 PS_Main(); } }

sampler uImage0 : register(s0);
texture uBloom;
sampler BloomSampler : register(s1) = sampler_state { Texture=<uBloom>; MinFilter=Linear; MagFilter=Linear; MipFilter=None; AddressU=Clamp; AddressV=Clamp; };
float2 uStep;
float uExtract;
float uStrength;
float3 Extract(float2 uv)
{
    float3 c=tex2D(uImage0,uv).rgb;
    float bright=max(c.r,max(c.g,c.b));
    return c*lerp(1,smoothstep(0.12,0.65,bright),uExtract);
}
float4 BlurMain(float2 uv:TEXCOORD0):COLOR0
{
    float3 c=Extract(uv)*0.227027;
    c+=(Extract(uv+uStep*1.384615)+Extract(uv-uStep*1.384615))*0.316216;
    c+=(Extract(uv+uStep*3.230769)+Extract(uv-uStep*3.230769))*0.070270;
    return float4(c,1);
}
float4 CompositeMain(float2 uv:TEXCOORD0):COLOR0
{
    return float4(tex2D(uImage0,uv).rgb+tex2D(BloomSampler,uv).rgb*uStrength,1);
}
technique Blur { pass BlurPass { PixelShader=compile ps_3_0 BlurMain(); } }
technique Composite { pass CompositePass { PixelShader=compile ps_3_0 CompositeMain(); } }

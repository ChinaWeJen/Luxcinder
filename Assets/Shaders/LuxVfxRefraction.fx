sampler uImage0 : register(s0);
sampler uImage1 : register(s1);
float4x4 uMaskTransform;
float2 uScreenSize;
float2 uMaskTexel;
float uIntensity;
float uOpacity;
float Height(float2 uv)
{
    if (uv.x<0 || uv.y<0 || uv.x>1 || uv.y>1) return 0;
    return dot(tex2D(uImage1,uv).rgb,float3(0.299,0.587,0.114));
}
float4 RefractMain(float2 uv:TEXCOORD0):COLOR0
{
    float2 maskUV=mul(float4(uv*uScreenSize,0,1),uMaskTransform).xy;
    float2 gradient=float2(Height(maskUV+float2(uMaskTexel.x,0))-Height(maskUV-float2(uMaskTexel.x,0)),
        Height(maskUV+float2(0,uMaskTexel.y))-Height(maskUV-float2(0,uMaskTexel.y)));
    float2 offset=gradient*uIntensity*uOpacity*12/max(uScreenSize,1);
    float4 color=tex2D(uImage0,saturate(uv+offset));
    color.r=tex2D(uImage0,saturate(uv+offset*1.12)).r;
    color.b=tex2D(uImage0,saturate(uv+offset*0.9)).b;
    return color;
}
technique VfxRefraction { pass VfxRefractionPass { PixelShader=compile ps_3_0 RefractMain(); } }

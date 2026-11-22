sampler uField : register(s0);
sampler uNoise : register(s1);
float4x4 MatrixTransform;
float uTime;
float2 uEye;
float uDetail;
float uAttackVisibility;
float uFloorOpacity;

struct VS_INPUT { float4 color:COLOR0; float3 position:POSITION; float2 uv:TEXCOORD0; };
struct PS_INPUT { float4 position:POSITION; float4 color:COLOR0; float2 uv:TEXCOORD0; };
PS_INPUT VS_Main(VS_INPUT i)
{
    PS_INPUT o; o.position=mul(float4(i.position,1),MatrixTransform); o.color=i.color; o.uv=i.uv; return o;
}
float4 PS_Main(PS_INPUT i):COLOR0
{
    float2 p=i.uv*float2(200,104);
    float4 field=tex2D(uField,i.uv);
    float2 drift=float2(uTime*.0013,-uTime*.0008);
    float2 uv=p/float2(160,138);
    float2 warp=tex2D(uNoise,uv*.43+drift*.7).rg-.5;
    float4 broad=tex2D(uNoise,uv*.83+warp*.48+drift);
    float middle=tex2D(uNoise,uv*1.87-warp*.41-drift*.63).g;
    float grain=middle;
    float lace=middle;
    if(uDetail>1.5)
    {
        grain=tex2D(uNoise,uv*4.17+warp*.6+drift*1.43).b;
        lace=tex2D(uNoise,uv*8.29+float2(middle,broad.g)*.37-drift*1.1).g;
    }
    float ridge=pow(saturate(1-abs(middle-.5)*6),2);
    float strands=ridge*smoothstep(.25,.78,grain)*(.45+lace*.55);
    if(uDetail<2.5) strands*=.65;
    // Multiscale folds share the transported density, including player clearings and piled wakes.
    float density=max(0,field.r*2-.02);
    float textureDensity=.5+pow(saturate(broad.r*1.35-.12),1.25)*.85+middle*.28+strands*.14;
    float opticalDepth=density*textureDensity;
    float alpha=min(1-exp(-opticalDepth*1.22),.68)*field.g;
    float3 dark=float3(.11,.10,.16), body=float3(.23,.21,.31), rim=float3(.34,.31,.43);
    float fold=smoothstep(.26,.77,middle)*(.63+.37*grain);
    float3 color=lerp(dark,body,saturate(broad.g*.46+fold*.57));
    color=lerp(color,rim,strands*.35+fold*.21);
    // The independently judged poison band is visualized by lit, non-additive floor wisps.
    float floor=smoothstep(84,99,p.y)*uFloorOpacity;
    float wisps=.36+broad.r*.36+middle*.2+strands*.08;
    alpha=1-(1-alpha)*(1-floor*wisps*.8*field.g);
    color=lerp(color,float3(.29,.14,.39),floor*.78);
    // Floor mist follows the same displacement and attack-clearance rules as the upper banks.
    float occupancy=smoothstep(.025,.2,density);
    float eye=smoothstep(10,31,length((p-uEye)*float2(.9,1)));
    alpha*=occupancy*lerp(.24,1,eye)*field.b*uAttackVisibility;
    // Premultiplied output for the vanilla AlphaBlend world batch.
    return float4(color*alpha,alpha);
}
technique Nebula { pass NebulaPass { VertexShader=compile vs_3_0 VS_Main(); PixelShader=compile ps_3_0 PS_Main(); } }

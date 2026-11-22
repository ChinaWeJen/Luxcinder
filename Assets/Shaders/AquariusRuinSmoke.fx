float4x4 MatrixTransform;
float2 uCenter;
float2 uSize;
float uTime;
float uMode;
float uPower;
float uLayer;
// Advected leading edge, trailing edge, rupture expansion, gathering strength.
float4 uStage;
struct Input { float4 Position : POSITION0; float4 Color : COLOR0; float2 UV : TEXCOORD0; };
struct Output { float4 Position : POSITION0; float2 Local : TEXCOORD0; };
Output VS(Input v)
{
    Output o;
    o.Position=mul(v.Position,MatrixTransform);
    o.Local=(v.Position.xy-uCenter)/uSize;
    return o;
}
float Hash(float2 p)
{
    float3 q=frac(float3(p.x,p.y,p.x)*.1031);
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float Noise(float2 p)
{
    float2 q=floor(p), f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(Hash(q),Hash(q+float2(1,0)),f.x),lerp(Hash(q+float2(0,1)),Hash(q+1),f.x),f.y);
}
float Fbm(float2 p)
{
    float v=.57*Noise(p);
    p=mul(p,float2x2(1.6,-1.2,1.2,1.6))+13.7;
    v+=.28*Noise(p); p=p*2.03+7.2;
    return v+.15*Noise(p);
}
float4 PS(Output i) : COLOR0
{
    float2 p=i.Local;
    float t=uTime, seed=uLayer*19.3;
    float density=0, detail=0, edge=0;
    if(uMode<.5)
    {
        float y=saturate(p.y+.5);
        // Negative time in the sampling coordinates transports density downwards.
        float2 flow=float2(p.x*10,y*9-t*1.7)+seed;
        float2 warp=float2(Noise(flow*.6+5),Noise(flow*.6-9))-.5;
        detail=Fbm(flow+warp*2.8);
        float center=sin(y*6-t*1.2+seed)*.055*sin(y*3.14159);
        float billow=.82+.18*sin(y*27-t*4+seed);
        float width=lerp(.032,.32,pow(y,.7))*billow;
        float radius=abs(p.x-center)/(width*(.55+detail*.95));
        density=(1-smoothstep(.35,1.25,radius))*(.2+detail*1.15);
        density*=smoothstep(y-.07,y+.03,uStage.x)*(1-smoothstep(y-.03,y+.07,uStage.y));
        density*=smoothstep(0,.02,y)*(1-smoothstep(.95,1,y));
        edge=saturate(radius);
    }
    else if(uMode<1.5)
    {
        // Elliptical rolling cloud, drawn as separate back and front strata.
        float2 q=p*2;
        float angle=atan2(q.y,q.x), r=length(q);
        // Outward-moving sample coordinates carry the visible wisps into the ruin.
        float2 inward=q/max(r,.08)*t*.38;
        float2 flow=q*3+inward+float2(sin(angle+t*.6),cos(angle-t*.4))*.5;
        detail=Fbm(flow+seed+float2(t*.18,-t*.25));
        float radius=r+(detail-.5)*.44;
        density=(1-smoothstep(.35,.98,radius))*(.5+detail*.8);
        float hole=smoothstep(uStage.z*.8,uStage.z*1.5+.02,r);
        density*=hole;
        edge=saturate(r);
    }
    else if(uMode<2.5)
    {
        // A turbulent low smoke wave; it expands without a hard circular outline.
        float2 q=p*2;
        float r=length(q);
        detail=Fbm(q*4+float2(-t*.8,t*.3)+seed);
        float band=abs(r-.66+(detail-.5)*.2);
        density=exp(-band*band*75)*(.3+detail*.9)*(1-smoothstep(.82,1,r));
        edge=saturate(band*4);
    }
    else
    {
        float2 q=p*2;
        detail=Fbm(q*3+float2(t*.4,-t*.5)+seed);
        float radius=length(q)+(detail-.5)*.35;
        density=(1-smoothstep(.2,.95,radius))*uStage.w;
        edge=saturate(radius);
    }
    // Every layer vanishes before its quad boundary, including low quality sampling.
    density*=1-smoothstep(.43,.5,max(abs(p.x),abs(p.y)));
    float alpha=saturate(density*uPower);
    float rim=saturate(edge*.55+detail*.95-.4);
    float3 color=lerp(float3(.002,.003,.005),float3(.1,.115,.135),rim*.8);
    return float4(color*alpha,alpha);
}
technique Smoke { pass P { VertexShader=compile vs_3_0 VS(); PixelShader=compile ps_3_0 PS(); } }

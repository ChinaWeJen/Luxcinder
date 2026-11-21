// A local procedural field; no screen capture or global post-processing state.
float4x4 MatrixTransform;
float uAge;
float uHold;
float uTime;
float2 uSize;
struct VSIn { float4 Color:COLOR0; float3 Position:POSITION0; float2 UV:TEXCOORD0; };
struct PSIn { float4 Position:POSITION0; float2 Pixel:TEXCOORD0; };
PSIn VSMain(VSIn i) { PSIn o; o.Position=mul(float4(i.Position,1),MatrixTransform); o.Pixel=i.Position.xy; return o; }
float Hash(float2 p) { return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453); }
float Noise(float2 p)
{
    float2 c=floor(p), f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(Hash(c),Hash(c+float2(1,0)),f.x),
        lerp(Hash(c+float2(0,1)),Hash(c+1),f.x),f.y);
}
float Feather(float2 p) { float2 d=abs(p)/(uSize*.5); return 1-smoothstep(.80,.98,max(d.x,d.y)); }
float4 Radiance(float3 c,float2 p) { return float4((1-exp(-c))*Feather(p),0); }
float4 Impact(PSIn i):COLOR0
{
    float2 p=i.Pixel-uSize*.5;
    // A shallow, left-facing portal plane rather than a frontal circle.
    float2 plane=float2(p.x/.88294759,p.y+p.x*.08);
    float r=length(plane), a=atan2(plane.y,plane.x);
    float grain=Noise(plane*.065+uTime*float2(.7,-.3));
    float3 c=0;
    if(uAge<0)
    {
        float charge=saturate(uHold), radius=lerp(39,20,charge);
        float ring=exp(-pow((r-radius-(grain-.5)*3)/2.8,2));
        float whorl=pow(saturate(.5+.5*sin(a*7+r*.18-uTime*11)),8);
        float bank=exp(-pow(r/49,2))*(.08+whorl*.2);
        c=float3(.25,.065,.58)*(ring*.75+bank)*charge;
        c+=float3(.65,.36,.95)*ring*pow(charge,3)*.8;
    }
    else
    {
        float t=saturate(uAge/46), life=pow(1-t,1.55);
        float radius=11+205*(1-pow(1-t,2));
        float distortion=(grain-.5)*(2+t*6);
        float rim=exp(-pow((r-radius-distortion)/(1.1+t*2.3),2));
        float bloom=exp(-pow((r-radius)/(5+t*8),2));
        float echo=exp(-pow((r-radius*.76)/(2+t*3),2))*.26;
        float broken=.58+.42*Noise(float2(a*10,uTime*2));
        float snap=exp(-dot(plane,plane)/680)*pow(saturate(1-uAge/7),2);
        c=(float3(.76,.61,1)*rim*2.5+float3(.28,.075,.67)*(bloom*.9+echo))*life*broken;
        c+=float3(.85,.75,1)*snap*2.2;
        float spokes=pow(saturate(.5+.5*sin(a*29+Noise(float2(a*7,0))*4)),30);
        float rays=spokes*exp(-pow((r-radius*.9)/(12+t*18),2));
        c+=float3(.40,.23,.78)*rays*life*.55;
    }
    return Radiance(c,p);
}
float4 Wake(PSIn i):COLOR0
{
    if(uAge<0 || uAge>38) return 0;
    float2 p=i.Pixel-uSize*.5;
    float2 direction=normalize(float2(-23.5,-9.5+uAge*.34));
    float along=dot(p,direction), side=dot(p,float2(-direction.y,direction.x));
    float age=saturate(uAge/38), life=pow(1-age,1.3);
    float width=10+saturate(-along/160)*28;
    float jitter=(Noise(float2(along*.06,uTime*8))-.5)*2;
    float tail=smoothstep(-215,-145,along)*(1-smoothstep(-3,21,along));
    float arc=exp(-pow((abs(side+jitter)-width)/1.25,2));
    float sheath=exp(-pow((abs(side)-width)/5,2));
    float3 c=(float3(.66,.43,.96)*arc+float3(.22,.08,.53)*sheath*.35)*tail*life;
    [unroll] for(int n=0;n<7;n++)
    {
        float seed=Hash(float2(n,2)), signSide=n%2==0?1:-1;
        float lane=signSide*(5+seed*21), phase=frac(seed+uAge*(.037+seed*.025));
        float head=15-phase*175;
        float stream=exp(-pow((side-lane-jitter*.4)/.7,2))*
            smoothstep(head-34,head-19,along)*(1-smoothstep(head-2,head+3,along));
        c+=float3(.55,.36,.92)*stream*life*.75;
    }
    return Radiance(c,p);
}
technique PortalReboundImpact { pass P { VertexShader=compile vs_3_0 VSMain(); PixelShader=compile ps_3_0 Impact(); } }
technique PortalReboundWake { pass P { VertexShader=compile vs_3_0 VSMain(); PixelShader=compile ps_3_0 Wake(); } }

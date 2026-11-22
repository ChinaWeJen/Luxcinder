float4x4 MatrixTransform;
float2 uCenter;
float2 uSize;
float2 uAxis;
float uTime;
float uMode;
float uPower;
texture Texture;
sampler TextureSampler = sampler_state { Texture = <Texture>; MinFilter = Linear; MagFilter = Linear; AddressU = Clamp; AddressV = Clamp; };
struct Input { float4 Position : POSITION0; float4 Color : COLOR0; float2 UV : TEXCOORD0; };
struct Output { float4 Position : POSITION0; float2 Local : TEXCOORD0; float2 UV : TEXCOORD1; float4 Color : COLOR0; };
Output VS(Input v)
{
    Output o;
    o.Position = mul(v.Position, MatrixTransform);
    float2 d = v.Position.xy - uCenter;
    o.Local = float2(dot(d, uAxis), dot(d, float2(-uAxis.y,uAxis.x))) / max(uSize,.01);
    o.UV=v.UV; o.Color=v.Color; return o;
}
float4 PS(Output i) : COLOR0
{
    float2 p=i.Local;
    float mask=0;
    float3 blue=float3(.22,.69,.94), color=blue;
    float ripple=.65+.35*sin(p.x*44-uTime*7+sin(p.y*19));
    if(uMode<.5)
    {
        float taper=saturate((.5-abs(p.x))*18);
        mask=exp(-p.y*p.y*180)*taper*(.4+.6*ripple);
        color=lerp(blue,float3(.8,.96,1),exp(-p.y*p.y*1400));
    }
    else if(uMode<1.5)
    {
        float tip=-.46+abs(p.x)*1.1+.04*sin(p.x*38-uTime*15);
        float body=saturate((p.y-tip)*20)*saturate((.5-p.y)*18);
        mask=body*saturate((.5-abs(p.x))*12);
        color=lerp(float3(.025,.08,.13),blue,saturate(1-abs(tip-p.y)*6));
    }
    else if(uMode<2.5)
    {
        float a=tex2D(TextureSampler,i.UV).a;
        float scan=.65+.35*sin(p.y*110-uTime*12);
        mask=a*scan*.65;
        color=blue+float3(.3,.3,.3)*pow(saturate(sin(p.y*33-uTime*6)),10);
    }
    else if(uMode<3.5)
    {
        float r=length(p*2);
        mask=exp(-pow((r-.78)*22,2))*(.6+.4*sin(atan2(p.y,p.x)*6-uTime*4));
    }
    else if(uMode<4.5)
    {
        // A curved wake, drawn within an oriented quad.
        float curve=.28*sin((p.x+.5)*3.141593);
        mask=exp(-pow((p.y-curve)*45,2))*saturate((.5-abs(p.x))*12)*ripple;
    }
    else if(uMode<5.5)
    {
        float t=saturate(p.y+.5);
        float edge=lerp(.014,.5,t);
        float flicker=(sin(t*110-uTime*17)+sin(t*57+uTime*9))*.012*t;
        mask=1-smoothstep(edge-.015,edge+flicker,abs(p.x));
        color=0;
    }
    else
    {
        float r=length(p*2.4);
        float teeth=sin(atan2(p.y,p.x)*43-uTime*12)*.05;
        mask=saturate((.95+teeth-r)*35)*saturate((r-.72)*30);
        color=0;
    }
    mask=saturate(mask*uPower)*i.Color.a;
    return float4(color*mask,mask);
}
technique Trident { pass P { VertexShader=compile vs_3_0 VS(); PixelShader=compile ps_3_0 PS(); } }

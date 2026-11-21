float4x4 MatrixTransform;
float2 uCenter;
float2 uSize;
float uTime;
float uMode;
float uSymbol;
float uPower;
struct Input { float4 Position : POSITION0; float4 Color : COLOR0; float2 UV : TEXCOORD0; };
struct Output { float4 Position : POSITION0; float2 P : TEXCOORD0; };
Output VS(Input v) { Output o; o.Position=mul(v.Position,MatrixTransform);o.P=(v.Position.xy-uCenter)/uSize*2;return o; }
float4 PS(Output i) : COLOR0
{
    float2 p=i.P;float r=length(p);float a=atan2(p.y,p.x);
    float mask=0;
    float3 color=float3(.35,.7,1);
    if(uMode<.5)
    {
        float d=r-.46;
        // Threshold blending keeps glyph selection consistent across FNA shader backends.
        d=lerp(d,(abs(p.x)+abs(p.y))*.7071-.42,step(.5,uSymbol));
        d=lerp(d,max(abs(p.x)*.866-p.y*.5,p.y)-.34,step(1.5,uSymbol));
        d=lerp(d,max(abs(p.x),abs(p.y))-.38,step(2.5,uSymbol));
        float ink=saturate((exp(-d*d*1100)+exp(-pow((r-.78)*28,2))*.3)*uPower);
        float plate=(1-smoothstep(.69,.81,r))*.82;
        float alpha=ink+plate*(1-ink);
        return float4(float3(.7,.93,1)*ink+float3(.025,.065,.09)*plate*(1-ink),alpha);
    }
    else if(uMode<1.5)
    {
        mask=exp(-pow((r-.72)*28,2))*(.7+.3*sin(a*4-uTime*3));
        mask+=exp(-r*r*6)*.13;
        color=float3(.25,.9,.72);
        float ink=saturate(mask*uPower);
        float rim=exp(-pow((r-.72)*15,2))*.6;
        return float4(color*ink+float3(.025,.09,.08)*rim*(1-ink),ink+rim*(1-ink));
    }
    else if(uMode<2.5)
    {
        float diamond=abs(p.x)+abs(p.y);
        mask=exp(-pow((diamond-.65)*28,2))+exp(-pow((r-.84)*25,2))*.5;
        color=float3(.9,.7,.27);
    }
    else if(uMode<3.5)
    {
        float segments=step(.3,frac(a/6.283185*8+uSymbol*.04));
        mask=exp(-pow((r-.78)*35,2))*segments*(.5+.5*sin(a*3+uTime));
        color=lerp(float3(.18,.42,.65),float3(.65,.9,1),saturate(uPower-1));
    }
    else
    {
        mask=exp(-pow((r-.82)*32,2))*(.8+.2*sin(a*4-uTime*2));
        mask+=exp(-r*r*5)*.08;
        color=float3(.42,.84,1);
    }
    mask*=1-smoothstep(.88,1,r);
    float alpha=saturate(mask*uPower);
    return float4(color*alpha,alpha);
}
technique Puzzle { pass P { VertexShader=compile vs_3_0 VS(); PixelShader=compile ps_3_0 PS(); } }

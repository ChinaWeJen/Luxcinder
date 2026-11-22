float4x4 MatrixTransform;
float2 uSize,uMapStep,uCoverageHeads;
float4 uTitleBox,uTextState,uRightHeads,uLeftHeads,uPlayerSafe,uBossSafe;
float4 uPresence;
float uTime,uClear,uMotion,uFacets,uReduced,uDetail,uSeed;
sampler MapSampler : register(s0);
texture uName;
sampler NameSampler : register(s1) = sampler_state { Texture=<uName>; MinFilter=Linear; MagFilter=Linear; MipFilter=None; AddressU=Clamp; AddressV=Clamp; };
texture uFlowNoise;
sampler FlowSampler : register(s2) = sampler_state { Texture=<uFlowNoise>; MinFilter=Linear; MagFilter=Linear; MipFilter=None; AddressU=Wrap; AddressV=Wrap; };

float3 VolumeNoise(float2 p)
{
    float2 cell=floor(p),f=frac(p); f=f*f*(3-2*f);
    return tex2D(FlowSampler,(cell+f+.5)/256).rgb;
}
// Independent scales: broad billow, folded sheets, then stretched shear fibers.
float4 MistField(float2 p,float clock)
{
    float2 wind=float2(-clock*.72,clock*.37);
    float3 a=VolumeNoise(p*float2(.64,.93)+wind+uSeed*3.7);
    float2 q=p+(a.gb-.5)*1.6;
    float3 b=VolumeNoise(q*float2(1.12,1.65)+wind*1.31+17.4);
    q+=(b.bg-.5)*.48;
    float3 c=VolumeNoise(q*float2(2.25,3.2)+wind*1.77+71.3);
    float3 d=VolumeNoise(q*float2(4.8,8.4)+wind*2.4+132.1);
    return float4(b.r*.48+c.g*.34+d.b*.18,c.r*.60+d.g*.40,a.g-.5,b.b-.5);
}

float Hash(float2 p)
{
    float3 q=frac(float3(p.x,p.y,p.x)*.1031); q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float Noise(float2 p)
{
    float2 i=floor(p),f=frac(p); f=f*f*(3-2*f);
    return lerp(lerp(Hash(i),Hash(i+float2(1,0)),f.x),lerp(Hash(i+float2(0,1)),Hash(i+1),f.x),f.y);
}
float Fbm(float2 p)
{
    float f=Noise(p)*.55;
    p=mul(p,float2x2(1.6,-1.2,1.2,1.6))+float2(7.4,3.1); f+=Noise(p)*.28;
    return f+Noise(p*2.03+5.8)*.17*lerp(.55,1,uDetail);
}
float Rect(float2 uv,float4 box,float feather)
{
    float2 d=max(box.xy-uv,uv-box.xy-box.zw)*uSize;
    return (1-smoothstep(0,feather,max(d.x,d.y)))*step(.0001,box.z)*step(.0001,box.w);
}
float ReleaseDistance()
{
    return uPresence.y*(2-uPresence.y);
}

struct DomainInput { float2 Position:POSITION0; float4 Meta:TEXCOORD0; float2 Flex:TEXCOORD1; };
struct DomainOutput { float4 Position:POSITION0; float4 Meta:TEXCOORD0; float2 UV:TEXCOORD1; };
DomainOutput MapVS(DomainInput v)
{
    DomainOutput o;
    float clock=uPresence.w;
    float wing=sin(v.Meta.x*11-clock*3.1+v.Meta.w*1.8)*.0025;
    float fine=sin(v.Meta.x*24-clock*4.6)*.0007;
    float2 p=v.Position+v.Flex*(wing+fine)*uMotion;
    float canopy=step(7.5,v.Meta.w);
    float2 center=uTitleBox.xy+uTitleBox.zw*float2(.48,.5);
    float2 pressure=float2(1-.06*uPresence.x+.025*uPresence.y,1-.29*uPresence.x+.12*uPresence.y);
    float2 carry=float2(1.05,-.43)*uTitleBox.w*uSize.y/uSize*ReleaseDistance();
    p=lerp(p,center+(p-center)*pressure+carry,canopy);
    o.Position=mul(float4(p,0,1),MatrixTransform); o.Meta=v.Meta; o.UV=p; return o;
}

float4 MapPS(DomainOutput i):COLOR0
{
    float s=i.Meta.x,order=i.Meta.y,v=i.Meta.z,kind=i.Meta.w;
    float left=kind==1||kind==3||kind==5||kind==7?1:0;
    float4 heads=lerp(uRightHeads,uLeftHeads,left);
    float clock=uPresence.w;
    float canopy=step(7.5,kind),veil=1-step(1.5,kind),tip=step(3.5,kind)*(1-step(7.5,kind));
    float follower=step(5.5,kind)*(1-step(7.5,kind));
    float drift=clock*(.12+tip*.16);
    float thrust=0;
    float large=Fbm(float2(s*6.1-drift,v*1.8+s*2.3)+uSeed);
    float rolling=Noise(float2(s*15-clock*.21,v*4.2+large*2)+kind*3.7);
    float warp=(large-.5)*.14+(rolling-.5)*.035;
    float across=v+warp;
    float profile=.55+.24*Noise(float2(s*9,kind+4.1))+.08*sin(s*21+kind*.8);
    float center=(Noise(float2(s*13-clock*.08,kind+1.7))-.5)*.25;
    float growth=smoothstep(-.022,.006,lerp(uCoverageHeads.x,uCoverageHeads.y,left)-s);
    float opacity=1,edgeSoft=.08,density=1;
    float4 canopyFog=0;
    float age=saturate((heads.x-s)/.32);

    if(veil>.5)
    {
        float haze=Fbm(float2(s*8-clock*.085,v*2.5)+large*1.8);
        float envelope=exp(-pow(abs(across-center)*1.65,2.4));
        density=saturate((haze-.16)*2.15)*envelope;
        opacity=.68; edgeSoft=.24;
        profile=.86;
    }
    else if(tip>.5)
    {
        float head=lerp(heads.x,heads.y,follower);
        float span=lerp(.40,.28,follower);
        float behind=(head-s)/span;
        clip(behind); clip(1-behind);
        thrust=left*(1-follower)*smoothstep(.438,.56,head)*(1-smoothstep(.69,.83,head));
        float blade=pow(saturate(behind/.30),1.10)*pow(saturate(1-behind),1.65);
        float bend=sin(behind*3.141593)*(heads.w*.16+follower*(.33+sin(behind*5)*.12));
        across-=bend;
        profile=blade*lerp(.52,.12,follower)*(1-heads.w*.28+thrust*.22);
        profile*=1-heads.w*.18*step(0,across*(1-2*left));
        float release=1-smoothstep(lerp(.70,1.78,left),lerp(.83,1.96,left),uTime);
        release*=1-left*smoothstep(.79,.89,heads.x);
        profile*=release; clip(release-.001);
        growth=1; opacity=lerp(.99,.70*(.22+.78*heads.w),follower);
        edgeSoft=lerp(.010,.10,smoothstep(.05,.60,behind)*step(0,across*(1-2*left)));
        density=smoothstep(0,.012,behind)*(1-smoothstep(.70,1,behind));
    }
    else if(canopy>.5)
    {
        float secondary=step(8.5,kind);
        float taper=pow(saturate(1-s),.76);
        profile=(.83+.08*sin(s*9))*taper;
        center=.05*sin(s*7)+secondary*(.13+.1*sin(s*4));
        across+=.12*sin(s*4+large*1.6);
        float canopyHead=saturate((uTime-1.20)/.21);
        growth=smoothstep(0,.015,canopyHead-s);
        profile*=pow(saturate((canopyHead-s)/.16),.7);
        float2 p=(i.UV-uTitleBox.xy)*uSize/(uTitleBox.w*uSize.y);
        float4 mist=MistField(p,clock);
        canopyFog=mist;
        profile*=.80+mist.x*.48;
        across+=mist.z*.18;
        density=.38+.62*smoothstep(.22,.74,mist.x);
        density=saturate(density*(1+.26*uPresence.x))*(1-.28*uPresence.y);
        opacity=lerp(.98,.73,secondary); edgeSoft=.14;
    }
    else
    {
        // The wake fans into a ragged sheet after the leading core passes it.
        float torn=Noise(float2(s*18+rolling*2,across*3.1-clock*.07));
        opacity=lerp(.84,.42,age);
        density=lerp(.95,smoothstep(.18,.68,torn),age*.80);
        profile*=lerp(1,1.35,age);
        edgeSoft=lerp(.035,.17,age);
    }

    if(canopy<.5&&tip<.5)
    {
        float lag=lerp(uCoverageHeads.x,uCoverageHeads.y,left)-s;
        profile*=pow(saturate(lag/.105),.72);
        profile*=pow(saturate((1-s)/.14),.8);
    }

    // Longitudinal tear contours, separated from low-frequency body roll.
    float thread=Noise(float2(s*21-clock*.34,across*43+large*3));
    if(left<.5&&canopy<.5&&tip<.5)
    {
        // Pull the old wake toward the lower exit as the left blade takes over.
        float retreat=smoothstep(.69,1.24,uTime);
        float front=smoothstep(.74,1.50,uTime);
        float fibers=smoothstep(.31,.74,thread);
        profile*=lerp(1,.52,retreat);
        opacity*=lerp(1,.14,retreat);
        density*=lerp(1,fibers*smoothstep(front-.19,front+.09,s+(thread-.5)*.09),retreat);
    }
    float edgeNoise=(thread-.5)*lerp(.12,.035,tip)+(rolling-.5)*.055;
    float distance=abs(across-center)-profile+edgeNoise;
    float aa=max(fwidth(across)*.75,.006);
    float form=1-smoothstep(-max(aa,edgeSoft*.24),max(aa,edgeSoft),distance);
    density*=form;

    float cutNoise=(large-.5)*.037+(thread-.5)*.017;
    float survive=smoothstep(-.018,.018,order-uClear+cutNoise);
    if(uClear<-.03)survive=1;
    if(uClear>1.06)survive=0;

    // The canopy keeps its natural density across the glyphs; no reading aperture is carved.
    float solid=0;
    if(canopy>.5)
    {
        solid=pow(saturate(1-abs(across-center)/max(profile,.001)),.4)*smoothstep(1.30,1.40,uTime);
    }
    float alpha=density*opacity*growth*survive;
    if(tip<.5)
    {
        // Fade within the swept domain even where noise pushes the form against its mesh edge.
        alpha*=(1-smoothstep(.78,1,abs(v)))*(1-smoothstep(.83,.97,s+(thread-.5)*.055));
    }
    float protect=max(Rect(i.UV,uPlayerSafe,35*uSize.y/1080),Rect(i.UV,uBossSafe,35*uSize.y/1080));
    alpha*=1-protect*.985;
    clip(alpha-.001);

    // Broad charcoal folds carry the form; the fine fibers never become an outline.
    float twist=across-center+(large-.5)*.16;
    float fold=smoothstep(-.26,-.04,twist+(rolling-.5)*.3)*(1-smoothstep(.12,.48,twist));
    fold*=smoothstep(.26,.70,large)*(.55+.45*rolling);
    float crease=pow(saturate(thread*.72+rolling*.28),3);
    float face=saturate(1-abs(twist)/max(profile,.01));
    float edge=exp(-abs(distance+.025)*55)*smoothstep(.54,.74,rolling)*(.25+.75*tip);
    float light=(fold*.18+crease*.065+face*.025+edge*.11)*uFacets;
    light*=lerp(1,.32,veil);
    light*=1-solid*.45;
    if(tip>.5)
    {
        float plane=smoothstep(-.22,.015,twist)*(1-smoothstep(.08,.38,twist));
        float lift=left*(1-follower)*smoothstep(.35,.69,large)*.11;
        float turnLight=thrust*smoothstep(.28,.69,rolling)*lerp(.14,.043,uReduced);
        light=(.020+plane*(.12*(.45+.55*large)+lift+turnLight)+edge*(.055+.055*heads.w))*uFacets;
    }
    else if(canopy<.5&&veil<.5) light*=.45;
    if(canopy>.5)
    {
        float scattering=smoothstep(.51,.77,canopyFog.y)*(1-smoothstep(.51,.83,canopyFog.x));
        light=(.020+(.82-canopyFog.x)*.070+scattering*.075)*uFacets;
    }
    float3 base=float3(.009,.012,.016)+float3(.82,.90,1)*light;
    return float4(base*alpha,alpha);
}

struct SpriteInput { float4 Position:POSITION0; float4 Color:COLOR0; float2 UV:TEXCOORD0; };
struct SpriteOutput { float4 Position:POSITION0; float2 UV:TEXCOORD0; };
SpriteOutput CompositeVS(SpriteInput i)
{ SpriteOutput o; o.Position=mul(i.Position,MatrixTransform); o.UV=i.UV; return o; }
float4 CompositePS(float2 uv:TEXCOORD0):COLOR0
{
    float4 material=tex2D(MapSampler,uv);
    float height=max(uTitleBox.w*uSize.y,1);
    float2 p=(uv-uTitleBox.xy)*uSize/height;
    float width=uTitleBox.z*uSize.x/height;
    if(p.x<-1.85||p.x>width+2.6||p.y<-2.5||p.y>2.9) return material;
    float clock=uPresence.w;
    float4 mist=MistField(p,clock);
    float formation=uTextState.x,flash=uTextState.y,erase=uTextState.z;
    float2 local=p/float2(max(width,.001),1);
    float2 pixel=1/uSize;
    float2 strokePixel=pixel*clamp(height/44,.85,1.7);
    float2 motion=mist.zw*height*pixel;
    float2 direction=float2(.91,-.415);
    float2 flow=normalize(direction+mist.zw*.6);
    float2 pull=flow*height*pixel*(.30*uPresence.x*(1-formation));
    float2 textUV=uv+(pull-motion*.24*pow(1-formation,2)*(1-.72*uPresence.x))*lerp(1,.45,uReduced);
    float letters=tex2D(NameSampler,textUV).a;
    float outline=0,glow=0,ghost=0;
    [unroll] for(int j=0;j<8;j++)
    {
        float angle=j*.785398; float2 d=float2(cos(angle),sin(angle));
        outline=max(outline,tex2D(NameSampler,textUV+d*strokePixel*.76).a);
        glow+=tex2D(NameSampler,textUV+d*pixel*3.8).a*.125;
    }
    // A spatial turbulence threshold forms irregular pieces of the actual glyphs.
    float chaos=saturate((mist.x-.5)*2.3+.5);
    float threshold=1.08-formation*1.16;
    float birth=smoothstep(threshold-.080,threshold+.080,chaos);
    float4 fixedMist=MistField(p,2.7);
    float eraseKey=local.x*.72+fixedMist.x*.28+sin(p.y*2.8+fixedMist.y*4)*.07;
    float eraseFront=erase*1.22-.11;
    float remaining=smoothstep(eraseFront-.055,eraseFront+.055,eraseKey);
    if(erase<=0) remaining=1;
    if(erase>=1) remaining=0;
    float shown=birth*remaining*step(.001,formation)*(1-smoothstep(4.12,4.2,uTime));
    float protect=max(Rect(uv,uPlayerSafe,35*uSize.y/1080),Rect(uv,uBossSafe,35*uSize.y/1080));
    float clearOfActors=1-protect*.985;

    // The pressure front leaves the top strokes in one torn, upward sheet.
    float kick=smoothstep(0,.16,uPresence.y)*(1-smoothstep(.29,1,uPresence.y));
    float travel=ReleaseDistance();
    float2 swept=p-direction*travel*2.1;
    float3 wisps=VolumeNoise(swept*float2(.48,3.4)+float2(46.5,72.3)+uSeed);
    float sheetOffset=swept.y+.43+(swept.x/max(width,.001)-.5)*.26+(wisps.g-.5)*.42;
    float sheet=1-smoothstep(.055,.47,abs(sheetOffset));
    float run=smoothstep(-.9,.12,swept.x)*(1-smoothstep(width-.12,width+.52,swept.x));
    float torn=smoothstep(.20,.70,wisps.r);
    float plume=kick*sheet*run*torn*.89*clearOfActors;
    float sheen=smoothstep(.29,.68,wisps.b)*(1-smoothstep(.025,.23,abs(sheetOffset+.08)));
    float3 plumeColor=float3(.027,.035,.048)+float3(.56,.63,.72)*sheen*lerp(1,.28,uReduced);
    material.rgb=lerp(material.rgb,plumeColor,plume);
    material.a+=plume*(1-material.a);

    float castShadow=tex2D(NameSampler,textUV-strokePixel*float2(.65,1.45)).a*.34
        +tex2D(NameSampler,textUV-strokePixel*float2(1.25,2.3)).a*.18;
    float shadow=max(outline*.66,castShadow)*shown;
    material.rgb=lerp(material.rgb,float3(.023,.027,.034),shadow);
    material.a=material.a+(1-material.a)*shadow;
    float light=glow*shown*.032;
    material.rgb+=float3(.75,.84,.94)*light; material.a=max(material.a,light);
    float bevel=tex2D(NameSampler,textUV-pixel*float2(.7,1.1)).a;
    float edge=saturate(letters-bevel);
    float glint=1-smoothstep(.045,.28,abs(local.x+local.y*.10-lerp(.08,1.16,travel)));
    glint*=1-smoothstep(.18,.87,p.y);
    float3 face=lerp(float3(.80,.82,.85),float3(.91,.93,.95),saturate(1-local.y)*.85);
    face+=edge*(.045+flash*glint*.77*clearOfActors);
    float ink=letters*shown;
    material.rgb=lerp(material.rgb,face,ink); material.a=material.a+(1-material.a)*ink;

    float carry=travel*height*step(.001,kick);
    [unroll] for(int k=0;k<4;k++)
    {
        float distance=(k+1)*(3.0+erase*3.5)+carry*(.27+k*.20);
        float2 trailUV=textUV-flow*pixel*distance+motion*.08*sin(k*2.7+clock*3);
        ghost+=tex2D(NameSampler,trailUV).a*(.30-k*.055);
    }
    float formationFray=saturate(1-abs(chaos-threshold)*4)*formation*(1-formation);
    float eraseFray=exp(-abs(eraseKey-eraseFront)*14)*smoothstep(3.40,3.53,uTime)*(1-smoothstep(4.04,4.18,uTime));
    float pulledStrokes=kick*lerp(.54,.19,uReduced)*(1-smoothstep(.04,.40,letters));
    float residue=ghost*(formationFray*.55+eraseFray*.32+pulledStrokes)*smoothstep(.30,.74,mist.y)*clearOfActors;
    float3 ash=float3(.35,.40,.47)+mist.y*.25;
    material.rgb=material.rgb*(1-residue)+ash*residue; material.a+=residue*(1-material.a);

    // Fog extends beyond the text silhouette and does not reserve an empty reading lane.
    float center=.48+mist.z*.60+sin(p.x*1.1-clock)*.17;
    float pressure=1-.29*uPresence.x+.12*uPresence.y;
    float vertical=1-smoothstep(.38+mist.x*.34,1.55+mist.y*.25,abs(p.y-center)/pressure);
    float horizontal=smoothstep(-1.75,-.25,p.x)*(1-smoothstep(width+.20,width+2.0,p.x));
    float envelope=vertical*horizontal;
    float spread=smoothstep(1.20,1.70,uTime)*1.65-.35;
    float arrival=local.x*.62+mist.x*.38+mist.z*.12;
    float spreadMask=1-smoothstep(spread-.14,spread+.14,arrival);
    float density=smoothstep(.24,.76,mist.x);
    float frontMist=uTextState.w*spreadMask*(.72-formation*.50)*(1-.70*travel);
    float exitMist=exp(-abs(eraseKey-eraseFront)*6)*smoothstep(3.36,3.52,uTime)*(1-smoothstep(4.02,4.20,uTime))*.72;
    float fogAlpha=envelope*density*max(frontMist,exitMist)*clearOfActors;
    float shear=pow(saturate(1-abs(mist.x-mist.y)*2),6);
    float rim=smoothstep(.54,.76,mist.y)*(1-smoothstep(.69,.89,mist.x));
    float3 fogColor=float3(.016,.022,.031)+float3(.70,.82,1)*(.065*shear+.10*rim);
    material.rgb=material.rgb*(1-fogAlpha)+fogColor*fogAlpha;
    material.a+=fogAlpha*(1-material.a);
    return saturate(material);
}
technique VeilMap { pass P { VertexShader=compile vs_3_0 MapVS(); PixelShader=compile ps_3_0 MapPS(); } }
technique Composite { pass P { VertexShader=compile vs_3_0 CompositeVS(); PixelShader=compile ps_3_0 CompositePS(); } }

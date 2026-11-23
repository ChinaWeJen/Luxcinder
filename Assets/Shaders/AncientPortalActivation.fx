// Compile with -NoPreshaders; time is authoritative projectile AI, not wall time.
float4x4 MatrixTransform;
float uTick;
float uTime;
float4 uEnergy; // Discharge envelope, shared pulse, frame charge, idle blend.
float uField;
float2 uAltar;
float2 uImpactOrigin;
float2 uStone;
float2 uView;
float4 uStages; // Shell start/end, emergence, conduction start.
float4 uTiming; // Conduction end, handoff, crack start, lift end.
float4 uLayout; // Aperture size XY and exterior padding ZW.
float2 uFieldSize;
float4 uCollapse; // Collapse age, crack tick, burst tick and remaining power.
sampler uShell : register(s1);
sampler uCore : register(s2);
sampler uPieces : register(s3);
sampler uBoundary : register(s4);
sampler uSurface : register(s5);
sampler uArchitecture : register(s6);
struct VSIn { float4 Color:COLOR0;float3 Position:POSITION0;float2 UV:TEXCOORD0; };
struct PSIn { float4 Position:POSITION0;float2 Pixel:TEXCOORD0; };
PSIn VSMain(VSIn input) { PSIn o;o.Position=mul(float4(input.Position,1),MatrixTransform);o.Pixel=input.Position.xy;return o; }
float Ease(float t) { t=saturate(t);return t*t*(3-2*t); }
float Pulse(float start,float duration) { return step(start,uTick)*pow(saturate(1-(uTick-start)/duration),3); }
float2 Hash(float n) { return frac(sin(float2(n*127.1+311.7,n*269.5+183.3))*43758.5453); }
float4 Over(float4 under,float4 top) { return float4(top.rgb+under.rgb*(1-top.a),top.a+under.a*(1-top.a)); }
float2 Rotate(float2 p,float a) { return float2(p.x*cos(a)-p.y*sin(a),p.x*sin(a)+p.y*cos(a)); }
float Line(float2 p,float2 a,float2 b) { float2 d=b-a;return length(p-a-d*saturate(dot(p-a,d)/max(dot(d,d),.001))); }
float Noise(float2 p)
{
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    float n=i.x+i.y*57;
    return lerp(lerp(Hash(n).x,Hash(n+1).x,f.x),lerp(Hash(n+57).x,Hash(n+58).x,f.x),f.y);
}
float2 GemOffset()
{
    float arrived=uTick<0?1:Ease(uTick/uTiming.w);
    float still = 1 - Ease((uCollapse.x + 1) / uCollapse.y);
    return float2(sin(uTime*1.7)*.55+sin(uTime*23)*uEnergy.y*uEnergy.x*.28,
        sin(uTime*2.15)*1.15)*arrived*still;
}

static const float2 CrystalSeeds[6] = {
    float2(-2,-14), float2(4,-8), float2(-4,-3),
    float2(5,3), float2(-4,8), float2(1,14)
};

float4 CrystalPart(float2 p, out float nearestPart, out float seam)
{
    nearestPart = -1;
    seam = 0;
    float2 uv = (p + float2(9,18)) / float2(18,36);
    if (any(uv < 0) || any(uv > 1)) return 0;
    float best = 4096, next = 4096;
    [unroll] for (int i=0; i<6; i++)
    {
        float2 d = p - CrystalSeeds[i];
        float r = dot(d,d);
        next = min(next, max(best,r));
        if (r < best) nearestPart = i;
        best = min(best,r);
    }
    seam = 1 - smoothstep(1, 12, next - best);
    return tex2Dlod(uCore,float4(uv,0,0));
}

float4 CollapseCrystal(float2 q)
{
    float age = uCollapse.x;
    if (age < uCollapse.z)
    {
        float part, seam;
        float2 p = q / 1.12;
        float4 core = CrystalPart(p, part, seam);
        float crackAge = age - uCollapse.y;
        float crackReach = 4 + 15 * Ease(crackAge / 20);
        float crack = step(0, crackAge) * seam * (1 - smoothstep(crackReach, crackReach + 3, abs(p.y + 3)));
        float glint = 0.42 + 0.58 * pow(saturate(1 - crackAge / 12), 2);
        core.rgb = core.rgb * (0.84 - crack * 0.39) +
            core.a * float3(0.64, 0.83, 0.98) * crack * glint;
        return core;
    }

    float ageAfterBurst = age - uCollapse.z;
    if (ageAfterBurst >= 44) return 0;
    float fade = 1 - Ease((ageAfterBurst - 15) / 29);
    float motion = ageAfterBurst * (1 - ageAfterBurst / 120);
    float4 result = 0;
    [unroll] for (int i=0; i<6; i++)
    {
        float2 seed = CrystalSeeds[i];
        float2 direction = normalize(float2(seed.x * 2, seed.y) + float2(0.01,-1.5));
        float2 travel = direction * (1.9 + Hash(i + 81).x * 1.55) * motion
            + float2(0, ageAfterBurst * ageAfterBurst * 0.037);
        float spin = (Hash(i + 34).y - 0.5) * ageAfterBurst * 0.14;
        float2 p = seed + Rotate((q - travel) / 1.12 - seed, -spin);
        float part, seam;
        float4 core = CrystalPart(p, part, seam);
        core.rgb *= 0.67 + 0.30 * saturate(1 - ageAfterBurst / 19);
        core.rgb += core.a * float3(0.26, 0.53, 0.72) * seam * (0.32 + 0.68 * saturate(1 - ageAfterBurst / 12));
        if (abs(part-i) < 0.25) result = Over(result, core * fade);
    }
    float flare = exp(-dot(q/float2(18,27),q/float2(18,27))*2) * pow(saturate(1 - ageAfterBurst / 7), 2);
    result.rgb += float3(0.60,0.81,1) * flare * 0.64;
    return result;
}

float4 Metamorphosis(PSIn input):COLOR0
{
    float2 q=input.Pixel-uLayout.zw-uStone-GemOffset();
    if(max(abs(q.x),abs(q.y))>112) return 0;
    if(uCollapse.x >= 0) return CollapseCrystal(q);
    float unlock=uTick<0?1:Ease((uTick-uStages.x)/(uStages.y-uStages.x));
    float tilt=sin(uTime*1.9)*.035+sin(uTime*19)*uEnergy.y*uEnergy.x*.018;
    float2 body=Rotate(q,-tilt)/lerp(1.45,1.12,unlock);
    float4 result=0;
    float2 coreUV=(body+float2(9,18))/float2(18,36);
    if(all(coreUV>=0)&&all(coreUV<=1))
    {
        float4 core=tex2Dlod(uCore,float4(coreUV,0,0));
        // Stable core alignment: a visible object inside the original shell.
        float awake=uTick<0?1:Ease((uTick-uStages.z)/16);
        core.rgb*=.77+awake*(.10+.20*uEnergy.x*uEnergy.y);
        result=Over(result,core);
    }
    float crack=Ease((uTick-uTiming.z)/(uStages.x-uTiming.z));
    float4 shell=0;
    if(uTick>=0 && uTick<uStages.y) [loop] for(int i=0;i<12;i++)
    {
        float2 seed=Hash(i+3);
        float layer=i<5?0:(i<9?1:2);
        float release=Ease((uTick-uStages.x-layer*30)/48);
        float2 outward=normalize(seed-.5+float2(.001,-.1));
        float spread=release*(9+seed.x*22);
        float2 offset=outward*spread+float2(0,release*release*(9+seed.y*14));
        float2 samplePoint=Rotate(body-offset,-release*(seed.y-.5)*1.5);
        float2 uv=(samplePoint+float2(12,20))/float2(24,40);
        if(any(uv<0)||any(uv>1))continue;
        float2 info=tex2Dlod(uPieces,float4(uv,0,0)).rg;
        float piece=floor(info.r*12);
        if(abs(piece-i)>.1)continue;
        float4 fragment=tex2Dlod(uShell,float4(uv,0,0));
        float edge=info.g*fragment.a;
        fragment.rgb+=float3(.06,.24,.37)*edge*crack*(.4+Pulse(uStages.x-12,20));
        fragment*=1-Ease((release-.82)/.18);
        shell=Over(shell,fragment);
    }
    result=Over(result,shell);
    float buried=uTick<0?0:Ease((uTick-uTiming.z)/45)*(1-Ease((uTick-uStages.z)/35));
    float coreLight=exp(-dot(q/float2(12,25),q/float2(12,25))*2);
    result.rgb+=float3(.03,.15,.27)*coreLight*buried;
    // The emerging light is pulled down into the altar, never a holographic ring.
    float ignition=uTick<0?0:Pulse(uStages.z,36);
    float flare=exp(-dot(q/float2(16,27),q/float2(16,27))*2)*ignition;
    result.rgb+=float3(.11,.19,.40)*flare;
    float halo=exp(-dot(q/float2(22,31),q/float2(22,31))*2);
    float crown=exp(-dot((q+float2(0,17))/float2(3,3),(q+float2(0,17))/float2(3,3))*2);
    float awakened=uTick<0?1:Ease((uTick-uStages.z)/12);
    float intensity=.18+uEnergy.x*(.22+.60*uEnergy.y);
    result.rgb+=(float3(.025,.060,.14)*halo+float3(.13,.34,.48)*crown)*awakened*intensity;
    return result;
}

float3 Downstream(float2 pixel)
{
    float2 start=uStone+GemOffset()+float2(0,15);
    float2 end=uAltar+float2(sin(uTime*3.1)*1.1,0);
    float span=end.y-start.y;
    if(span<2 || pixel.y<start.y || pixel.y>end.y+.5)return 0;
    float along=saturate((pixel.y-start.y)/span);
    float center=lerp(start.x,end.x,along);
    float intermittent=.28+.72*smoothstep(.13,.40,uEnergy.y);
    float packet=.35+.65*pow(saturate(.5+.5*cos(along*18-uTime*24)),5);
    float filament=0,glow=0;
    [unroll] for(int lane=-1;lane<=1;lane++)
    {
        float bend=sin(along*17+floor(uTime*22)*1.73+lane*2.7)*sin(along*3.14159)*1.6;
        float x=center+lane*.90*sin(along*3.14159)+bend;
        float d=abs(pixel.x-x);
        float stripes=.45+.55*pow(saturate(.5+.5*cos(along*38-uTime*31+lane)),3);
        filament+=exp(-d*d*5)*stripes;
        glow+=exp(-d*d*.10);
    }
    return (float3(.28,.58,.92)*filament*packet*.85+float3(.13,.055,.31)*glow*.09)*
        uEnergy.x*intermittent;
}

float4 FrameWake(PSIn input):COLOR0
{
    if(uEnergy.x<=0 && uField<=0)return 0;
    float2 pixel=input.Pixel-uLayout.zw;
    float2 uv=(pixel+uLayout.zw)/uFieldSize;
    float3 field=tex2Dlod(uBoundary,float4(uv,0,0)).rgb;
    float4 stone=tex2Dlod(uArchitecture,float4(uv,0,0));
    float2 normal=tex2Dlod(uSurface,float4(uv,0,0)).rg*2-1;
    float inner=(field.r-.5)*64,outer=(field.g-.5)*80;
    // Baked arc increases from left base to right base. Charge enters at the right.
    float path=1-field.b;
    float reach=Ease((uEnergy.z-path*.86)/.14);
    float front=exp(-pow((uEnergy.z-path*.86-.045)/.05,2))*uEnergy.x*(1-uEnergy.w);
    float grain=Noise(pixel*.24);
    float grainFlow=Noise(pixel*.052+float2(uTime*.32,-uTime*.17));
    float seam=saturate(length(normal)*1.75);
    float current=pow(saturate(.5+.5*sin(path*67-uTime*12+grainFlow*5)),16);
    float range=1-smoothstep(14,33,abs(outer));
    float sustain=1-uEnergy.w*.74;
    float charge=reach*sustain*(.28+.72*uEnergy.y);
    float stoneTone=1-smoothstep(.055,.20,max(stone.r,max(stone.g,stone.b))-min(stone.r,min(stone.g,stone.b)));
    float material=lerp(.16,1,stoneTone);
    float3 color=float3(.29,.095,.61)*stone.a*range*material*
        (charge*(.055+seam*.25)+front*.22);
    color+=float3(.27,.27,.65)*stone.a*range*reach*sustain*material*
        current*(.12+seam*.45)*(.45+grain*.55);
    float jagged=sin(path*83-uTime*3)*1.3+sin(path*171+uTime*5)*.6;
    float wireGate=pow(saturate(.5+.5*sin(path*47-uTime*7+grainFlow*4)),5);
    float wire=exp(-pow((outer+jagged)/.65,2))*wireGate+
        exp(-pow((inner-2.8+jagged*.65)/.55,2))*(1-wireGate)*.65;
    color+=float3(.33,.23,.83)*wire*stone.a*reach*sustain*material*.55;
    // The plinth and threshold form the return path, rather than lighting all stone equally.
    float baseReach=Ease((uEnergy.z-abs(pixel.x-uAltar.x)/240)/.20);
    float base=exp(-pow((pixel.y-283)/8,2))*baseReach;
    color+=float3(.14,.045,.27)*base*stone.a*sustain*(.055+seam*.13)*(.4+.6*uEnergy.y);
    float2 contact=pixel-uAltar;
    contact.y+=contact.x*.055;
    float pad=exp(-dot(contact/float2(9,2.4),contact/float2(9,2.4))*2);
    float column=exp(-pow(contact.x/13,2))*smoothstep(-1,3,contact.y)*(1-smoothstep(37,57,contact.y));
    color+=float3(.23,.075,.44)*uEnergy.x*(.15+.85*uEnergy.y)*stone.a*
        (pad*.75+column*(.065+seam*.15)*(.55+.45*sin(contact.y*.40-uTime*7)));
    if (uCollapse.x < uCollapse.z) color+=Downstream(pixel);
    // Transparent, layered potential bands are clipped against both the aperture
    // and actual opaque art: no rectangular fog and no new artificial inner wall.
    float opening=(1-smoothstep(-.6,.7,inner))*(1-stone.a);
    float2 plane=pixel-uLayout.xy*.5;
    plane.x/=uView.x;plane.y+=plane.x*.055;
    float2 source=float2(88,94);
    float r=length(plane-source),angle=atan2(plane.y-source.y,plane.x-source.x);
    float distort=Noise(plane*.028+float2(uTime*.11,-uTime*.08))*3.2;
    float phase=r*.115-uTime*5.4+distort+sin(angle*3+uTime*.45)*.65;
    float bands=pow(saturate(.5+.5*sin(phase)),12);
    float bandsBack=pow(saturate(.5+.5*sin(r*.078+uTime*2.6-distort)),9);
    float broken=.18+.82*smoothstep(.30,.73,Noise(plane*.035+float2(0,uTime*.13)));
    float edge=exp(-abs(inner)*.13);
    color+=(float3(.20,.075,.52)*bands*broken*.55+
        float3(.055,.11,.28)*bandsBack*.16+float3(.12,.06,.33)*edge*(.14+.20*bands))*opening*uField;
    // Release at the old animation's transverse-impact beat, with a soft,
    // aperture-clipped front instead of a baked rectangular cyan bar.
    float release=uTick<0?0:Pulse(uTiming.x,38);
    float spread=Ease((uTick-uTiming.x)/26);
    float2 impact=pixel-uImpactOrigin;
    float transverse=exp(-pow((abs(impact.x)-(10+spread*160))/8,2))*
        exp(-pow(impact.y/(1.6+spread*3.5),2));
    float flash=exp(-dot(impact/float2(16,28),impact/float2(16,28))*2);
    color+=float3(.30,.16,.64)*(transverse*.65+flash*.25)*release*opening;
    float2 border=min(input.Pixel,uFieldSize-input.Pixel);
    return float4(color*smoothstep(0,20,min(border.x,border.y))*uCollapse.w,0);
}
technique PortalMetamorphosis { pass P { VertexShader=compile vs_3_0 VSMain();PixelShader=compile ps_3_0 Metamorphosis(); } }
technique PortalFrameWake { pass P { VertexShader=compile vs_3_0 VSMain();PixelShader=compile ps_3_0 FrameWake(); } }

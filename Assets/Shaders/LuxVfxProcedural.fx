#include "AquariusEnergy.fxh"
float4x4 MatrixTransform;
float2 uOrigin;
float uRadius;
float uTime;
float uProgress;
float uRotation;
float uSeed;
float uOpacity;
float3 uPrimary;
float3 uSecondary;
float2 uFlow;
// Noise octaves, detail layers, glow strength, local field distortion.
float4 uQuality;
float uFlash;
float4 uMask;
float uMaskFeather;
float4 uPath;
float2 uPathEnd;
float2 uBeamShape;
float2 uSpriteSize;
float4 uSourceUV;
// Roughness, rim exponent, detail amount and detail frequency.
float4 uSurfaceA;
// Exposure, saturation, edge softness, optional surface enabled.
float4 uSurfaceB;
float2 uSurfaceFlow;
float3 uHighlight;
float2 uArt; // Style: pixel / cinematic / legacy; authored local texel size.
texture uSprite;
sampler SpriteSampler : register(s1) = sampler_state { Texture = <uSprite>; MinFilter = Linear; MagFilter = Linear; MipFilter = None; AddressU = Clamp; AddressV = Clamp; };

struct VSInput { float4 Color : COLOR0; float3 Position : POSITION0; float2 UV : TEXCOORD0; };
struct PSInput { float4 Position : POSITION0; float2 Pixel : TEXCOORD0; };
PSInput VSMain(VSInput input)
{
    PSInput output;
    output.Position = mul(float4(input.Position, 1), MatrixTransform);
    output.Pixel = input.Position.xy;
    return output;
}
float Band(float distance, float width)
{
    if (uSurfaceB.w > 0.5) width *= uSurfaceB.z;
    float x = distance / max(width, 0.0005);
    return exp(-x * x);
}
float3 SurfaceTone(float3 color)
{
    if (uSurfaceB.w < 0.5) return color;
    float luminance=dot(color,float3(0.2126,0.7152,0.0722));
    return max(lerp(luminance.xxx,color,uSurfaceB.y),0)*uSurfaceB.x;
}
float Field(float2 p)
{
    float value = 0, weight = 0.5, total = 0;
    for (int octave = 0; octave < 4; octave++)
    {
        if (octave >= uQuality.x) break;
        value += AquariusNoise(p) * weight;
        total += weight;
        p = p * 2.03 + float2(5.1, 1.7);
        weight *= 0.5;
    }
    return value / max(total, 0.1);
}
float2 LocalSmooth(float2 pixel)
{
    float2 p = (pixel - uOrigin) / max(uRadius, 1);
    float c = cos(uRotation), s = sin(uRotation);
    p=float2(p.x * c + p.y * s, -p.x * s + p.y * c);
    return p;
}
float2 Local(float2 pixel)
{
    if (uArt.x<0.5) pixel=floor(pixel+0.01);
    float2 p=LocalSmooth(pixel);
    if (uArt.x<0.5) p=(floor(p/uArt.y+0.001)+0.5)*uArt.y;
    return p;
}
float4 Finish(float3 color, float2 p)
{
    float edge = 1 - smoothstep(1.15, 1.28, length(p));
    if (uMask.x > 0.5)
    {
        float2 q = abs(p) / max(uMask.yz, 0.001);
        float distance = uMask.x < 1.5 ? length(q) - 1 : max(q.x, q.y) - 1;
        edge *= 1 - smoothstep(-uMaskFeather, 0, distance);
    }
    if (uSurfaceB.w > 0.5 && uQuality.y >= 2 && uSurfaceA.z > 0)
        color *= 1+(Field(p*uSurfaceA.w+uSurfaceFlow*uTime*uFlow.y+uSeed)-0.5)*uSurfaceA.z*0.4;
    color=SurfaceTone(AquariusRadiance(max(color,0)));
    if (uArt.x<0.5)
    {
        float light=max(color.r,max(color.g,color.b));
        color*=floor(saturate(light)*8+0.5)/8/max(light,0.0001);
    }
    return float4(color * uOpacity * edge, 1);
}
float2 Curve(float2 a, float2 b, float2 c, float t)
{
    return lerp(lerp(a, b, t), lerp(b, c, t), t);
}
float Segment(float2 p, float2 a, float2 b)
{
    float2 d = b - a;
    return length(p - a - d * saturate(dot(p - a, d) / max(dot(d,d), 0.000001)));
}
float CurveDistance(float2 p, float2 a, float2 b, float2 c,float jitter)
{
    float distance = 100;
    float count = 10 + uQuality.y * 4;
    float2 previous = a;
    float2 normal = normalize(float2(-(c-a).y,(c-a).x));
    float reveal = smoothstep(0,0.18,uProgress);
    [loop] for (int i = 1; i <= 26; i++)
    {
        if (i > count) break;
        float t = i/count*reveal;
        float clock=uArt.x<0.5?floor(uTime*12)/12:uTime;
        float wave=uArt.x<0.5 ? AquariusHash(float2(i+uSeed,floor(clock*8)))*2-1 : sin(t*45+clock*8+uSeed);
        float2 next = Curve(a,b,c,t) + normal*sin(t*3.14159265)
            *wave*uBeamShape.x*jitter*uQuality.w*3.3;
        distance = min(distance, Segment(p,previous,next));
        previous = next;
    }
    return distance;
}
float3 BeamColor(float2 p, bool forks)
{
    float time = uTime * uFlow.y;
    float2 a = uPath.xy, b = uPath.zw, c = uPathEnd;
    float n = Field(p * 8 * uFlow.x + float2(time * 1.6,uSeed));
    float d = CurveDistance(p,a,b,c,forks?1.5:0.12);
    float width = max(uBeamShape.x, 0.85/max(uRadius,1));
    if (uArt.x<0.5) width*=0.7+floor(n*3)*0.16;
    float sheath = Band(d + (n - 0.5) * width * 0.6 * uQuality.w, width);
    float core = Band(d, width * 0.21 + 0.65/max(uRadius,1));
    float3 color = uPrimary * (sheath * 1.9 + core * 1.3) + uSecondary * Band(d,width*2.8) * uQuality.z * 0.55;
    color += float3(0.65,0.9,1)*core*0.8;
    if (uArt.x<0.5)
    {
        float along=dot(p-a,c-a)/max(dot(c-a,c-a),.001);
        float taper=.35+.65*pow(saturate(sin(saturate(along)*3.14159265)),.45);
        float body=1-smoothstep(width*.28*taper,width*.62*taper,d);
        float spark=step(.47,frac(along*7-time*.7+n*.3))*(1-smoothstep(width*.12,width*.26,d));
        color=uPrimary*body*1.75+uSecondary*Band(d,width*1.25)*uQuality.z*.25+uHighlight*spark*2;
    }
    float along = dot(p-a,c-a) / max(dot(c-a,c-a),0.001);
    color += uSecondary * Band(d - width * 1.4,width*0.3) * pow(saturate(sin(along * 36 - time * 12 + n * 3)),5);
    if (forks)
    {
        float2 direction = normalize(c-a);
        float2 normal = float2(-direction.y,direction.x);
        [loop] for (int branch = 0; branch < 4; branch++)
        {
            if (branch >= uQuality.y) break;
            float sign = branch % 2 == 0 ? 1 : -1;
            float t = 0.25 + branch * 0.16;
            float2 start = Curve(a,b,c,t);
            float2 end = lerp(start,c,0.5) + normal * sign * uBeamShape.y * (0.75 + 0.2*sin(time*3+branch+uSeed));
            float2 control = lerp(start,end,0.5) + normal * sign * uBeamShape.y * 0.3;
            float branchD = CurveDistance(p,start,control,end,0.8);
            float branchBirth = smoothstep(t*0.18,t*0.18+0.04,uProgress);
            color += uSecondary * Band(branchD,width*(uArt.x<.5?.22:.45)) * (0.8 + 0.2*sin(time*8+branch))*branchBirth;
            color += uPrimary * Band(branchD,width*(uArt.x<.5?.65:1.5)) * 0.25*uQuality.z*branchBirth;
        }
    }
    return color;
}
float4 CurveMain(PSInput input) : COLOR0
{
    float2 p = Local(input.Pixel);
    return Finish(BeamColor(p,false),p);
}
float4 ForkMain(PSInput input) : COLOR0
{
    float2 p = Local(input.Pixel);
    return Finish(BeamColor(p,true),p);
}
float4 PhaseSprite(PSInput input, bool assemble)
{
    float2 p = LocalSmooth(input.Pixel);
    float2 uv = p / max(uSpriteSize,0.001) + 0.5;
    float inside = step(0,uv.x)*step(uv.x,1)*step(0,uv.y)*step(uv.y,1);
    float4 sprite = tex2D(SpriteSampler,uSourceUV.xy+saturate(uv)*uSourceUV.zw) * inside;
    float t = assemble ? 1-saturate(uProgress) : saturate(uProgress);
    float noise = Field(uv * 9 * uFlow.x + uSeed);
    // Noise is stationary so each source pixel crosses the threshold once.
    float threshold = lerp(-0.05,1.05,t);
    float remaining = smoothstep(threshold-0.015,threshold+0.015,noise);
    float edge = Band(noise-threshold,0.04)*sin(saturate(uProgress)*3.14159265);
    float veins = pow(saturate(sin(uv.y*90+uTime*7+noise*8)),8);
    float3 color = sprite.rgb * remaining
        + AquariusRadiance(uPrimary*edge*2+uSecondary*edge*veins*uQuality.z) * sprite.a;
    // Texture RGB is already premultiplied. Preserve it at the assembled endpoint.
    float mask = 1;
    if (uMask.x > 0.5)
    {
        float2 q = abs(p)/max(uMask.yz,0.001);
        float distance = uMask.x < 1.5 ? length(q)-1 : max(q.x,q.y)-1;
        mask = 1-smoothstep(-uMaskFeather,0,distance);
    }
    return float4(SurfaceTone(color)*uOpacity*mask,1);
}
float4 DissolveMain(PSInput input) : COLOR0 { return PhaseSprite(input,false); }
float4 AssembleMain(PSInput input) : COLOR0 { return PhaseSprite(input,true); }
float4 ImpactMain(PSInput input) : COLOR0
{
    float2 p = Local(input.Pixel);
    float r = length(p), a = atan2(p.y, p.x);
    float t = saturate(uProgress), time = uTime * uFlow.y;
    float n = Field(p * 7 * uFlow.x + float2(uSeed, -time));
    float radius = lerp(0.025, 0.94, pow(t, 0.62));
    float front = r - radius + (n - 0.5) * 0.1 * uQuality.w;
    float ring = Band(front * uRadius, 1.25 + (1 - t) * 2.5);
    float wake = Band(front + 0.045, 0.055) * (1 - t);
    float spokes = pow(saturate(sin(a * 23 + n * 10 - time * 2)), 16)
        * Band(front - 0.025, 0.07) * (1 - t);
    float flash = exp(-r * r / max(0.004, t * 0.08)) * pow(1 - t, 6) * uFlash;
    float3 color = uPrimary * (ring * 1.7 + spokes * 1.1)
        + uSecondary * wake * 1.4 + float3(0.8, 0.92, 1) * flash * 2;
    if (uQuality.y >= 2) color += uSecondary * Band(r - radius * 0.79, 0.018) * (1 - t) * 0.8;
    if (uQuality.y >= 3) color += uPrimary * pow(saturate(sin(a * 61 + n * 7)), 32)
        * Band(front - 0.09, 0.045) * 0.8;
    if (uQuality.y >= 4) color += uSecondary * Band(front + 0.13, 0.008)
        * pow(saturate(sin(a * 11 - time * 4)), 4) * (1 - t) * 0.8;
    color += uPrimary * Band(front, 0.1) * 0.45 * uQuality.z;
    return Finish(color, p);
}
float4 ChargeMain(PSInput input) : COLOR0
{
    float2 p = Local(input.Pixel);
    float r = length(p), a = atan2(p.y, p.x);
    float t = saturate(uProgress), time = uTime * uFlow.y;
    float n = Field(p * 5 * uFlow.x + float2(time, uSeed));
    float radius = lerp(0.82, 0.34, smoothstep(0, 1, t));
    float front = r - radius + (n - 0.5) * 0.05 * uQuality.w;
    float ring = Band(front * uRadius, 1.5);
    float spiral = pow(saturate(sin(a * 4 + r * 12 + time * 5 + n)), 12)
        * smoothstep(0.04, 0.2, r) * (1 - smoothstep(0.6, 1.1, r));
    float intake = pow(1 - frac(r * 3 + time * 1.7 + n * 0.15), 7)
        * pow(saturate(sin(a * 9 - time)), 10) * smoothstep(0.15, 0.5, r);
    float core = exp(-r * r / (0.005 + t * 0.01)) * (0.4 + t);
    float3 color = uPrimary * (ring * 1.5 + spiral * 0.65 + core)
        + uSecondary * intake * 1.1;
    if (uQuality.y >= 2) color += uSecondary * Band(r - radius - 0.1, 0.01)
        * pow(saturate(sin(a * 3 + time * 2)), 3);
    if (uQuality.y >= 3) color += uPrimary * pow(saturate(sin(a * 31 + time * 3)), 30)
        * Band(r - radius - 0.15, 0.05) * 0.7;
    if (uQuality.y >= 4)
    {
        float2 orbit = float2(cos(time * 2 + uSeed), sin(time * 2 + uSeed)) * radius;
        color += uSecondary * (Band(length(p - orbit), 0.02) + Band(length(p + orbit), 0.02)) * 1.5;
    }
    color += uPrimary * (Band(front, 0.07) * 0.4 + exp(-r * r / 0.1) * 0.18) * uQuality.z;
    return Finish(color, p);
}

float4 PressureWaveMain(PSInput input) : COLOR0
{
    float2 p = LocalSmooth(input.Pixel);
    float t = saturate(uProgress);
    float r = length(p);
    float radius = lerp(0.025, 0.94, t);
    float n = AquariusNoise(p * 11 + float2(14.5, uTime * 0.28));
    float front = (r - radius) * uRadius + (n - 0.5) * 5 * uQuality.w;
    float rim = Band(front, 2.0 + 2.2 * t);
    float wake = Band(front + 8 + 7 * t, 8 + 10 * t);
    float vents = lerp(0.42, 1, smoothstep(0.24, 0.72, n));
    float3 light = (uPrimary * rim * 0.80 + uSecondary * wake * uQuality.z) * vents;
    return float4(AquariusRadiance(light) * uOpacity, 1);
}
float4 RiftMain(PSInput input) : COLOR0
{
    float2 p = Local(input.Pixel);
    float t = smoothstep(0, 0.25, saturate(uProgress)), time = uTime * uFlow.y;
    float2 q = p / float2(0.18 + t * 0.3, 0.1 + t * 0.9);
    float r = length(q), a = atan2(q.y, q.x);
    float n = Field(q * 5 * uFlow.x + float2(time * 0.6, uSeed));
    float front = r - 0.82 + (n - 0.5) * 0.15 * uQuality.w;
    float rim = Band(front, 0.025);
    float filaments = pow(saturate(sin(a * 17 + n * 9 + time * 3)), 10) * Band(front, 0.09);
    float inner = (1 - smoothstep(0.65, 0.85, r)) * smoothstep(0.02, 0.18, r);
    float flow = pow(saturate(sin(a * 4 + r * 14 - time * 4 + n * 4)), 8) * inner;
    float3 color = uPrimary * (rim * 1.7 + filaments * 1.2)
        + uSecondary * (flow * 0.7 + inner * 0.08);
    if (uQuality.y >= 2) color += uSecondary * Band(front - 0.13, 0.02)
        * pow(saturate(sin(a * 5 - time)), 4) * 0.7;
    if (uQuality.y >= 3) color += uPrimary * pow(saturate(sin(a * 47 + n * 10)), 24)
        * Band(front - 0.2, 0.1) * 0.7;
    if (uQuality.y >= 4) color += uSecondary * Band(front + 0.11, 0.009)
        * pow(saturate(sin(a * 7 + time * 3 + r * 6)), 5) * 0.9;
    color += uPrimary * Band(front, 0.14) * 0.6 * uQuality.z;
    return Finish(color, p);
}
float HexEdge(float2 p)
{
    const float2 grid=float2(1.7320508,3);
    float2 a=p-grid*floor(p/grid)-grid*0.5;
    float2 b=(p-float2(0.8660254,1.5))-grid*floor((p-float2(0.8660254,1.5))/grid)-grid*0.5;
    float2 q=dot(a,a)<dot(b,b)?a:b;
    q=abs(q);
    return abs(max(q.x,q.x*0.5+q.y*0.8660254)-0.8660254);
}
float4 BarrierMain(PSInput input) : COLOR0
{
    float2 p=Local(input.Pixel);
    if (uArt.x<1.5)
    {
        float r=length(p),a=atan2(p.y,p.x),time=uTime*uFlow.y;
        float radius=.82*lerp(.25,1,smoothstep(0,.23,uProgress));
        float edge=max(uArt.y,.009);
        float front=r-radius;
        float broken=step(.16,frac(a/6.2831853*12+uSeed));
        float arc=1-smoothstep(edge,edge*1.8,abs(front));
        float pulse=pow(saturate(sin(a*3-time*2)),6);
        float inner=Band(r-radius*.91,edge*.65)*step(.48,frac(a/6.2831853*8-time*.08));
        float3 color=uPrimary*arc*(1.3+broken*.7)+uSecondary*inner*1.3;
        color+=uHighlight*arc*step(.85,frac(a/6.2831853*5-time*.15))*.7;
        color+=uSecondary*Band(front,.025)*uQuality.z*.25;
        color+=uHighlight*arc*pulse*.85;
        if (uQuality.y>=2)
        {
            float segment=abs(frac(a/6.2831853*8+0.5)-.5);
            float runes=(1-smoothstep(.035,.065,segment))*Band(r-radius*.8,.025);
            color+=uHighlight*runes*(.55+uSurfaceA.z*.7);
        }
        return Finish(color,p);
    }
    float radius=0.82*lerp(0.25,1,smoothstep(0,0.23,uProgress));
    float2 q=p/radius;
    float r=length(q),z=sqrt(saturate(1-dot(q,q)));
    float aa=max(fwidth(r)*uSurfaceB.z,1.5/max(uRadius,1));
    float inside=1-smoothstep(1-aa,1+aa,r);
    float fresnel=pow(1-z,uSurfaceA.y)*inside;
    float3 normal=normalize(float3(q,z+0.001));
    float3 halfLight=normalize(float3(-0.55,-0.7,1.7));
    float highlight=pow(saturate(dot(normal,halfLight)),lerp(110,8,uSurfaceA.x))*(1-uSurfaceA.x*0.6)*inside;
    float rim=Band(r-1,max(0.008,1.1/max(uRadius,1)));
    float3 color=uPrimary*(fresnel*1.15+rim*1.8+inside*0.015)
        +uSecondary*Band(r-1,0.055)*uQuality.z*0.6+uHighlight*highlight*0.7;
    if (uQuality.y>=2 && uSurfaceA.z>0)
    {
        float2 flow=uSurfaceFlow*uTime*uFlow.y;
        float cellEdge=HexEdge(q*uSurfaceA.w+flow);
        float cells=Band(cellEdge,max(0.035,fwidth(cellEdge)*0.8));
        float sweep=pow(saturate(sin(q.y*8+uTime*uFlow.y*2+uSeed)),12);
        color+=lerp(uPrimary,uHighlight,sweep)*cells*(0.18+fresnel*0.65+sweep*0.4)*inside*uSurfaceA.z;
    }
    if (uQuality.y>=3)
    {
        float refractionHue=pow(saturate(1-z),3)*inside;
        color+=uSecondary*refractionHue*max(0,sin(atan2(q.y,q.x)*3-uTime*uFlow.y))*0.4;
    }
    return Finish(color,p);
}
float4 SigilMain(PSInput input) : COLOR0
{
    float2 p=Local(input.Pixel);
    float r=length(p),a=atan2(p.y,p.x),time=uTime*uFlow.y;
    float reveal=smoothstep(0,0.22,uProgress);
    float outer=0.84*lerp(0.3,1,reveal);
    float aa=max(fwidth(r)*uSurfaceB.z,0.75/max(uRadius,1));
    float width=max(0.006,aa);
    float ring=Band(r-outer,width)+Band(r-outer*0.88,width*0.65)*0.6;
    float turns=a+time*0.16+uSurfaceFlow.x*time;
    float segments=clamp(floor(uSurfaceA.w+0.5),6,24);
    float sector=abs(frac(turns/6.2831853*segments+0.5)-0.5);
    float ticks=(1-smoothstep(0.018,0.04,sector))*Band(r-outer*0.95,0.026);
    float3 color=uPrimary*(ring*1.5+ticks*0.9);
    if (uQuality.y>=2 && uSurfaceA.z>0)
    {
        float cells=floor(turns/6.2831853*segments+0.5);
        float stroke=Band(sector-0.16,0.024)+Band(sector-0.32,0.018);
        float radial=1-smoothstep(0.024,0.034,abs(r-outer*0.75));
        float engraving=stroke*radial*(0.55+0.45*sin(cells*2.1+uSeed)*sin(cells*2.1+uSeed));
        color+=uHighlight*engraving*uSurfaceA.z*1.2;
    }
    if (uQuality.y>=3)
    {
        float polygon=cos(3.14159265/6)/cos(fmod(a+time*0.12+6.2831853,6.2831853/6)-3.14159265/6);
        color+=uSecondary*Band(r-outer*0.6*polygon,width*0.7)*uSurfaceA.z;
    }
    float flow=pow(saturate(sin(a*4-time*1.8)),8);
    color+=uSecondary*Band(r-outer,0.05)*(0.25+flow*0.6)*uQuality.z;
    // Intentionally empty center for player/projectile readability.
    color*=smoothstep(0.18,0.3,r)*reveal;
    return Finish(color,p);
}
technique Impact { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 ImpactMain(); } }
technique PressureWave { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 PressureWaveMain(); } }
technique Charge { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 ChargeMain(); } }
technique Rift { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 RiftMain(); } }
technique CurveBeam { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 CurveMain(); } }
technique ForkBeam { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 ForkMain(); } }
technique Dissolve { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 DissolveMain(); } }
technique Reassemble { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 AssembleMain(); } }
technique Barrier { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 BarrierMain(); } }
technique Sigil { pass VfxPass { VertexShader = compile vs_3_0 VSMain(); PixelShader = compile ps_3_0 SigilMain(); } }

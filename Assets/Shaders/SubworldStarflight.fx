sampler Surface : register(s0);

float4 uView;       // aspect ratio, viewport height, flare gain, exposure
float4 uFlight;     // horizontal travel, seconds, speed, arrival
float4 uPilot;      // screen UV, visibility, sprite scale
float4 uAtmosphere; // sky coverage, visible stars, horizontal wind, vertical wind
float4 uAirLight;   // seal afterglow, air compression, vertical travel, horizontal travel
float3 uMark;       // destination seal in screen pixels, and its pixel-art grid
float3 uDestination;
float4 uAvatar;      // inverse texture size, scale in viewport heights, roll angle

struct Vertex
{
    float3 position : POSITION0;
    float4 color : COLOR0;
    float2 uv : TEXCOORD0;
};

struct SkyPixel
{
    float4 position : POSITION0;
    float2 screenPoint : TEXCOORD0;
};

SkyPixel SkyVS(Vertex input)
{
    SkyPixel output;
    output.position = float4(input.position.xy, 0, 1);
    output.screenPoint = input.position.xy * float2(uView.x, -1) * .5;
    return output;
}

float3 Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return tex2D(Surface, (cell + f + .5) / 256).rgb;
}

float2 Turn(float2 p)
{
    return float2(.80 * p.x - .60 * p.y, .60 * p.x + .80 * p.y);
}

float Cloud(float2 p)
{
    float value = Noise(p).r * .52;
    p = Turn(p) * 2.06 + 19.3;
    value += Noise(p).g * .27;
    p = Turn(p) * 2.11 + 47.8;
    value += Noise(p).b * .14;
    p = Turn(p) * 2.03 + 11.7;
    return value + Noise(p).r * .07;
}

float ArrivalEdge(float2 p)
{
    float x = p.x / uView.x + .5;
    float curve = .16 * p.y * p.y + .035 * sin(p.y * 13 + uFlight.x * 2);
    float wipe = smoothstep(.08, .98, uFlight.w);
    return x - lerp(1.21, -.23, wipe) - curve;
}

float ArrivalMask(float2 p)
{
    return 1 - smoothstep(-.075, .075, ArrivalEdge(p));
}

// The seal uses the same pixel grid as the traveler and foreground embers.
float3 DestinationSeal(float3 sky, float2 p)
{
    float2 screen = (p + .5 * float2(uView.x, 1)) * uView.y;
    float2 cell = floor((screen - uMark.xy) / uMark.z + .5);
    float x = abs(cell.x), y = cell.y;
    float lower = step(0, y) * step(y, 7) * step(x, floor((7 - y) * .50));
    float fork = step(-6, y) * step(y, 0) * step(abs(x - floor(1.5 - y * .62)), 1);
    float center = step(x, .5) * step(-4, y) * step(y, 3);
    float spark = step(abs(cell.x - 1) + abs(y + 8), .5);
    float silhouette = saturate(lower + fork + center + spark);
    float facet = saturate(center + step(cell.x, -1) * .48 + spark * .75);
    float3 ink = lerp(uDestination * .78, lerp(uDestination, float3(1, .94, .85), .83), facet);
    float caption = smoothstep(.12, .57, uFlight.y) * (1 - smoothstep(0, .54, uFlight.w));
    return lerp(sky, ink, silhouette * caption);
}

float3 Nebula(float2 p)
{
    float2 far = p + float2(uFlight.x * .34, 0);
    float2 mid = p + float2(uFlight.x * .88, 0);
    float2 gas = mid * float2(3.1, 11.0) + float2(33.1, 72.6);
    float2 bend = Noise(gas * .43).rg - .5;
    float cloud = Cloud(gas + bend * 1.8);
    float filaments = Cloud(gas * float2(2.3, 4.1) + bend * 2.7 + 42.0);
    float mist = Cloud(far * float2(2.8, 8.5) + 18.4);
    float farCurve = far.y + .095 * sin(far.x * 2.4 + .6);
    float upper = p.y + .237 + .077 * sin(mid.x * 3.5) + bend.y * .12;
    float lower = p.y - .228 + .096 * sin(mid.x * 2.75 + 2.8) + bend.x * .13;
    float upperBank = exp2(-24 * upper * upper);
    float lowerBank = exp2(-31 * lower * lower);
    float farVeil = exp2(-19 * farCurve * farCurve) * smoothstep(.26, .86, mist);
    float broken = smoothstep(.28, .82, cloud * .75 + filaments * .25);
    float dust = smoothstep(.36, .72, cloud) * exp2(-132 * (upper + .053) * (upper + .053));
    float edge = exp2(-48 * abs(upper + (filaments - .5) * .066)) * broken;
    float braid = exp2(-37 * abs(lower + (filaments - .5) * .096)) * broken;
    float threads = exp2(-24 * abs(filaments - .54)) * broken;

    float3 light = float3(.024, .020, .064);
    light += float3(.066, .051, .205) * farVeil;
    light += float3(.105, .067, .268) * upperBank * broken * (1 - dust * .71);
    light += lerp(float3(.077, .095, .234), uDestination * .29, .45) * lowerBank * broken;
    light += float3(.277, .319, .70) * (edge * .47 + threads * upperBank * .11);
    light += lerp(float3(.24, .20, .56), uDestination * .62, .49) * (braid * .51 + threads * lowerBank * .12);
    return light;
}

float3 Shear(float2 p)
{
    // Two refracting sheets. Their bowed edges and all embedded detail translate together.
    float envelope = smoothstep(.115, .39, abs(p.y));
    float curl = p.y * p.y;
    float a = frac((p.x + uFlight.x * 1.48 - .70 * curl + .16 * p.y) * .54 + .19) - .5;
    float b = frac((p.x + uFlight.x * 2.04 + 1.20 * curl - .22 * p.y) * .48 + .68) - .5;
    float3 spectrum = lerp(float3(.21, .45, .79), uDestination, smoothstep(-.36, .42, p.y) * .72);
    float lines = exp2(-73 * abs(a)) * .33 + exp2(-137 * abs(b)) * .23;
    lines += exp2(-29 * abs(a + .021)) * .11 + exp2(-80 * abs(b + .018)) * .070;
    float shafts = exp2(-41 * abs(a)) * .14 + exp2(-24 * abs(b)) * .077;
    return spectrum * (lines + shafts) * envelope * saturate(uFlight.z);
}

float3 Wake(float2 p)
{
    float2 fromPilot = p - (uPilot.xy - .5) * float2(uView.x, 1);
    float along = max(0, -fromPilot.x);
    float lengthFactor = saturate(along / (.21 + .31 * uFlight.z));
    float wave = sin(along * 21 - uFlight.y * 13) * lengthFactor;
    float y = fromPilot.y - along * (.10 + .065 * sin(uFlight.y * 3.8));
    float width = lerp(.004, .020, lengthFactor);
    float core = exp2(-abs(y) / width * 2.5);
    float edges = exp2(-abs(y - wave * .030) / width * 3)
        + exp2(-abs(y + wave * .031) / width * 3);
    float aura = exp2(-20 * length(fromPilot * float2(.78, 1.4)));
    float weight = (1 - lengthFactor) * (1 - lengthFactor)
        * smoothstep(-.018, .021, -fromPilot.x) * uPilot.z;
    float3 blue = float3(.34, .55, 1);
    return (lerp(blue, uDestination, .58) * edges * .50 + float3(.67, .80, 1) * core * .62) * weight
        + blue * aura * .14 * uPilot.z * uView.z;
}

float WindStreaks(float2 p, float travel, float elongation)
{
    float2 cell = p * float2(6.1 / elongation, 71) + float2(travel, 0);
    float3 seed = tex2D(Surface, (floor(cell) + .5) / 256).rgb;
    float2 f = frac(cell);
    float streak = exp2(-18 * abs(f.y - lerp(.19, .81, seed.g)));
    float length = lerp(.26, .86, seed.b);
    float span = smoothstep(.02, .25, f.x) * (1 - smoothstep(.24, length, f.x));
    return streak * span * smoothstep(.69, .99, seed.r);
}

float3 AtmosphereLight(float2 p)
{
    float2 pilot = (uPilot.xy - .5) * float2(uView.x, 1);
    float2 local = p - pilot;
    float radial = length(local * float2(1, .84));
    float radius = .045 + (1 - uAirLight.x) * .12;
    float halo = exp2(-17 * radial) * .42 + exp2(-95 * abs(radial - radius)) * .15;
    float3 seal = lerp(uDestination, float3(1, .88, .60), .55) * halo * uAirLight.x * uAirLight.x;

    float along = max(0, -local.x);
    float envelope = exp2(-along * 5.5) * smoothstep(-.045, .072, -local.x);
    float sweep = local.y - .013 * sin(along * 11 - uAirLight.w * 2) * saturate(along * 3);
    float sheet = exp2(-36 * abs(sweep)) * .10 + exp2(-155 * abs(abs(sweep) - (.019 + along * .077))) * .12;
    float rim = exp2(-72 * abs(length((local - float2(.026, 0)) * float2(1.8, .90)) - .050));
    float pressure = envelope * sheet + rim * smoothstep(.006, .049, local.x) * .11;
    float blush = exp2(-17 * abs(p.y - .35 + .08 * sin(p.x * 2.3))) * .034;
    return seal + float3(.53, .70, .91) * pressure * uAirLight.y
        + lerp(float3(.55, .61, .93), uDestination, .31) * blush * uAirLight.y;
}

float4 SkyPS(SkyPixel input) : COLOR0
{
    float2 p = input.screenPoint;
    float3 light = Nebula(p) + Shear(p);
    float vignette = 1 - .38 * saturate(dot(p / float2(uView.x, 1), p / float2(uView.x, 1)) * 2.0);
    light *= vignette * uView.w;
    float grain = frac(52.9829189 * frac(dot(p * uView.y, float2(.06711056, .00583715))));
    light = max(0, light + (grain - .5) / 255);
    light = DestinationSeal(light, p);
    light = lerp(float3(.004, .005, .012), light, smoothstep(.13, .94, uAtmosphere.y));

    float edge = ArrivalEdge(p);
    float reveal = ArrivalMask(p);
    float alpha = reveal * uAtmosphere.x;
    float seam = exp2(-44 * abs(edge)) * smoothstep(.08, .19, uFlight.w)
        * (1 - smoothstep(.79, .98, uFlight.w));
    float3 glow = lerp(uDestination, float3(.58, .76, 1), .44) * seam * (.21 + .26 * uView.z);
    float wind = WindStreaks(p, uAirLight.w, 1.1 + .8 * uAirLight.y) * uAtmosphere.z
        + WindStreaks(float2(-p.y, p.x), uAirLight.z, 1.15) * uAtmosphere.w;
    float3 air = (float3(.46, .67, .91) * wind * .67 + AtmosphereLight(p)) * lerp(.58, 1, uView.z);
    float3 wake = Wake(p) * max(.20 * uAtmosphere.z, uAtmosphere.y);
    return float4(light * alpha + (air + wake) * reveal + glow, alpha);
}

struct StarPixel
{
    float4 position : POSITION0;
    float4 tint : COLOR0;
    float4 shape : TEXCOORD0; // offset in core radii, trail length in core radii, pixel-art cell size
    float4 optics : TEXCOORD1; // screen position, luminosity, star variation
};

StarPixel StarVS(Vertex input)
{
    StarPixel output;
    float depth = input.position.z;
    float near = depth * depth;
    float seed = input.color.a;
    float glint = smoothstep(.84, 1, seed) * near;
    float speed = .23 + 1.26 * near;
    float phase = frac(input.position.x - uFlight.x * speed / 1.6);
    float2 head = float2((phase * 1.6 - .78) * uView.x, input.position.y * (1.01 + .19 * depth));
    float radius = max(.52 / uView.y, .00038 + .00088 * near + .00105 * glint);
    float cells = radius * uView.y / uMark.z;
    head = lerp(head, floor(head / (uMark.z / uView.y) + .5) * (uMark.z / uView.y), smoothstep(.48, 1.12, cells));
    float trail = uFlight.z * speed * (.009 + .046 * near + .075 * glint) * uView.x;
    float margin = radius * (4.5 + 3 * glint);
    float2 local = float2(lerp(-margin, trail + margin, input.uv.x), (input.uv.y * 2 - 1) * margin);
    float2 p = head + local;
    output.position = float4(2 * p * float2(1 / uView.x, -1), 0, 1);
    float3 tint = lerp(input.color.rgb, uDestination, smoothstep(.63, .99, seed) * .76);
    output.tint = float4(tint, smoothstep(0, .04, phase) * (1 - smoothstep(.94, 1, phase)));
    output.shape = float4(local / radius, trail / radius, cells);
    output.optics = float4(p, .12 + .45 * near + .37 * glint, seed);
    return output;
}

float4 StarPS(StarPixel input) : COLOR0
{
    float2 q = input.shape.xy;
    float r = length(q);
    float size = input.shape.w;
    float aa = .53 / max(size * uMark.z, .52);
    float core = 1 - smoothstep(1 - aa, 1 + aa, r);
    float2 cell = abs(floor(q * size + .5));
    float facet = step(cell.x + cell.y, floor(size + .21));
    float sparkle = step(min(cell.x, cell.y), .5) * step(max(cell.x, cell.y), floor(size * 2.75))
        * smoothstep(.90, .98, input.optics.w) * smoothstep(.82, 1.13, size);
    core = max(lerp(core, facet, smoothstep(.68, 1.10, size)), sparkle * .59);
    float along = saturate(q.x / max(input.shape.z, .001));
    float crossSection = q.y / (.32 + .41 * (1 - along) + aa * .38);
    float trail = exp2(-1.75 * crossSection * crossSection) * (1 - along) * (1 - along)
        * smoothstep(-.32, 1.08, q.x);
    float bloom = exp2(-1.35 * r) * .40 * (1 - smoothstep(3.4, 4.5, r));
    float3 light = lerp(input.tint.rgb, float3(.88, .93, 1), .31) * core;
    light += input.tint.rgb * (trail * (.39 + .28 * input.optics.w) + bloom * uView.z);
    float2 pilot = (uPilot.xy - .5) * float2(uView.x, 1);
    float quiet = 1 - exp2(-115 * dot(input.optics.xy - pilot, input.optics.xy - pilot)) * .54 * uPilot.z;
    float amount = uAtmosphere.y;
    float threshold = 1 - pow(amount, 1.95);
    float visible = smoothstep(threshold, threshold + .025, input.optics.w);
    visible = lerp(visible, 1, smoothstep(.92, 1, amount)) * smoothstep(0, .22, amount);
    return float4(light * input.optics.z * input.tint.a * quiet * uView.w * visible * ArrivalMask(input.optics.xy), 0);
}

struct TravelerPixel
{
    float4 position : POSITION0;
    float2 uv : TEXCOORD0;
};

TravelerPixel TravelerVS(Vertex input)
{
    TravelerPixel output;
    float2 local = (input.uv - .5) * uAvatar.z / uAvatar.xy;
    float s, c;
    sincos(uAvatar.w, s, c);
    float2 rotated = float2(c * local.x - s * local.y, s * local.x + c * local.y);
    float2 p = uPilot.xy + rotated / float2(uView.x, 1);
    output.position = float4((p * 2 - 1) * float2(1, -1), 0, 1);
    output.uv = input.uv;
    return output;
}

float4 TravelerPS(TravelerPixel input) : COLOR0
{
    float2 uv = input.uv;
    float4 sprite = tex2D(Surface, uv);
    float left = tex2D(Surface, uv + float2(uAvatar.x, 0)).a;
    float right = tex2D(Surface, uv - float2(uAvatar.x, 0)).a;
    float top = tex2D(Surface, uv + float2(0, uAvatar.y)).a;
    float bottom = tex2D(Surface, uv - float2(0, uAvatar.y)).a;
    float cold = saturate(max(left, top) - sprite.a);
    float warm = saturate(max(right, bottom) - sprite.a) * (1 - cold);
    float3 rim = cold * float3(.38, .63, 1) + warm * uDestination * .63;
    float3 film = sprite.rgb * float3(.88, .91, 1) + float3(.032, .045, .074) * sprite.a;
    float starlight = lerp(.30, 1, uAtmosphere.y);
    return float4(lerp(sprite.rgb, film, starlight) + rim * (.67 * starlight),
        saturate(sprite.a + .74 * (cold + warm) * starlight)) * uPilot.z;
}

technique DeepSky
{
    pass P0
    {
        VertexShader = compile vs_3_0 SkyVS();
        PixelShader = compile ps_3_0 SkyPS();
    }
}

technique PassingStars
{
    pass P0
    {
        VertexShader = compile vs_3_0 StarVS();
        PixelShader = compile ps_3_0 StarPS();
    }
}

technique Traveler
{
    pass P0
    {
        VertexShader = compile vs_3_0 TravelerVS();
        PixelShader = compile ps_3_0 TravelerPS();
    }
}

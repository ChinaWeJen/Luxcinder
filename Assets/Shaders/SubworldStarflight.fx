sampler NoiseMap : register(s0);

float4 uView;       // aspect ratio, viewport height, flare gain, exposure
float4 uFlight;     // distance travelled, seconds, forward speed, arrival
float4 uCamera;     // vanishing point and lateral camera position, in viewport heights
float3 uMark;       // destination seal in screen pixels, and its pixel-art grid
float3 uDestination;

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

// The three independent channels of the existing volume-noise lookup share a lattice.
float3 Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return tex2D(NoiseMap, (cell + f + .5) / 256).rgb;
}

float2 Turn(float2 p)
{
    return float2(.80 * p.x - .60 * p.y, .60 * p.x + .80 * p.y);
}

float Cloud(float2 p)
{
    float value = Noise(p).r * .50;
    p = Turn(p) * 2.06 + 19.3;
    value += Noise(p).g * .27;
    p = Turn(p) * 2.11 + 47.8;
    value += Noise(p).b * .14;
    p = Turn(p) * 2.03 + 11.7;
    return value + Noise(p).r * .09;
}

float DistantStars(float2 sky)
{
    float2 cell = sky * 83;
    float3 seed = tex2D(NoiseMap, (floor(cell) + .5) / 256).rgb;
    float2 offset = (frac(cell) - (.13 + .74 * seed.rg)) / 83;
    float radius = max(.55 / uView.y, .00043);
    return exp2(-2.2 * dot(offset, offset) / (radius * radius)) * smoothstep(.77, .99, seed.b);
}

float ArrivalMask(float2 p)
{
    float2 delta = (p - uCamera.xy) / float2(uView.x, 1);
    float2 farCorner = .5 + abs(uCamera.xy / float2(uView.x, 1));
    float radius = length(delta) / length(farCorner);
    return smoothstep(-.28, .28, radius - lerp(-.29, 1.29, uFlight.w));
}

// A split ember with a pale face and a copper edge, like the flame on the mod's emblem.
// Only the seal and the luminous material passing close to the camera use this grid.
float3 DestinationSeal(float3 sky, float2 p)
{
    float2 screen = (p + .5 * float2(uView.x, 1)) * uView.y;
    float2 cell = floor((screen - uMark.xy) / uMark.z + .5);
    float x = abs(cell.x), y = cell.y;
    if (x > 6 || abs(y) > 8) return sky;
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

float4 SkyPS(SkyPixel input) : COLOR0
{
    float2 p = input.screenPoint;
    float2 eye = p - uCamera.xy;
    float2 drift = uCamera.zw * .62 + float2(.14 * sin(uFlight.x * .55), .043 * sin(uFlight.x * .46));
    float2 sky = eye * (1 - .10 * sin(uFlight.x * .57)) + uCamera.xy + drift;
    float2 band = float2(.935 * sky.x - .355 * sky.y, .355 * sky.x + .935 * sky.y);

    // A folded sheet of gas. The bright lip and the absorbing dust sample the same
    // folds at different depths, so the silhouette breaks into backlit filaments.
    float2 domain = band * float2(3.4, 5.1) + float2(33.1, 72.6) + uFlight.x * float2(.080, .024);
    float2 bend = Noise(domain * .52).rg - .5;
    float2 folds = Noise(domain * 1.14 + bend * 1.8 + 12.7).gb - .5;
    float2 gas = domain + bend * 1.55 + folds * .69;
    float cloud = Cloud(gas * 1.27);
    float detail = Cloud(gas * 3.7 + float2(18.4, 8.2));
    float lace = Noise(gas * 29 + 1.65 * Noise(gas * 8.3).rg).b;
    float height = band.y - .016 + .086 * sin(band.x * 4.1 + .65)
        + bend.y * .195 + folds.x * .095 + (cloud - .5) * .115;
    float bank = exp2(-25 * height * height);
    float wisps = smoothstep(.24, .78, cloud * .80 + detail * .20);
    float lip = height + .024 + (detail - .5) * .069;
    float rim = exp2(-39 * abs(lip)) * smoothstep(.22, .68, cloud);
    float filament = exp2(-110 * abs(lip + .013 + folds.y * .026));
    float dust = exp2(-200 * (height - .039) * (height - .039)) *
        smoothstep(.29, .68, .70 * cloud + .30 * detail);

    float pool = exp2(-3.7 * (band.x - .27) * (band.x - .27));
    float veil = exp2(-9 * (band.y + .11) * (band.y + .11));
    float violet = exp2(-3.5 * (p.y - .18) * (p.y - .18) - 1.5 * (p.x + .17) * (p.x + .17));
    float3 light = float3(.052, .022, .121) + float3(.061, .012, .13) * violet;
    light += float3(.078, .035, .211) * veil * (.48 + .52 * cloud);
    light += float3(.16, .039, .36) * bank * (.20 + .93 * wisps);
    light *= 1 - dust * .72;
    float warm = saturate(.46 - band.x * .70 + bend.x * .73);
    float3 emberBank = lerp(float3(.51, .13, .32), uDestination * .75, .66);
    float3 emission = lerp(float3(.18, .19, .54), emberBank, warm);
    light += emission * (rim * (.32 + .75 * pool) + filament * .23 * wisps);
    light += float3(.082, .034, .14) * bank * smoothstep(.39, .78, detail) * wisps;
    float threads = exp2(-21 * abs(detail + .16 * (lace - .5) - .51)) * exp2(-19 * abs(lip));
    light += emission * threads * (.06 + .15 * wisps);
    light += float3(.51, .41, .70) * DistantStars(p + drift * .28) * (.16 + .78 * wisps * bank);

    // Backlight catches individual breaks in the gas instead of spanning the screen.
    float lamp = exp2(-7.4 * length(eye * float2(1, 1.36)));
    light += float3(.16, .08, .21) * lamp;
    light += uDestination * lamp * (rim * .36 + threads * .11) * uView.z;

    float vignette = saturate(1 - .31 * dot(p / float2(uView.x, 1), p / float2(uView.x, 1)) * 3.1);
    light *= vignette * uView.w;
    float grain = frac(52.9829189 * frac(dot(p * uView.y, float2(.06711056, .00583715))));
    light += (grain - .5) / 255;

    light = DestinationSeal(light, p);
    float alpha = ArrivalMask(p);
    return float4(light * alpha, alpha);
}

struct StarPixel
{
    float4 position : POSITION0;
    float4 tint : COLOR0;
    float4 shape : TEXCOORD0;  // pixel relative to the head in core radii, length of wake, AA width
    float4 optics : TEXCOORD1; // camera-aligned offset, luminosity, prominent-star weight
    float2 screenPoint : TEXCOORD2;
    float4 sprite : TEXCOORD3; // wake direction, core radius in art pixels, stellar variation
};

StarPixel StarVS(Vertex input)
{
    StarPixel output;
    float rank = input.color.a;
    float giant = pow(rank, 12);
    float layerSpeed = .26 + .74 * rank * rank;
    float phase = frac(input.position.z - uFlight.x * layerSpeed);
    float depth = .055 + phase * .945;
    float2 axis = input.position.xy - uCamera.zw;
    float2 head = axis / depth + uCamera.xy;
    float variation = frac(input.position.z * 31.7 + input.position.x * 7.18);
    float shutter = smoothstep(.24, .92, frac(input.position.z * 19.7 + abs(input.position.x) * 7.9));
    float exposure = (.011 + .044 * rank * rank + .16 * shutter * rank) * layerSpeed * uFlight.z;
    float2 displacement = axis * (1 / depth - 1 / (depth + exposure));
    float trail = length(displacement);
    float2 outward = displacement / max(trail, .0000001);
    float2 across = float2(-outward.y, outward.x);
    float radius = max(.61 / uView.y,
        (.00027 + .00132 * rank * rank + .00275 * giant) / (.25 + 1.28 * depth));
    float cells = radius * uView.y / uMark.z;
    head = lerp(head, floor(head * uView.y + .5) / uView.y, smoothstep(.42, .95, cells));
    float margin = radius * (6 + giant * 10) + 1 / uView.y;
    float2 local = float2(lerp(-trail - margin, margin, input.uv.x), (input.uv.y * 2 - 1) * margin);
    float2 offset = outward * local.x + across * local.y;
    float2 screenPoint = head + offset;
    output.position = float4(2 * screenPoint * float2(1 / uView.x, -1), 0, 1);
    float3 tint = lerp(input.color.rgb, uDestination, smoothstep(.70, .91, variation) * .86);
    output.tint = float4(tint, smoothstep(.004, .065, phase) * (1 - smoothstep(.78, 1, phase)));
    output.shape = float4(local / radius, trail / radius, .64 / (radius * uView.y));
    output.optics = float4(offset / radius, (.22 + .93 * rank * rank) / (.71 + .32 * depth), giant);
    output.screenPoint = screenPoint;
    output.sprite = float4(outward, cells, variation);
    return output;
}

float3 EmberSprite(StarPixel input)
{
    float size = input.sprite.z;
    float2 cell = floor(input.optics.xy * size + .5);
    float2 a = abs(cell);
    float mantle = floor(size * 1.08 + .34);
    float cut = a.x + a.y;
    if (input.sprite.w > .53)
    {
        float bevel = input.sprite.w > .78 ? .67 : -.67;
        cut = abs(cell.x + cell.y * bevel) + a.y * .64;
    }
    float body = step(cut, mantle + .12);
    float inner = step(cut, floor(mantle * .42));
    float tall = step(.21, input.sprite.w);
    float2 arms = floor(float2(1.85 - .58 * tall, 1.45 + .92 * tall) * size + .73);
    float rays = max(step(a.x, .4) * step(a.y, arms.y), step(a.y, .4) * step(a.x, arms.x));
    rays *= (1 - step(.41, input.sprite.w)) * step(.96, size);
    float shade = step(cell.x + cell.y * .48, -.4);
    float3 tint = input.tint.rgb;
    float3 enamel = lerp(tint * .76, lerp(tint, 1, .49), shade);
    float3 ink = lerp(tint * .77 * rays, enamel, body);
    ink = lerp(ink, lerp(tint, float3(1, .98, .94), .88), inner);

    // Sample the wake on the same screen-aligned cells as the head. A fast, close
    // pass sheds two shorter pieces of light behind the connected leading stroke.
    float lengthCells = max(.01, input.shape.z * size);
    float along = -dot(cell, input.sprite.xy);
    float fraction = saturate(along / lengthCells);
    float crossTrack = abs(dot(cell, float2(-input.sprite.y, input.sprite.x)));
    float width = max(.53, (.27 + .30 * (1 - fraction)) * size);
    float wake = step(crossTrack, width) * step(1, along) * step(along, lengthCells);
    float pieces = 1 - step(.46, fraction) + step(.54, fraction) - step(.72, fraction)
        + step(.84, fraction) - step(.94, fraction);
    wake *= lerp(1, pieces, smoothstep(5, 12, lengthCells));
    float level = floor((1 - fraction) * 3.8 + .4) * .21;
    return max(ink, tint * wake * level * (.53 + .34 * input.optics.w));
}

float4 StarPS(StarPixel input) : COLOR0
{
    float2 q = input.shape.xy;
    float r = length(q);
    float large = input.optics.w;
    float core = 1 - smoothstep(.72 - input.shape.w, 1.04 + input.shape.w, r);
    float nimbus = exp2(-1.18 * r) * .40 + exp2(-.52 * r) * (.07 + .12 * large);
    nimbus *= 1 - smoothstep(4.2 + 6 * large, 6 + 10 * large, r);
    float lengthInRadii = max(input.shape.z, .001);
    float along = saturate(-q.x / lengthInRadii);
    float crossSection = q.y / (.25 + .38 * (1 - along) + input.shape.w * .4);
    float wake = exp2(-2.1 * crossSection * crossSection) * (1 - along) * (1 - along);
    wake *= smoothstep(-.6, .9, -q.x) * saturate(lengthInRadii * .45);
    float3 color = lerp(input.tint.rgb, 1, .16 + .47 * large) * core;
    color += input.tint.rgb * wake * .29;
    float nearWeight = smoothstep(.57, 1.08, input.sprite.z);
    color = lerp(color, EmberSprite(input), nearWeight);
    color += input.tint.rgb * nimbus * uView.z;
    color *= input.optics.z * input.tint.a * uView.w * ArrivalMask(input.screenPoint);
    // Premultiplied alpha zero adds only emitted light to the sky or the arriving world.
    return float4(color, 0);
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

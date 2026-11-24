float4x4 MatrixTransform;
sampler uImage : register(s0);
texture uGlyphAtlas;
sampler GlyphSampler : register(s1) = sampler_state
{
    Texture = <uGlyphAtlas>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float3 uAccent;
float4 uMotion; // time, reveal, focus, option index
float uGlyphMaskReady;
float4 uPanelBox; // logical x, y, width, height
float4 uSeedBox; // source center and size in UI coordinates
float4 uSpread; // normalized time, maximum distance, initial optical density, initial focus

struct SpriteInput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
};

struct SpriteOutput
{
    float4 Position : POSITION0;
    float4 Color : COLOR0;
    float2 UV : TEXCOORD0;
    float2 Point : TEXCOORD1;
};

SpriteOutput TransformSprite(SpriteInput input)
{
    SpriteOutput output;
    output.Position = mul(input.Position, MatrixTransform);
    output.Color = input.Color;
    output.UV = input.UV;
    output.Point = input.Position.xy;
    return output;
}

float Hash(float2 p)
{
    float3 q = frac(p.xyx * float3(.1031, .1030, .0973));
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
        lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
}

float GlyphAt(float2 uv, float2 offset)
{
    float2 sampleAt = uv + offset / float2(224, 100);
    return tex2D(GlyphSampler, float2(sampleAt.x, (sampleAt.y + uMotion.w) / 3)).a;
}

float InkLight(float2 uv, float focus)
{
    if (focus < .005 || uGlyphMaskReady < .5 || any(abs(uv - .5) > float2(.40, .29)))
        return 0;

    float close = GlyphAt(uv, 0) * .16 +
        (GlyphAt(uv, float2(4, 0)) + GlyphAt(uv, float2(-4, 0)) +
         GlyphAt(uv, float2(0, 4)) + GlyphAt(uv, float2(0, -4))) * .13;
    float scatter = (GlyphAt(uv, float2(8, 5)) + GlyphAt(uv, float2(-8, 5)) +
        GlyphAt(uv, float2(8, -5)) + GlyphAt(uv, float2(-8, -5)) +
        GlyphAt(uv, float2(12, 0)) + GlyphAt(uv, float2(-12, 0)) +
        GlyphAt(uv, float2(0, 11)) + GlyphAt(uv, float2(0, -11))) * .052;
    return pow(saturate(close + scatter), .74) * focus;
}

float4 MenuMist(float2 uv, float focus)
{
    float2 p = (uv - .5) * 2;
    float2 drift = float2(uMotion.w * 13.7 - uMotion.x * .15, uMotion.x * .06);
    float2 field = p * float2(3.8, 3.2) + drift;
    float2 flow = float2(Noise(field * .66 + 17.9), Noise(field * .82 - 8.3)) - .5;
    float2 warped = field + flow * 1.55;
    float broad = Noise(warped);
    float folds = Noise(warped * 2.07 + float2(3.9, 7.1));
    float fine = Noise(warped * 4.61 + folds * .7);
    float vapor = dot(float3(broad, folds, fine), float3(.52, .34, .14));

    // Warp the long axis so the body and the wake dissolve at different positions.
    float spine = .15 * p.x + flow.y * .49;
    float along = p.x + flow.x * .25 + (broad - .5) * .15;
    float endFade = 1 - smoothstep(.26, 1.01, abs(along));
    float thickness = (.29 + broad * .22 + focus * .04) * (.70 + .30 * endFade);
    float distance = abs(p.y - spine) / thickness;
    float body = (1 - smoothstep(.11, 1.40, distance - (vapor - .5) * 1.15)) * endFade;
    float wakeDistance = abs(p.y - spine + .23 + .14 * sin(p.x * 3.6 + uMotion.w * 2)) / (.15 + folds * .14);
    float wakeLength = 1 - smoothstep(.23, .92, abs(along + .13 - uMotion.w * .12));
    float wake = (1 - smoothstep(.16, 1.34, wakeDistance)) * wakeLength * smoothstep(.26, .75, vapor);
    float density = body * (.34 + .76 * smoothstep(.18, .79, vapor)) + wake * (.15 + focus * .10);
    float taper = (1 - smoothstep(.76, 1, abs(p.x))) * (1 - smoothstep(.73, 1, abs(p.y)));

    // Maintain a quiet pocket immediately under the label on bright backgrounds.
    float labelShade = (1 - smoothstep(.09, .51, abs(p.y))) * (1 - smoothstep(.45, .78, abs(p.x)));
    float alpha = (1 - exp(-(density * (1.40 + focus * .69) + labelShade * .88))) * taper;
    float tone = smoothstep(.24, .83, vapor * .72 + folds * .28);
    float3 ash = lerp(float3(.185, .188, .220), uAccent * .53, .29 + focus * .32);
    float scattering = (.61 + .72 * tone) * (.86 + focus * .14);
    float3 color = lerp(float3(.033, .032, .045), ash * scattering,
        .80 - labelShade * .52);
    float lit = InkLight(uv, focus) * smoothstep(.16, .61, density) * (.69 + .31 * tone);
    color += lerp(uAccent, float3(.84, .81, .74), .32) * lit * .54;
    return float4(color, 1) * alpha;
}

float4 MistPS(SpriteOutput input) : COLOR0
{
    return MenuMist(input.UV, uMotion.z) * uMotion.y;
}

float2 SpreadField(float2 position)
{
    float time = uSpread.x;
    float2 delta = position - uSeedBox.xy;
    float2 axes = max(uPanelBox.zw * float2(.73, .85), uSeedBox.zw);
    float2 field = delta / 48 + float2(uMotion.w * 7.2 - time * .9, time * 1.1);
    float lobes = Noise(field * .64);
    float roll = Noise(field * 1.45 + lobes * 1.6);
    float distance = length(delta / axes) + (lobes - .5) * .24 + (roll - .5) * .095;
    float progress = smoothstep(.08, .87, time);
    float radius = lerp(.09, uSpread.y + .30, pow(progress, .89));
    return float2(radius - distance, lobes * .65 + roll * .35);
}

float4 PanelPS(SpriteOutput input) : COLOR0
{
    float front = SpreadField(input.Point).x;
    float coverage = smoothstep(-.13, .115, front) * smoothstep(.16, .47, uSpread.x);
    return tex2D(uImage, input.UV) * input.Color * coverage;
}

float4 SpreadMistPS(SpriteOutput input) : COLOR0
{
    float time = uSpread.x;
    float2 position = input.Point;
    float opening = smoothstep(0, .51, time);
    float2 panelCenter = uPanelBox.xy + uPanelBox.zw * .5;
    float2 seed = lerp(uSeedBox.xy, panelCenter, opening * .24);
    float2 size = uSeedBox.zw * lerp(float2(1, 1), float2(1.62, 1.9), opening);
    float4 source = MenuMist((position - seed) / size + .5, uSpread.w * (1 - opening));
    source *= uSpread.z * (1 - smoothstep(.14, .59, time));

    float2 field = SpreadField(position);
    float2 outside = max(abs(position - panelCenter) - uPanelBox.zw * .5, 0);
    float nearPanel = 1 - smoothstep(4, 29, length(outside));
    float nearSeed = 1 - smoothstep(.23, .63, length((position - seed) / size));
    float envelope = max(nearPanel, nearSeed * (1 - smoothstep(.53, .85, time)));
    float surge = smoothstep(.025, .29, time) * (1 - smoothstep(.61, 1, time));
    float billow = exp(-abs(field.x + .023) * 5.7) * smoothstep(.17, .73, field.y);
    float wake = smoothstep(-.12, .19, field.x) * (1 - smoothstep(.20, .67, field.x)) *
        smoothstep(.32, .78, field.y);
    float vapor = (billow * .72 + wake * .27) * envelope * surge;
    float3 color = lerp(float3(.065, .062, .082), uAccent * .62,
        smoothstep(.14, .76, field.y) * .84);
    float4 plume = float4(color, 1) * vapor;
    return plume + source * (1 - plume.a);
}

technique Mist
{
    pass P0
    {
        VertexShader = compile vs_3_0 TransformSprite();
        PixelShader = compile ps_3_0 MistPS();
    }
}

technique RevealPanel
{
    pass P0
    {
        VertexShader = compile vs_3_0 TransformSprite();
        PixelShader = compile ps_3_0 PanelPS();
    }
}

technique SpreadMist
{
    pass P0
    {
        VertexShader = compile vs_3_0 TransformSprite();
        PixelShader = compile ps_3_0 SpreadMistPS();
    }
}

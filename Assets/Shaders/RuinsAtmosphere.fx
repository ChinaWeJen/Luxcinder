sampler uImage0 : register(s0);
float4 uFocus;
float2 uViewSize;
float uIntensity;
float uOpacity;
float uTime;
float Hash(float n) { return frac(sin(n * 127.1) * 43758.5453); }
float Tentacles(float along, float depth, float seed, float strength)
{
    float segment = floor(along * 7);
    float local = frac(along * 7) - 0.5;
    float h = Hash(segment + seed);
    float reach = (0.025 + 0.085 * strength) * (0.55 + 0.45 * h);
    reach *= 0.88 + 0.12 * sin(uTime * 0.7 + h * 6.28);
    float t = saturate(depth / max(reach, 0.001));
    float curl = sin(t * 5.2 + uTime * 0.6 + h * 9) * 0.13 * t;
    float width = (0.075 + h * 0.11) * pow(1 - t, 0.7);
    float shape = 1 - smoothstep(width, width + 0.015, abs(local - curl));
    return shape * (1 - smoothstep(reach - 0.004, reach, depth));
}
float4 Atmosphere(float2 uv : TEXCOORD0) : COLOR0
{
    float strength = saturate(uIntensity * uOpacity);
    float2 pixel = uv * uViewSize;
    // Distance from the building rectangle leaves the entire structure in sharp focus.
    float2 outside = max(max(uFocus.xy - pixel, pixel - uFocus.zw), 0);
    float radius = lerp(420, 95, strength);
    float peripheral = smoothstep(radius, radius + 180, length(outside));
    float2 texel = 1 / uViewSize;
    float blurRadius = 7 * strength * peripheral;
    float2 d = texel * blurRadius;
    float4 original = tex2D(uImage0, uv);
    float4 blur = original * 0.2;
    blur += tex2D(uImage0, saturate(uv + float2(d.x, 0))) * 0.12;
    blur += tex2D(uImage0, saturate(uv - float2(d.x, 0))) * 0.12;
    blur += tex2D(uImage0, saturate(uv + float2(0, d.y))) * 0.12;
    blur += tex2D(uImage0, saturate(uv - float2(0, d.y))) * 0.12;
    blur += tex2D(uImage0, saturate(uv + d * 0.707)) * 0.08;
    blur += tex2D(uImage0, saturate(uv - d * 0.707)) * 0.08;
    blur += tex2D(uImage0, saturate(uv + float2(d.x, -d.y) * 0.707)) * 0.08;
    blur += tex2D(uImage0, saturate(uv + float2(-d.x, d.y) * 0.707)) * 0.08;
    float4 scene = lerp(original, blur, strength * peripheral);
    float2 edgeDist = min(uv, 1 - uv);
    float edge = 1 - smoothstep(0, 0.3, min(edgeDist.x, edgeDist.y));
    scene.rgb *= 1 - strength * (peripheral * 0.35 + edge * 0.25);
    float ink = max(max(Tentacles(uv.y, uv.x, 3, strength), Tentacles(uv.y, 1 - uv.x, 19, strength)),
        max(Tentacles(uv.x, uv.y, 37, strength), Tentacles(uv.x, 1 - uv.y, 61, strength)));
    // Pure black silhouettes stay within the outer 11% of each edge.
    scene.rgb *= 1 - ink * strength;
    return scene;
}
technique RuinsAtmosphere
{
    pass AtmospherePass { PixelShader = compile ps_3_0 Atmosphere(); }
}

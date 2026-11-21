sampler uImage0 : register(s0);
float2 uPlayerCenter;
float2 uViewSize;
float uIntensity;
float uOpacity;
float uTime;
float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
float Noise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3 - 2 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
}
float EdgeSmoke(float along, float depth, float seed, float strength)
{
    // Match the building's layered, advected noise instead of discrete tendril shapes.
    float2 flow = float2(along * 7 + seed, depth * 16 - uTime * 0.25);
    float turbulence = Noise(flow + Noise(flow * 0.57) * 2.3);
    float detail = Noise(flow * 2.6 + float2(0, uTime * 0.35));
    float reach = (0.035 + 0.09 * strength) * (0.65 + turbulence * 0.35);
    float envelope = 1 - smoothstep(0, reach, depth);
    return smoothstep(0.24, 0.76, turbulence * 0.7 + detail * 0.3) * envelope;
}
float4 Atmosphere(float2 uv : TEXCOORD0) : COLOR0
{
    float strength = saturate(uIntensity * uOpacity);
    float2 pixel = uv * uViewSize;
    // A gentle haze around the player, without a shrinking building or boss focus window.
    float distanceFromPlayer = length(pixel - uPlayerCenter);
    float peripheral = smoothstep(40, 170, distanceFromPlayer);
    float2 texel = 1 / uViewSize;
    float blurRadius = 1.8 * strength * peripheral;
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
    float4 scene = lerp(original, blur, strength * peripheral * 0.45);
    float ink = max(max(EdgeSmoke(uv.y, uv.x, 3, strength), EdgeSmoke(uv.y, 1 - uv.x, 19, strength)),
        max(EdgeSmoke(uv.x, uv.y, 37, strength), EdgeSmoke(uv.x, 1 - uv.y, 61, strength)));
    // Pure black smoke rolls in from the edges; the central scene keeps its original color.
    scene.rgb *= 1 - ink * strength * 0.85;
    return scene;
}
technique RuinsAtmosphere
{
    pass AtmospherePass { PixelShader = compile ps_3_0 Atmosphere(); }
}

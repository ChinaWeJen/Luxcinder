sampler uImage0 : register(s0);
float2 uScreenResolution;
float4 uFogFrame;
float2 uEye;
float uFlowTime;

float Hash(float2 p)
{
    float3 q = frac(p.xyx * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
}

float4 BloodMist(float4 color : COLOR0, float2 uv : TEXCOORD0) : COLOR0
{
    float4 scene = tex2D(uImage0, uv);
    float2 pixel = uv * uScreenResolution;
    float2 world = (pixel - uFogFrame.xy) / max(uFogFrame.zw, float2(0.01, 0.01));
    if (world.y >= 0.0) return scene;

    float depth = -world.y;
    float wisp = Noise(float2(world.x / 83.0, depth / 42.0 + uFlowTime * 0.38));
    float curl = Noise(float2(world.x / 41.0 - uFlowTime * 0.19, depth / 25.0 + wisp * 0.7));
    float billow = wisp * 0.62 + curl * 0.38;
    float mask = smoothstep(0.0, 75.0, max(0.0, depth - billow * 35.0));
    float rim = smoothstep(2.0, 36.0, depth) * (1.0 - smoothstep(64.0, 194.0, depth));
    float2 eye = (pixel - uEye) / max(uFogFrame.zw, float2(0.01, 0.01));
    float localSight = 1.0 - smoothstep(23.0, 96.0, length(eye));
    float keep = lerp(1.0, 0.055, mask * (1.0 - localSight * 0.65));
    float3 red = float3(0.25, 0.020, 0.041) * rim * mask * (0.19 + billow * billow * 0.92);
    return float4(saturate(scene.rgb * keep + red), scene.a);
}

technique Technique1
{
    pass FangFearFogPass
    {
        PixelShader = compile ps_3_0 BloodMist();
    }
}

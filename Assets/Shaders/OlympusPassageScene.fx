sampler uImage0 : register(s0);

// x: seconds, y: opacity, z: waterline, w: signed travel speed
float4 uScene;
float uSkyOpacity;
float2 uPixel;
float2 uAlignment;
float3 uRider;

float4 PassageScene(float2 uv : TEXCOORD0) : COLOR0
{
    float time = uScene.x;
    float strength = smoothstep(0.0, 0.22, time) * uScene.y;
    float2 sourceUv = uv - uAlignment;
    float depth = sourceUv.y - uScene.z;
    float surface = 1.0 - smoothstep(0.0, 0.065, abs(depth));
    float underwater = smoothstep(0.018, 0.14, depth);
    float2 wave = float2(
        sin(uv.y * 49.0 + uv.x * 15.0 - time * 3.6),
        sin(uv.x * 29.0 + uv.y * 26.0 - time * 2.8));
    float2 rider = abs(sourceUv - uRider.xy);
    float aroundHull = max(smoothstep(uRider.z, uRider.z + 0.11, rider.x), smoothstep(0.085, 0.16, rider.y));
    float parallax = lerp(0.20, 1.0, smoothstep(-0.22, 0.06, depth));
    float pan = sign(uScene.w) * (1.0 - exp2(-time * abs(uScene.w) * 0.28)) * .105;
    float2 waves = wave * float2(8.0 * underwater + 3.6 * surface, 2.5 * underwater + surface);
    float2 edge = smoothstep(0.0, 0.13, min(uv, 1.0 - uv));
    float2 drift = float2(pan * parallax * aroundHull, sin(time * 2.1) * uPixel.y * 2.4);
    // Keep the retained sky and distant scenery visible after the live hull has come through.
    float sky = (1.0 - smoothstep(-0.13, -0.025, depth)) * aroundHull;
    float opacity = lerp(uScene.y, uSkyOpacity, sky);
    float3 scene = tex2D(uImage0, sourceUv + (drift + waves * uPixel) * strength * edge).rgb;
    return float4(scene * opacity, opacity);
}

technique Technique1
{
    pass OlympusPassageScenePass
    {
        PixelShader = compile ps_3_0 PassageScene();
    }
}

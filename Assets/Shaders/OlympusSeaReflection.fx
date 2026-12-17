sampler Scene : register(s0);
sampler WaterMask : register(s1);
sampler TileMask : register(s2);
float2 uSceneSize;
float4 uWaterUV;
float4 uTileUV;
// x: waterline on screen, y: world zoom, z: night blend, w: time in seconds
float4 uReflection;
float2 uWorldX;

float4 ReflectSea(float2 uv : TEXCOORD0) : COLOR0
{
    float4 scene = tex2D(Scene, uv);
    float2 pixel = uv * uSceneSize;
    float depth = (pixel.y - uReflection.x) / uReflection.y;
    if (uReflection.z <= 0.0 || depth < 0.0 || depth > 108.0)
        return scene;

    float2 waterUV = pixel * uWaterUV.xy + uWaterUV.zw;
    if (any(waterUV < 0.0) || any(waterUV > 1.0))
        return scene;

    float2 tileUV = pixel * uTileUV.xy + uTileUV.zw;
    if (any(tileUV < 0.0) || any(tileUV > 1.0))
        return scene;

    float water = smoothstep(0.14, 0.55, tex2D(WaterMask, waterUV).a);
    water *= 1.0 - tex2D(TileMask, tileUV).a;
    if (water <= 0.0)
        return scene;

    float worldX = pixel.x * uWorldX.x + uWorldX.y;
    float time = uReflection.w;
    float swell = sin(worldX * 0.040 + depth * 0.205 - time * 1.0472);
    float chop = sin(worldX * 0.094 - depth * 0.316 + time * 2.61799);
    float shimmer = smoothstep(-0.60, 0.77, 0.65 * swell + 0.35 * chop);
    float stretch = depth * (1.03 + depth * 0.046);
    float rippleGrowth = smoothstep(0.0, 23.0, depth);
    float distortion = (1.8 * swell + 0.85 * chop) * (0.30 + 2.3 * rippleGrowth);
    float sampleDepth = max(0.7, stretch + 0.95 * chop * rippleGrowth);
    float2 mirror = float2(pixel.x + distortion * uReflection.y,
        uReflection.x - sampleDepth * uReflection.y) / uSceneSize;
    if (any(mirror < 0.0) || any(mirror > 1.0))
        return scene;

    float spread = (0.7 + 3.6 * rippleGrowth) * uReflection.y / uSceneSize.x;
    float3 reflected = tex2D(Scene, mirror).rgb * 0.66
        + (tex2D(Scene, mirror + float2(spread, 0.0)).rgb
        + tex2D(Scene, mirror - float2(spread, 0.0)).rgb) * 0.17;
    float luminance = dot(reflected, float3(0.25, 0.59, 0.16));
    float3 silverPurple = luminance * float3(0.37, 0.35, 0.66) + reflected * 0.17;
    float softKnee = smoothstep(0.065, 0.60, luminance);
    float depthFade = exp2(-depth * 0.025) * (1.0 - smoothstep(59.0, 108.0, depth));
    float strength = water * depthFade * uReflection.z * (0.59 + 0.41 * shimmer);
    float3 reflection = silverPurple * (0.27 + 0.42 * softKnee + 0.62 * shimmer * softKnee);
    return float4(scene.rgb + reflection * strength, scene.a);
}

technique OlympusSeaReflection
{
    pass ReflectionPass { PixelShader = compile ps_3_0 ReflectSea(); }
}

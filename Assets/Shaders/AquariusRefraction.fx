sampler uImage0 : register(s0);
float2 uRitualCenter;
float2 uRitualSize;
float uRitualRadius;
float uRitualScale;
float uProgress;
float uIntensity;
float uOpacity;
float uTime;

float4 Refraction(float2 uv : TEXCOORD0) : COLOR0
{
    float scale = uRitualScale > 0 ? uRitualScale : 1;
    float2 size = max(uRitualSize, float2(1, 1));
    float2 delta = (uv * size - uRitualCenter) / scale;
    float radius = length(delta);
    float legacyRadius = max(max(length(uRitualCenter), length(uRitualSize - uRitualCenter)),
        max(length(float2(uRitualSize.x, 0) - uRitualCenter), length(float2(0, uRitualSize.y) - uRitualCenter))) + 90;
    float waveRadius = saturate(uProgress) * (uRitualRadius > 0 ? uRitualRadius : legacyRadius);
    float band = exp(-pow((radius - waveRadius) / 28, 2));
    float2 direction = delta / max(radius, 1);
    float ripple = sin((radius - waveRadius) * 0.16 - uTime * 12);
    float2 offset = direction * ripple * band * uIntensity * uOpacity * 5 * scale / size;
    float4 scene = tex2D(uImage0, saturate(uv + offset));
    scene.r = tex2D(uImage0, saturate(uv + offset * 1.25)).r;
    scene.b = tex2D(uImage0, saturate(uv + offset * 0.8)).b;
    float inner = exp(-pow((radius - waveRadius + 30) / 65, 2)) * uIntensity * uOpacity;
    scene.rgb = lerp(scene.rgb, scene.rgb * float3(0.67, 0.75, 1.0), inner * 0.3);
    return scene;
}
technique AquariusRefraction
{
    pass RefractionPass { PixelShader = compile ps_3_0 Refraction(); }
}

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
    float2 delta = (uv * uRitualSize - uRitualCenter) / (uRitualScale > 0 ? uRitualScale : 1);
    float radius = length(delta);
    float legacyRadius = max(max(length(uRitualCenter), length(uRitualSize - uRitualCenter)),
        max(length(float2(uRitualSize.x, 0) - uRitualCenter), length(float2(0, uRitualSize.y) - uRitualCenter))) + 90;
    float waveRadius = saturate(uProgress) * (uRitualRadius > 0 ? uRitualRadius : legacyRadius);
    float band = exp(-pow((radius - waveRadius) / 28, 2));
    float2 direction = delta / max(radius, 1);
    float ripple = sin((radius - waveRadius) * 0.16 - uTime * 12);
    float2 offset = direction * ripple * band * uIntensity * uOpacity * 7 / uRitualSize;
    float4 scene = tex2D(uImage0, saturate(uv + offset));
    scene.r = tex2D(uImage0, saturate(uv + offset * 1.25)).r;
    scene.b = tex2D(uImage0, saturate(uv + offset * 0.8)).b;
    float inner = (1 - smoothstep(waveRadius - 80, waveRadius + 8, radius)) * uIntensity * uOpacity;
    scene.rgb = lerp(scene.rgb, scene.rgb * float3(0.67, 0.75, 1.0), inner * 0.3);
    return scene;
}
technique AquariusRefraction
{
    pass RefractionPass { PixelShader = compile ps_3_0 Refraction(); }
}

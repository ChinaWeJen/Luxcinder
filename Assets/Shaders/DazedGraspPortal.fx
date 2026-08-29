sampler uImage0 : register(s0);
sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float uProgress;

struct VS_INPUT {
    float4 color : COLOR0;
    float3 position : POSITION;
    float2 texCoord : TEXCOORD0;
};

struct PS_INPUT {
    float4 position : POSITION;
    float4 color : COLOR0;
    float2 texCoord0 : TEXCOORD0;
};

PS_INPUT VS_Main(VS_INPUT input) {
    PS_INPUT output;
    output.position = mul(float4(input.position, 1.0f), MatrixTransform);
    output.color = input.color;
    output.texCoord0 = input.texCoord;
    return output;
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float2 uv = input.texCoord0;
    float2 centered = uv - 0.5f;

    float2 p = float2(centered.x / 0.44f, centered.y / 0.40f);
    float r = length(p);

    float progress = saturate(uProgress);
    float openR = r / max(progress, 0.001f);

    float swirlRotation = r * 19.0f - uTime * 5.0f;
    float sinA = sin(swirlRotation);
    float cosA = sin(swirlRotation + 1.57f);
    float2x2 rotMatrix = float2x2(cosA, -sinA, sinA, cosA);
    float2 swirlUV = mul(p, rotMatrix) + 0.5f;

    float4 swirlNoise = lerp(tex2D(uNoise, swirlUV), tex2D(uNoise, swirlUV * 2.3f + 0.37f), 0.5f);
    float noiseMask = saturate(pow(swirlNoise.r, 0.6f) * 1.2f);

    float3 mainColor = float3(0.55f, 0.20f, 0.95f);
    float3 secondaryColor = float3(0.85f, 0.45f, 1.0f);
    float swirlFade = clamp((openR - 0.5f) * 2.0f, 0.0f, 1.0f);
    float3 swirlBase = lerp(mainColor, secondaryColor, pow(swirlFade, 0.63f));

    float4 endColor = lerp(float4(swirlBase, 0.55f), float4(0.0f, 0.0f, 0.0f, 0.0f), swirlFade);
    float4 portal = lerp(float4(0.0f, 0.0f, 0.0f, 0.0f), endColor * (1.0f + (1.0f - swirlFade) * 1.6f), noiseMask);

    portal.rgb *= lerp(0.75f, 1.0f, saturate(openR * 1.4f));

    float rim = 1.0f - saturate(abs(openR - 1.0f) * 9.0f);
    portal.rgb += float3(0.70f, 0.50f, 1.0f) * rim * 1.5f;
    portal.a += rim * 0.9f;

    float crackBand = saturate((openR - 1.0f) * 3.0f) * saturate(1.6f - openR);
    float crack = tex2D(uNoise, float2(centered.x * 2.4f, centered.y * 6.0f)).b;
    portal.rgb += float3(0.45f, 0.25f, 0.80f) * crack * crack * crackBand;
    portal.a += crackBand * crack * 0.4f;

    float halo = saturate(1.0f - (openR - 1.0f) * 1.4f) * saturate((openR - 1.0f) * 3.0f);
    portal.rgb += float3(0.30f, 0.10f, 0.55f) * halo * 0.8f;
    portal.a += halo * 0.4f;

    portal.a *= saturate(progress * 3.0f);

    return portal * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

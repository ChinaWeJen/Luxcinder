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

    float2 p = centered * 2.0f;
    float r = length(p) * 1.35f;

    float progress = saturate(uProgress);
    float openR = r / max(progress, 0.001f);
    float radius = length(p);
    float angle01 = atan2(p.y, p.x) * 0.15915494f;
    float radial = saturate(openR);

    float3 mainColor = float3(0.10f, 0.38f, 0.95f);
    float3 secondaryColor = float3(0.55f, 0.85f, 1.0f);

    // Vortex: 3-arm spiral + counter-rotating thin filaments + hollow eye.
    float armPhaseA = angle01 * 3.0f + radial * 3.6f - uTime * 1.55f;
    float fracA = frac(armPhaseA);
    float distA = min(fracA, 1.0f - fracA);
    float armA = pow(saturate(1.0f - distA * 4.4f), 2.2f);

    float armPhaseB = angle01 * -5.0f + radial * 5.4f + uTime * 2.35f;
    float fracB = frac(armPhaseB);
    float distB = min(fracB, 1.0f - fracB);
    float armB = pow(saturate(1.0f - distB * 6.8f), 2.6f);

    float innerMask = smoothstep(0.05f, 0.26f, openR);
    float outerMask = 1.0f - smoothstep(0.68f, 1.0f, openR);
    float diskMask = innerMask * outerMask;

    float2 flowUv = float2(angle01 * 2.0f + radial * 0.75f - uTime * 0.20f,
                           radial * 0.80f - uTime * 0.32f);
    float flowNoise = saturate(tex2D(uNoise, flowUv).r);
    float wisp = saturate(pow(flowNoise, 0.78f) * 1.28f);

    float streakNoise = tex2D(uNoise, float2(angle01 * 3.0f + radial * 0.4f - uTime * 0.15f,
                                             radial * 3.6f - uTime * 0.85f)).r;
    float radialStreak = pow(saturate(streakNoise * 1.35f), 4.0f);

    float eyeRing = pow(saturate(1.0f - abs(openR - 0.20f) / 0.055f), 2.0f);

    float armEnergy = armA * (0.55f + 0.45f * wisp) + armB * 0.55f;
    float vortexEnergy = (armEnergy + radialStreak * 0.55f + eyeRing * 0.95f) * diskMask;
    float fill = (0.10f + 0.32f * wisp) * diskMask;

    float3 vortexColor = lerp(mainColor, secondaryColor,
        saturate(armA * 1.15f + eyeRing * 0.7f + radialStreak * 0.4f));
    vortexColor = lerp(vortexColor, float3(1.0f, 1.0f, 1.0f),
        saturate(armA * 0.35f + eyeRing * 0.5f));
    float4 portal = float4(vortexColor * (fill + vortexEnergy * 1.35f),
        saturate(fill * 0.55f + vortexEnergy));

    portal.rgb *= lerp(0.75f, 1.0f, saturate(openR * 1.4f));

    float rim = 1.0f - saturate(abs(openR - 1.0f) * 9.0f);
    portal.rgb += float3(0.75f, 0.95f, 1.0f) * rim * 1.5f;
    portal.a += rim * 0.9f;

    float streakBand = saturate((openR - 1.0f) * 3.0f) * saturate(1.6f - openR);
    float streak = tex2D(uNoise, float2(centered.x * 2.4f, centered.y * 6.0f)).b;
    portal.rgb += float3(0.50f, 0.85f, 1.0f) * streak * streak * streakBand;
    portal.a += streakBand * streak * 0.4f;

    float halo = saturate(1.0f - (openR - 1.0f) * 1.4f) * saturate((openR - 1.0f) * 3.0f);
    portal.rgb += float3(0.20f, 0.50f, 1.0f) * halo * 0.8f;
    portal.a += halo * 0.4f;

    portal.a *= saturate(progress * 3.0f);

    float borderR = length(centered * 2.0f);
    float edgeFade = 1.0f - smoothstep(0.82f, 1.0f, borderR);
    portal.rgb *= edgeFade;
    portal.a *= edgeFade;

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

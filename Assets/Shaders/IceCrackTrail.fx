
sampler uNoise : register(s1);

float uTime;
float uSpeed;
float uJag;

float4 IceCrack(float2 coords : TEXCOORD0, float4 colorIn : COLOR0) : COLOR0
{
    float alongX = 1.0f - saturate(coords.x);
    float acrossY = coords.y;

    float nA = tex2D(uNoise, float2(frac(alongX * 1.5f - uTime * uSpeed * 0.018f), 0.1f + alongX * 0.6f)).a;
    float nB = tex2D(uNoise, float2(frac(alongX * 2.2f + uTime * uSpeed * 0.011f), 0.83f)).a;

    float crack = 0.5f + (nA - 0.5f) * uJag + (nB - 0.5f) * uJag * 0.5f;
    crack = clamp(crack, 0.18f, 0.82f);

    float d = acrossY - crack;

    float core = exp(-abs(d) * 12.0f);

    float edge = exp(-abs(d - 0.035f) * 16.0f) + exp(-abs(d + 0.035f) * 16.0f);

    float inner = smoothstep(-0.60f, 0.0f, d) * exp(-max(d, 0.0f) * 3.5f);

    float3 rgb = float3(0.96f, 0.99f, 1.0f) * core
        + float3(0.42f, 0.75f, 1.0f) * edge
        + float3(0.10f, 0.32f, 0.80f) * inner * 0.75f;
    float a = clamp(core + edge * 1.1f + inner * 0.65f, 0.0f, 1.0f);

    a *= smoothstep(0.0f, 0.12f, acrossY) * (1.0f - smoothstep(0.88f, 1.0f, acrossY));

    a *= 1.0f - smoothstep(0.90f, 1.0f, coords.x);

    rgb /= 1.0f + max(rgb.r,max(rgb.g,rgb.b));
    return float4(rgb * colorIn.rgb * saturate(a), colorIn.a);
}

technique Technique1
{
    pass IceCrackPass
    {
        PixelShader = compile ps_3_0 IceCrack();
    }
}

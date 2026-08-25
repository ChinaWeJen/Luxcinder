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

    float time = uTime;
    float progress = saturate(uProgress);

    float noiseA = tex2D(uNoise, float2(uv.x * 1.5f + time * 0.07f, time * 0.11f)).r;
    float noiseB = tex2D(uNoise, float2(uv.x * 4.0f - time * 0.13f, 0.37f + time * 0.05f)).g;

    float halfWidth = 0.5f * progress;
    float distX = abs(centered.x);
    float edgeWobble = (noiseA - 0.5f) * 0.18f;
    float edge = distX + edgeWobble;

    float vertical = 1.0f - smoothstep(0.0f, 0.55f, abs(centered.y) * (2.2f - noiseB * 0.6f));

    float inside = smoothstep(halfWidth, halfWidth - 0.10f, edge);

    float core = saturate(1.0f - distX / max(halfWidth, 0.001f));
    float3 deepPurple = float3(0.16f, 0.03f, 0.30f);
    float3 brightMagenta = float3(0.80f, 0.30f, 1.0f);
    float3 col = lerp(deepPurple, brightMagenta, core * core);

    float streak = tex2D(uNoise, float2(centered.x * 3.0f + 0.2f, uv.y * 1.2f - time * 0.45f)).b;
    col += brightMagenta * streak * streak * 0.5f * inside;

    float rim = smoothstep(halfWidth - 0.07f, halfWidth - 0.01f, edge) * (1.0f - smoothstep(halfWidth - 0.01f, halfWidth + 0.05f, edge));
    col += float3(0.55f, 0.35f, 1.0f) * rim * 1.6f;

    float alpha = saturate(inside + rim * 0.7f) * vertical;
    float glow = (1.0f - smoothstep(0.0f, halfWidth + 0.15f, edge)) * 0.35f;
    alpha = saturate(alpha + glow * vertical);

    return float4(col * input.color.rgb, alpha * input.color.a);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_2_0 VS_Main();
        PixelShader = compile ps_2_0 PS_Main();
    }
}

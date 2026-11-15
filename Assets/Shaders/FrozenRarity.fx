sampler uImage0 : register(s0);
sampler uNoise : register(s1);

float4x4 MatrixTransform;
float uTime;
float2 uTextMin;
float2 uTextSize;

struct VS_INPUT {
    float4 color : COLOR0;
    float3 position : POSITION;
    float2 texCoord : TEXCOORD0;
};

struct PS_INPUT {
    float4 position : POSITION;
    float4 color : COLOR0;
    float2 texCoord0 : TEXCOORD0;
    float2 objPos : TEXCOORD1;
};

PS_INPUT VS_Main(VS_INPUT input) {
    PS_INPUT output;
    output.position = mul(float4(input.position, 1.0f), MatrixTransform);
    output.color = input.color;
    output.texCoord0 = input.texCoord;
    output.objPos = input.position.xy;
    return output;
}

float4 PS_Main(PS_INPUT input) : COLOR0
{
    float4 glyph = tex2D(uImage0, input.texCoord0);
    float a = glyph.a;
    if (a <= 0.003f)
        return float4(0.0f, 0.0f, 0.0f, 0.0f);

    float2 suv = (input.objPos - uTextMin) / max(uTextSize, float2(1.0f, 1.0f));
    float frostT = saturate(suv.y);

    float3 top = float3(0.75f, 0.88f, 1.0f);
    float3 mid = float3(0.35f, 0.65f, 1.0f);
    float3 deep = float3(0.10f, 0.35f, 0.95f);
    float3 col = lerp(top, mid, smoothstep(0.0f, 0.55f, frostT));
    col = lerp(col, deep, smoothstep(0.55f, 1.0f, frostT));

    float bandPos = frac(suv.x * 0.7f - suv.y * 0.35f - uTime * 0.10f);
    float glint = pow(saturate(1.0f - abs(bandPos - 0.5f) * 6.0f), 2.0f);
    col += float3(0.50f, 0.70f, 1.0f) * glint * 0.55f;

    float sp = tex2D(uNoise, input.objPos * 0.02f + float2(uTime * 0.010f, -uTime * 0.013f)).g;
    float tw = pow(sp, 6.0f) * (0.5f + 0.5f * sin(uTime * 3.0f + sp * 40.0f));
    col += float3(0.80f, 0.95f, 1.0f) * tw * 0.85f;

    float wet = smoothstep(0.78f, 1.0f, frostT);
    col = lerp(col, col * float3(0.75f, 0.88f, 1.05f), wet * 0.6f);
    float edge = smoothstep(0.08f, 0.42f, a) * (1.0f - smoothstep(0.42f, 0.95f, a));
    col += float3(0.25f, 0.85f, 1.0f) * edge * 1.6f;

    return float4(col, a) * input.color;
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}

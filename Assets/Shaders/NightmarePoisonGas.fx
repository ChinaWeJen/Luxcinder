sampler uNoise : register(s0);

float4x4 MatrixTransform;
float uTime;
float uOpacity;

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

    // 软边遮罩：按到四边距离羽化，消除矩形边界感（0.05 = 5% 宽度渐隐）
    float edgeD = min(min(uv.x, 1.0f - uv.x), min(uv.y, 1.0f - uv.y));
    float edgeMask = smoothstep(0.0f, 0.05f, edgeD);

    // 与静态雾气同一张 SoftGasStrip：uTime 线性滚动（wrap 循环），B 层速度慢 40%
    float nA = tex2D(uNoise, float2(uv.x + uTime * 0.15f, uv.y)).a;
    float densA = saturate((nA - 0.32f) / 0.45f);

    // 第二层：0.06 = 慢 40%，相位错开
    float nB = tex2D(uNoise, float2(uv.x + uTime * 0.06f + 0.37f, uv.y)).a;
    float densB = saturate((nB - 0.32f) / 0.45f);

    // 第三层：不动，相位再错开
    float nC = tex2D(uNoise, float2(uv.x + 0.73f, uv.y)).a;
    float densC = saturate((nC - 0.32f) / 0.45f);

    float dens = saturate(densA * 0.4f + densB * 0.4f + densC);

    float3 col = float3(0.50f, 0.28f, 0.95f) * (1.26f + 1.12f * dens);

    float alpha = (0.77f * dens) * uOpacity * edgeMask;
    return float4(col, alpha);
}

technique Technique1
{
    pass P0
    {
        VertexShader = compile vs_3_0 VS_Main();
        PixelShader = compile ps_3_0 PS_Main();
    }
}
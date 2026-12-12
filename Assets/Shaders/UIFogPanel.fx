#include "WindowMist.fxh"

float2 uPanelSize;
float2 uMistDrift;
float uRibbonHeight;
float uCornerRadius;
float uOpacity;
float uEmphasis;
float3 uPanelShade;
float3 uPanelLight;
float3 uAirTint;

float4 FogPanelPS(float2 uv : TEXCOORD0) : COLOR0
{
    float radius = min(uCornerRadius, min(uPanelSize.x, uPanelSize.y) * 0.5);
    float2 corner = abs((uv - 0.5) * uPanelSize) - (uPanelSize * 0.5 - radius);
    float distance = length(max(corner, 0.0)) + min(max(corner.x, corner.y), 0.0) - radius;
    float coverage = 1.0 - smoothstep(-1.0, 0.0, distance);
    float rim = smoothstep(-(2.5 + 1.25 * uEmphasis), -0.5, distance);

    // Let the same rolling bank and thinner ribbon collect at the bottom of the glass.
    float mist = saturate(Mist(uv, uMistDrift) * 0.72 + CrossingMist(uv, uMistDrift, uRibbonHeight) * 0.62);
    float upperLight = 1.0 - smoothstep(0.0, 0.32, uv.y);
    float3 glass = float3(0.029, 0.044, 0.072) + uPanelShade * 0.13;
    glass = lerp(glass, uAirTint, mist * 0.54 + upperLight * 0.055);
    glass = lerp(glass, lerp(uAirTint, uPanelLight, saturate(upperLight * 0.64 + uEmphasis * 0.75)), rim * (0.25 + upperLight * 0.27 + uEmphasis * 0.36));
    float opacity = coverage * (0.73 + mist * 0.09) * uOpacity;
    return float4(glass * opacity, opacity);
}

technique UIFogPanel
{
    pass DrawPanel { PixelShader = compile ps_3_0 FogPanelPS(); }
}

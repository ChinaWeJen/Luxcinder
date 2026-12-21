sampler SpriteTexture : register(s0);
texture uSurfaceProfile;
sampler SurfaceProfile : register(s1) = sampler_state
{
    Texture = <uSurfaceProfile>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};
texture uWaterFlow;
sampler WaterFlow : register(s2) = sampler_state
{
    Texture = <uWaterFlow>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Wrap;
    AddressV = Wrap;
};
texture uFilteredBuilding;
sampler FilteredBuilding : register(s3) = sampler_state
{
    Texture = <uFilteredBuilding>;
    MinFilter = Linear;
    MagFilter = Linear;
    MipFilter = None;
    AddressU = Clamp;
    AddressV = Clamp;
};

float4x4 uBuildingTransform;
float4x4 uViewProjection;
float3 uMistColor;
float3 uWaterColor;
float uDaylight;
float2 uBuildingAppearance; // Distance haze and water contact.
float4 uSurface; // Flat Y, profile left edge, inverse profile width in world pixels, and maximum lift.
float3 uRipple; // Camera X and the sea's cross-swell and chop phases.
float4 uFlowScroll;
float2 uCaptureSize; // Negative width reverses the horizontal UV offset for mirrored sprites.
float2 uCaptureAxis;

struct BuildingVertex
{
    float4 position : POSITION0;
    float4 tint : COLOR0;
    float2 uv : TEXCOORD0;
};

struct BuildingPixel
{
    float4 position : POSITION0;
    float4 tint : COLOR0;
    float2 uv : TEXCOORD0;
    float2 world : TEXCOORD1;
};

BuildingPixel RefractBuilding(BuildingVertex input)
{
    BuildingPixel output;
    float4 world = mul(input.position, uBuildingTransform);
    float depth = max(0.0, world.y - uSurface.x);
    float worldX = world.x + uRipple.x;
    float bend = smoothstep(4.0, 32.0, depth) * (1.0 - smoothstep(100.0, 225.0, depth));
    world.x += sin(worldX * 0.039 + depth * 0.094 - uRipple.y) * (1.35 * bend * uBuildingAppearance.y);
    output.position = mul(world, uViewProjection);
    output.world = world.xy;
    output.tint = input.tint;
    output.uv = input.uv;
    return output;
}

float3 ApplyDistanceHaze(float4 material, float worldY)
{
    // Sea mist is thicker near the surface. Let brighter material and lanterns retain more contrast.
    float height = smoothstep(-16.0, 144.0, uSurface.x - worldY);
    float luminance = dot(material.rgb, float3(0.2126, 0.7152, 0.0722));
    float detail = lerp(1.0, 0.56, smoothstep(0.16, 0.78, luminance));
    float haze = uBuildingAppearance.x * lerp(0.82, 0.30, height) * detail;
    return lerp(material.rgb, uMistColor * material.a, haze);
}

float4 BuildingMist(BuildingPixel input) : COLOR0
{
    float4 tile = tex2D(SpriteTexture, input.uv) * input.tint;
    tile.rgb = ApplyDistanceHaze(tile, input.world.y);
    if (uBuildingAppearance.y == 0.0)
        return tile;

    float profileX = (input.world.x - uSurface.y) * uSurface.z;
    float lift = tex2D(SurfaceProfile, float2(profileX, 0.5)).r * uSurface.w;
    float depth = input.world.y - uSurface.x + lift;
    if (depth <= 0.0)
        return tile;

    float wet = smoothstep(0.0, 8.0, depth);
    float extinction = 1.0 - exp2(-depth * 0.012);
    float3 submerged = tile.rgb * lerp(float3(0.62, 0.86, 0.92), float3(0.23, 0.56, 0.72), extinction);
    submerged = lerp(submerged, uWaterColor * tile.a, lerp(0.16, 0.53, extinction));
    tile.rgb = lerp(tile.rgb, submerged, wet);

    float worldX = input.world.x + uRipple.x;
    float ripples = sin(worldX * 0.085 + depth * 0.14 + uRipple.y) *
        sin(worldX * 0.041 - depth * 0.105 - uRipple.z);
    float glint = smoothstep(0.23, 0.9, ripples) * (1.0 - smoothstep(9.0, 75.0, depth)) * wet;
    float rim = (1.0 - smoothstep(1.0, 5.0, depth)) * smoothstep(0.0, 1.0, depth);
    tile.rgb += max(0.0, tile.a - tile.rgb) * float3(0.44, 0.78, 0.86) *
        (rim * 0.15 + glint * 0.11) * uDaylight;
    return tile;
}

BuildingPixel TransformCapture(BuildingVertex input)
{
    BuildingPixel output;
    float4 world = mul(input.position, uBuildingTransform);
    output.position = mul(world, uViewProjection);
    output.world = world.xy;
    output.tint = input.tint;
    output.uv = input.uv;
    return output;
}

float4 BuildingUnderwater(BuildingPixel input) : COLOR0
{
    float2 uv = input.uv;
    float2 world = input.world;
    float2 vertical = float2(-uCaptureAxis.y, uCaptureAxis.x);
    float3 profile = tex2D(SurfaceProfile, float2((world.x - uSurface.y) * uSurface.z, 0.5)).rgb;
    float depth = world.y - uSurface.x + profile.r * uSurface.w;

    [branch]
    if (depth <= 0.0 || profile.b >= 0.5)
    {
        float4 dry = tex2D(SpriteTexture, uv) * input.tint;
        dry.rgb = ApplyDistanceHaze(dry, world.y);
        return dry;
    }

    float wet = smoothstep(0.0, 4.5, depth);
    float slope = (profile.g - 128.0 / 255.0) * (255.0 / 127.0);
    // The repeating flow is anchored in the sea, so it slides over the hull as it rocks.
    float x = world.x + uRipple.x;
    float y = world.y - uSurface.x;
    float2 broadUV = float2(x + y * 0.32, y) / float2(282.0, 174.0) + uFlowScroll.xy;
    float2 detailUV = float2(x - y * 0.44, y) / float2(162.0, 116.0) + uFlowScroll.zw + 0.27;
    float broad = tex2D(WaterFlow, broadUV).a;
    float detail = tex2D(WaterFlow, detailUV).a;
    float crossFlow = tex2D(WaterFlow, broadUV + float2(0.083, 0.147)).a;
    float2 lens = float2((broad - crossFlow) * 4.6 - slope * 2.8, (detail - broad) * 2.7);
    lens *= wet * (0.48 + 0.52 * smoothstep(2.0, 21.0, depth)) * (1.0 - 0.50 * smoothstep(54.0, 215.0, depth));
    float axisLengthSquared = dot(uCaptureAxis, uCaptureAxis);
    float2 offset = float2(dot(lens, uCaptureAxis), dot(lens, vertical)) / (axisLengthSquared * uCaptureSize);
    float2 refractedUV = uv + offset;

    // Keep the point-sampled coverage at the refracted position while softening the interior color.
    float4 refracted = tex2D(SpriteTexture, refractedUV);
    float2 spread = (0.23 + 1.18 * smoothstep(10.0, 150.0, depth)) * float2(1.0, 0.58) / uCaptureSize;
    float4 filtered = tex2D(FilteredBuilding, refractedUV) * 0.64;
    filtered += (tex2D(FilteredBuilding, refractedUV - spread) + tex2D(FilteredBuilding, refractedUV + spread)) * 0.18;
    float3 filteredColor = filtered.rgb * (refracted.a / max(filtered.a, 1.0 / 255.0));
    refracted.rgb = lerp(refracted.rgb, filteredColor, refracted.a);
    refracted *= input.tint;
    refracted.rgb = ApplyDistanceHaze(refracted, world.y);

    float3 transmission = exp2(-depth * float3(0.023, 0.012, 0.007));
    float3 water = refracted.rgb * transmission + uWaterColor * refracted.a * (1.0 - transmission);
    float veil = 0.095 + 0.20 * smoothstep(8.0, 132.0, depth);
    water = lerp(water, uWaterColor * refracted.a, veil);

    // Intersect two advected light fields to get broken, moving caustic ridges.
    float pathA = tex2D(WaterFlow, broadUV * 1.71 + float2(detail * 0.12, 0.26)).a;
    float pathB = tex2D(WaterFlow, detailUV * 1.27 + float2(0.41, crossFlow * 0.17)).a;
    float ridge = 1.0 - smoothstep(0.017, 0.105, abs(pathA - pathB));
    float focused = ridge * smoothstep(0.16, 0.48, max(pathA, pathB));
    float caustic = focused * (0.40 + 0.60 * detail) * smoothstep(2.0, 12.0, depth) * exp2(-depth * 0.030);
    float rim = (1.0 - smoothstep(1.0, 6.5, depth)) * (0.23 + 0.77 * smoothstep(0.32, 0.69, broad));
    water += max(0.0, refracted.a - water) * float3(0.49, 0.83, 0.88) *
        (0.28 * caustic + 0.22 * rim) * uDaylight;
    return float4(lerp(refracted.rgb, water, wet), refracted.a);
}

technique Mist
{
    pass Mist
    {
        VertexShader = compile vs_3_0 RefractBuilding();
        PixelShader = compile ps_3_0 BuildingMist();
    }
}

technique Underwater
{
    pass Refraction
    {
        VertexShader = compile vs_3_0 TransformCapture();
        PixelShader = compile ps_3_0 BuildingUnderwater();
    }
}

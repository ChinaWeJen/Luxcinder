// LuxNoise.fxh — Luxcinder 通用噪声 / 分形杂色函数库（2026-12-20）
//
// 来源：
//   - The Book of Shaders ch.13 "Fractal Brownian Motion"（fBm / ridged / turbulence 结构）
//     https://thebookofshaders.com/13/
//   - Dave Hoskins "Hash without Sine"（无 sin 哈希，跨 GPU 稳定，不抖不条纹）
//   - 本仓库 WindowMist.fxh / MenuVersionMist.fx 的 value-noise 骨架
//
// 约定：
//   - 所有公开噪声函数输出 0..1（*Signed 输出 -1..1）；直接接 smoothstep / lerp，无需再 remap。
//   - 每层（octave）乘旋转矩阵，避免梯度噪声的横竖格子感。
//   - 需要四方连续贴图时不要用这里的函数，改用 ProceduralNoises.FractalNoise
//     （Assets/Textures/Procedural/Baked/FractalNoise.rawimg，512×512 无缝，RGB 三通道三种变体）。
//   - 用法：在 Assets/Shaders/*.fx 顶部 #include "LuxNoise.fxh"。

#ifndef LUXCINDER_NOISE_INCLUDED
#define LUXCINDER_NOISE_INCLUDED

// ---------------------------------------------------------------- 哈希

float LuxHash11(float n)
{
    n = frac(n * 0.1031);
    n *= n + 33.33;
    n *= n + n;
    return frac(n);
}

float LuxHash21(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * 0.1031);
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.x + p3.y) * p3.z);
}

float2 LuxHash22(float2 p)
{
    float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
    p3 += dot(p3, p3.yzx + 33.33);
    return frac((p3.xx + p3.yz) * p3.zy);
}

// ---------------------------------------------------------------- 基础噪声

// 平滑 value 噪声，输出 0..1（最便宜，适合大量采样 / ps_2_0）
float LuxValueNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    float2 u = f * f * (3.0 - 2.0 * f);
    float a = LuxHash21(i);
    float b = LuxHash21(i + float2(1.0, 0.0));
    float c = LuxHash21(i + float2(0.0, 1.0));
    float d = LuxHash21(i + float2(1.0, 1.0));
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float2 LuxGradient(float2 cell)
{
    float angle = LuxHash21(cell) * 6.28318530718;
    return float2(cos(angle), sin(angle));
}

// 梯度噪声（Perlin），输出 -1..1
float LuxGradientNoiseSigned(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    // quintic fade：一阶二阶导在格点处都为 0，放大后不出菱形折痕
    float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);

    float n00 = dot(LuxGradient(i), f);
    float n10 = dot(LuxGradient(i + float2(1.0, 0.0)), f - float2(1.0, 0.0));
    float n01 = dot(LuxGradient(i + float2(0.0, 1.0)), f - float2(0.0, 1.0));
    float n11 = dot(LuxGradient(i + float2(1.0, 1.0)), f - float2(1.0, 1.0));

    float nx0 = lerp(n00, n10, u.x);
    float nx1 = lerp(n01, n11, u.x);
    return clamp(lerp(nx0, nx1, u.y) * 1.41421356, -1.0, 1.0);
}

// 梯度噪声，输出 0..1
float LuxGradientNoise(float2 p)
{
    return LuxGradientNoiseSigned(p) * 0.5 + 0.5;
}

// ---------------------------------------------------------------- 分形叠加

float2 LuxRotateOctave(float2 p)
{
    return float2(p.x * 0.8 - p.y * 0.6, p.x * 0.6 + p.y * 0.8);
}

// 标准 fBm（梯度噪声，gain 0.5 / lacunarity 2.0），输出 0..1
float LuxFbm(float2 p, int octaves)
{
    float sum = 0.0;
    float amp = 1.0;
    float norm = 0.0;
    for (int i = 0; i < octaves; i++)
    {
        sum += LuxGradientNoise(p) * amp;
        norm += amp;
        amp *= 0.5;
        p = LuxRotateOctave(p) * 2.0;
    }
    return sum / max(norm, 1e-4);
}

// 自定义 gain / lacunarity 的 fBm，输出 0..1
float LuxFbmEx(float2 p, int octaves, float gain, float lacunarity)
{
    float sum = 0.0;
    float amp = 1.0;
    float norm = 0.0;
    for (int i = 0; i < octaves; i++)
    {
        sum += LuxGradientNoise(p) * amp;
        norm += amp;
        amp *= gain;
        p = LuxRotateOctave(p) * lacunarity;
    }
    return sum / max(norm, 1e-4);
}

// 脊状 fBm（(1 - |n|)^2）：山脊、裂纹、闪电、血管，输出 0..1
float LuxRidgedFbm(float2 p, int octaves)
{
    float sum = 0.0;
    float amp = 1.0;
    float norm = 0.0;
    for (int i = 0; i < octaves; i++)
    {
        float n = 1.0 - abs(LuxGradientNoiseSigned(p));
        n *= n;
        sum += n * amp;
        norm += amp;
        amp *= 0.5;
        p = LuxRotateOctave(p) * 2.0;
    }
    return clamp(sum / max(norm, 1e-4), 0.0, 1.0);
}

// 湍流 fBm（|n|）：烟云、火舌、水渍，输出 0..1
float LuxTurbulence(float2 p, int octaves)
{
    float sum = 0.0;
    float amp = 1.0;
    float norm = 0.0;
    for (int i = 0; i < octaves; i++)
    {
        sum += abs(LuxGradientNoiseSigned(p)) * amp;
        norm += amp;
        amp *= 0.5;
        p = LuxRotateOctave(p) * 2.0;
    }
    return clamp(sum / max(norm, 1e-4), 0.0, 1.0);
}

// 域扭曲 fBm：先用两层粗 fBm 推挤采样坐标，再叠 fBm（云雾/流体/大理石纹），输出 0..1
// warpStrength 典型 0.5..3.0
float LuxWarpedFbm(float2 p, int octaves, float warpStrength)
{
    float2 warp;
    warp.x = LuxFbm(p + float2(1.7, 9.2), 3);
    warp.y = LuxFbm(p + float2(8.3, 2.8), 3);
    return LuxFbm(p + (warp - 0.5) * warpStrength, octaves);
}

#endif

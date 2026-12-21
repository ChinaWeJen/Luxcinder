# 通用分形杂色（Fractal Noise）

2026-12-20 落地。以后做烟、火、水、云、裂纹、扭曲、溶解等效果，先从这里取，不要再各写一份 hash / fBm。

## 来源

- [The Book of Shaders ch.13 — Fractal Brownian Motion](https://thebookofshaders.com/13/)：fBm / turbulence / ridged / domain warping 的标准叠加公式（amplitude × gain、frequency × lacunarity）。
- [Dave Hoskins — Hash without Sine](https://www.shadertoy.com/view/4djSRW)：无三角函数哈希，跨 GPU 数值稳定，不会出现 sin 哈希的条纹与平台差异。
- 仓库内先例：`Assets/Shaders/WindowMist.fxh`、`MenuVersionMist.fx` 的 value-noise 骨架；`InfernumMode` 的 fBm 旋转矩阵（每层旋转抖动，消除格子感）。
- 2026-12-20 更新：烘焙贴图改用 Downloads/fractal-noise.zip 里的 **FractalNoiseEngine**（AE 分形杂色同参数的 3D Perlin + fBm + `SampleTileable` 无缝采样），源码已拷入 `Tools/FractalNoiseEngine/Noise.cs`，由 `Tools/ProceduralNoiseBaker/ProceduralNoiseBaker.csproj` 引用。

## 我们改了什么、为什么

- 把散落在各 `.fx` 里的私有 `Hash` / `Noise` / `fbm` 收拢成一份共享库 `Assets/Shaders/LuxNoise.fxh`；统一输出 0..1，直接接 `smoothstep/lerp`。
- 梯度噪声的每层都乘 2D 旋转矩阵再乘频率，去掉 Perlin 的横竖格子感；渐变用 quintic fade 避免放大折痕。
- 烘焙版用 FractalNoiseEngine 的 `SampleTileable` 做四方连续（Scale=128 整除 512 保证整数周期），RGB 三通道分别打包 TurbulentSmooth fBm（Contrast 200）/ Ridged（Contrast 130, Brightness -18）/ TurbulentSharp（Contrast 180, Brightness 48），独立种子；一张贴图顶三种噪声，A 固定 255 避免直通/预乘踩坑。

## 两套用法

| 场景 | 用哪个 |
|---|---|
| 贴图采样（性能好、无缝平铺、适合大面积流动） | `ProceduralNoises.FractalNoise`（`Assets/Textures/Procedural/Baked/FractalNoise.rawimg`，512×512 rawimg） |
| 任意坐标/连续空间（顶点世界坐标、屏幕空间、域扭曲嵌套） | `#include "LuxNoise.fxh"` 里的函数 |

### 1. 贴图版 `ProceduralNoises.FractalNoise`

| 通道 | 内容 | 典型用途 |
|---|---|---|
| R | TurbulentSmooth fBm（3D Perlin，6 层，Scale 128，Contrast 200） | 云、烟、雾、溶解阈值 |
| G | Ridged（`(1 - |n|)^2`，Contrast 130 / Brightness -18） | 裂纹、血管、闪电、山脊 |
| B | TurbulentSharp / billow（`|n|`，Contrast 180 / Brightness 48） | 火舌、水渍、翻滚烟团 |
| A | 恒 255 | — |

- 512×512，四方连续（上下/左右接缝差 ≈ 相邻列差，可放心 `SamplerState.LinearWrap` 平铺）。
- shader 里读 `.r` / `.g` / `.b`（RGB 有灰度、A=255；不要读 `.a`）。
- 另导出同名预览/自定义噪声候选 PNG：`C:\Users\Owner\Downloads\FractalNoise_512.png`。
- 演化图集：`Tools/ProceduralNoiseBaker` 支持可选第二个输出目录，会额外写出 `FractalNoiseAtlas.rawimg`（4096×512，8 帧 × 512²，`Evolution = 256*f/8`，0→256 无缝循环）。已烘到 `LuxSR/Assets/Textures/Noise/FractalNoiseAtlas.rawimg` 供竖极光演化使用；重跑命令追加第二个参数 `"../LuxSR/Assets/Textures/Noise"`。
- 烘焙入口：`Tools/ProceduralNoiseBaker/Program.cs::CreateFractalNoise`（FractalNoiseEngine），重跑命令：
  ```
  dotnet run --project Tools/ProceduralNoiseBaker -c Release "-p:TmlInstall=<tModLoader 目录>" -- Assets/Textures/Procedural/Baked
  ```

### 2. 函数库版 `Assets/Shaders/LuxNoise.fxh`

```hlsl
#include "LuxNoise.fxh"
// float n = LuxFbm(uv * 6.0, 5);              // 0..1 标准 fBm
// float r = LuxRidgedFbm(uv * 4.0, 4);        // 0..1 脊状
// float t = LuxTurbulence(uv * 3.0, 4);       // 0..1 湍流
// float w = LuxWarpedFbm(uv * 2.0, 5, 1.5);   // 0..1 域扭曲 fBm
// float e = LuxFbmEx(uv * 6.0, 4, 0.5, 2.0);  // 自定义 gain / lacunarity
```

另有基础函数：`LuxHash11 / LuxHash21 / LuxHash22`、`LuxValueNoise`（最便宜）、`LuxGradientNoise`（0..1）、`LuxGradientNoiseSigned`（-1..1）。

- 变量 octaves 的循环在 **ps_3_0** 下编译通过（已用 fxc 验证）；ps_2_0 指令数会爆（64 槽上限），用本库请把 pass 编译到 `ps_3_0`。
- 本库是程序化坐标噪声，**不保证四方连续**；需要平铺请采样 `FractalNoise` 贴图。
- 已接入：`AlloySlashTrail.fx`（合金撕裂者：R 熔流、G 合金冷纹/拉丝、B 火舌/火花）；`NightmareContractSlashTrail.fx` / `BloodthirstySlashTrail.fx` 自 2026-12-21 起改为 AE 分层烘焙动态 shader（`Assets/Textures/Trails/*.png`，脚本 `Tools/Art/GenerateSlashTrailBakedMaps.ps1`；数据只放 RGB、alpha 恒 255，贴图通道说明见 VFX_LIBRARY），`ProceduralNoises.FractalNoise` 只留作轻微脉动（读 R/G，不再承担主体形状）。

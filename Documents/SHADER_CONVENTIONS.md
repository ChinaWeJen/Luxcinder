# Shader 约定（2026-12-13 起：跟北巷子的做法）

> 起因：北巷子主菜单那次更新（`f6e195b`）用 **AE 出素材 + 烘焙流场/噪声 + 分层 art map**
> 做的动态着色器，观感明显比我们现写的程序化版本"实"。
> 从这里开始，**新写的特效 shader 默认按这套做法**；老 shader 改到哪条就顺手对齐。
>
> 对照分析（谁强在哪、逐条代码）见 LuxSR 仓库：`LuxSR/Documents/SHADER-STYLE.md`。
> 本篇是**执行约定**，不是分析报告。

---

## 一、素材来源：AE 烘焙优先

| 要做的效果 | 别这样 | 这样做 |
|---|---|---|
| 流动（河、雾、裂纹、雨痕） | `sin(uv * k + t)` 硬滚 | AE 里画路径 → 烘焙 **flow map**（RG 打包 16-bit 旅行时间） |
| 噪声/光斑/眼窝 | 运行时程序化生成 | AE/工具生成 → `Assets/Textures/Procedural/Baked/*.rawimg` |
| 形状（珊瑚、波纹、宝石） | 单张噪声凑 | 分 `xxxBed` / `xxxStrokes` / `xxxMask` 三件套 |

参考实现：`Assets/Shaders/MenuWallpaperMotion.fx`（RiverCoordinates1-3 / RiverWeights /
RiverStrokes / Fissure / Stars / CoralBed/CoralBranches/CoralMask / Ripple*）。
`Assets/Register/ProceduralNoises.cs` 已改成读 `Textures/Procedural/Baked/`，不要又写回程序化生成。
- 通用分形杂色：贴图 `ProceduralNoises.FractalNoise`（R=fBm / G=ridged / B=turbulence，无缝平铺）+ 函数库 `Assets/Shaders/LuxNoise.fxh`，说明见 [NoiseLibrary.md](NoiseLibrary.md)。

## 二、亮度：屏幕式合成，禁止裸 Additive 削顶

```hlsl
scene += (1 - scene) * light;     // 以"剩余空间"为权重，永远不超 1
scene *= 1 - mask.r * 0.30;       // 吸收也走乘法，保住饱和度
```

裸 `add` 在高光处会削平成白——这正是我们反复出现的「发白 / 没颜色」。
新 shader 里凡是要"加光"的地方，一律用上面的写法。

## 三、区域门控：每个元素先算自己的矩形

```hlsl
float2 fissureUv = (artPixel - float2(285, 199)) / float2(180, 163);
[branch]
if (Inside(fissureUv)) { /* 只在这块区域算 */ }
```

全屏 pass 里逐元素换算到自己的 rect，不在范围内直接跳过。
参考：`MenuWallpaperMotion.fx` 的 MountainPS / RuinsPS。
注意：`ps_2_0` 没有真分支，写了会被展开成两路；确认 profile 或改 `[flatten]`。

## 四、alpha：预乘输出

```hlsl
return float4(color * alpha, alpha);
```

UI 雾（`UIFog.fx`）就是这么写的；Additive 批里也能避免 `rgb × alpha × alpha` 被压暗两次。

## 五、文件组织：共享 `.fxh` + 单文件多 technique

- 噪声/公共函数放 `.fxh`：`WindowMist.fxh` 被 `MenuWindowFrost.fx`、`UIFog.fx`、`UIFogPanel.fx` 共用；
- 同一套效果的不同阶段放一个 `.fx` 的多 technique：
  `Mountain / Ruins`、`GlassFog / FrontVeil`、`UIFog / UIFogScrollbar`。
- 我们这边 Bloom 拆成 6 个 `.fx`、sampler 声明重复，属于待合并对象。

## 六、坐标：参考分辨率 + 元素偏移

```hlsl
static const float2 ReferenceSize = float2(960, 540);
float2 artPixel = uv * ReferenceSize;
float2 uvElement = (artPixel - float2(285, 199)) / float2(180, 163);
```

美术在 AE 里按 960×540 摆位，shader 里减去元素左上角像素偏移即可精确对位；
不要用「屏幕 UV × 猜出来的常量」。

---

## 构建流程（我们的）

1. 新 shader：`Assets/Shaders/<Name>.fx` + `<Name>.fxbuild.json`（内容 `{"NoPreshaders": true}`）；
2. **新文件没有旧 xnb 当模板**：先 `Copy-Item` 一个同目录已有 `.xnb` 改成新名字，再跑
   ```
   powershell -File Tools/fxc/rebuild-xnb.ps1 -FxPath "<fx 绝对路径>" -WorkDir "<仓库根>"
   ```
   脚本会从模板取固定头、重算 `@6-9`（总长）与 `@164-165`（字节码长 +16）、拼回新字节码；
3. 注册到 `Assets/Register/Shader.cs`（`try/catch` + `Warn` 回退，`Unload` 里置 null）；
4. 参数契约优先复用 `Common/Graphics/Vfx/VfxMaterials.cs` 的既有 binding
   （`sprite-field`：`MatrixTransform / uTime / uProgress / uSpriteSize / uColorMain / uColorSecondary`），
   避免每个特效各写一套 setter。

## 别照抄的地方

- 他的常量（`0.42 / 0.132 / 3.8 * sway` 等）是在 AE 里量出来的，换构图/换分辨率要重测；
- 他是 `ps_3_0` 真分支；我们部分 pass 仍是 `ps_2_0`；
- `.fxbuild.json` 只是构建标记，xnb 仍要按上面流程生成（tML 不会自动编 `.fx`）。

## 相关

- `LuxSR/Documents/SHADER-STYLE.md`：逐条对照 + 落地优先级；
- `Documents/known_issues.md` bug4：噩梦契约 / 嗜血之刃 伪 3D 刀柄盖手，修复方案第 1 条就是本篇的「分层 + 遮罩」；
- `Assets/Shaders/BloodImpact.fx`：2026-12-13 按本篇写的第一个 shader（贴地椭圆、角度噪声断续）；同日二次改为「一个 effect 两个 pass」的起跳/落地方向性双生。注意它是**故意反例**：血泊要压暗地面，所以那一个效果走 `NonPremultiplied` + `float4(rgb, alpha)`，其余特效仍守预乘 alpha。
- `Assets/Shaders/MainMenuLuxSRHypercube.fx` + `Content/Menu/LuxSRBadge/Hypercube*.png`：2026-12-20 主菜单“LuxSR已启用”标识图标。来源：无外部先例，沿本篇第一节 AE 分层烘焙做法，由 `Tools/Art/GenerateLuxSRBadgeBakedMaps.ps1` 离线烘焙 120 帧（20s 循环，12×10 格 64px）四张 768×640 atlas（Bed/Strokes/Flow/Glow）；改了什么：RG16 行程时间流光 + 屏幕式合成 + 主题色 `uAccent/uHighlight/uDeep` + 预乘 alpha，PS-only technique 由 SpriteBatch 自带 VS 负责定位；为什么：避免 CPU 逐边绘制、让图标有沿棱能量流动和呼吸感，缺失时回退旧 CPU 4D 线框。宿主 `Content/Menu/MainMenuLuxSRBadge.cs`，位置/可见性/配色仍跟随 Lux 主题。
- `Assets/Shaders/NightmareContractSlashTrail.fx` / `BloodthirstySlashTrail.fx` + `Assets/Textures/Trails/*.png`：2026-12-21 两条近战拖尾从运行时程序化噪声改为 AE 分层烘焙动态 shader。来源：无外部先例，沿本篇第一节 + `FrostThunderPillar.fx` 的 Bed/Strokes/Mask/Flow/Glow 分层 + RG16 flow + 屏幕式合成 + 预乘 alpha 做法，由 `Tools/Art/GenerateSlashTrailBakedMaps.ps1` 离线烘焙 8 帧（4×2 atlas，256×128/格）五张图（Bed/Strokes/Mask/Flow/Glow；数据只放 RGB，alpha 恒 255，见下方第 4 条坑）；改了什么：8 帧平滑循环 + 双段 flow 能量脉冲 + `uHaloPass` 外层光晕，宿主改走 `Common/Graphics/AeSlashTrailRenderer.cs` 的 `AlphaBlend` 裸图元（拖尾桥 `LuxTrailBatch` 固定 Additive，无法做预乘合成），`SlashTrailArtMaps` 负责绑定；为什么：让梦魇契约（深渊裂隙）与嗜血刃（沸腾血月）的拖尾有稳定的分层手绘细节、持续流动感与不削顶的饱和配色，缺失时仍回退 `BloodSlashTrail.fx` + `LuxPrimitiveTrail`。**数据贴图坑**：FNA/tML 载入 PNG 会按 alpha 预乘 RGB，若把遮罩放 alpha（初版做法）会把 RGB 通道整片乘没，表现为拖尾只剩纯色底——凡给 shader 当数据用的 PNG 一律 `A=255`，遮罩单独放 Mask 图的 RGB。另外顺手修了两处拖尾宽度函数把 XNA `MathHelper.SmoothStep(value1,value2,amount)` 当 GLSL `smoothstep(edge0,edge1,x)` 用的问题（`HeadEase(edge,completion)` 改走 0→1 插值），拖尾恢复设计宽度（之前被压到 ~40%）。

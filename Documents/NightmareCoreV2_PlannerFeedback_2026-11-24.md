# 梦魇核心 V2 · 策划反馈（2026-11-24）

> 来源：DxP 转述策划反馈，共 10 条。**先记录，逐条解决**；每条都标「现状 / 涉及文件 / 待确认」。
> 处理顺序按 DxP 指定「一个个来」，不要一次改多条。

## 1. 花太小，而且位置过于靠内，应当在场地边缘

- 现状：花贴图本身只有 33×27 / 16×13 / 31×25 px，`NPC.scale` 一直是 1；`RottenLair` 的花位解析原先要求「朝内空位 ≥8 格」，会跳过最外层墙面、落到房间内侧的岩台/枝条上。
- 本次改动（**已改，待验收**）：
  - `NightmareFlower.FlowerScale = 3f`：`NPC.scale`、碰撞箱宽高都按 3× 放大（墙面安装时仍横竖互换）。
  - `RottenLair.MinOpenClearance`：8 → **3**，兜底 2；从建筑黑框边界往里扫到的**第一处**可生长面就是花位，不再往房间内部退。
- 涉及：`LinkedEntities/NightmareFlower.cs`、`LinkedEntities/RottenLair/RottenLair.cs`
- 待确认：3× 是否够大；若仍偏小直接调 `FlowerScale`。

## 2. 花丛没有因「未攻击花」而蔓延、缩小活动范围

- 原状：上下两条水平带**同时存在**；厚度只按花血占比算（满血 12 格），不随时间蔓延。
- 本次改动（**已改，待验收**）：
  - **分阶段单侧生成**：一阶段只生成**上半**水平带，二阶段只生成**下半**水平带（另一侧完全不生成）。
  - **随时间蔓延**：`NightmareFlowerbedSystem` 维护 `_bedGrowth`（0→1），用时 **90 秒** 从最小厚度长到「场地高度 × 50%」≈ 半屏。
  - **攻击花 = 抑制蔓延**：厚度 = `Lerp(4 格, 场地高×0.5, growth × 该半场花血占比)`；花血掉一半，带立刻薄一半；该半场花全灭 → 回到 4 格细带，且蔓延计时**暂停**（花复活后从原进度继续）。
  - 左右竖直带保持常驻（设计里的入口侧/对侧，未改）。
- 涉及：`NightmaresNucleus.Flowerbed.cs`、`Systems/NightmareFlowerbedSystem.cs`
- 可调旋钮：`FlowerbedMaxThicknessRatio = 0.5f`（最大厚度 = 半屏）、`BedGrowDurationTicks = 90 秒`、`FlowerbedMinThicknessTiles = 4`。
- 待确认：90 秒长满是否合适；需不需要「清完花就回缩」而不是只停住。

## 3. 手的环绕轨道太近，起不到保护核心的作用

- 现状：`DazedGrasp` 两只绕核心 **320px**（20 格）半径，比 474px 高的本体还小，基本贴在核心身上。
- 本次改动（**已改，待验收**）：`OrbitRadius` 320 → **640f**（40 格）。
  - 上限依据：本体锚点离场地底约 45 格（720px），椭圆转到竖直时 640 仍留 5 格余量。
  - 一阶段螺旋外扩上限 560，二阶段 640，过渡上是「继续往外」而不是突然缩回。
- 涉及：`LinkedEntities/DazedGrasp/DazedGrasp.cs`
- 待确认：640 是否够"屏障感"；若还嫌近，上限在 700 左右（再大椭圆竖直时会顶地板）。

## 4. 一阶段缺少「以手作为攻击手段」的技能

- 策划定案（2026-11-24 补充）：一阶段召唤 **2 只恍惚之握**，沿**斐波那契数列**半径**螺旋向外扩散**；
  **环绕（小行星环）是二阶段（永夜之梦）专属**。
- 已改（**待验收**）：
  - 一阶段攻击池本来就有 `GraspSpiral`（`SweepLaser` / `GraspSpiral`），本轮修的是行为：
  - `SpiralMaxRadius` 560 → **2400**（仅安全上限），新增 `SpiralDespawnRadius = 1500f`；
  - 螺旋到 1500px 自动离场（头 `deactivate`，体节/尾跟随），不再停在外圈假装环绕；
  - 二阶段保持 640 伪 3D 环绕 + 每 4s 补满 2 只。
- 涉及：`NightmaresNucleus.AttackDirector.cs`、`LinkedEntities/DazedGrasp/DazedGrasp.cs`
- 待确认：螺旋每 16f 一档是否太快（约 3 秒飞出），要不要放慢到 24f/档。

## 5. 120° 扫射没有攻击预警

- 原状：`SweepLaser`（120° 扫射）直接出光束，没有预警。
- 本次改动（**已改，待验收**）：
  - 正式光束生成前先进行 **45f** 长条粒子蓄力（`SweepChargeTelegraph` + `SweepCharge.fx`，旧版做法恢复）；
  - 蓄力结束才生成本体全功率 120° 扫射；
  - （曾短暂改成“假激光预览”，按 DxP 要求**已回滚**；二阶段的 360° 预览不受影响。）
  - `SweepLaser` 的时间轴改为「45f 蓄力 → 110f 扫射 → 30f 花针延迟 → 收尾」。
- 涉及：`NightmaresNucleus.SweepLaser.cs`、`Content/Projectiles/Bosses/NightmaresNucleusProjectiles/SweepChargeTelegraph.cs`、`Assets/Shaders/SweepCharge.fx/.xnb`、`Assets/Register/Shader.cs`
- 可调旋钮：`SweepChargeTelegraph.TelegraphTicks`（45f）、`SweepDurationTicks`（110f）。
- 待确认：45f 蓄力是否够/太长；粒子密度与颜色是否需要更“水晶”一点。

## 6. 花的十字型射弹不是从花中发射

- 原状：十字弹幕生成点不对；另外日志显示 `fixed slots resolved 6/8`，2 朵花走了**场地中央的孢子兜底**。
- 已改（**待验收**）：
  - 花位解析重写为**从场地中心往外扫**（第一面实心墙 = 房间内壁），限制离黑框 ≤24 格；解析失败也**强制钉在黑框边**，不再回中央；
  - 十字 → **米字**：8 发，每 45°；方向在激光扫到花的那一刻锁定；
  - 新增 `FlowerNeedleTelegraph`：**0.5s（30f）** 8 条紫色射线预警，方向与弹幕一致；
    - 线条走 **`LaserBeam.fx`（`LuxPrimitiveTrail`）**：软边、流动噪声、两端收尖（不再用 MagicPixel 硬矩形）；
    - shader 缺失时才回退到旧的 MagicPixel 画法。
  - `NightmareNeedle`：`tileCollide = false`（穿物块），速度 **30 px/t**，带 **7 段自绘紫色残影**（逐级变淡/缩小，不额外开批次）；
  - 激光扫过花：回复 **20% 最大生命**（1 血封印会解除）。
- 涉及：`RottenLair.cs`、`NightmaresNucleus.SweepLaser.cs`、`NightmareNeedle.cs`、`FlowerNeedleTelegraph.cs`、`NightmareFlower.cs`
- 待确认：米字方向是否要对齐花瓣（现在对齐玩家方向）；30px/t 是否合适。

## 7. 二阶段散射弹的弹速应从慢到快加速

- 现状：二阶段攻击池里的 `MandalaFlower`（花引导弹 → 曼陀罗扇形弹）初速恒定。
- 已改（**待验收**）：
  - `MandalaSeed.Burst` 出膛速度 18 → **5 px/t**（先慢）；
  - `MandalaArc` 每帧前向加速 **+0.55 px/t²**，封顶 **26 px/t**（约 0.6 秒加到满速），横向弧线保留。
- 另外：旧攻击池里的 `DecayedProjectile2` 本来就有 1.2→1.8 的轻微加速；如果策划指的不是曼陀罗而是腐星散射，再单独加强那条。
- 涉及：`MandalaSeed.cs`、`MandalaArc.cs`
- 待确认：初速 5 / 封顶 26 / 0.6 秒是否合适。

## 8. 二阶段激光：360° 预警（重色/淡色扇区）+ 四角虚影按序 45° 扫射

- 策划定案（2026-11-24 最终版）：
  - 预警：从**正上方**顺时针 360°，每 90° 象限前 45° 重色（会打），后 45° 淡色（安全区）；
  - 预警完成后 4 只虚影飞到四个角落；
  - 攻击顺序：**左下 → 左上 → 右上 → 右下**；
  - 每个角扫一个 45° 扇区（游戏角度，0=右、+90=下）：
    - 左下：**-90° → -45°**（安全区 -45° → 0°）
    - 左上：**0° → 45°**（安全区 45° → 90°）
    - 右上：**90° → 135°**（安全区 135° → 180°）
    - 右下：**180° → 225°**（安全区 225° → 270°）
- 实现：
  - 预警 90f（`EclipseWarningTicks`）：360° 预警激光本身**保持重色宽度/亮度**；重色/淡色/扫过区域改由**象限扇面 shader**（`WarningSector.fx`）绘制：只画当前象限已扫过的部分，前 45° 品红（攻击区）、后 45° 冷蓝（安全区），45° 处有亮分界线，进入下一象限自动清掉上一象限；
  - 攻击步骤：每步**一条** 90° 光束（前 45° 真伤，后 45° 无伤、alpha 0.8 的安全尾巴），每步 80f + 60f 间隔；
  - 虚影在预警期间飞到四个角落（`EclipseCornerAnchor = -3`），结束后收回本体；
  - 光束起点用角落 + `BindOriginVeil` 遮罩。
- 涉及：`NightmaresNucleus.EclipseLaser.cs`、`NightmareLaserBeam.cs`、`NightmarePhantom.cs`

## 9. 二阶段全屏轰炸：范围太小、没有预警

- 现状：`ShadowBombardment` 落点分散；预警只有 **20f**，几乎看不清；范围 48px 半径。
- 已做（**2026-11-24 待验收**）：
  - `ShadowBombardStrike.TelegraphTicks` 20 → **60f**（1 秒）；
  - `ShadowBombardRoundIntervalTicks` 46 → **86**（= 预警 60 + 尾焰 26），三轮预警不再互相叠；
  - **覆盖面积 ×4 ⇒ 半径 ×2**：`RadiusPx` 48 → **96f**（约 6 格半径 / 12 格直径）。
- **还没做**：
  - "屏幕上逐渐变明显的圆圈"——当前是每个落点自己的收缩环/刻度，是否是"整屏大圈"需要再确认。
- 涉及：`NightmaresNucleus.ShadowBombardment.cs`、`ShadowBombardStrike.cs`
- 待确认：落点间距 `ShadowBombardMinSpacingTiles = 5.5`（88px）现在小于直径 192px，圈会重叠；要不要把间距拉大到 10~12 格。

## 10. 「虚影」的定义（已确认）

- 策划原意：**像老梦魇核心那样在 boss 旁边抖动的虚影**。
- DxP 确认：现在的虚影表现是对的；补充要求：**常驻时无规律抖动（环绕保持）**、**眼睛 alpha 与身体一致**、
  **不同部位用近似紫分层叠加**，抖动时形成随机混色。
- 已改（**2026-11-24 待验收**）：
  - 常驻（环绕/散开）改为**随机目标 + 平滑追踪 + 高频扰动**的无规律抖动；
  - **抖动速度随本体血量降低而加快**：换目标间隔 6~11f → 2~4f、跟随 0.30 → 0.58、幅度 5 → 9px、高频 31 → 62Hz；
  - **四只虚影对应 CMYK 四色**：青 / 品红 / 黄 / 黑（K 用近黑深紫，纯黑加法不可见，靠眼睛与亮边保持可见）；
  - **本体放大 50%**（`NPC.scale = 1.5`，伤害圈同步），**4 只虚影叠在本体上、同尺寸**（`BodyScale = 1.5`，环绕半径 0）；
  - 四色叠加保留混色；守角哨兵仍用较小尺寸（`GuardBodyScale = 0.55`）；
  - **接触伤害** 20/30/40（经典/专家/大师），命中箱同步本体尺寸；**散开期间（ScatterTicksLeft > 0）伤害归零、`CanHitPlayer` 返回 false**。
  - 身体仍为 **3 层同色系**叠加（权重 0.50/0.28/0.22），眼睛三层用同色系并统一 `bodyAlpha`；
  - 守角哨兵保持轻微规律抖动。
- 涉及：`LinkedEntities/NightmarePhantom.cs`

---

## 附：Bug 修复记录

### 2026-11-24 · 虚影被自己的接力激光打

- 症状：玩家没攻击，虚影在守角发射激光时突然掉大血（伤害数字大），本体 HP 也被扣。
- 根因：`NightmarePhantom.CanBeHitByProjectile` 直接返回 `IsHitWindowOpen`（非 null 的 true/false）。
  tML `CombinedHooks.CanHitNPCWithProj` 会把非 null 值当成"允许命中"，进而**跳过原版 hostile/friendly 过滤**；
  接力激光 `NightmareLaserBeam` 是 `hostile = true`，起点就在守角虚影身上 → 每帧命中。
- 修复：
  - `CanBeHitByProjectile` 只放行"玩家来源的友好弹幕"（`friendly && !hostile && !npcProj`），其余返回 false；
    命中窗口开着时返回 null 交回原版判定。
  - `ApplyPhantomDamage` 增加 `boss.dontTakeDamage` 保护（接力隐没期间虚影不再帮本体扣血）。
- 涉及：`LinkedEntities/NightmarePhantom.cs`

---

## 当前构建状态（2026-11-24）

- 已完成并 stage（均 `dotnet build -t:Compile` 0 error）：
  - 第 1 条：花 3× 放大 + **从场地中心往外扫**的贴边花位（不再有 6/8 兜底）
  - 第 2 条：分阶段单侧花丛 + 90 秒蔓延到半屏 + 花血抑制
  - 第 3 条：手轨道 320 → 640
  - 第 4 条：一阶段握螺旋到 1500px 离场（环绕只留二阶段）
  - 第 5 条：120° 扫射 45f 长条粒子蓄力（`SweepCharge.fx`）
  - 第 6 条：花位修正 + 米字弹幕 + 0.5s 紫线预警 + 穿物块 + 30px/t + 激光扫过回 20% 血
  - 第 9 条（部分）：轰炸预警 20f → 60f，轮间隔 86
  - 第 10 条：虚影补眼睛
  - 附：虚影被自己激光打的 bug 修复
- **未完成**：第 7 条（散射弹慢→快加速曲线）、第 8 条（二阶段激光预警/45°）、第 9 条的 400% 范围与整屏圆圈。
- **待确认**：
  - 第 2 条：清完花后是“停住”还是“回缩”；
  - 第 7 条：具体哪支弹幕是“二阶段散射弹”；
  - 第 8 条：指四角接力还是别的激光；360° 假预警的定义；
  - 第 9 条：400% 按半径还是面积；
  - 2-2 反向接力是否也按玩家侧筛成两角（现在是筛了）。
- **安装状态**：最新包 stage 于 20:10:55；游戏仍在运行，含新弹幕类型（`FlowerNeedleTelegraph` / `SweepChargeTelegraph`），需要退出游戏后 `-InstallStaged` 再启动（F8 不一定能注册新类型）。

## 2026-12-16 花丛烟雾

- 来源：主菜单版本字烟雾 `Assets/Shaders/MenuVersionMist.fx` 的 `Fog()`（coarse/detail 云团 + veil 断层 + plume/curl/ribbon 权重，暗烟尘 + 亮烟 + 细丝）；纹理换成主菜单同款软云噪声 `Assets/Textures/SoftNoise.png`（RGB 灰度，读 `.r`）。
- 改动：`Assets/Shaders/FlowerbedFlameTrail.fx` 的 PS 从「同心环/螺旋/血管」改成上述烟雾三层结构；`NightmareFlowerbedSystem.DrawFlamesAt` 的 `pattern` 从 `ProceduralNoises.EldritchNoise` 换成 `LuxNoiseTextures.Soft`；xnb 已重建。
- 为什么：DxP 要求花丛场不再像精神污染花纹，改参考主菜单烟雾的观感；保留 primitive 契约（`uWorldViewProjection/uTime/uNoise(s1)/Technique1`、顶点色 alpha 渐变与 Additive 预乘输出）。
- 2026-12-16 后续（第二轮）：① 烟雾改在 `On_FilterManager.EndCapture` 返回后绘制（`NightmareFlowerbedSystem.EndCaptureHook` → `DrawFlamesCore(insideWorldBatch:false)`，`VfxDeviceState(targets:true)`），宿主弹幕 `FlowerbedFlameHost.PreDraw` 仅在引擎没跑 EndCapture 时兜底——因为 LuxSR `SunCorona.fx` 的体积光遮挡 `occludeMask` 用的是场景捕获亮度（`SceneLuma`），烟雾进场景会把暗处照亮、把体积光阴影擦掉；② 密度阈值再压（veil 0.02~0.62、plume 0.04~0.66、core 0.10~0.70），底层填充 `fill = 0.40 * body`、`body = lerp(0.30,1,veil)*(0.55+0.45*plume)`。
- 2026-12-16 后续（第三轮，最终方案）：DxP 决定不用 EndCapture 绕法——改回 `FlowerbedFlameHost.PreDraw` 画烟雾，并新增 `Common/Systems/LuxSRTileAOSuppression.cs`：梦魇核心（`NightmaresNucleus`）或血肉祭牙（`FleshSacrificedFang`）任一在场时把 LuxSR 物块环境光遮蔽 `TileAOEffect.Strength` 置 0 且 `Enabled = false`，Boss 消失/退世界恢复原值（`[JITWhenModsEnabled("LuxSR")]` + `ModLoader.HasMod`，仿 `LuxSRWeatherSuppression`）。注：DxP 说的"体积光"指的就是物块环境光遮蔽（贴墙/墙角体积阴影），不是太阳 `SunCorona`；第一版关错了对象，已改。
- 2026-12-16 后续（第四轮）：`FlowerbedFlameHost.DrawBehind` 把宿主挂到 `overWiresUI` 层（原版 `Terraria.Main.cs` 73416，在 73404/73408 `DrawLiquid(bg:false)` 前景液体之后），烟雾画在液体上方；默认 `DrawProjectiles` 层（73383）会被前景液体盖住。
- 2026-12-16 后续（第五轮）：`NightmareFlowerbedSystem.DrawSolidMass` 不再按花丛条带拼几何（条带之间/端部羽化后留黑块、四角没烟），改为存在花丛时铺一整张覆盖 `Main.ViewSize` 且四边外扩 320px 的全屏烟幕 quad（`AddQuadC`，顶点色 `(150,80,215,255)`，UV 仍走世界坐标/420）；云团结构全交给 shader，四角与空隙都在 quad 内。
- 2026-12-16 后续（第六轮）：全屏烟会盖住中间玩家战斗区域，DxP 纠正「中间区域是玩家战斗区域」。改为全屏 quad + shader 净空遮罩：`DrawSolidMass` 按花丛条带内沿算出净空矩形（`clearTop/Bottom` 取活跃横带内沿，`clearLeft/Right` 取左右竖带内沿，缺横带时退到 `BuildingBounds` 边），通过 `uClearRect` / `uClearFade=180` 传给 `FlowerbedFlameTrail.fx`；PS 按世界坐标到净空矩形的距离算 `clearMask`（smoothstep）乘进 alpha，中间战斗区净空、外围四边四角完整连续。
- 2026-12-16 后续（第七轮）：全屏改净空框后烟雾处处满密度叠加，DxP 反馈「亮过头了」→ `FlowerbedFlameTrail.fx` alpha 密度系数 `1.9 → 1.35`，颜色乘子 `1.35 → 0.72`（约缩到原来的 55% 亮度），xnb 重建。

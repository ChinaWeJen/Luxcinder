# 嗜血之刃（BloodthirstyBlade）实现计划

> 状态：**第一版已实现**（2026-11-21），待游戏内调手感 / 刀柄原点 / 狂暴数值。
> 与「碎骨」**两者保留**（DxP 2026-11-21 确认）。
>
> 路线：**B 实体刀自定义挥舞 + 伪 3D 来回横砍**
> 设计输入（DxP 2026-11-21）：两段挥砍、伪 3D、更俯视、3~4f 起手蓄势；
> 攻击缓慢积累狂暴值（参考噩梦契约），≥50% 进入狂暴，挥砍更快；
> 第二刀伤害略高；狂暴时每刀末尾甩血刃。

---

## 1. 基础属性

| 项 | 值 |
|---|---|
| 伤害 | 34（可调） |
| 伤害类型 | 近战 |
| `useTime` / `useAnimation` | 34（一次按键两刀） |
| 暴击 | 4% |
| 击退 | 6 |
| 稀有度 / 售价 | `LightRed` / 1 金 |
| `noUseGraphic` / `noMelee` | true / true |
| `useStyle` | `ItemUseStyleID.Shoot` |
| `shoot` | `BloodthirstySwing` |
| `autoReuse` / `useTurn` | true / false（方向按下时锁死） |

---

## 2. 伪 3D 模型（2026-11-21 修正：扫掠平面转 90°）

刀尖在「瞄准方向 × 屏幕上下」的平面里扫（不是水平圆）：

```
forward = 瞄准角单位向量，再向下压 SwingDownTiltDegrees = 30°
side    = forward 旋转 90°，并强制朝屏幕下方（近/前）
θ       = -100°（上后/远） → 0°（瞄准线再下压 30°） → +100°（下前/近）
刀尖    = 手位 + forward * (R * cosθ) + side * (R * sinθ * DepthTilt)
```

- `DepthTilt = 0.9`（1 = 半圆，越小越扁）
- `SwingDownTiltDegrees = 30`（整条弧相对瞄准方向下压；DxP 截图的青色效果）
- `scale = 1 + sinθ * 0.32` → 0.68 ~ 1.32（下前明显变大、上后明显变小；2026-11-21 加强伪 3D）
- 亮度：`lightColor * lerp(0.55, 1.18, 归一化深度)`（近处亮、远处暗）
- 额外深度线索：两片亮红速度残影 + 近处更亮的红底辉（**取消地面黑影**，2026-11-21）
- 握把原点：`(7,65)`（58×72 中心 `(29,36)` + 偏移 `(-22,29)`）；刀身约 45° 朝右上 → 绘制 rotation 需加 45°（进游戏微调）
- 拖尾采样刀尖屏幕位置，形成上下扫的弧
- **拖尾 shader（2026-11-21）**：`LuxPrimitiveTrail` + 专用 `Assets/Shaders/BloodSlashTrail.fx`：
  - 横截面羽化 + 极窄白热芯 + 沿刀路滚动的低频血纹/高频火星 + 刀头白热；
  - 契约同 `RingTrail`（`uNoise(s1)` / `uWorldViewProjection` / `uTime` / `Technique1`），
    由 `LuxShader.BloodSlashTrail` 注册，加载失败回退 `RingTrail`；
  - **坐标坑（2026-11-21）**：`LuxPrimitiveTrail.Draw` 的点必须传**屏幕坐标**；本项目点都是世界坐标，所以 `generalOffset` 必须传 `-Main.screenPosition`（照 `EnhancedCorruptedFilthArrow`）。传 `Vector2.Zero` 会把轨迹画到世界坐标对应的屏幕外 → 只有刀身红辉、看不到轨迹。
  - **血刃 shader（2026-11-21）**：`Assets/Shaders/BloodWave.fx`（s0 月牙、s1 SoftNoise）：
    沿弧流动的双层血纹 + UV 轻微扭曲 + 白热芯；`LuxShader.BloodWave` 注册，
    `BloodThirstWave.PreDraw` 用 `Immediate + Additive + Begin(null) → 设 uTime → Apply → 绑 s1 → 画 → 还原批次`；
    加载失败回退原来的三层贴图叠色。
  - `.xnb` 由 fxc + `rebuild-xnb.ps1` 重建（**必须用 magic@184 模板**，如 `ManaAftermathBurst.xnb`；`DazedGraspPortal.xnb` 是 magic@168，会双 FXB 崩）。
- **side 永远朝屏幕下方**，左右瞄准不会让深度翻转（旧版水平圆会让正左瞄准时弧翻到上方）

---

## 3. 两刀时间轴（普通）

总 34f：

| 阶段 | 帧数 | 内容 |
|---|---|---|
| Windup | 4f | 刀向后拉（θ 反向偏移 18%），手臂举起 |
| Slash 1 | 12f | θ: **-100° → +100°**，伤害 ×1.0 |
| Link | 3f | 不停手，刀顺势回带（+100° → +110°） |
| Slash 2 | 10f | θ: **+110° → -100°**，伤害 **×1.15** |
| Recover | 5f | 过冲收势 |

- 第二刀开始前 `Projectile.ResetLocalNPCHitImmunity()`。
- 方向、`baseRot` 在 `Shoot` 时锁死，两刀共用。
- 判定：手位 → 刀尖的线段，宽 18px（2D 投影，不做真 3D 距离）。
- `localNPCHitCooldown = 单刀帧数 + 2`。

---

## 4. 狂暴值系统

- 数值 `Rage`：0 ~ 100。
- 攒值：每次**命中** +4（两刀可叠两次）。
- **≥50 进入狂暴**；<50 退出。
- 狂暴期间：每帧 -0.08（约 4.8/秒），继续命中可维持/爬升。
- 未持刀：每帧 -0.1 归零。
- 持刀但未狂暴：不自然衰减（保留蓄势）。

### 狂暴效果
- 近战攻速 **+33%**（`Player.GetAttackSpeed(DamageClass.Melee) += 0.33f`；`useTime` 与弹幕时长自动跟着变，约 25.5f）
- **每刀末尾甩一道血刃**（两刀 = 两道）
- 视觉：红色向心尘、狂暴激活时 `SoundID.Roar` + 战斗文字「狂暴」
- 结束：红色尘散去

### 血刃（`BloodThirstWave`）
- 伤害：武器伤害 ×50%
- 弹速 12、穿透 2、`timeLeft 45`、无重力
- 从手位沿**鼠标方向**生成（不跟挥砍的 30° 下压走），月牙贴图/程序化绘制
- 命中血滴复用 `BloodDust`

### 显示
- 动态 tooltip：`狂暴值：42%` / `狂暴中`（参考 `SwordContract` 的 `ModifyTooltips`）
- 玩家周身红雾表示状态；**先不做头顶血条**（可选后续）

---

## 4.5 狂暴体态（≥50%）

DxP 追加：狂暴时**刀常驻手持显示**（不攻击也看得见），且**整个人前倾**（类似疯癫）。

### 常驻手持刀
- 新增 `Content/Players/BloodthirstyHeldBladeLayer.cs : PlayerDrawLayer`
  - 位置：`AfterParent(PlayerDrawLayers.HeldItem)`（与 `SourceSpiritBowInspectDrawLayer` 同层）
  - 条件：`Player.HeldItem.ModItem is BloodthirstyBlade` && `Rage >= 50` && 当前没有挥砍弹幕
  - 手位：`Player.GetFrontHandPosition(Full, 持刀角 - π/2)`，`Y += Player.gfxOffY`
  - 持刀角沿用检视那套：右向 35°、左向 180°-35°（`LuxcinderPlayer.GetInspectHandAngle` 同款）
  - 10f 淡入/淡出，避免进出狂暴时突然出现/消失
  - 待机手臂姿势在 `BloodthirstyBladePlayer.PostUpdate` 里 `SetCompositeArmFront` 设置（和检视姿态同法）

### 全身前倾
- `BloodthirstyBladePlayer.TransformDrawData(ref PlayerDrawSet drawInfo)`
  - `LeanAmount` 0→1 缓动（12f 一档），只在狂暴且持刀时生效
  - 把 `drawInfo.DrawDataCache` 里**全部** DrawData 绕 `Player.Bottom + gfxOffY - Main.screenPosition`（PlayerDrawLayer 的 DrawData 是屏幕坐标，参考 `SourceSpiritBowInspectDrawLayer`）旋转：
    - `angle = LeanAmount * 10° * Player.direction + sin(time * 6) * 1.2°`（轻微“疯癫”抖动）
    - `d.position` 绕脚底旋转，`d.rotation += angle`
  - **头部不跟着前倾**（DxP 2026-11-21）：以 `drawInfo.headVect` 为 origin 的 DrawData（头/发/头饰）位置仍随身体走，但旋转只吃 `sin(time * 4.2) * 2.2° * LeanAmount` 的**微微点头**，保持朝前看
  - 挥砍弹幕自己绘制、不在 DrawDataCache 里 ⇒ `BloodthirstySwing` 里用同一个 `LeanRadians` 把手位和 `baseRot` 一起绕脚底转，保证刀和身体不脱节
- 进入狂暴：红雾向心 + `SoundID.Roar` + 战斗文字「狂暴」；退出时全部缓出
- 死亡 / 换武器 / 非狂暴：`LeanAmount` 与手持刀淡出归零

> 不做 `Player.fullRotation`：它只影响玩家本体绘制、不影响手持弹幕，还会和坐骑/其他姿态打架；统一走 `TransformDrawData` 更可控。


---

## 5. 文件清单

新增/修改：

```
Content/Items/BOSS_Booty/FleshSacrificeFang/BloodthirstyBlade.cs      // 重做
Content/Projectiles/FleshSacrificeFang/BloodthirstySwing.cs           // 两刀 + 伪3D + 拖尾
Content/Projectiles/FleshSacrificeFang/BloodThirstWave.cs             // 狂暴血刃
Systems/FleshSacrifice/BloodthirstyBladePlayer.cs                    // Rage / 攻速 / 特效
Localization/zh-Hans.hjson / en-US.hjson                              // 动态 tooltip 键
```

贴图：物品沿用 `BloodthirstyBlade.png`；血刃可先用程序化月牙或复用 `SwordContractWave.png` 调红，后续再换专属图。

---

## 6. 实现要点 / 坑

1. `Shoot` 只在 `Main.myPlayer == whoAmI` 生成；`SendExtraAI` 同步 `spriteDirection`。
2. 手臂：`SetCompositeArmFront(true, Full, 投影角 - π/2)`；`bodyFrame.Y = bodyFrame.Height` 防原版挥砍帧。
3. `Owner.heldProj = Projectile.whoAmI`，`Projectile.Center = 手位`。
4. 两刀同一弹幕内完成；每刀独立 `localNPCHitCooldown`。
5. 攻速加成走 `GetAttackSpeed`（不要手动改 `duration`，避免和物品动画脱节）。
6. 联机：Rage 只在本机算，命中回传服务器结算；当前项目以单人为主，先留接口。
7. 狂暴时每刀甩血刃：在 Slash 阶段结束点生成，避免和下一次挥砍叠加。
8. **刀柄跟手（2026-11-21）**：刀的方向 `offset.ToRotation()` 先算出来 → 用它设 `SetCompositeArmFront(angle - π/2)` → 立刻用 `GetFrontHandPosition` 取真实前手位置当握点；绘制、判定、割草共用同一个 `GetHandPosition()`，不再绕 `MountedCenter` 转。

---

## 7. 待确认（默认值已写在上文）

1. `Rage` 命中 +4 / 狂暴 -0.08/帧，这个节奏行不行（约 13 次命中进狂暴、无命中约 10 秒掉完）？
2. 100% 满值要不要额外效果（目前只是封顶）？
3. 要不要“命中回血”（嗜血）——目前**没加**。
4. 嗜血之刃和计划里的「碎骨」关系：顶替碎骨的战士剑位，还是两者都保留？
5. 狂暴状态要不要头顶小血条（目前只做 tooltip + 红雾）？

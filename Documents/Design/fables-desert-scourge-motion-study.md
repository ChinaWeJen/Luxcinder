# Fables 荒漠灾虫（Desert Scourge）丝滑攻击方法拆解

用途：给霜噬巨虫（冰虫子）找可复用的运动/攻击手感参考。
来源：`ModSources/FablesRelease-main`（Calamity Fables 公开源码），核心目录
`Content/Boss/DesertWormBoss/`。以下行号以本机当前源码为准。

> 先说结论：Fables 灾虫的“丝滑”不在复杂物理，而在三层配合——
> **① 头驱动、固定间距 + 角度插值的链式身体；② 环绕/径向定位把身位“滑”到攻击起点；③ 每次攻击用归一化 `AttackTimer` 做蓄力、预告和速度曲线，提交瞬间才写死速度。**

---

## 1. 真正让身体丝滑的两处代码

### 1.1 链式跟随：`UpdateSegmentPositions`（`NPCs.DesertScourge.cs:791-828`）
它不是每节独立物理体，而是**只有头是 NPC，身体是 `segmentPositions[]` 位置数组**，每帧从头部倒推：

```csharp
segmentPositions[0] = NPC.Center + NPC.velocity;
for (int i = 1; i < segmentPositions.Length; i++)
{
    segmentPositions[i] += NPC.velocity * pow(recoil, i);      // 仅倒退动作有 recoil
    if (i > (ForceRotation ? 2 : 1))
    {
        Vector2 idealRotation = segmentPositions[i - 1] - segmentPositions[i - 2];
        rotationGoal = Vector2.Lerp(rotationGoal, idealRotation, 1 / rotationFade);
    }
    Vector2 dir = (rotationAmount * rotationGoal
        + (segmentPositions[i] - segmentPositions[i - 1]).SafeNormalize()).SafeNormalize();
    float sep = (SEGMENTSEPARATION + (i == 1 ? 12 : 0)) * NPC.scale;
    segmentPositions[i] = segmentPositions[i - 1] + dir * sep;
}
if (!ForceRotation) NPC.rotation = SegmentRotation(0);
```

拆开看：
- **固定步距**：每节只和前一节保持 `SEGMENTSEPARATION = 46px`（颈部 +12），身体永不拉伸/折叠。
- **`rotationFade`**：弯曲跟随的阻尼。默认 95（很松），突进/定位时压到 3～35（快速拉直或收紧弯），所以转弯时身体是“甩过去”的而不是瞬移。
- **`rotationAmount`**：给每一节额外叠加一个固定偏角。默认 0.01（几乎直线），蓄力 0.02～0.04，环绕/弧线 0.15～0.22，倒退/甩尾时更高——**这是身体自带弧度和盘卷感的来源**。
- **`ForceRotation`**：蓄力锁头时让脖子第 1 节严格对齐 `NPC.rotation`，保证“头朝哪就冲哪”，身体其余节再慢慢跟上。
- **分数索引**：`SegmentPosition(float)` / `SegmentRotation(float)` 支持小数索引（`Vector2.Lerp` + `Utils.AngleLerp`），取中段/外推位置、画特效、放危险判定都是连续采样。
- **整体摆尾代替真物理**：主循环末尾（`:568-569`）
  ```csharp
  NPC.velocity = NPC.velocity.RotatedBy(
      sin(GlobalTimeWrappedHourly * velocityWiggleFrequency) * velocityWiggle / NPC.velocity.Length());
  ```
  只旋转速度方向、不改大小；空闲默认 `wiggle=0.2, freq=4`，突进时归零避免弹道抖，定位时放大到 0.2～0.6 让虫身“扭着找位”。**所有看起来的活灵活现都是确定性数学，没有弹簧抖动。**

### 1.2 配对的命中盒（`NPCs.DesertScourge.cs:636-728`）
- 每节身体一个 `DesertScourgeHitbox` NPC，`ai[1]` 串成链表，`realLife` 共享；每帧 `hitbox.Center = SegmentPosition(i)`。
- 被弹幕/近战打到时，用 `RecursivelySpoof*IFrames` 把无敌帧递归刷给全身，避免多节重复命中。
- 尾巴后段（`NoHurtingTailTipStart = 0.7f`）不伤人，近战对灾虫有 `MeleeWeakness = 1.75f` 加成；每节还有 4 段“耐久/受损”贴图帧（`TakeSegmentDamage`）。

---

## 2. 运动层：两个“滑”的定位器

### 2.1 `CirclePlayer` 环绕（`NPCs.DesertScourgeAttacks.cs:195-246`）
空闲和多个攻击前摇都用它盘着玩家游走：

```csharp
goalPosition = targetPos + NPC.SafeDirectionFrom(targetPos).RotatedBy(side) * radius;
goalVelocity = (goalPosition - NPC.Center) / speed;
NPC.velocity += ((goalVelocity - NPC.velocity) / speed) * (0.5f + 0.5f * AntiGravityCharge);
```

- 速度不是瞬间赋值，而是按 `1/speed` 的权重逐帧追向目标速度；`AntiGravityCharge`（0..1）越高追得越紧。
- **`AntiGravityCharge` 是“浮空/盘卷能量”**：在地里每帧 `+0.03`（回满），在空中按离玩家的高度衰减：
  ```csharp
  depletion = 0.02f * Lerp(500, 0, Center.Y - target.Y, true);
  velocity.Y += 1f * (1 - AntiGravityCharge);
  ```
  满能量时可贴脸悬停盘绕，能量耗尽自然落地。共 4 种空闲姿态（`:296-308`）：
  - 大弧 r=200；小弧 r=200 + 抬高 300 + 耗能 x4；
  - 近身弧 r=100 + 抬高 100；慢弧 r=40 且速度限 10。
  只改半径/高度/耗能就能演出“绕圈、探头、贴脸盘身”的连续姿态。

### 2.2 `GoTowardsRadial` 径向定位（`NPCs.DesertScourgeAttacks.cs:256-284`）
要在 N 帧内精确滑到圆心周围的某个点（不管现在在哪）：

```csharp
dRadial = |goal - orbit| - |center - orbit|;
dAngle  = 最短角差(旋转到 goal);
velocity = (new Vector2(dRadial, dAngle * radius).RotatedBy(angle)
          + (goal - center)) / 2 / timeLeft;
```

把“径向误差 + 切向误差”合成速度，按 `timeLeft` 收缩：`timeLeft<=1` 直接落点。Leviathan/Chungry 的前摇收位全靠它，所以起手不会出现“瞬移摆位”。

---

## 3. 五种攻击的“不硬切”写法（`NPCs.DesertScourgeAttacks.cs`）

共性：**每个攻击都有 `Entry → 入土过渡 → 定位 → 蓄力(Ante) → 突进(Lunge) → 回土/落地`**，且所有渐变都用归一化 `AttackTimer`（0..1）而不是原始帧数。

| 攻击 | 位置 | 关键丝滑点 |
|---|---|---|
| **FastLunge** 直线钻地突刺 | `:315-458` | 先钻到玩家正下方 1300px → 蓄力阶段用 `Lerp(y, target.Y+1300-100*t, 0.2)` 平滑上浮，`rotation.AngleTowards(-π/2, 0.02+t*0.07)` 逐渐抬头；沙尘速度 `16*t²`、震屏 `t*4`、`soundDelay` 随 t 缩短；`t>=1` 才以 55px/t 锁定方向冲出；冲出后只在低于玩家 600px 时以 `0.05` 权重微修方向、每帧 `*=0.99` 减速；落回阶段 X 加速度限 ±8 平滑追玩家，Y 重力 `1.2+0.3*t/60` 渐增 |
| **LeviathanLunge** 侧向大回环 | `:462-668` | 以 `player.Center + (0,1200)` 为圆心；先 `GoTowardsRadial` 到位；蓄力时圆心坐标按 `0.5s / 0.95s` 窗口用 `Lerp` 吸附到理想圆心，头用 `AngleTowards(圆周点, 0.06)`；沿整个圆弧采样地面扬沙；突进**直接参数化圆**：`goal = axis + rotated(angle)`，`jumpProgress = pow(t, 1.0/1.3)`（前快后慢的扇形跃出），`velocity = goal - Center` |
| **ElectroLunge** 探头蓄电跳劈 | `:942-1322` | 探头：`velocity *= 0.98` 减速、`AngleLerp(-π/2, 0.02+...)` 摆正、张口用 `SineInOutEasing`；**前 80% 全额追踪玩家，最后 20% 追踪权重线性降到 0**（给闪避窗口）；起跳用 `GetArcVel` 解抛物线；空中每帧模拟 70 步预测落点 `FindJumpEndPosition`，按剩余时间幂次加减 X 速度修正落点并夹 ±maxSpeed；落地/贴脸触发爆炸 |
| **PreyBelch** 探头喷吐 | `:757-940` | `CirclePlayer(500, 40)` 等到速度朝上分量 `dot(-UnitY, vel)>0.7` 或超时才开喷（顺势头而不是硬定时）；蓄力 `velocity *= 0.98`、下颌开合 `mandibleJerkiness = pow(AttackTimer, 0.7)`；前 50% 锁定目标，后 50% `Lerp` 渐松；喷完给反向 8px/t + 上抛小踢，`AntiGravityCharge=0` 自然坠回土里 |
| **ChungryLunge** 弹道扑咬 | `:1324-1579` | 用 `GetArcVel` 对肉/目标解高抛物线；蓄力 20 帧内 `GoTowardsRadial(..., 20 - t*19)` 收到发射位，`NPC.rotation = AngleTo(肉)`；起跳后 0.5s 内每帧用 `Lerp(velocity, 重新解算的弹道, pow(1-elapsed/0.5, 0.4))` 修正命中；飞行中始终 `velocity.X -= ±0.1~0.2` 微调 |

### 攻击之间的呼吸（`:90-171`）
- 每次结束回 `IdleMovement` 随机挑一种空闲弧线，倒计时 `2～4.5s`（二阶段 `-200 tick`，下限 90）。
- 选招是 `WeightedRandom`：FastLunge / Leviathan / PreyBelch 权重 1，Electro 0.85；**上一招权重 ×0.1** 防连放；攻击前若在空中/平台则先走 `TransitionIntoAttack` 自动落回地面再开。

---

## 4. 预告与“手感调料”
- **地面扬沙预告** `TelegraphSand`（`NPCs.DesertScourge.cs:832-900`）：按 16px 列扫描 NPC 头顶到地表，取实块上方格子；按 `sideness^0.5` 概率从列边缘衰减地生成该物块的真实碎屑尘；`dustSpeed`、概率随 `AttackTimer` 二次增长；只在虫子位于本地玩家下方 60～400px、横向 300px 内时才震屏。
- **圆弧轨迹预告** `TelegraphSandCirleTrajectory`（`Attacks.cs:670-752`）：沿圆心弧线采样，逐列找地表扬尘，可给速度方向偏置（`dustAngleBias`）和随机旋转，用来提前画出 Leviathan 的轨迹。
- **头部次级动作**（`DesertScourgeDrawing.cs:164-184`）：`mandiblesOpenness = 0.1*sin(time*3)*0.5+0.5` 呼吸；`mandibleJerkiness` 用 `Lerp(...,0.1)` 阻尼回零，随机每隔几十帧抽动并配音；攻击时强制 `SineInOutEasing`/幂次张开。**下颌是单独贴图、绕各自 origin 旋转**（`Drawing.cs:323-335`），所以头部有生命感。
- **声音**：钻地循环音用 ActiveSound slot 跟踪，音量/音高随深度 `MathHelper.Lerp`；蓄力时 `NPC.soundDelay` 越来越短（钻地声加密），`CameraManager.Shake` 随 `AttackTimer` 爬升；入土/破土各一次 SoundStyle 事件音（`CanPlayBurrowSound / CanPlayEmergeSound` 用 `PreviouslyInTheFloor` 边沿检测防止重复播放）。

---

## 5. 对霜噬巨虫（冰虫子）的迁移建议

我们现有的优势：真物理链（`PhysicsDistanceTrail2D` 路径采样 + `PhysicsChainLink2D` 关节 + `PhysicsTurn2D`）、锁定冲撞、扫掠伤害、联机快照。**不要换成 Fables 的假身体**，但可以借它的丝滑心法：

1. **连招之间加“地上盘绕/游走”阶段**：现在冰虫只在土里钻 + 冒出来冲，视觉上经常消失。借 `CirclePlayer` + `AntiGravityCharge` 做一套冰面盘身/贴脸绕行（半径 100/200/40 + 高度偏移，能量耗尽自然入土），让玩家一直看得见它的弧线，也顺便给 `rotationAmount`（身体弯曲）戏份。
2. **把蓄力/转场改成归一化 `AttackTimer` + 曲线**：现有 `SpikeWindup` 可加 `AngleTowards` 抬头、`velocity *= 0.98` 收势、地面冰裂/雪尘按 `t^2` 渐强、`soundDelay` 随 t 缩短、震屏 `t*k`；比当前按 tick 线性硬切更有“憋大招”的感觉。
3. **用径向定位器替代部分硬切路径**：新招（如霜棘/回马）起手前用 `GoTowardsRadial` 滑到目标半场的圆周点，避免 `BeginPath` 式突然拉一条新路径。
4. **弓形预告**：把现在的直线/虚线预警升级为沿预定弧度采样的地面冰屑/霜痕预告（对应 `TelegraphSandCirleTrajectory`），尤其适合 P2 霜棘落点和 P3 回马破冰。
5. **部分追踪衰减**：给 P3 新招一个“前 70–80% 追踪、最后 20–30% 锁定”的窗口（现有锁线 12 tick 是硬锁，可以保留给冲撞，新招用软锁定区分层次）。
6. **头部次级动作**：手绘头部分层出下颌/冰晶獠牙，单独绕 origin 开合 + 受击抖动，冲撞前用 easing 张开；比整张图旋转更像活物。
7. **选招权重**：若扩成多招循环，用 `WeightedRandom` + 上一招 ×0.1 防复读，比固定 combo 顺序耐打。
8. **命中体验**：身体多节耐久/受损贴图帧 + 尾巴末段安全区 + 近战弱点，可让“打身体/打头”有区别，但需和现有 `ModifyIncomingHit`/`realLife` 共享血量逻辑对齐，不能破坏现有测试。

---

## 6. 参考文件清单
- `FablesRelease-main/Content/Boss/DesertWormBoss/NPCs.DesertScourge.cs`
- `FablesRelease-main/Content/Boss/DesertWormBoss/NPCs.DesertScourgeAttacks.cs`
- `FablesRelease-main/Content/Boss/DesertWormBoss/NPCs.DesertScourgeDrawing.cs`
- `FablesRelease-main/Helpers/FablesUtils.cs`（`SineInOutEasing`、`GetArcVel`、`NonZeroSign`）
- 我方现状：`Content/NPCs/Bosses/GoddessDimLight/LinkedEntities/FrostBitingGiantWorm/*.cs`

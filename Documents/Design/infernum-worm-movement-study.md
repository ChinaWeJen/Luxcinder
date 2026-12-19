# Infernum 蠕虫类 Boss「不同攻击用不同移动方式」拆解

用途：给霜噬巨虫（冰虫子）做“每招一套移动语法”的参考。
来源：本机 `ModSources/InfernumMode-master`，以下行号以当前源码为准。

调查对象（全是蠕虫/多节 Boss）：
- 荒漠灾虫 `Content/Boss/DesertWormBoss`（DesertScourgeHeadBigBehaviorOverride）
- 毁灭者 `Content/BehaviorOverrides/BossAIs/Destroyer`
- 世界吞噬者 `.../EoW`
- 水生灾虫 `.../AquaticScourge`
- 穿孔者（小/中/大）`.../Perforators`

---

## 0. 先说结论

Infernum 的蠕虫身体本身很朴素：所有 Boss 的身体节都是**逐节跟随前一节**的标准链式跟随，没有专门的物理模拟（只有水生灾虫死亡后切 Verlet）。

```csharp
// 通用身体跟随（DestroyerBody:51-58 / AquaticScourgeBody:105-113 / EoWBody / PerforatorBody）
Vector2 dir = aheadSegment.Center - npc.Center;
if (aheadSegment.rotation != npc.rotation)
    dir = dir.RotatedBy(WrapAngle(aheadSegment.rotation - npc.rotation) * damping); // 0.03 ~ 0.08
dir = dir.SafeNormalize(Vector2.Zero);
npc.rotation = dir.ToRotation() + PiOver2;
npc.Center = aheadSegment.Center - dir * spacing; // spacing = width/scale 相关
```

所以它的“不同攻击不同移动方式”**全部发生在头部的速度控制上**：每招换一套转向/加速/轨道/碰撞规则，身体只负责被头拖着走。这正好适合我们——我方已有 `PhysicsDistanceTrail2D` 弧长采样 + 关节约束，身体层比 Infernum 强，缺的只是头部按攻击切换运动语法。

---

## 1. 共用运动词汇（所有招都在拼这些积木）

| 积木 | 代码写法 | 出处 |
|---|---|---|
| 双旋钮转向 | `vel.RotateTowards(targetAngle, turnSpeed)` + `vel.MoveTowards(idealVel, accel)` | EoW `DoDefaultMovement:452-454`、Destroyer RegularCharge:231-232 |
| 距离调速 | `idealSpeed = base + dist(target)*coef` | DesertScourge SandSpit:269、GasBreath:1027 |
| 近身急加速 | `WithinRange(250~400) → velocity *= 1.0x+k` 或 `+= 步长` | DS SandSpit:282-289、EoW VineCharge:272-280 |
| 攻击前减速/收势 | `velocity *= 0.96f` 逐帧，或 `idealVel = dir * pow(t/delay, 2) * chargeSpeed` | 水生 PerpendicularSpikeBarrage:967、WallHitCharges:755 |
| 预告后提交速度 | 前摇阶段 Lerp 追目标方向（如 33 帧 *0.08），到点才 `velocity = dir * chargeSpeed` | 水生 BubbleSpin:617-625、WallHitCharges:761-765 |
| 椭圆/圆周巡游 | `pos = center + (TwoPi*t/period).ToRotationVector2()*半径; vel = dir(pos)*Clamp(dist,0.4,50)` | Destroyer ProbeBombing:476-482、LaserSpin:677-683、水生 Typhoon:1359-1363 |
| 原地旋转扫射 | `velocity = velocity.SafeNormalize().RotatedBy(spinArc) * spinSpeed` | 水生 BubbleSpin:580 |
| 入土横冲 | 先按重力/曲线俯冲入地，确认地下 3 格后：`vel.Y = Lerp(vel.Y,0,0.175)`；`vel.X = Lerp(vel.X, chargeSpeed*dir, 0.08)` | DS SandRushCharge:333-385 |
| 重力跳水 | 上升：`vel.Y = Lerp(vel.Y,-speed,0.045)`；下落：`vel.Y += g`，入土钳制并触发冲击 | 水生 AcidRain:1232-1323 / DS GroundSlam:508-581 / EoW DownwardSlam:374-413 |
| 高空蓄势俯冲 | 上升到目标侧上方 `(±750,-1600)`，到点 `vel = vel.RotateTowards(angleTo(predicted), Pi*0.66)`，然后 `*1.024` 加速+对预测点微调 | Destroyer DiveBombing:509-546 |
| 撞墙反弹+硬直 | 冲锋中 `Collision.SolidCollision()` 击中地形（且离目标 1200 内）→ `vel = vel.RotatedByRandom(0.32)*-0.1`，stunTimer 接管，撞 N 次循环 | 水生 WallHitCharges:791-869 |
| 持续曲线追踪+甩尾离开 | `vel = vel.RotateTowards(angleTo(target), 0.027) * ...`；贴近再离开时喷气/喷沙 | 水生 GasBreath:1077-1108 |
| 多节编排 | 选招：固定相位循环表（Destroyer:40-79、水生 PhaseNAttackCycle:1615-1621）或随机不重复（DS:662-667）；攻击时长/次数随血量阶段变化 | 各 Boss `SelectNextAttack` |

---

## 2. 逐 Boss 逐招的「移动方式」清单

### 2.1 荒漠灾虫 — 4 个阶段招 4 种移动

| 招式 | 移动语法 | 关键行 |
|---|---|---|
| **SandSpit** 沙弹 | 空中**旋翼追踪**：远距离朝目标旋转+MoveTowards 飞（速度随距离略增），进 280px 内改为**倍增加速**冲到 1.54x；定时喷沙环 | `:262-320` |
| **SandRushCharge** 沙下突进 | 先**甩尾俯冲入沙**（前 30 帧向上减速加速度 −0.72→0，之后重力 0.38；横向只在离目标 500 外才拉）；确认埋进地表 3 格后切状态：**垂直速度 Lerp→0，水平 Lerp→固定 chargeSpeed** 长距离横冲，沿途从地表向上喷沙 | `:322-428` |
| **SandstormParticles** 沙暴 | 慢速追踪（4~7），距离越远越快，只丢沙暴弹不管身位 | `:430-489` |
| **GroundSlam** 空降砸地 | 两连砸：上升阶段 `vel.Y=Lerp(-16,0.08)`、横向只在离目标 400 外才补；到顶后 `vel.Y=Lerp(+21,0.08)` 俯冲、横向高速衰减 0.975；入地即爆环+双沙卷，循环第 2 次 | `:491-585` |

### 2.2 毁灭者 — 5 种轨迹差异最大

| 招式 | 移动语法 | 关键行 |
|---|---|---|
| **RegularCharge** 悬停冲撞 | 先飞到与目标**对角线 ±485px** 的悬停点（速度 24.5→39 渐增，RotateTowards+MoveTowards，进入 40px 提前结束）；记下对目标未来位置（lead 15 帧）的冲锋速度；前 40 帧 `MoveTowards(冲锋速度, 5)` 再朝实时目标 `MoveTowards(...,3)` 软修正；36 帧后 `*0.9` 减速；重复 2 次 | `:206-296` |
| **UpwardBombLunge** 升空砸弹 | 三段：① 从地下**垂直上冲**越过目标 450px（低速阶段横向追 X，接近目标倍速）；② 顶点停住横移蓄势、同时投 32 颗弹；③ **重力自由落体**回目标下方 1450px，循环 2 次 | `:298-408` |
| **LaserWalls** 激光墙 | 先飞到目标**正下方 400px、横移 2300px 的远端**；到位后锁定**水平滑行**（`vel.X=±12~17, vel.Y=8` 再 `Y*=0.98` 渐停），像钻头横切地面放激光 | `:410-472` |
| **ProbeBombing / LaserSpin** 绕圈 | 以目标为圆心、半径 1580→2700（360~420 帧渐扩）、**周期 150 帧**的轨道；速度取指向轨道点的方向×速度（离点近自动减速），并让朝向 `AngleTowards(切线角, 0.15)`；每 45/55 帧放探针，LaserSpin 时逐节发射 | `:474-500` / `:673-711` |
| **DiveBombing** 三连俯冲 | 飞到目标上方一侧 `(±750,-1600)` 的固定集结点（Lerp 速度 0.08 + MoveTowards 15）；到位瞬间 `RotateTowards(目标预测点, 2.07rad)` 并 `*1.024` 每帧持续加速到 37；115 帧/次 ×3 | `:502-547` |
| **EnergyBlasts** 追击→升空 | ① 远距离用 `RotateTowards(0.03) + 速度 Lerp(23.5)` 粘着玩家，140 帧后定时朝玩家射弹；② 结束后直接复用俯冲起手（升到侧上 1600 再 115 帧冲） | `:549-620` |
| **HyperspeedCharge** 超速持续追 | 全程 `RotateTowards(angleTo(target), accel)`；速度随 AttackTimer 14→26 渐增，480~510 帧渐降到 0.35x；离目标越远速度额外 +15；贴脸 240px 内改 `*1.04` 爆发 | `:622-671` |

### 2.3 世界吞噬者 — 空中蛇形 + 悬停/砸地

- **DoDefaultMovement**（大多数招共用）：`offsetAngle = Lerp(-0.76, 0.76, whoAmI%4/4)` 按虫头编号错开 ±43° 包围角，在远离时朝目标**偏角追踪**（避免多头叠成一条线）；`vel = vel.RotateTowards(target+offsetAngle, k*0.023) * idealSpeed` 再做 `Lerp(k*0.03)` 与 `MoveTowards(k*0.56)` 三层混合；进入 400px 内改为 `*1.03` 加速到 1.6x 爆发。
- **VineCharge**：前 75 帧整体 0.6x 低速蓄势，之后同样的偏角追踪 + 贴近 2.1x 加速。
- **RainHover**：悬停在目标头顶 300px + `target.velocity*25`（预测横向移动），远时偏角追踪、进 225px 稳定。
- **DownwardSlam**：先 75 帧上升（空中 19/s，土中 9/s，横向离 300 外才补），之后重力下落（+0.5，狂暴 +0.9），撞土后钳制 Y 并触发冲击波；每头独立循环。

### 2.4 水生灾虫 — 最丰富的招式移动语

| 招式 | 移动语法 | 关键行 |
|---|---|---|
| **BubbleSpin** | ① 靠近目标 300px 内（速度 11→23）；② **原地旋转**：`vel = dir.RotatedBy(Pi/270*3) * 23`，离目标超 600 才 `MoveTowards(8)` 拉近；③ 33 帧 Lerp 0.08 转向目标，最后一帧**直接赋 chargeSpeed** 突刺；重复 | `:528-638` |
| **RadiationPulse** | 慢速贴脸 6.7，进 200px 内缓慢加速 1.01x 上限 1.5x 绕身 | `:640-710` |
| **GasBreath** | 持续**固定角速度追踪**：`RotateTowards(angleTo(target), 0.027)` + 速度按距离 14.5→38；进 240px 内 `*1.02` 擦身而过，刚离开时回头喷一团气（“贴近→甩开→吐气”节拍） | `:1021-1128` |
| **WallHitCharges** | 5 连撞墙：每次前摇 `vel = Lerp(vel, dir(t) * (t/delay)² * chargeSpeed, 0.08)`（二次方蓄力，速度从 0 慢慢提到满速）；到点 snap 直线冲锋；撞地形后**反弹 −0.1 速度+随机偏转 0.32rad+硬直 60 帧**（狂暴 16），硬直结束换下一发；再撞不出就 59 帧后自己停 | `:712-869` |
| **PerpendicularSpikeBarrage** | 飞到目标头顶 250px 一圈徘徊（速度 `t*0.05+20` Lerp 0.075），进 600px 但大于 250px 立即刹车 `velocity *= 0.96` 悬停 shudder；从身体节垂直射棘 2 轮 | `:924-1019` |
| **AcidRain** | 复刻 Destroyer UpwardBombLunge：地下升起→顶点横移喷 3 轮酸→重力坠回目标下方 1450→循环 2 次 | `:1200-1324` |
| **SulphurousTyphoon** | 绕龙卷风**椭圆轨道**：`pos = tornado.Center + Vec(RotatedBy(2πt/120)) * (708, -330)`，Y 加 `sin` 浮动；速度 = `SafeDirectionTo(pos)*Clamp(dist, 0.4, 50)`，`Center.MoveTowards(pos, 2)`；到位才吐泡 | `:1326-1376` |

（Perforators 的小/中蠕虫只是基础追击：中虫按速度轴向衰减 `xDamp/yDamp` 追，贴脸 400px 倍增加速 1.01x；小虫在目标正下方 375px 悬停 150 帧→震动预告→上升 45 帧释放弹幕→重力落回，循环 330 帧。属于轻量版同类语法。）

---

## 3. 对霜噬巨虫（冰虫子）的落地映射

我方现状（`FrostBitingGiantWormHead.cs`）：`Burrowing → BreachLeap → SpikePositioning → SpikeWindup → SpikeCharging → CrossingTurn → SpikeDiving → Burrowing`，头部用 `PhysicsTurn2D`（角加速度 0.012、速度相关转向上限）+ `PhysicsSteering2D`，身体用 `PhysicsDistanceTrail2D` 弧长采样 + 关节约束（比 Infernum 强，**保留不动**）。

建议只补“头部每招一个移动语法”，可直接抄 Infernum 的积木：

| 冰虫招式/新招 | 参考 Infernum 招 | 具体改法 |
|---|---|---|
| **SpikePositioning**（侧翼定位） | Destroyer RegularCharge 悬停点 + 水生 PerpendicularSpikeBarrage | 不再直冲目标侧位点，改成对侧的圆周/对角线集结点；离点近自动减速，加偏角避免直线撞脸 |
| **SpikeWindup**（蓄力，现为停住等锁线） | 水生 WallHitCharges 二次方前摇 + DS 震屏曲线 | 拉回时按 `pow(t/windup, 2) * 蓄力速度` 从 0 渐起（或反之收势），贴近终点速度自然归零；可加小幅度横向 shudder 再锁线；保持现有关卡：锁定后不再追踪 |
| **SpikeCharging → CrossingTurn** | DS SandRushCharge / Destroyer RegularCharge 的“Lerp 转向+减速” | 冲过终点后不马上 `BeginPath` 硬切，先用 15~25 帧 `vel.Lerp` 把水平分量转向下一侧并逐帧减速（−2~4），把动量花完再接 S 形回位；或像 Destroyer 一样提前 40 帧软修正再提交 |
| **P2 新招：冰棘横切（地面法术）** | 水生 WallHitCharges“撞地形反弹” + Destroyer LaserWalls 地下横滑 | 入地后 `vel.Y=Lerp(...,0,0.175)`、`vel.X=Lerp(...,speed*dir,0.08)` 水平横切放冰棘；撞到实心冰/岩石则**反向反弹−0.1+短硬直**（给玩家贴墙躲的节奏点），不撞就定时自停 |
| **P3 新招：回马破冰/顶角冲** | EoW DownwardSlam + 水生 AcidRain 上升-坠地 | 垂直上升 60~75 帧（空中快/土中慢），到顶短暂悬停蓄势→重力下砸（+0.5/0.9）入地触发冲击波+环形弹；比现有一维直线冲更有纵向层次 |
| **P2/P3 新招：冰暴盘旋** | 水生 BubbleSpin 原地旋转 / Destroyer ProbeBombing 椭圆轨道 / 水生 Typhoon | 绕玩家/绕冰柱做 150 帧周期的椭圆巡游（速度=指向轨道点×Clamp(dist)），到位再放弹幕；或原地 `RotatedBy(spinArc)` 旋转扫射，用来填补“看得见但不直冲”的招式 |
| **P3 新招：冰棱追踪** | 水生 GasBreath / EoW VineCharge | 固定角速度 `RotateTowards(0.027)` 环绕追踪，进 240px 内 `*1.02` 擦身而过并回头吐冰屑，而不是每招都“锁线冲撞” |
| **收尾/离场** | EoW DownwardSlam 撞土 clamp / DS GroundSlam | 冲完最后一趟后先 `vel *= 0.9` 收速再转 `SpikeDiving` 入土，不用两段硬切换 |

**不该抄的**：Infernum 的 17~60 节“多 NPC 实体身体 + 碰撞盒”方案（我方 Single-NPC-head + 身体 NPC 与弧长历史更稳、联机快照更成熟）；也不建议抄它的固定相位表完全锁死（可学 DS 的随机不重复，或固定骨架+阶段加权）。

---

## 4. 参考文件清单

- `InfernumMode-master/Content/Boss/DesertWormBoss/DesertScourgeHeadBigBehaviorOverride.cs`
- `InfernumMode-master/Content/Boss/DesertWormBoss/DesertScourgeBodyBigBehaviorOverride.cs`
- `InfernumMode-master/Content/BehaviorOverrides/BossAIs/Destroyer/DestroyerHeadBehaviorOverride.cs` & `DestroyerBodyBehaviorOverride.cs`
- `InfernumMode-master/Content/BehaviorOverrides/BossAIs/EoW/EoWHeadBehaviorOverride.cs`
- `InfernumMode-master/Content/BehaviorOverrides/BossAIs/AquaticScourge/AquaticScourgeHeadBehaviorOverride.cs` & `AquaticScourgeBodyBehaviorOverride.cs`
- `InfernumMode-master/Content/BehaviorOverrides/BossAIs/Perforators/*PerforatorHeadBehaviorOverride.cs`
- `InfernumMode-master/Common/VerletIntergration/VerletSimulations.cs`（仅水生灾虫死亡用）
- 我方：`Content/NPCs/Bosses/GoddessDimLight/LinkedEntities/FrostBitingGiantWorm/*.cs`、`Documents/Design/frost-biting-worm-proposal.md`、`Documents/Design/fables-desert-scourge-motion-study.md`

---

## 5. 落地记录（霜噬巨虫 · 冰然刺骨 绕圈速度）

- 来源：Destroyer `DoAttack_ProbeBombing` / `DoAttack_LaserSpin`（`:476-483`、`:677-684`，追轨道点 31→15 px/t 并携带玩家速度）与水生灾虫 `DoBehavior_SulphurousTyphoon`（`:1359-1363`，追椭圆轨道点最高 50 px/t）。
- 我们改了什么：`FrostBitingGiantWormHead.FrostOrbit.cs` 把固定 10 px/t 改为随半径收缩递增的 30/32/34 px/t（`FrostOrbitBaseSpeed` + `FrostOrbitSpeedStep`）；半径改为 40/35/30 格（640/560/480 px，每 3 秒缩 5 格）；相对玩家速度构建轨道速度并做离散曲率补偿，同时把 `PhysicsTurn2D` 转向马达的稳态跟踪滞后前馈（`ErrorDamping` 常量化）抵消，使半径准确落在 40/35/30 格。冰锥改为共 3 轮（tick 120/300/480，每轮分别对应 40/35/30 格半径），虫身体节由 35 节加长到 **66 节**（全长约 3221 px，在 40/35/30 格绕圈半径下覆盖约 288°/330°/385° 圆弧），每轮仍按旧规则生成角度间隙方案（普通 20°–72°、20% 概率一个 96°–112° 大缺口、最大不超过 120°）并映射到对应方向最近的 6–8 个不重复体节；改为在每个选中体节**外侧**（沿玩家→体节方向再向外 96px）生成冰之吻同款 `IceRiftPortalFx` 传送门（112px，成对生成主圆/侧椭圆），冰锥从传送门射出而非直接贴体节；角度仍与体节一致所以保留最大可躲避角 ≤120° 与 20% 大缺口概率，身体绕满一圈多时玩家乱走把虫身甩弯弹道随之变化。每根冰锥在传送门处 0.5 秒（30 tick）预警并保持无伤害，预警细线从传送门指向玩家当前位置；随后沿发射瞬间锁定的方向以 180 格/秒（48 px/tick）直线飞出，并用扫掠线段碰撞避免高速穿透玩家。预警线改为神吞式细线（来源：`InfernumMode-master/Content/BehaviorOverrides/BossAIs/DoG/DoGDeathInfernum.cs:103-125` 与 `DoGChargeGate.cs:158-173` 的 `BloomLineSmall` 外发光 + 中层 + 白芯叠画），0.5 秒内闪 2 下。
- 为什么：原速 10 只有常规巡游速度（20–26）的一半，圈太慢没有压迫感；改后每圈约 134/110/89 tick（2.23/1.83/1.48 秒），在角速度 ≤0.14 rad/t、角加速度 ≤0.012 rad/t² 的物理约束内保持“紧迫贴脸绕圈”的 Infernum 手感。

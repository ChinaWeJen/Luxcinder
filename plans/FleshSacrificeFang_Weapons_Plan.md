# 血肉祭牙武器系列 · 实现计划

> 依据：`Documents/Design_Weapons` 第 116 行起的「*血肉祭牙* 系列武器」；
> 目标：用六把新武器**替换**现有旧占位五件套。
> 状态：**计划阶段**（尚未动代码）。第一把按 DxP 指定从 **碎骨** 开始。

---

## 0. 范围与结论

- 新增六把：**碎骨 / 引祭 / 行祭 / 血饲 / 血祀录 / 祭牙融合体**。
- 旧五件里 `BloodthirstyBlade`（嗜血之刃）**保留并重做**（见 `plans/BloodthirstyBlade_Plan.md`，2026-11-21 第一版已实现）；
  其余四件下线：`BloodfangAxe`、`BloodiedBoneBow`、`BloodInvokingBoneStaff`、`WickedBloodDagger`。
- **碎骨与嗜血之刃两者保留**（DxP 2026-11-21 确认）。
- 保留材料与饰品：`Bloodfang`、`EvilBlood`、`FleshCrystal`、`BloodMangledBones`、`CarnageGloves`。
- 掉落：血肉祭牙（含宝藏袋）改成**六选一保证掉落**；直掉与袋同池。
- `Content/Items/BOSS_Booty/FleshSacrificeFang2/BadOmen.cs` 是另一条未完成原型，本批**不动**（避免误删）。

---

## 1. 命名与文件（贴图按这个放）

物品目录统一 `Content/Items/BOSS_Booty/FleshSacrificeFang/`，类名 = 贴图名（tML 自动加载）。

| 中文 | 类名（英文名） | 类型 | 物品贴图（必须放这里） |
|---|---|---|---|
| 碎骨 | `Shatterbone` | 战士·剑 | `Content/Items/BOSS_Booty/FleshSacrificeFang/Shatterbone.png` |
| 引祭 | `RitualDraw` | 战士·长矛 | `.../FleshSacrificeFang/RitualDraw.png` |
| 行祭 | `RitualLash` | 召唤·鞭 | `.../FleshSacrificeFang/RitualLash.png` |
| 血饲 | `BloodFeeding` | 射手·弓 | `.../FleshSacrificeFang/BloodFeeding.png` |
| 血祀录 | `BloodRitualTome` | 法师·魔法书 | `.../FleshSacrificeFang/BloodRitualTome.png` |
| 祭牙融合体 | `FangFusionStaff` | 召唤·法杖 | `.../FleshSacrificeFang/FangFusionStaff.png` |

弹幕目录 `Content/Projectiles/FleshSacrificeFang/`：

| 用途 | 类名 | 贴图 |
|---|---|---|
| 引祭矛体 | `RitualDrawSpear` | `.../FleshSacrificeFang/RitualDrawSpear.png`（尖端朝右） |
| 行祭鞭节 | `RitualLashProjectile` | `.../FleshSacrificeFang/RitualLashProjectile.png`（可平铺的鞭节，末端单独设计也行） |
| 血饲箭矢 | `BloodFeedingArrow` | `.../FleshSacrificeFang/BloodFeedingArrow.png`（朝右） |
| 血珠 | `BloodPearl` | `.../FleshSacrificeFang/BloodPearl.png` |
| 咒印 | `BloodRitualSeal` | `.../FleshSacrificeFang/BloodRitualSeal.png` |
| 祭牙融合体召唤物 | `FangFusion` | `.../FleshSacrificeFang/FangFusion.png`（有多帧请告诉本姑娘帧数与布局） |

Buff 图标放 `Content/Buffs/`（和现有 `Frostbite.png` 同目录，文件名 = 类名）：

| Buff | 类名 | 图标 |
|---|---|---|
| 粉碎护甲（-6 防御 4s） | `ShatteredArmor` | `Content/Buffs/ShatteredArmor.png` |
| 被狩猎（血饲标记） | `Hunted` | `Content/Buffs/Hunted.png` |
| 祭品（行祭标记） | `SacrificialMark` | `Content/Buffs/SacrificialMark.png` |
| 祭祀（普通敌人） | `SacrificeRite` | `Content/Buffs/SacrificeRite.png` |
| 献祭（Boss 版） | `Oblation` | `Content/Buffs/Oblation.png` |
| 血珠强化（射手自身 buff） | `BloodFeastCharge` | `Content/Buffs/BloodFeastCharge.png` |
| 祭祀满值（+8% 召唤 5s） | `RiteOverflow` | `Content/Buffs/RiteOverflow.png` |

> 如果某张你暂时没有，本姑娘先用现有图标临时顶（`Frostbite.png` 之类），不阻塞程序。

---

## 2. 共享系统（先搭，六把复用）

目录：`Systems/FleshSacrifice/`（新）

1. `FleshSacrificeGlobalNPC`
   - `ModifyIncomingHit`：`粉碎护甲` 期间 `modifiers.Defense.Flat -= 6f`；
     若攻击者是碎骨持有者则 `modifiers.FinalDamage *= 1.25f`（已实证 `HitModifiers.Defense` 是 `StatModifier`）。
   - 统一提供 `IsBossLike(NPC)`（`npc.boss || npc.realLife >= 0 || NPCID.Sets.BossHeadTextures[...]`）。
2. `FleshSacrificeDamage`：延迟伤害/真伤的服务器侧结算助手（`StrikeNPC` + `HitInfo` 统一入口），避免每把各写一套。
3. `FleshSacrificeText`：本地化键助手（物品名/描述/tooltip 走 `Mods.Luxcinder.Items.<类名>.*`）。
4. 玩家状态 `FleshSacrificePlayer`：血饲蓄力/血珠层数、行祭祭祀值计时；多人只做本机输入，数值发给服务器。

---

## 3. 六把武器拆解

### 3.1 碎骨（`Shatterbone`）—— 第一把落地

- 属性：伤害 36（占位）、use 46f、暴击 4%、击退 10、尺寸中等、`Swing`、`autoReuse`、`useTurn`。
- 表现：大范围挥舞（`Item.scale ≈ 1.35` + 命中箱加宽；后续可加挥砍弧 VFX）。
- 命中：`OnHitNPC` 给目标挂 `ShatteredArmor` 4s（-6 防御）。
- 增伤：`GlobalNPC.ModifyIncomingHit` 里，目标带 `ShatteredArmor` 且来源是碎骨 → `FinalDamage *= 1.25f`（需求写的是“额外 25%”）。
- 文件：
  - `Content/Items/BOSS_Booty/FleshSacrificeFang/Shatterbone.cs`
  - `Content/Buffs/ShatteredArmor.cs`
  - 复用 `Systems/FleshSacrifice/FleshSacrificeGlobalNPC.cs`
- 验证：命中后目标面板防御 -6；第二次命中伤害约 +25%；多人下 buff/伤害一致（服务器结算）。

### 3.2 引祭（`RitualDraw`）—— 战士·长矛

- 属性：伤害 48、use 58f、暴击 4%、击退 7。
- 三段动作：戳 → 挑 → 挥（58f 内完成）。实现方式：自定义 `RitualDrawSpear` 弹幕，`ai[0]` 走时间轴，命中箱跟着矛尖；每段独立命中判定。
- 碎片：戳击命中后给目标挂“体内碎片”状态（`GlobalNPC` 槽位记录，最多 3 个目标，带冷却），延迟约 20f 后引爆一次额外近战伤害；挑/挥命中时刷新并提高引爆倍率。
- 文件：`RitualDraw.cs`、`Projectiles/FleshSacrificeFang/RitualDrawSpear.cs`、`Projectiles/FleshSacrificeFang/RitualFragmentBurst.cs`。
- 风险：连续三段判定要避免同帧重复命中；服务器权威结算。

### 3.3 行祭（`RitualLash`）—— 召唤·鞭

- 属性：伤害 40、use 52f、暴击 0、击退 9、尺寸大。
- 抄现有 `Bitter` + `BitterProjectile`：`Item.DefaultToWhip` + `Projectile.DefaultToWhip` + `ProjectileID.Sets.IsAWhip`；鞭节数/范围按“大”调。
- 命中：挂 `SacrificialMark`（祭品）5s。
- 优先攻击：`GlobalProjectile.PreAI`（只对 `projectile.minion` 且主人戴行祭）把无目标召唤物的速度轻微转向最近的祭品目标；已有目标则不改。
- 祭祀值：每玩家对每个目标独立计数。被标记目标 1 秒内有召唤物命中 → 开始以固定速度增长，7 秒满；召唤物再次命中刷新窗口。
  - 满值：777 真实伤害（走 `FleshSacrificeDamage`）、清空、玩家 +20 HP、获得 `RiteOverflow`（+8% 召唤伤害 5s，不叠加）。
- 文件：`RitualLash.cs`、`Projectiles/FleshSacrificeFang/RitualLashProjectile.cs`、`Content/Buffs/SacrificialMark.cs`、`Content/Buffs/RiteOverflow.cs`、`Systems/FleshSacrifice/RitualOfferingSystem.cs`。

### 3.4 血饲（`BloodFeeding`）—— 射手·弓

- 属性：伤害 46、蓄力 48f（必须蓄满才射）、弹速 14、暴击 4%、击退 6。
- 蓄力：`Item.channel = true` + `FleshSacrificePlayer` 记录按住时长；松开且 ≥48f 发射。蓄力过程出粒子/音效，未满松开不射（或射弱箭，待定）。
- 命中：挂 `Hunted`（被狩猎）。
- 血珠：
  - 被标记目标累计受到 3 次伤害 → 生成一颗 `BloodPearl`；击杀也产一颗；同一敌人 60f 冷却。
  - Boss：被标记时每 480f 稳定产一颗。
  - 场上最多 6 颗，超限最旧的先消散；血珠短时间后自行消散。
- 拾取：血珠小范围吸附玩家 → 回 1 HP + `BloodFeastCharge` +1 层（最多 3 层）。
  - 1/2/3 层：下一箭伤害 +30% / +50% / +90%（层数在本箭命中后清空）。
- 待确认：设计里“随后在目标体内造成一次延迟的范围伤害，伤害值为上次伤害的 10%”——本姑娘暂按“强化箭命中后 20f 在目标处爆一次范围伤害 = 该箭伤害 ×10%”实现。
- 文件：`BloodFeeding.cs`、`Projectiles/FleshSacrificeFang/BloodFeedingArrow.cs`、`Projectiles/FleshSacrificeFang/BloodPearl.cs`、`Content/Buffs/Hunted.cs`、`Content/Buffs/BloodFeastCharge.cs`、`Systems/FleshSacrifice/BloodPearlSystem.cs`。

### 3.5 血祀录（`BloodRitualTome`）—— 法师·魔法书

- 属性：伤害 110（魔法）、use 90f、弹速 6、暴击 4%、击退 2、耗蓝 50。
- `BloodRitualSeal`：缓慢直线飞行，命中挂 `SacrificeRite`（祭祀 4s）。
- 普通敌人：祭祀结束时对目标造成一次高额魔法伤害（占位 2.5× 武器伤害）；若目标在祭祀期间死亡 → 提前完成并对附近敌人（半径 ~8 格）造成一次范围伤害。
- Boss：改挂 `Oblation`（献祭 5s）：
  - 每 45f 一次魔法伤害；
  - 结束时 `终祭爆发` 一次高额魔法伤害；
  - Boss 无敌/形态切换期间计时暂停、但不清除。
  - 暂停判定：`npc.dontTakeDamage || npc.immortal`（后续按实际 Boss 接口补充）。
- 文件：`BloodRitualTome.cs`、`Projectiles/FleshSacrificeFang/BloodRitualSeal.cs`、`Content/Buffs/SacrificeRite.cs`、`Content/Buffs/Oblation.cs`、`Systems/FleshSacrifice/SacrificeRiteSystem.cs`。

### 3.6 祭牙融合体（`FangFusionStaff`）—— 召唤·法杖（最复杂，放最后）

- 属性：伤害 72（召唤）、暴击 4%、击退 5、弹速 116、占 1 个召唤栏。
- `FangFusion` 状态机：
  1. `Idle/Orbit`：绕玩家悬浮；
  2. `Pounce`：直线扑向目标（可能扑空，扑空后回位）；
  3. `Attached`：嵌入目标，持续撕扯：每 28f 一次普通召唤伤害；每 90f 触发【血肉撕裂】额外召唤伤害；
  4. 附着 15s 后脱离，3s 调整后再次扑击；脱离后保持进化形态。
- 限制：同一普通敌人最多 1 个融合体；Boss 不受限（可叠多只）。
- 多人：附着状态用 `Projectile.ai[]` + `netUpdate` 同步，服务器判定附着与伤害。
- 文件：`FangFusionStaff.cs`、`Projectiles/FleshSacrificeFang/FangFusion.cs`（可能拆 `FangFusion.Attach.cs`）。

---

## 4. 旧五件替换清单（引用点已审计）

删除：
- 类+贴图：`BloodfangAxe`、`BloodiedBoneBow`（含 `BloodiedBoneBowPlayer`）、`BloodInvokingBoneStaff`、`WickedBloodDagger`。
- ~~`BloodthirstyBlade`~~ **保留并重做**（见 `plans/BloodthirstyBlade_Plan.md`）。
- 随之失效的专属弹幕/Buff（确认无他处引用后删）：`BloodboneFang`、`BloodboneFangBuff`、`BloodiedArrow`、`BloodTendril`、`BloodiedThornDamage`。
  - `BloodDust`、`BloodMistParticle` 是通用血液 VFX，**保留**给新武器复用。
- 本地化：旧五件物品块、`BloodiedBoneBow.NotEnoughHealth/OnCooldown/HealthCost`、`BloodboneFangBuff`、`BloodiedArrow/BloodTendril/BloodboneFang` 的 DisplayName。
- `Tools/FangRewardTests/Program.cs`、`Host.cs`、`FangRewardTests.csproj` 里旧武器引用 → 改为新六把。

修改：
- `Content/Items/BOSS_Booty/FleshSacrificeFang/FleshSacrificeLoot.cs`：`OneFromOptions` 换成新六把。
- `Content/Items/BOSS_Booty/FleshSacrificeFang/FleshSacrificeRecipes.cs`：六条新配方（沿用 Bloodfang/EvilBlood/FleshCrystal + Anvils，配比先按旧表类推，待你定）。
- `plans/MaliceWhisperBow_Plan.md` 里“参考代码”指向的 `BloodiedBoneBow.cs` 会失效——改成“已下线的旧弓”或指向 `BloodFeeding.cs`。

---

## 5. 属性/数值占位（设计文档已有值，先照抄）

| 武器 | 伤害 | 频率 | 暴击 | 击退 | 备注 |
|---|---|---|---|---|---|
| 碎骨 | 36（待调） | 46f | 4% | 10 | |
| 引祭 | 48（待调） | 58f | 4% | 7 | 三段 |
| 行祭 | 40 | 52f | 0 | 9 | 777 真伤 |
| 血饲 | 46 | 蓄力 48f | 4% | 6 | 弹速 14 |
| 血祀录 | 110 | 90f | 4% | 2 | 蓝耗 50 |
| 祭牙融合体 | 72 | 撕扯 28f / 撕裂 90f | 4% | 5 | 弹速 116 |

稀有度/售价：建议统一 `ItemRarityID.LightRed` + `Item.sellPrice(0, 1, 0, 0)`（旧五件是 Orange/55 银，可以再调）。

---

## 6. 落地顺序（每把独立可验收）

0. **嗜血之刃**（已实现第一版，见 `plans/BloodthirstyBlade_Plan.md`；待游戏内调手感）
1. **碎骨** + 粉碎护甲 + GlobalNPC 增伤（验证近战/减防/多人）
2. **引祭**（三段判定 + 碎片延迟伤害）
3. **行祭**（鞭 + 祭品 + 祭祀值）
4. **血饲**（蓄力 + 血珠 + 层数）
5. **血祀录**（祭祀/献祭两套结算）
6. **祭牙融合体**（附着状态机）
7. 最后统一：删旧五件、改掉落/配方/本地化/测试，`dotnet build` 清零。

每把完成后的硬校验：`error CS` 0、旧符号 grep、`git diff --stat` 对账；有 `.fx` 改动才需要重建 `.xnb`（本批目前不涉及）。

---

## 7. 待 DxP 确认

1. 上面六个英文类名/贴图名认不认（认了本姑娘就按这个接图）。
2. 行祭的“召唤物优先攻击祭品”是否接受 `GlobalProjectile` 轻微转向的方案（原版没有统一 minion 目标 API）。
3. 血饲“延迟范围伤害 = 上次伤害 10%”的触发时机与范围。
4. 行祭 777 真伤是否吃召唤伤害加成（现在计划是**不吃**，固定真伤）。
5. 六把的合成配比、稀有度/售价。

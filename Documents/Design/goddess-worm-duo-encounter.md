# 凛冬使者（女神微光）＋霜噬巨虫双 Boss 合战

状态：已落地（开发版开关仍由 `BossContentAvailability` 控制）。

## 风格定调（2026-12-19）

| 阶段 | 出场 | 风格关键词 | 设计落点 |
|---|---|---|---|
| 阶段一 MixedOpening | 双打 | **配合、创意** | 两人招式互相搭台而不是各打各的：交替压制、走位被彼此限制、需要读两边的预告；招式组合要有记忆点（不是简单叠加弹幕） |
| 阶段二 Solo（女神退场） | 冰虫单挑 | **急促、快速** | 高频率、短前摇、连续压迫；连招节奏快、间隔短，不拖慢拍、不长演出 |
| 阶段二 Solo（虫子退场） | 冰女单挑 | **华丽、强演出** | 大范围、高亮度特效、镜头感强的招式演出；招式要好看、有仪式感、有明确的视觉高潮 |
| 阶段三 MixedFinal | 双打 | **创意 + 华丽** | 双方底牌同时登场，组合招式既有配合创意又有强演出，是整场的最高潮 |

后续做招式/演出/节奏调整时都按这张表对齐；与关键词冲突的现有招式（例如虫子阶段二刚恢复的 `FrostOrbit` 12 秒绕圈 + 冰雷天闪长演出）需要重新评估节奏或压缩。

## 旧技能恢复：合战阶段二使用
- 虫子的绕圈冰锥（`FrostOrbit` + `FrostWormIceSpike`）与冰雷天闪（`FrostSkyStrike` + `FrostSkyLightning`）**代码、贴图、shader、音效、测试全部保留**。
- 恢复方式：双 Boss 合战进入**阶段二 Solo**、且退场的是女神（`GoddessDimLight.IsWormSoloActive`）时，虫子在回到 `Burrowing` 的那个 tick 触发一次 `FrostOrbit(720t)` → `FrostSkyStrike(~472t)`，结束后自动回到 `Burrowing` 继续多段冲撞循环（`_openingAttackDone` 保证 `FrostOrbit` 整场只触发一次，**不循环**）。
- `FrostSkyStrike` 作为虫子的**大招**：开场连招必放一次；之后阶段二 Solo 期间，每轮冲撞连招（`SpikeDiving`）结束回 `Burrowing` 时按 `SoloUltimateChance = 0.15f`（15%）低概率再次直接触发 `FrostSkyStrike`（不经 `FrostOrbit`，`TryBeginSoloUltimate`）。阶段三或非 Solo 状态不掷骰；大招本体流程/数值未改。
- 若进入 Solo 时虫子正在冲撞/转向中，会先打完当前动作回到 `Burrowing` 再释放；在阶段二结束前没等到 `Burrowing` 的极端情况不会补放。单独召唤的虫子默认仍不进入这两个状态，`FrostBitingGiantWormHead.EnableLegacySkillsForTesting()` 仍作为独立测试的显式开关。

## 阶段二 Solo 循环招式：霜弧预判钻地（`FrostArcDive`）
- 来源：Fables 荒漠灾虫 `FastLunge`（在玩家身后破土）/ `LeviathanLunge`（弧线甩过玩家）的走位语法（见 `Documents/Design/fables-desert-scourge-motion-study.md`），雷电预警直接复用现有 `FrostSkyLightning` `[!]` 雷区；我们改了：改为从玩家移动反方向地下 760px 弧形破土、动态追踪玩家移动方向前 5 格（80px）的地面落点钻入，前 34 tick 每 3 tick 扫描玩家当前位置落一个 `[!]`（共 12 个），让最后一雷刚好落完时虫子刚好到达预判点；原因：对齐阶段二虫子「急促、快速」定调，并落实 DxP 的短促弧飞 + 动态锁定雷击想法。
- 触发：阶段二 Solo、开场一次 `FrostOrbit` → `FrostSkyStrike` 放完之后，每轮冲撞 `SpikeDiving` 结束回 `Burrowing` 时先掷 `SoloUltimateChance = 0.15` 大招；没中时按 `_soloChargeCycles` 奇偶轮换，奇数轮（间隔 2）置 `_soloArcDivePending` 挂起（`TryQueueSoloArcDive` / `IsSoloArcDiveCycle`），进入 `Burrowing` 垂直高速下潜（≥38 px/tick），直到**整条虫（头 + 全部体节 + 尾）完全进入地表以下**（`IsWormCompletelyUnderground`）才调用 `BeginFrostArcDive` 发动；偶数轮或未完全下潜前不发动，离开 Solo/退场则清掉挂起。
- 时序（总 90 tick = 1.5 秒）：tick 1 在玩家移动反方向后方 760px（无移动时用 `facing` 反方向）地下 35px 直接破土（头身全程可见、无隐藏帧），沿二次贝塞尔高弧（`FrostArcDiveArcHeight = 1080`）快速飞出；前 72 tick（80%）持续跟踪预判点、最后 18 tick 锁定；tick 90 刚好到达预判点并钻入地下 70px、同时回 `Burrowing`。tick 1–34 每 3 tick（tick 1, 4, …, 34，共 12 个）在玩家**当前**位置生成 `FrostSkyLightning`（64px、42 tick 预警 + 14 tick 落雷、伤害 26）；最后一雷在 tick 90 刚好落完（末帧为 tick 89，tick 90 消失），与虫子到达预判点同 tick。
- 表现：弧飞阶段头身全程 `alpha = 0`、体节 opacity 1，`_headContact` 在 tick 2–87 开启；`FrostArcDive` 字段（起点/预判点/锁定/循环计数）随 ExtraAI 同步。

## 双 Boss 三阶段
-  goddess authority AI 在 `GoddessDimLight.Encounter.cs` 中首次更新时自动生成一条虫子（独立血条，两套 `NPC.life`）。
- 阶段阈值：`85%`（`EncounterPhase2TriggerRatio`）与 `45%`（`EncounterPhase3TriggerRatio`）。
  1. **阶段一 MixedOpening**：双方同场混合双打。
  2. **阶段二 Solo**：任意一方血量比例 ≤ 85% 时，**血量比例较高的一方退场**；较低的一方单独战斗，直到当前出战者血量 ≤ 45%（或死亡）。
  3. **阶段三 MixedFinal**：退场者回归，双方一起打到结束；若一方先死，另一方继续。
- 退场表现：
  - 女神退场：新增 `AttackState.Retreat`，飞到侧上方并 24 tick 渐隐，免疫伤害、接触关闭；回归时重新走 `Spawn` 入场。
  - 虫子退场：`_encounterRetreated` 置真，强制回到 `Burrowing` 隐藏钻地（头 alpha 255、体节 opacity 0、无接触/无伤害，不会触发破土），回归时从当前钻地位重新进入正常冲撞循环。
- 独立血条、独立击杀；生成过一条虫子后 `encounterWormSpawnAttempted` 记录，不会在虫子死亡后自动补一条。

## 交替压制（配合战斗）
- 女神蓄力/月斩（`FrostMoonSlashWindup` / `FrostMoonSlashDash`）期间：虫子可以在 `SpikePositioning` 绕侧等待，但在 `UpdateSpikePositioning` / `UpdateCrossingTurn` 被 `IsGoddessSlashThreat()` 拦住，不会开始 `SpikeWindup` 锁线冲锋。
- 女神 `RunHover` 到时间准备开斩时，如果虫子正在 `SpikeWindup` 或 `SpikeCharging`（`IsCoopChargeThreat`），女神继续悬停等待，直到虫子这轮冲锋结束才开斩，避免“月斩 + 锁线冲撞”同时无解夹击。
- 任一阶段进入单挑（另一方退场）时门控自然失效：退场方状态不构成威胁，在场方正常攻击。

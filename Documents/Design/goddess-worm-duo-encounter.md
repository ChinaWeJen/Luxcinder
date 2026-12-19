# 凛冬使者（女神微光）＋霜噬巨虫双 Boss 合战

状态：已落地（开发版开关仍由 `BossContentAvailability` 控制）。

## 旧技能分离弃用
- 虫子的绕圈冰锥（`FrostOrbit` + `FrostWormIceSpike`）与冰雷天闪（`FrostSkyStrike` + `FrostSkyLightning`）**代码、贴图、shader、音效、测试全部保留**，以后可直接给新 Boss 复用。
- 虫子默认不再进入这两个状态：`FrostBitingGiantWormHead._legacyOpeningSkills` 默认 `false`，只有测试通过 `EnableLegacySkillsForTesting()` 显式开启；正常战斗只走钻地/破土/锁线/多段冲撞/入土循环。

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

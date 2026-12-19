# 灾厄「至尊灾难 / 灾祸」参考笔记

来源（本地 CalamityModPublic-1.4.4）：
- `NPCs\SupremeCalamitas\SupremeCatastrophe.cs`（持刀兄弟，月牙刀光、交替左右斩）
- `NPCs\SupremeCalamitas\SupremeCataclysm.cs`（拳套兄弟，重拳、兄弟协同）
- 对应贴图：`SupremeCatastrophe.png`（400×230，16 帧）、`SupremeCataclysm.png`（212×208，27 帧）

## 动画 / 表现
- **攻击帧按进度插值**：`SupremeCatastrophe.FindFrame` 在 `AttackDelayTimer >= 120` 后用
  `CurrentFrame = Round(Lerp(6, 15, slashInterpolant))`，其中 `slashInterpolant` 由
  `SlashCounter + (SlashingFromRight ? 0 : SlashCounterLimit)` 映射到 `0..2*Limit`；
  `SupremeCataclysm` 对应 `Lerp(12, 21, punchInterpolant)`。待机循环 6/12 帧，每 tick +0.15。
- **左右交替斩**：`SlashingFromRight` 每次出刀后取反，`CurrentFrame = 0` 复位；帧表 6–10 与 11–15
  分别对应一个方向的月牙挥砍，贴图里直接烘焙了青白色月牙刀光（f6、f11 最明显）。
- **残影 + 辉光**：两者 `PreDraw` 都用 `NPC.oldPos[1]`、`[3]` 循环绘制半透明残影（`afterimageCount = 4`），
  再叠 `Glow` 贴图（灾祸染青白、灾难染红紫）。
- **节奏**：出招后 `BroIsAlive` 用 `NPC.AnyNPCs` 重新检查兄弟是否存活；`BigAttackTimer` 控制
  500 tick 的大招循环，前 50 tick 是 `PreBigAttackPause`，两部共用同一套暂停/齐射节奏。

## 双体协同
- 两个兄弟分站目标两侧：`HorizontalOffset = 750`，一方用
  `+HorizontalOffset * (targetSide ? -1 : 1)`、另一方用负号；每轮大招结束一起
  `targetSide = !targetSide` 换边。
- `VerticalOffset` 在 `-400..400` 间上下往返（初始方向由 `ai[0]` 决定，一上一下错开）。
- 攻速与移动速度共用 `totalLifeRatio`（自己 + 存活兄弟血量比的平均值），一人掉血会同时影响双方节奏。
- 一个兄弟死亡后另一个进入 `Phase2`：攻速更快、`BigAttackLimit` 从 7 变 11/29，会追加双发/大范围招式
  （灾祸 30 连冲刺斩、灾难重拳爆发）；死亡模式里 Supreme Calamitas 的 `respawnBro` 还允许兄弟复活。
- 主 Boss Supreme Calamitas 不存在时，两个兄弟直接自毁退场。

## 本项目的采用
- HTML 预览 `Tools/Preview/goddess-rig-swing.template.html` 的月牙刀光改为参考灾祸的
  f6/f11 月牙形状：按 `sin(π·u)^0.72` 收尖两端、0.30 宽度的青蓝外月牙 + 0.13 宽度的白青内芯 + 亮边，
  取代原先从手部铺开的扇形色块；后臂绘制顺序改到躯干/头发之后，左手不再被长发遮住。
- 后续可继续沿用：C# 侧可加 `oldPos` 残影与武器 Glow 叠层；双 Boss 合战可把女神/虫子的站位改成
  目标两侧换边 + 上下错位绕行，并在一方死亡时给存活者加二阶段提速。

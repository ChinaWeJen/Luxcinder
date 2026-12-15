# 纵火者（Arsonist）重做计划

## 目标

把现有的「所有箭变爆炸箭」升级成 **烈焰箭 + 回旋镖抛弓 + 燃烧目标爆燃** 的三段式武器。
核心手感：先用箭把敌人点着、在地上留火，再把弓当回旋镖掷出去穿透、对燃烧目标打出额外伤害并引爆。

## 玩法

- **左键**：烈焰爆炸箭（保留原功能），命中/撞墙留下小火场，给目标挂 `OnFire`。
- **右键**：把弓当回旋镖掷出（26 帧自定义动作：垂手 → 过肩后拉 → 甩出 → 收手；甩到位那一帧才真正离手）：
  - 去程直线穿透、回程自动飞回手里；
  - 对每个敌人一次伤害（`localNPCHitCooldown = 90`）；
  - 命中纵火灼烧（`ArsonistBurn`）中的敌人：伤害 ×1.6，并在目标脚下引爆一个大火场；
  - 爆燃只认纵火者自己的灼烧（箭 / 火场挂上），普通 `OnFire` 或第一发抛弓本身不触发；
  - 飞过火场时「引燃」自己，火尾变白热、附加 `OnFire3`。
- **抛弓期间**：手上是空的（`noUseGraphic` + 手绘层），弓不在手上；闲置时也不手持、不漂浮（只在射箭 / 抛弓 / 飞行时出现）。
- **回程必定回手**：去程 34 帧后进入回程，每帧续住 `timeLeft`，不再靠总寿命 90 帧半路超时自灭；离得越远追得越快。
- **限制**：右键消耗 1 支箭，2.5 秒冷却；场上最多 4 个火场；火不烧方块。

## 数值

| 参数 | 数值 |
|---|---|
| 弓伤害 | 26 |
| 箭：命中火场 | 面板 25%，持续 150 帧，每敌 60 帧一跳 |
| 回旋镖 | 面板 100%，穿透，去程/回程各命中同一敌人一次 |
| 对燃烧目标 | ×1.6 伤害 + 0.35× 面板的火场爆炸 |
| 火场上限 | 4 |
| 冷却 | 150 帧 |
| 抛弓耗箭 | 1 |

## 文件

```
Content/Items/QuenchedSeries/Arsonist.cs         # 弓 + 烈焰箭（保留现有 ArsonistArrow 贴图路径）
Content/Players/ArsonistPlayer.cs                # 右键监听、冷却、BowInFlight
Content/Players/ArsonistHandLayer.cs             # 手持弓绘制（抛出时隐藏）
Content/Projectiles/QuenchedSeries/ArsonistBoomerang.cs
Content/Projectiles/QuenchedSeries/ArsonistFirePatch.cs
```

## 渲染

- 回旋镖：弓本体旋转 + 贴图边缘荧光（把弓贴图沿 8 方向偏移叠两圈加色荧光，贴着轮廓/透明 `.` 位置发亮，无任何拖尾）+ `Lighting.AddLight`。
- 火场：前 14 帧 `FireBurst.fx`（橙红火团 + 火环 + 火舌 + 火星，不混白）爆开，之后低矮的橙色 bloom + 火星 dust 持续燃烧。
- 命中燃烧目标：小范围屏幕震动 + 爆燃音效。
- 抛弓动作：`ArsonistHandLayer` 在 `ThrowPending` 期间改用手部位置 + 手臂摆动角画弓，出手后由回旋镖弹幕计数隐藏，形成“空手—飞回”的完整动作。

## 先例

- 抛弓动作曲线沿 `WickedBloodDaggerPlayer.UpdateThrowAnimation` 的“垂手 → 背后上方 → 瞄准角 → 收回”骨架，改成 26 帧的轻量版；
- 回旋镖去掉所有拖尾 shader，改为贴图轮廓荧光；火场爆点保留 `FireBurst.fx`（骨架借用已验证的 `BombardBurst.fx`，去掉混白白热核换成橙红火团）。

## 同步

- 抛弓与火场都由 `owner == Main.myPlayer` 生成，`Projectile.NewProjectile` 自动同步。
- 回旋镖的飞行、旋转、timeLeft 由引擎同步；火场尺寸/寿命走 `ai[0]`、`ai[1]`。
- `ArsonistPlayer.BowInFlight` 由 `ownedProjectileCounts` 自动回收，不依赖网络消息。

## 验收

1. 左键箭命中留下火场，火场能点燃经过的敌人。
2. 右键抛弓能直线飞出、穿透多个敌人并在回程飞回手里。
3. 对 `OnFire` 敌人：伤害明显更高，并在目标脚下爆出大火场。
4. 抛弓期间手上没有弓，回来恢复；切武器不会丢弓。
5. 多人：非 owner 不重复生成火场/爆炸。
6. `dotnet build -p:BuildMod=false` 无 error CS。

# 女神微光骨骼绑定 / 校验方法（避免再靠看图猜）

## 1. 先定骨骼链，再由贴图锚点反推长度
- 关节层级：`root(躯干) → neck → head`、`shoulder → elbow → wrist → palm(握点)`、两段腿、`palm → weaponTip`。
- 每张肢体部件贴图都有明确的 **prox（入关节像素）** 与 **dist（出关节像素）** 锚点：
  - 骨骼原生角度 `nativeAngle = atan2(dist.y - prox.y, dist.x - prox.x)`
  - 骨骼长度 `length = |dist - prox| × scale`
  - 绘制时以 `prox` 为原点旋转，使 `dist` 精确落在下一关节上。
- 禁止先拍一个“看起来差不多”的骨长再让贴图去凑；贴图锚点决定骨长。

## 2. 双手持刀 + 锚点校准（2026-12-19 v14）
- 青龙刀改为**双手持握**：右/主手在 `gripRest + gripOffset`，左/辅手锁在武器轴线上向后 `supportDistance` 的位置（待机 `30px`、蓄力 `34px`、挥砍 `24px`、余势 `22px`）：`support = grip - handDir × supportDistance`。
- 两条手臂都使用两段 IK：`肩 → 肘 → 手`，左右手都落在武器轴上，缩放统一 `bodyScale = armScale = legScale = 2.0`，`weaponScale = 1.8`。
- 当前实际部件映射（见 `Tools/Art/GenerateGoddessLimbLayers.ps1`）：
  - 左/后臂：上臂 `1.png`（`10×11`，锚点 `(5.5, 3.0) → (5.5, 9.5)`）+ 前臂连手 `1.5.png` 原图（`11×18`，锚点 `(4.0, 2.5) → (5.5, 15.0)`）。
  - 右/前臂：上臂 `2.png`（`12×15`，锚点 `(4.5, 6.0) → (5.0, 13.0)`）+ 水平镜像 `1.5.png`（`11×18`，按 `x → 11 - x` 镜像锚点 `(7.0, 2.5) → (5.5, 15.0)`）。
  - 修正了旧版小臂 `prox` 落在透明区（原 `(8.5, 2.5)` / `(2.5, 2.5)`）、以及髋部超出 `38×53` 躯干底边（原 `(16, 55)` / `(32, 57)`）的问题：现肩点 `Back (15.0, 25.0)` / `Front (29.0, 22.0)`，髋点 `Back (17.5, 47.5)` / `Front (29.5, 47.5)`（收进裙摆开衩内）。
  - 腿部锚点：左大腿 `(5.5, 2.0) → (5.0, 11.0)`、左小腿 `(5.0, 11.0) → (5.0, 25.0)`、右大腿 `(4.0, 1.5) → (5.5, 11.0)`、右小腿 `(5.5, 11.0) → (10.5, 20.5)`。
  - 头部与武器锚点：`headPivot = (23.5, 20.0)`（下巴正中蓝颈）；武器 `weaponPivot = (36.5, 40.0)`、`weaponNativeAngle = atan2(25, 26)`（43.88°，由 `y=20..45` 杆身中心拟合），护手/刀刃段保持 `guard=(49, 52)`、`bladeLength=133.12`。
- 挥砍（`DASH`）握位由 `(16, 6)` 收回 `(10, 2)`，使四组关键帧双臂 IK 伸展比保持在 `51%–88%` 自然弯曲区间，避免 `97%` 极限拉直。
- 绘制顺序：**腿 → 躯干/头 → 左/后臂（在躯干上、刀杆下）→ 武器 → 右/前臂（在刀杆上）**。

## 3. 数值校验（不靠肉眼）
HTML 预览内置 `validateRig` + `runRigSelfTest`：
- 对每个部件用实际绘制变换（含镜像负 scale 与旋转）计算 prox/dist 锚点世界坐标，和子关节世界坐标比对，求 `maxAnchorError`。
- 检查双臂 IK `rawDistance / (upper + lower)` 是否超界、是否触发收束。
- 关键帧伸展比（`v14` 校准后）：
  - `REST`：右 `57%` / 左 `88%`
  - `WINDUP`：右 `51%` / 左 `72%`
  - `DASH`：右 `76%` / 左 `73%`
  - `FOLLOW`：右 `59%` / 左 `67%`

## 4. 网上资料与动作修正（2026-12-19）
参考页面（`webfetch` 抓取）：
- Wikipedia《Guandao》https://en.wikipedia.org/wiki/Guandao ：偃月刀是重刃长柄武器，杆尾带配重；演练强调**双手持握、强斩击与连续回旋斩的动量**。
- Wikipedia《Polearm》https://en.wikipedia.org/wiki/Polearm ：长柄武器双手在杆上分开握持以获得杠杆与角动量，适合挥砍。
- 中文维基《偃月刀》https://zh.wikipedia.org/wiki/偃月刀 ：刀身重，斩劈威力大，以腰胯和全身带动而非单靠手臂。
- Wikipedia《Inverse kinematics》https://en.wikipedia.org/wiki/Inverse_kinematics ：肢体是刚体段+关节的 kinematic chain，成功动画必须遵循拟人关节限制，并避免帧间 IK 解跳变（本实现固定肘部 pole 方向 + 解析双骨 IK + 过伸时整组平移；臂长与躯干同 scale 1.9，双手目标保持在臂展 60%~90% 的自然弯曲区间，避免 <40% 的极限折叠）。
- Wikipedia《Twelve basic principles of animation》https://en.wikipedia.org/wiki/Twelve_basic_principles_of_animation ：采用 anticipation（沉胯后引）、slow in/out（缓起—加速—缓收）、arc（刀尖圆弧/月牙）、follow through & overlapping action（余势、头部反向滞后、腿部重心）、timing（重刀慢蓄快斩）。

落地到动作参数：
- 握距改为 `supportDistance = 36px`：右手靠近刀刃护手一侧，左手沿杆向杆尾方向分开，形成真正双手杠杆握法。
- 预备：重心后移下沉 `offset(-12, +5)`、后倾 `lean -0.26`、屈膝，双手把刀抬到右上方 `weapon -0.95`（待机 `weapon -0.35`，刀尖同样指右上）。
- 斩击：蹬地前冲 `offset +32`、前倾 `+0.30`，刀从右上扫到右下 `weapon +1.08`，前腿承重、后腿拖后。
- 余势/收势：继续到 `weapon +1.18 / offset +38` 再缓速回正；头部略微反向抵消躯干倾斜以保持盯住目标。
- 缓动函数从单一 smoothstep 改为 easeInOutCubic（蓄力/收势）、快起后缓出的分段 slash 曲线、easeOutCubic（余势）。

## 5. 后续动作检查清单
1. 新增姿势先跑 `runRigSelfTest`，要求 `maxAnchorError < 0.01` 且 `clampedSamples == 0`。
2. 检查关节角速度连续性：相邻 tick 的 elbow/wrist/weapon 角度变化不要突变（特别是蓄力转挥砍那 1–2 帧）。
3. 肘部 pole 方向固定（正面持刀朝向身体外下方），避免 IK 解在拐点翻面。
4. 手部不要独立于武器轴乱转；手随握点旋转 + wrist IK 收拢即可。
5. C# 与 HTML 两套预览必须同步同一组锚点/scale/长度常量。

# 冰雷天闪落地记录（冰虫第二个开场技能）

当前触发位置：双 Boss 合战阶段二 Solo（女神退场）开场由 `FrostOrbit` 结束后自动接入；之后阶段二 Solo 期间每次冲撞连招结束回 `Burrowing` 时有 15%（`SoloUltimateChance`）低概率直接再次触发 `FrostSkyStrike` 作为大招（单虫测试用 `EnableLegacySkillsForTesting()` 开启）。阶段二 Solo 奇数轮冲撞结束后改走 `FrostArcDive`（见 `goddess-worm-duo-encounter.md`），其 1.5 秒内每 3 tick 动态 `[!]` 雷击（末雷与虫到达同 tick 落完）直接复用本文件的 `FrostSkyLightning`（64px、42t 预警 + 14t 落雷、伤害 26），不改变本文件的四轮雷区流程。

来源：
- 机制参考 Undertale Wiki《Asriel/In battle》的 **Shocker Breaker / Shocker Breaker II**（https://undertale.wiki/w/Asriel/In_battle）：`[!]` 雷电预警方格、粗柱子闪电、交替条纹与横扫。
- 传送门特效复用冰之吻（`Content/Items/Mission/IceDagger.cs`）的 `IceRiftPortalFx` 双弹幕（`ai0=0` 开启，`ai1=0` 主圆 / `ai1=1` 侧椭圆）。
  - 漩涡重做（2026-12-19）：仅改 `Assets/Shaders/IceRiftPortal.fx` 的核心漩涡（外圈精灵环/光晕/粒子/开合尺寸与 C# 绘制全不动）——由单层噪声旋涡改为 **3 臂对数螺旋 + 逆向细丝 + 中空黑眼与冰蓝眼环 + 径向流光**，整体轮廓、rim/halo 与 `uProgress`/`uTime` 契约不变；原因：DxP 要求只换漩涡样子、不换传送门整体。`IceRiftPortal.xnb` 已用 `Tools/fxc/rebuild-xnb.ps1` 重建。
- 粗柱雷电 shader：`Assets/Shaders/FrostThunderPillar.fx`（`LuxShader.FrostThunderPillar` 注册，`fxc /T fx_2_0` + `rebuild-xnb.ps1` 生成 `.xnb`）；形状参考 Asriel 雷电截图：近垂直粗白柱 + 冰蓝边缘亮带 + 锯齿边 + 侧边细电弧。
- 进出传送门的身体逻辑参考 Infernum 神吞 `DoGSegmentBehaviorOverride.cs` 的 `BodySegmentFadeType.EnteringPortal` / `ApproachAheadSegmentOpacity`（逐节淡出/淡入）；进门运动同时参考 `DoGPhase2HeadBehaviorOverride.cs:1128-1141` 的持续加速飞入（`flySpeed = Clamp(velocity.Length()*1.045, 40, 180)`，接触传送门后不转向、不停顿，沿当前速度方向继续走），横冲前的固定传送门 + 预判瞄准线 + 从传送门朝 Destination 冲出参考 `DoGChargeGate.cs`（`DoGChargeGate` 的 80% 瞄准时间、`Lerp(0.1).MoveTowards(5px)` 平滑、前导 `(36, 27)`）。

流程（FrostOrbit 720 tick 结束后自动进入 `AttackState.FrostSkyStrike`，总 472 tick）：
1. **飞向传送门**（tick 1–32）：传送门开在**屏幕最左上角**（`Main.screenPosition + 内缩 (直径/2 + 24px)`，服务器按标准 1920×1080 从玩家中心换算；直径 **240px**），冰虫以最高 80 px/tick 直飞过去。传送门不再瞬间出现：`IceRiftPortalFx` 的 `OpeningOpen` 改为 24 tick，`Progress` 与 `openScale` 用 SmootherStep 从 0 成长到 1，外环/核心/涟漪/粒子同步由小变大（冰之吻共用同款成长动画）。
2. **穿入传送门**（飞行结束后 74 tick）：飞行阶段用转向马达（速度方向 = `_turn.Heading`）持续朝出口传送门飞，速度按 `distance / remainingTicks` 调度，恰好在飞行 32 tick 末尾抵达传送门；接触传送门那一 tick 记录**实际来向** `_skyEntryDirection = 归一化(_incomingVelocity)`（不再硬掰成固定的 (-1,-1) 斜向），随后进门阶段以 **48 px/tick 沿同一方向直接穿过传送门**——不转向、不停顿、不减速，和 Infernum 神吞进门时继续沿当前速度方向飞一致，因此传送门处没有折角与甩尾。体节按 `EnteringPortal` 规则使用 `_skyEntryDirection` 沿实际进门方向随距离逐节淡出，约 3552px 行程足够把 3222px 长链完全送过传送门；进门及隐藏/冲锋阶段 `GetBodyWave` 返回零（屏蔽身体波与尾部弹簧偏摆）。`_skyEntryDirection` 随 ExtraAI 同步，进门结束后后面的隐身/横冲/雷区全部按 `_skyFlyStartTick` 顺延。
3. **幕间传送到右侧出口**（tick 69–144）：全虫隐身（身体 opacity=0），以 ≤98 px/tick 滑到玩家右侧 **70 格**的出口并转成水平朝左；到达后把轨迹整成出口后的水平直线。
4. **DoG 式传送门现身冲锋**（起点为隐身阶段结束后的 `CurrentSkyChargeStartTick`）：开冲前 **30 tick（0.5 秒）** 显示与冰锥同款的 **DoG 式三层细预警线**（见 `FrostBitingGiantWormHead.DrawFrostSkyChargeWarning`）。预警开始即把右侧出口传送门（`IceRiftPortalFx`）**固定生成在玩家右侧 `FrostSkyPortalInOffsetX` 处，整段预警与冲锋期间绝不再移动**；同时锁定初始 Destination = `PredictFrostSkyChargeTarget(target.Center, target.velocity)`（`target.Center + velocity * (36, 27)`）。此后预警线只围绕固定传送门与移动的 Destination 更新：前 **80%**（24 tick）每 tick 按 DoGChargeGate 规则 `Destination = Lerp(Destination, ideal, 0.1).MoveTowards(ideal, 5px)` 平滑追踪玩家预判点，最后 **20%**（6 tick）冻结——玩家在最后 0.2 秒有真正躲避窗口。隐身虫体滑到固定传送门中心并随瞄准方向转头。开冲那一 tick 计算 `_chargeDirection = SafeNormalize(Destination - 传送门中心)`（可斜向，不再是固定水平横扫），走廊长度沿该方向重测，同时在尽头 `传送门中心 + _chargeDirection * GetFrostSkyChargeTravel(corridor)` 开启尽头传送门；隐身阶段每 tick 把 `_bodyTrail` 重排成沿 `传送门 -> Destination` 的直线（预先把所有体节关节转直），冲锋阶段 `GetBodyWave` 返回零（不叠加身体波/尾部偏摆），保证冰虫从传送门朝锁定 Destination **整条身体笔直冲出**，体节按 `ApproachAheadSegmentOpacity` 沿该方向逐节从出口淡入（透明度按冲锋方向投影）。最后 8 tick 头与可见身体一起淡入尽头传送门；之后整条虫暂时不在场上，隐身滑到玩家下方等待。
5. **第一轮雷电区**（右 → 左出现）：从 `CurrentSkyChargeStartTick` 起，每 **5 tick** 亮起一个 `!` 预警，顺序由右向左（column 0 在最右，依次向左）；每格 **10 格正方形（160px）**、空隙 10 格、间距 20 格（320px），数量按走廊长度动态计算（500 格上限时 25 个）。每个 `!` 预警 **30 tick（0.5 秒 = `FrostSkyRound12WarningTicks`）** 后落雷，落雷持续 14 tick（伤害 26，同一水平高度）。
6. **第二轮雷电区（相反位置，左 → 右出现）**：第一轮最后一个 `!` 出现后 **+5 tick（`FrostSkyRound2DelayAfterRound1 = FrostSkyZoneSequenceIntervalTicks`）** 立刻接上 round2 的 `!` 预警——`!` 的出现节奏保持每 5 tick 一个不断档（右→左走完后下一格从左端开始右→左反向变成左→右），因此 round2 第一道雷正好在 round1 最后一道雷出现后 **5 tick** 落下（两轮雷击波在 14 tick 持续期内自然交叠）；顺序由左向右（最左的相反空隙先出现，依次向右），数量按走廊长度动态计算（500 格时 24 个）；第一轮位置成为空隙。每个 `!` 同样预警 30 tick + 落雷 14 tick。
7. **第三轮（缩小横扫·右→左，0.5 秒）**：第二轮最后一个 `!` 出现后 **+17 tick**（30 预警 +14 落雷 +15 间隔（0.25 秒）− 42 横扫预警 = `FrostSkyRound3DelayAfterRound2`）开始预警，因此 round3 第一道雷落在 round2 最后一道雷结束后的 **0.25 秒（15 tick）**；每 2 tick 从右向左生成；格子 **5 格正方形（80px）**、空隙 **5 格（80px）**，间距 10 格（160px），同一水平高度。42 tick 预警 + 12 tick 落雷；首雷开始到末雷结束 30 tick（0.5 秒）。
8. **第四轮（相反·左→右，0.5 秒）**：round4 预警开始 = round3 预警开始 **+18 tick（0.3 秒）**（`FrostSkyRound4DelayAfterRound3 = 18`；由于两边预警同为 42 tick，round4 **第一道雷正好在 round3 第一道雷落下后 0.3 秒落下**，与 round3 横扫后段重叠）；每 2 tick 自左向右生成；占第三轮空隙（横向错开 5 格），同一水平高度；同样 42 tick 预警 + 12 tick 落雷，30 tick（0.5 秒）扫完。
9. 第四轮结束后，在玩家下方恢复现身并切回 `Burrowing` 进入冲撞连招；总时长由 `GetFrostSkyStrikeDurationTick(CurrentSkyRound4WarningStartTick)` 动态计算。

粗柱雷电贴图与绘制：
- 两张贴图：`Assets/Textures/Particles/FrostThunderPillar.png`（白柱，384×1024，桌面 `Thunder.png`）与 `Assets/Textures/Particles/FrostThunderArcs.png`（像素风电弧主柱 **4 帧横向帧表 1536×1024，单帧 384×1024**，桌面 `FrostThunderArcs_frames.png`，由 `Tools/Art/GenerateFrostThunderArcFrames.ps1` 在 96×256 网格绘制后最近邻放大 4 倍）。
  - 宽度收窄（2026-12-18）：电弧柱只占 96 格中的 `x=40..55`（16 格 = **64px** 包围盒，平均实体宽约 44px），与 10 格雷区的 `!` 图标绘制宽度（`clamp(zoneSize*0.40, 26, 64)=64px`）一致，5 格雷区随四边形缩放为 32px；生成脚本每帧仍保留锯齿折角、外侧 1 格回声弧和底部落点爆裂帧变化。
  - 参考：Undertale Wiki《Asriel/In battle》Shocker Breaker（https://undertale.wiki/w/Asriel/In_battle）与本地实机截图；Undertale 原版彩色残影柱是**平涂实心大块折线柱体 + 少量硬拐角细电弧回声 + 命中地面时向两侧炸开的粗像素爆裂冠形**，没有随机细毛边和刻痕。
  - 改法：主柱用少量大折角阶梯轮廓，外侧只留几根 1 像素宽斜折回声弧与少量方形火花；**每帧改变柱体折角抖动、细弧位置和底部命中地面的反馈形状**（4 帧底部爆裂尖刺方向/长度/碎像素不同，落在贴图底边即雷区中心 `center.Y`）。原因：旧版近看像噪点描边且底部无落点反馈，像素块+帧动画更贴近原版命中地面的动感。
  - 动画：`FrostSkyLightning.ArcFrameCount = 4`、`ArcFrameTicks = 2`，`GetArcFrameIndex(strikeTick) = ((tick-1)/2)%4` 每 2 tick 切一帧循环；`DrawTexturedPillar` 用 `frameIndex * frameWidth` 的源矩形绘制，随电弧残影 `arcFade` 一起淡出。
- 四边形宽度直接绑定 `!` 图标宽度：`GetAlertIconSize(size) = clamp(size×0.40, 26, 64)`，`GetFrostSkyPillarWidth(size) = 图标宽 × 6`（电弧剪影占 64/384，乘 6 后包围盒宽正好等于图标宽）；10 格雷区四边形 384px、电弧 64px，5 格雷区四边形 192px、电弧 32px。
- 雷电柱不再停在 `!` 雷区中心：`MeasureFrostSkyPillarGroundY` 从雷区中心向下按 8px 步进（命中后 1px 精修），以 `!` 图标宽度（`ceil(GetAlertIconSize)` px）做 `Collision.SolidCollision` 竖带探针，遇到物块就停在物块顶面；`ComputePillarQuad` 让贴图顶端仍超出屏幕上沿、底端落在该物块顶面（最大下探 4096px 兜底），底部爆裂帧、光晕与流动带一起落到真正落点。白柱横向按 `WhitePillarWidthScale = 0.15`（10 格雷区可见宽约 29px、5 格雷区约 15px），比电弧柱更细。
- 白柱在前 5 tick 显示并淡出（`GetWhitePillarFade`），第 6 tick 起完全消失；后层冰蓝电弧柱完整露出作为雷电残影，并在剩余落雷时间内淡出（`GetArcAfterimageFade`）。总 12/14 tick 伤害时序不变。
- 贴图/烘焙地图/shader 缺失时回退旧的纯纹理叠放，再缺则回退像素闪电。
- 预警格 `[!]` 图标使用 `Assets/Textures/Particles/FrostSkyAlert.png`（桌面 `1.png` + `2.png` 拼成的 40×20 两帧表），每 5 tick 切帧；**不再叠加正弦亮度闪烁**（帧贴图本身就是动画），改为在 `!` 图标正方形外圈绘制 5 层由亮到暗的冰蓝荧光方环（`DrawAlertGlow` / `DrawSquareRing`，加色叠层）提高辨识度。
- 冰锥预警细线方向锁定后，线长改为 `传送门到玩家距离 + 3200px`，沿射线穿过玩家并一直延伸出屏幕外。

## 左上传送门错过时的额外绕圈
- `FrostSkyStrike` 刚开始（timer 1）在左上角生成传送门时，检查头部当前朝向（`_turn.Heading`）与“头部→传送门”方向夹角：`IsFrostSkyPortalApproachAligned` 要求点积 ≥ `FrostSkyPortalApproachDot = 0.95`（约 18°）。
- 若未对准（默认开场在第 720 tick 的轨道切线上，头部在下方朝右，未对准），**不硬掰头**：继续按 `FrostOrbit` 同一半径/速度绕玩家转，直到切线自然对准传送门（默认约 timer 44 起飞，延迟约 43 tick）或达到 `FrostSkyMaxApproachWaitTicks = 110` 安全上限。
- 起飞后飞行阶段仍持续 `FrostSkyFlyTicks = 32`，随后进门/隐身/横冲/四轮雷区全部按 `_skyFlyStartTick` 顺延；`_skyFlyStartTick` 随 ExtraAI 同步。
- 出发传送门生成时统一带 `FrostSkyDeparturePortalExtraHoldTicks = 160` 保持时间（`IceRiftPortalFx` 读取 `ai[2]` 延长 OpeningHold），避免绕圈/进门期间提前消失。
- 整条虫进完门（hidden 阶段开始）时不再 `Kill()` 传送门，而是 `CloseFrostSkyDeparturePortals()` 把 `ai[0]=2`（`IceRiftPortalFx` 新增 Closing 模式）：关闭计数 `localAI[1]` 从 0 走到 `ClosingFadeTicks = 40`，`Progress = 1 - SmootherStep(close/40)` 同时驱动 shader 收缩与精灵环缩小，40 tick（约 0.67 秒）内渐缩渐隐消失；`netUpdate = true` 同步给客户端。

## 按北巷子 AE 烘焙风格重做电弧（2026-12-18）
- 参考项目内北巷子代码：`Content/Menu/MenuWallpaperMotion.cs` + `Assets/Shaders/MenuWallpaperMotion.fx`（AE 导出静态分层 art map → 烘焙 RG16 行程时间 flow map → shader 只做分层采样/区域门控/预乘 alpha 合成；`Tools/GenerateMountainSkyMotion.py` 做离线 atlas）；以及 `Assets/Shaders/UIFog.fx` / `WindowMist.fxh` 的共享函数与预乘输出约定。另参考 `Documents/SHADER_CONVENTIONS.md` 的 AE 烘焙、屏幕式合成、`Inside()`、预乘 alpha 约定。
- 本机没装 AE 软件，按他的管线用 `Tools/Art/GenerateFrostThunderBakedMaps.ps1` 离线烘焙等效图层（保留原像素剪影，不引入运行时噪声生成）：
  - `Assets/Textures/Particles/FrostThunderEnergy.png`（1536×1024，4 帧）：R=本体、G=能量脉络、B=落点爆裂、A=边缘描边；
  - `Assets/Textures/Particles/FrostThunderFlow.png`（384×1024）：RG 打包 16-bit 竖向行程时间、B=分股相位；
  - `Assets/Textures/Particles/FrostThunderGlow.png`（1536×1024，4 帧）：R=近层模糊光晕、G=远层柔光（AE 式 glow 预烘焙，shader 不实时采样模糊）；
  - 原 `FrostThunderArcs.png` 作为 Bed 剪影、`FrostThunderPillar.png` 作为前层白柱。
- `Assets/Shaders/FrostThunderPillar.fx` 改为 `MenuWallpaperMotion.fx` 同款写法：`texture uX; sampler X : register(sN)` 绑定 5 张图，`ScreenAdd(acc + (1-acc)*color*amount)` 逐层合成，输出预乘 alpha `float4(light*alpha, alpha)`（切到 AlphaBlend，避免裸 Additive 把冰蓝高光削成白），用 `SoftNoise` 给流动带做脉动扰动；`.fxbuild.json` 带 `NoPreshaders: true`，xnb 由 `rebuild-xnb.ps1` 重建。
- `FrostSkyLightning.DrawBakedPillar` 绑定 `uBed/uFlow/uEnergy/uGlow/uNoise` + `uFrame/uTime/uSeed/uIntensity`，电弧用 AlphaBlend 绘制、白柱随后 AlphaBlend 叠在前面；地图或 shader 缺失时回退旧纹理叠放，再缺则像素闪电。桌面预览：`FrostThunderAE_preview.png`（4 帧窄电弧）、`FrostThunderAE_stacked.png`（白柱更细的前后叠放），窄版源帧表 `FrostThunderArcs_frames.png` / 4 格并排 `FrostThunderArc_frames_preview.png`。

## 走廊动态延展（遇到物块 / 最多 500 格）
- `MeasureFrostSkyCorridorLength`：从固定右侧出口中心沿 `_chargeDirection`（指向锁定 Destination）按 16px 采样（16×16 探针），遇到 `Collision.SolidCollision` 立即停止，最多 500 格（8000px）；结果存入 `_skyCorridorLength` 并随 ExtraAI 同步。
- 横冲距离 `GetFrostSkyChargeTravel` 与时长 `GetFrostSkyChargeTicks` 由走廊长度推导（速度从 9 加速到 42 px/tick）；尽头传送门放在实际冲锋终点；四轮雷区**保持水平不斜**：所有 `!` / 落雷区仍按 `_skyChargeStart.X` 向左排成一排、`Y = _skyChargeStart.Y`，不随斜向冲锋旋转。
- 雷电伤害判定：`FrostSkyLightning.Colliding` 改为沿可见雷电柱的整条竖列判定（横向宽度 = `GetAlertIconSize(ZoneSize)`），从雷区中心上方一直覆盖到 `MeasureFrostSkyPillarGroundY` 测得的物块顶面；`CooldownSlot = ImmunityCooldownID.Bosses`。原因：旧判定只有 `!` 雷区中心小方块，玩家在可见柱体的上/下方时看起来被雷劈中却没有伤害。
- 落雷音效：使用 `Assets/Sounds/Boss/FrostBitingGiantWorm/Thunder.ogg`（来自桌面下载 `thunder.ogg`），`FrostSkyLightning.AI` 在 `localAI[1] == 1` 首次落雷时通过 `SoundEngine.PlaySound` 播放一次；`SoundStyle` 设为音量 0.55、`PitchVariance = 0.12`、`MaxInstances = 0`（不限制实例数，确保每道雷都播一次、不会被旧实例顶掉）。
- 四轮雷区列数按实际冲锋距离动态计算：
  - 第 1 轮 `floor((travel - 10格) / 20格) + 1`，沿路经过时逐列生成；
  - 第 2 轮相反位置同理（错开半格）；
  - 第 3/4 轮按 5 格格 / 5 格空隙的 10 格间距算出对应列数。
- 轮次时间按实际列数动态推导：第 1 轮从 `CurrentSkyChargeStartTick` 起每 5 tick 一个 `!`（右→左，30 tick 预警 + 14 tick 落雷）；第 2 轮 = 第 1 轮最后一个 `!` + 5（与上一轮同节奏无缝接上，round2 第一道雷 = round1 最后一道雷 +5 tick；左→右，每 5 tick 一个、30 tick 预警 + 14 tick 落雷）；第 3 轮 = 第 2 轮最后一个 `!` + 17（round2 最后一道雷结束后 0.25 秒）；第 4 轮 = 第 3 轮预警开始 + 18（round3 第一道雷落下后 0.3 秒）；总时长 = 第 4 轮预警开始 + 42 + 30 + 18。
- 第 3/4 轮横扫窗口固定为 0.5 秒（30 tick，落雷 12 tick，18 tick 内扫完全部列）：`GetFrostSkySweepStrikeOffset(order, columns)` 把列序映射到 0–18 tick 偏移（10 列时正好每隔 2 tick，列数更多时同一 tick 可落多列），保证无论走廊多长都在 0.5 秒内扫完。
- 在 500 格空场地测试下：冲锋 192 tick（7986px）、总时长 624 tick、第 1/2/3/4 轮列数为 25/24/50/49；另有 `FrostSkyCorridorStopsAtSolidBlocks` 验证前方 120 格处放物块时走廊只延展到约 119 格。

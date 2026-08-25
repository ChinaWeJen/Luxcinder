using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.StiltSpiderPrototype
{
    /// <summary>
    /// 高脚蜘蛛 Boss 原型（几何色块占位）
    /// 需求对齐版：
    /// - 正面朝屏幕：不侧身、不爬墙
    /// - 6 条腿（左右各 3 条），腿外张撑地
    /// - 身体底边离地 10 格（160px）
    /// - 站立整体宽高比约 3:4（包含腿）
    /// - 步态：脚点锁定 -> 抬脚 -> 落脚（减少"滑行拖腿"）
    /// </summary>
    // [AutoloadBossHead] // 临时禁用：头部贴图文件缺失
    public class StiltSpiderPrototype : ModNPC
    {
        public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.StiltSpiderPrototype;

        #region 常量

        // 身体本体（不含腿）
        private const int BodyWidthTiles = 6;
        private const int BodyHeightTiles = 8;
        private const float BodyWidthPx = BodyWidthTiles * 16f;
        private const float BodyHeightPx = BodyHeightTiles * 16f;

        // 离地高度：地面->身体底边
        private const int ClearanceTiles = 10;
        private const float ClearancePx = ClearanceTiles * 16f;

        // 站立轮廓宽高比（包含腿）：3:4
        private const float StandingHeightPx = BodyHeightPx + ClearancePx;
        private const float StandingWidthPx = StandingHeightPx * 3f / 4f;
        private const float StandingHalfWidthPx = StandingWidthPx * 0.5f; // 13.5格/2 = 6.75格 = 108px

        // 水平追击
        private const float MoveMaxSpeed = 5.0f;
        private const float MoveAcceleration = 0.22f;
        private const float MoveDeceleration = 0.28f;

        // 身体高度跟随（弹簧）
        private const float HeightFollowStrength = 0.20f;
        private const float HeightMaxSpeed = 12f;

        // 腿
        private const int LegsPerSide = 3;
        private const int SideCount = 2; // 0=左，1=右
        private const int LegCount = LegsPerSide * SideCount;

        // 腿长：必须覆盖"离地 10 格 + 外张"，这里给足裕量
        // 让腿在"站立离地 10 格"时依然有明显膝关节折角：总长需要显著大于髋->脚距离
        private const float LegUpperLength = 158f;
        private const float LegLowerLength = 142f;
        private const float LegReachMargin = 18f;

        private const float StepTriggerDistanceBase = 48f;
        private const float StepEmergencyDistanceBase = 110f;
        private const float StepSpeed = 0.075f;
        private const float StepLift = 22f;
        private const float StepPredictFrames = 14f;

        // 用于让步态更像蜘蛛：每次落脚会略微"向前"一点
        private const float StepLead = 18f;

        // 临时调试：显示跳跃地形采样与判定（F9 切换）
        private static bool _debugHopEnabled;
        private static bool DebugHop => _debugHopEnabled;

        #endregion

        #region 状态

        private enum AIState
        {
            Marching = 0
        }

        private AIState CurrentState
        {
            get => (AIState)NPC.ai[0];
            set => NPC.ai[0] = (float)value;
        }

        private int Timer
        {
            get => (int)NPC.ai[1];
            set => NPC.ai[1] = value;
        }

        #endregion

        public override string Texture => "Terraria/Images/NPC_" + NPCID.BlueSlime;

        private bool _legsInitialized;
        private float _legTime;
        private float _cachedMoveDir = 1f;
        private bool _supportInitialized;
        private float _smoothedSupportGroundY;
        private bool _clearanceInitialized;
        private float _smoothedClearancePx;
        private bool _posInitialized;
        private Vector2 _lastPos;
        private int _stuckTimer;
        private int _hopTimer;
        private int _hopCooldown;

        // Debug：跳跃地形采样
        private bool _debugHopHasProbe;
        private readonly Vector2[] _debugHopProbeWorld = new Vector2[4]; // 0=当前支撑, 1~3=前方采样
        private float _debugHopRise;
        private float _debugHopDrop;
        private float _debugHopRough;
        private bool _debugHopTargetBelow;
        private bool _debugHopTryingMove;
        private bool _debugHopHasSupport;
        private bool _debugHopShouldHop;
        private readonly Vector2[] _footWorld = new Vector2[LegCount];
        private readonly Vector2[] _stepFromWorld = new Vector2[LegCount];      
        private readonly Vector2[] _stepToWorld = new Vector2[LegCount];        
        private readonly float[] _stepProgress = new float[LegCount];
        private readonly bool[] _stepping = new bool[LegCount];
        private readonly float[] _supportYBuffer = new float[LegCount];
        private readonly int[] _stepCooldown = new int[LegCount];
        private readonly int[] _stepId = new int[LegCount];

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            NPCID.Sets.DangerDetectRange[Type] = 1600;
            NPCID.Sets.MustAlwaysDraw[Type] = true;
        }

        public override void SetDefaults()
        {
            NPC.width = (int)BodyWidthPx;
            NPC.height = (int)BodyHeightPx;
            NPC.damage = 24;
            NPC.defense = 10;
            NPC.lifeMax = 3000;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath14;
            NPC.value = Item.buyPrice(gold: 1);
            NPC.knockBackResist = 0f;
            NPC.aiStyle = -1;

            NPC.noGravity = true;
            // 大体型 Boss 用"核心碰撞"或无碰撞更自然；原型先走无碰撞路线
            NPC.noTileCollide = true;
            NPC.boss = true;

            _legsInitialized = false;
            _supportInitialized = false;
            _clearanceInitialized = false;
            _posInitialized = false;
            _stuckTimer = 0;
            _hopTimer = 0;
            _hopCooldown = 0;
            CurrentState = AIState.Marching;
        }

        public override void AI()
        {
            if (Main.netMode == NetmodeID.SinglePlayer &&
                Main.keyState.IsKeyDown(Keys.F9) && !Main.oldKeyState.IsKeyDown(Keys.F9))
                _debugHopEnabled = !_debugHopEnabled;

            if (!NPC.HasValidTarget)
                NPC.TargetClosest(false);

            if (!NPC.HasValidTarget || (uint)NPC.target >= Main.maxPlayers)
            {
                NPC.velocity *= 0.98f;
                NPC.velocity.Y -= 0.10f;
                if (NPC.timeLeft > 30)
                    NPC.timeLeft = 30;
                return;
            }

            Player target = Main.player[NPC.target];
            if (!target.active || target.dead)
            {
                NPC.velocity *= 0.98f;
                NPC.velocity.Y -= 0.10f;
                if (NPC.timeLeft > 30)
                    NPC.timeLeft = 30;
                return;
            }

            Timer++;

            // 1) 水平追击
            float toPlayerX = target.Center.X - NPC.Center.X;
            float desiredX = MathF.Sign(toPlayerX) * MoveMaxSpeed;
            if (MathF.Abs(toPlayerX) < 20f)
                desiredX = 0f;
            NPC.velocity.X = Approach(NPC.velocity.X, desiredX, MoveAcceleration, MoveDeceleration);

            // 卡住检测（用于越障跳跃）：用"实际位移很小 + 前方有碰撞 + 仍在尝试前进"判定
            if (!_posInitialized)
            {
                _lastPos = NPC.position;
                _posInitialized = true;
            }
            float movedX = NPC.position.X - _lastPos.X;
            _lastPos = NPC.position;

            float moveDir = MathF.Sign(desiredX);
            if (moveDir == 0f)
                moveDir = _cachedMoveDir;
            bool tryingMove = MathF.Abs(desiredX) > 1.2f;
            bool blockedAhead = tryingMove && IsBlockedAhead(moveDir);
            // 不用 desiredX==0 时的 velocity 判定，否则"撞墙时速度被压成 0"会导致永远不算卡住
            if (tryingMove && blockedAhead && MathF.Abs(NPC.velocity.X) < 0.35f && MathF.Abs(movedX) < 0.10f)
                _stuckTimer++;
            else
                _stuckTimer = Math.Max(0, _stuckTimer - 1);

            if (_hopCooldown > 0)
                _hopCooldown--;

            // 2) 更新腿（脚锁定步态）+ 估算支撑高度
            float rawSupportGroundY = UpdateLegsAndGetSupportGroundY(target);   
            float supportGroundY = rawSupportGroundY;
            if (!float.IsNaN(rawSupportGroundY))
            {
                if (!_supportInitialized)
                {
                    _smoothedSupportGroundY = rawSupportGroundY;
                    _supportInitialized = true;
                }
                else
                {
                    // 限制每帧支撑高度变化，避免某条腿测地面抖一下就把身体带着抖
                    const float maxDeltaPerTick = 10f;
                    float clamped = MathHelper.Clamp(rawSupportGroundY, _smoothedSupportGroundY - maxDeltaPerTick, _smoothedSupportGroundY + maxDeltaPerTick);
                    _smoothedSupportGroundY = MathHelper.Lerp(_smoothedSupportGroundY, clamped, 0.20f);
                }

                supportGroundY = _smoothedSupportGroundY;
            }
            else
            {
                _supportInitialized = false;
            }

            bool hasSupport = !float.IsNaN(supportGroundY);

            // 越障跳跃：无碰撞模式下，以"前方地形高度变化/深坑预测"为主；卡住计时作为兜底
            if (_hopTimer <= 0 && _hopCooldown <= 0 && hasSupport && tryingMove)
            {
                if (ShouldHopForTerrain(moveDir, supportGroundY, target, tryingMove, hasSupport) || _stuckTimer >= 18)
                    StartHop(moveDir, supportGroundY);
            }

            // 3) 根据支撑高度维持"身体底边离地 >= 10 格"
            float rawClearancePx = ComputeDesiredClearancePx();
            float clearancePx = rawClearancePx;
            if (hasSupport)
            {
                if (!_clearanceInitialized)
                {
                    _smoothedClearancePx = rawClearancePx;
                    _clearanceInitialized = true;
                }
                else
                {
                    const float maxDeltaPerTick = 14f;
                    float clamped = MathHelper.Clamp(rawClearancePx, _smoothedClearancePx - maxDeltaPerTick, _smoothedClearancePx + maxDeltaPerTick);
                    _smoothedClearancePx = MathHelper.Lerp(_smoothedClearancePx, clamped, 0.18f);
                }

                clearancePx = _smoothedClearancePx;
            }
            else
            {
                _clearanceInitialized = false;
            }

            if (_hopTimer > 0)
            {
                _hopTimer--;
                NPC.velocity.Y = MathHelper.Clamp(NPC.velocity.Y + 0.45f, -HeightMaxSpeed, HeightMaxSpeed);
            }
            else if (hasSupport)
            {
                float desiredTopY = (supportGroundY - clearancePx) - NPC.height;
                float error = desiredTopY - NPC.position.Y;
                float vyTarget = MathHelper.Clamp(error * HeightFollowStrength, -HeightMaxSpeed, HeightMaxSpeed);
                NPC.velocity.Y = MathHelper.Lerp(NPC.velocity.Y, vyTarget, 0.35f);
            }
            else
            {
                // 找不到地面时，缓慢下落
                NPC.velocity.Y = MathHelper.Clamp(NPC.velocity.Y + 0.25f, -HeightMaxSpeed, HeightMaxSpeed);
            }

            // 正面朝屏幕：不转身、不偏头；身体随水平速度轻微倾斜（观感优先）
            float targetRot = MathHelper.Clamp(NPC.velocity.X * 0.020f, -0.22f, 0.22f);
            NPC.rotation = NPC.rotation.AngleTowards(targetRot, 0.05f);
            NPC.spriteDirection = 1;
            NPC.direction = 1;
        }

        #region 腿与步态

        private float UpdateLegsAndGetSupportGroundY(Player target)
        {
            _legTime += 1f;

            for (int i = 0; i < LegCount; i++)
            {
                if (_stepCooldown[i] > 0)
                    _stepCooldown[i]--;
            }

            // 低速/停下时 velocity.X 会在 0 附近抖，直接取 Sign 会导致 moveDir 来回翻转 -> 目标落脚点抖动
            if (MathF.Abs(NPC.velocity.X) > 0.10f)
                _cachedMoveDir = MathF.Sign(NPC.velocity.X);
            else
            {
                float toTargetX = target.Center.X - NPC.Center.X;
                if (MathF.Abs(toTargetX) > 12f)
                    _cachedMoveDir = MathF.Sign(toTargetX);
            }
            if (_cachedMoveDir == 0f)
                _cachedMoveDir = 1f;
            float moveDir = _cachedMoveDir;

            bool canStep = MathF.Abs(NPC.velocity.X) > 0.2f;
            int stepCooldownFrames = GetStepCooldownFrames();

            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    int index = Index(side, leg);
                    Vector2 hip = GetHipWorld(side, leg);
                    Vector2 desiredFoot = FindDesiredFootSmart(side, leg, moveDir, target);

                    if (!_legsInitialized)
                    {
                        _footWorld[index] = desiredFoot;
                        _stepping[index] = false;
                        _stepProgress[index] = 0f;
                        _stepCooldown[index] = 0;
                        _stepId[index] = 0;
                        continue;
                    }

                    if (!canStep)
                    {
                        _stepping[index] = false;
                        _stepProgress[index] = 0f;
                        // 站立时优先"脚锁定"，只在脚点无效时才回正，避免停下后脚点自己乱跑/跨线
                        bool supported = Collision.SolidCollision(_footWorld[index] + new Vector2(-2f, 2f), 4, 4);
                        bool embedded = !IsFootSpaceClear(_footWorld[index]);
                        if (!supported || embedded)
                            _footWorld[index] = desiredFoot;
                        else
                            _footWorld[index] = Vector2.Lerp(_footWorld[index], desiredFoot, 0.02f);
                        continue;
                    }

                    if (_stepping[index])
                    {
                        _stepProgress[index] = MathF.Min(1f, _stepProgress[index] + StepSpeed);
                        float t = SmoothStep(_stepProgress[index]);
                        float lift = MathF.Sin(MathHelper.Pi * _stepProgress[index]) * StepLift;

                        float sideSign = side == 0 ? -1f : 1f;
                        float swingOut = GetSwingOut(leg);
                        float outAmount = MathF.Sin(MathHelper.Pi * _stepProgress[index]) * swingOut;
                        Vector2 stepped =
                            Vector2.Lerp(_stepFromWorld[index], _stepToWorld[index], t)
                            + (-Vector2.UnitY * lift)
                            + (Vector2.UnitX * (sideSign * outAmount));

                        // 抬脚外摆可能导致中途插进墙：如果嵌入则先去掉外摆；仍嵌入则退回上一帧脚点
                        if (!IsFootSpaceClear(stepped))
                        {
                            stepped =
                                Vector2.Lerp(_stepFromWorld[index], _stepToWorld[index], t)
                                + (-Vector2.UnitY * lift);
                            if (!IsFootSpaceClear(stepped))
                                stepped = _footWorld[index];
                        }

                        _footWorld[index] = stepped;

                        if (_stepProgress[index] >= 1f)
                        {
                            _stepping[index] = false;
                            _stepProgress[index] = 0f;
                            _footWorld[index] = _stepToWorld[index];
                            _stepCooldown[index] = stepCooldownFrames;
                        }

                        continue;
                    }

                    float dist = Vector2.Distance(_footWorld[index], desiredFoot);
                    bool groupA = IsTripodGroupA(side, leg);
                    bool phaseOk = IsTripodPhaseActive(groupA);
                    bool otherGroupStepping = IsAnyTripodGroupStepping(!groupA);

                    float triggerDist = GetStepTriggerDistance(leg);
                    float emergencyDist = GetStepEmergencyDistance(leg);
                    bool emergency = dist >= emergencyDist;
                    if (_stepCooldown[index] <= 0 && (emergency || (!otherGroupStepping && dist >= triggerDist && phaseOk)))
                    {
                        _stepping[index] = true;
                        _stepFromWorld[index] = _footWorld[index];
                        _stepToWorld[index] = desiredFoot;
                        _stepProgress[index] = 0f;
                        _stepId[index]++;
                    }
                    else
                    {
                        // "脚锁定"：不走步时不跟随身体滑动
                        // 若脚点落在空中（例如越过坑），则补种一次避免飘       
                        bool supported = Collision.SolidCollision(_footWorld[index] + new Vector2(-2f, 2f), 4, 4);
                        bool embedded = Collision.SolidCollision(_footWorld[index] + new Vector2(-2f, -2f), 4, 4);
                        if (!supported || embedded)
                            _footWorld[index] = desiredFoot;
                    }
                }
            }

            _legsInitialized = true;

            // 支撑高度：用中位数代替平均值，抗"单条腿测地面抖动"
            int count = 0;
            for (int i = 0; i < LegCount; i++)
            {
                if (_stepping[i])
                    continue;
                _supportYBuffer[count++] = _footWorld[i].Y;
            }

            if (count <= 0)
                return float.NaN;

            Array.Sort(_supportYBuffer, 0, count);
            if ((count & 1) == 1)
                return _supportYBuffer[count / 2];
            return (_supportYBuffer[count / 2 - 1] + _supportYBuffer[count / 2]) * 0.5f;
        }

        private Vector2 GetHipWorld(int side, int leg)
        {
            float sideSign = side == 0 ? -1f : 1f;

            // 脚的轮廓宽高比已由 StandingHalfWidthPx 控制；
            // 髋点更靠近身体本体边缘。
            float hipX = sideSign * (BodyWidthPx * 0.52f);

            // 腿的髋点靠近身体下方，否则离地 10 格时髋->脚距离太大，IK 会被迫拉直
            float hipY = BodyHeightPx * 0.30f;

            return NPC.Center + new Vector2(hipX, hipY);
        }

        private Vector2 FindDesiredFoot(int side, int leg, float moveDir)
        {
            float sideSign = side == 0 ? -1f : 1f;

            // 让腿呈"扇形外张"，不要平行排队：
            // 注意：站立时希望整体宽高比约 3:4（包含腿），因此以 StandingHalfWidthPx 为"外轮廓上限"
            float baseOut = StandingHalfWidthPx - 18f;
            float fan = leg switch
            {
                0 => 18f,
                1 => 0f,
                2 => -18f,
                _ => 0f
            };

            float lead = StepLead * (leg switch
            {
                0 => 1.10f,
                1 => 1.00f,
                2 => 0.90f,
                _ => 1.00f
            });

            float footX = NPC.Center.X + sideSign * (baseOut + fan) + moveDir * lead;

            // 从身体下方一定高度开始向下找地面
            float castStartY = NPC.position.Y + NPC.height + 40f;
            Vector2 start = new Vector2(footX, castStartY);
            float legReach = GetLegReach(leg);
            Vector2 foot = FindFootPoint(start, Vector2.UnitY, legReach + ClearancePx + 120f);

            return foot;
        }

        private static int Index(int side, int leg) => side * LegsPerSide + leg;

        private Vector2 FindDesiredFootSmart(int side, int leg, float moveDir) => FindDesiredFootSmart(side, leg, moveDir, target: null);

        private Vector2 FindDesiredFootSmart(int side, int leg, float moveDir, Player target)
        {
            float sideSign = side == 0 ? -1f : 1f;
            int index = Index(side, leg);

            // 站立时希望整体宽高比约 3:4（包含腿），因此以 StandingHalfWidthPx 为"外轮廓上限"
            float baseOut = StandingHalfWidthPx - 18f;
            float fan = leg switch
            {
                0 => 18f,
                1 => 0f,
                2 => -18f,
                _ => 0f
            };

            float lead = StepLead * (leg switch
            {
                0 => 1.10f,
                1 => 1.00f,
                2 => 0.90f,
                _ => 1.00f
            });

            float predict = NPC.velocity.X * StepPredictFrames;
            float baseX = NPC.Center.X + sideSign * (baseOut + fan) + moveDir * lead + predict;
            float castStartY = NPC.position.Y + NPC.height + 40f;
            Vector2 hip = GetHipWorld(side, leg);
            float targetOut = baseOut + fan;
            float legReach = GetLegReach(leg);
            float boneSum = MathF.Max(4f, legReach - LegReachMargin);
            float strideRange = MathHelper.Clamp(boneSum * 0.55f, 90f, 260f) * GetStepDistanceScale(leg);
            float referenceY = _supportInitialized ? _smoothedSupportGroundY : (NPC.position.Y + NPC.height + ClearancePx);

            // 追击目标在更低处时，允许落脚更深（下洞追击）；否则优先选地表/台阶，避免"竖裂缝探到洞底"
            float maxDrop = 112f;
            if (target != null && target.Center.Y > NPC.Center.Y + 160f)
                maxDrop = 360f;

            // 防止跨中线：脚点必须留在对应侧，并保持一定外张距离
            float minOut = MathF.Max(18f, targetOut * 0.35f);

            Vector2 bestFoot = default;
            float bestScore = float.NegativeInfinity;

            for (int pass = 0; pass < 2; pass++)
            {
                float passMaxDrop = pass == 0 ? maxDrop : float.PositiveInfinity;
                float passMinOut = pass == 0 ? minOut : 6f;

                // 连续采样 + 轻微抖动：打散模板但保持稳定（抖动 seed 只随落脚次数变化）
                int seed = (NPC.whoAmI + 1) * 1000003 + (index + 1) * 9176 + (_stepId[index] + 1) * 1013 + pass * 70001;
                const int samples = 11;

                for (int i = 0; i < samples; i++)
                {
                    float u = samples <= 1 ? 0f : (i / (samples - 1f)) * 2f - 1f; // -1..1
                    float jitter = HashToSignedUnit(seed + i * 199);
                    float x = baseX + u * strideRange + jitter * 14f;

                    float outward = (x - NPC.Center.X) * sideSign;
                    if (outward < passMinOut)
                        continue;

                    Vector2 start = new Vector2(x, castStartY);
                    Vector2 foot = FindFootPoint(start, Vector2.UnitY, legReach + ClearancePx + 200f);

                    // 竖裂缝/洞穴：避免脚点探到非常深的地方（追击下方目标时会放宽）
                    if (foot.Y > referenceY + passMaxDrop)
                        continue;

                    // 脚点必须有空间，避免贴墙/半砖/斜坡边缘导致嵌入
                    if (!IsFootSpaceClear(foot))
                        continue;

                    float reach = Vector2.Distance(hip, foot);

                    float score = 0f;
                    score += -MathF.Abs(outward - targetOut) * 0.030f;
                    score += (castStartY - foot.Y) * 0.0038f;
                    score += -MathF.Abs(x - baseX) * 0.010f;

                    // 软偏好：避免 hip->foot 太短导致膝盖长期锐角（不是角度硬约束）
                    float minComfort = boneSum * 0.72f;
                    float sweet = boneSum * 0.84f;
                    score += -MathF.Max(0f, minComfort - reach) * 0.22f;
                    score += -MathF.Abs(reach - sweet) * 0.020f;
                    score += -MathF.Max(0f, reach - boneSum * 0.98f) * 0.28f;

                    // 让目标脚点别每帧乱跳：略微偏好离当前脚点近一些（迈步仍由触发距离决定）
                    if (_legsInitialized)
                        score += -MathF.Abs(x - _footWorld[index].X) * 0.0034f;

                    if (_legsInitialized)
                    {
                        float minDist = float.PositiveInfinity;
                        for (int l = 0; l < LegsPerSide; l++)
                        {
                            if (l == leg)
                                continue;
                            int other = Index(side, l);
                            minDist = MathF.Min(minDist, Vector2.Distance(_footWorld[other], foot));
                        }
                        if (!float.IsPositiveInfinity(minDist))
                            score += MathF.Min(minDist, 110f) * 0.0060f;
                    }

                    if (score > bestScore)
                    {
                        bestScore = score;
                        bestFoot = foot;
                    }
                }

                if (!float.IsNegativeInfinity(bestScore))
                    break;
            }

            if (float.IsNegativeInfinity(bestScore))
            {
                // 所有候选都无效（坡顶/洞口/贴墙等极端场景），兜底用传统落脚或保持当前脚点，避免返回 (0,0)
                if (_legsInitialized)
                    return _footWorld[index];
                return FindDesiredFoot(side, leg, moveDir);
            }

            return bestFoot;
        }

        private static float GetSwingOut(int leg)
        {
            // 抬脚时外摆更大：迈腿时更"张开"，同时减少互相穿插
            return leg switch
            {
                0 => 40f,
                1 => 30f,
                2 => 34f,
                _ => 32f
            };
        }

        private static float GetLegUpperScale(int leg)
        {
            // 由内到外：全长增大
            return leg switch
            {
                0 => 1.08f, // 外侧：更长
                1 => 0.88f,
                2 => 0.72f, // 内侧：更短
                _ => 1.00f
            };
        }

        private static float GetLegLowerScale(int leg)
        {
            // 由内到外：小腿/大腿比例增大
            return leg switch
            {
                0 => 1.84f,
                1 => 1.56f,
                2 => 1.14f,
                _ => 1.00f
            };
        }

        private static float GetLegReach(int leg)
        {
            float upper = LegUpperLength * GetLegUpperScale(leg);
            float lower = LegLowerLength * GetLegLowerScale(leg);
            return upper + lower + LegReachMargin;
        }

        private static float GetStepDistanceScale(int leg)
        {
            // 外侧腿更长，也允许迈更大步，减少"碎步"
            return leg switch
            {
                0 => 1.15f,
                1 => 1.00f,
                2 => 0.90f,
                _ => 1.00f
            };
        }

        private static float GetStepTriggerDistance(int leg)
        {
            // 用腿长自适应阈值：腿越长越允许更大跨步，从而降低落脚频率
            float boneSum = MathF.Max(4f, GetLegReach(leg) - LegReachMargin);
            float baseDist = MathHelper.Clamp(boneSum * 0.28f, StepTriggerDistanceBase, 190f);
            return baseDist * GetStepDistanceScale(leg);
        }

        private static float GetStepEmergencyDistance(int leg)
        {
            float scale = GetStepDistanceScale(leg);
            float baseDist = StepEmergencyDistanceBase * scale;
            return MathF.Max(baseDist, GetStepTriggerDistance(leg) * 2.15f);
        }

        private int GetStepCooldownFrames()
        {
            // 大步幅 + 低频落脚：用冷却防止"刚落脚又立即触发下一步"
            float speed01 = MathHelper.Clamp(MathF.Abs(NPC.velocity.X) / MoveMaxSpeed, 0f, 1f);
            return (int)MathF.Round(MathHelper.Lerp(46f, 22f, speed01));
        }

        private float ComputeDesiredClearancePx()
        {
            // 改为 >=10格：以 ClearancePx 为下限；当腿折得太厉害时，允许机体自动抬高一点
            float desired = ClearancePx;
            if (!_legsInitialized)
                return desired;

            float extra = 0f;
            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    int index = Index(side, leg);
                    if (_stepping[index])
                        continue;

                    float legReach = GetLegReach(leg);
                    float boneSum = MathF.Max(4f, legReach - LegReachMargin);
                    float minComfort = boneSum * 0.72f;

                    Vector2 hip = GetHipWorld(side, leg);
                    float reach = Vector2.Distance(hip, _footWorld[index]);
                    if (reach < minComfort)
                        extra = MathF.Max(extra, (minComfort - reach));
                }
            }

            return desired + extra;
        }

        private static bool IsFootSpaceClear(Vector2 footWorld)
        {
            // 4x4 太严格会误判斜坡边缘；稍微放大到 8x10，并检查脚点上方一点避免"插进墙边"
            if (Collision.SolidCollision(footWorld + new Vector2(-4f, -8f), 8, 10))
                return false;
            if (Collision.SolidCollision(footWorld + new Vector2(-3f, -18f), 6, 10))
                return false;
            return true;
        }

        private bool ShouldHopForTerrain(float moveDir, float supportGroundY, Player target, bool tryingMove, bool hasSupport)
        {
            // 预测前方 2~3 个采样点的地表高度，遇到"深凹/陡坎/锯齿"就跳，避免掉进生命树/竖裂缝凹槽
            float speed01 = MathHelper.Clamp(MathF.Abs(NPC.velocity.X) / MoveMaxSpeed, 0f, 1f);
            float lookAhead = MathHelper.Lerp(110f, 190f, speed01);
            float castStartY = supportGroundY - ClearancePx - 32f;

            float maxLegReach = 0f;
            for (int i = 0; i < LegsPerSide; i++)
                maxLegReach = MathF.Max(maxLegReach, GetLegReach(i));

            float maxDist = maxLegReach + ClearancePx + 520f;

            float y0 = supportGroundY;
            float x0 = NPC.Center.X;
            float x1 = NPC.Center.X + moveDir * lookAhead * 0.70f;
            float x2 = NPC.Center.X + moveDir * lookAhead * 1.05f;
            float x3 = NPC.Center.X + moveDir * lookAhead * 1.40f;
            float y1 = FindFootPoint(new Vector2(x1, castStartY), Vector2.UnitY, maxDist).Y;
            float y2 = FindFootPoint(new Vector2(x2, castStartY), Vector2.UnitY, maxDist).Y;
            float y3 = FindFootPoint(new Vector2(x3, castStartY), Vector2.UnitY, maxDist).Y;

            float minAhead = MathF.Min(y1, MathF.Min(y2, y3));
            float maxAhead = MathF.Max(y1, MathF.Max(y2, y3));

            // 目标在明显更低处时允许下探，减少"明明要下洞追击却一直跳"
            bool targetBelow = target != null && target.Center.Y > NPC.Center.Y + 220f;

            float rise = y0 - minAhead; // 正值=前方更高（需要上抬/翻越）
            float drop = maxAhead - y0; // 正值=前方更低（深坑/凹槽）
            float rough = maxAhead - minAhead;

            bool shouldHop = false;
            if (rise > 70f)
                shouldHop = true;
            if (!targetBelow && drop > 120f)
                shouldHop = true;
            if (rough > 160f)
                shouldHop = true;

            if (DebugHop)
            {
                _debugHopHasProbe = true;
                _debugHopProbeWorld[0] = new Vector2(x0, y0);
                _debugHopProbeWorld[1] = new Vector2(x1, y1);
                _debugHopProbeWorld[2] = new Vector2(x2, y2);
                _debugHopProbeWorld[3] = new Vector2(x3, y3);
                _debugHopRise = rise;
                _debugHopDrop = drop;
                _debugHopRough = rough;
                _debugHopTargetBelow = targetBelow;
                _debugHopTryingMove = tryingMove;
                _debugHopHasSupport = hasSupport;
                _debugHopShouldHop = shouldHop;
            }
            else
            {
                _debugHopHasProbe = false;
            }

            return shouldHop;
        }

        private bool IsBlockedAhead(float moveDir)
        {
            int dir = moveDir >= 0f ? 1 : -1;
            // 用更靠近底部的检测，解决"坡/台阶能爬但判不到阻挡"
            Vector2 lower = NPC.position + new Vector2(dir * 10f, NPC.height * 0.58f);
            Vector2 mid = NPC.position + new Vector2(dir * 10f, NPC.height * 0.30f);
            int checkW = 18;
            int checkHLower = (int)(NPC.height * 0.34f);
            int checkHMid = (int)(NPC.height * 0.40f);
            return Collision.SolidCollision(lower, checkW, checkHLower) || Collision.SolidCollision(mid, checkW, checkHMid);
        }

        private void StartHop(float moveDir, float supportGroundY)
        {
            float speed01 = MathHelper.Clamp(MathF.Abs(NPC.velocity.X) / MoveMaxSpeed, 0f, 1f);
            float lookAhead = MathHelper.Lerp(110f, 190f, speed01);
            float castStartY = supportGroundY - ClearancePx - 32f;

            float maxLegReach = 0f;
            for (int i = 0; i < LegsPerSide; i++)
                maxLegReach = MathF.Max(maxLegReach, GetLegReach(i));
            float maxDist = maxLegReach + ClearancePx + 520f;

            float y0 = supportGroundY;
            float y1 = FindFootPoint(new Vector2(NPC.Center.X + moveDir * lookAhead * 1.05f, castStartY), Vector2.UnitY, maxDist).Y;
            float rise = MathF.Max(0f, y0 - y1);
            float drop = MathF.Max(0f, y1 - y0);

            float strength = MathF.Max(rise, drop * 0.70f);
            float vy = -MathHelper.Clamp(9.2f + strength * 0.030f, 9.2f, 15.2f);

            _hopTimer = (int)MathF.Round(MathHelper.Lerp(32f, 48f, MathHelper.Clamp(strength / 260f, 0f, 1f)));
            _stuckTimer = 0;
            _hopCooldown = 80;
            NPC.velocity.Y = vy;
            NPC.velocity.X += (moveDir >= 0f ? 1f : -1f) * MathHelper.Lerp(0.8f, 1.6f, speed01);
        }

        private static float HashToSignedUnit(int seed)
        {
            unchecked
            {
                uint x = (uint)seed;
                x ^= x >> 16;
                x *= 0x7feb352d;
                x ^= x >> 15;
                x *= 0x846ca68b;
                x ^= x >> 16;
                return (x / (float)uint.MaxValue) * 2f - 1f;
            }
        }

        private static bool IsTripodGroupA(int side, int leg)
        {
            // 6腿三足：A=(左上,右中,左下) / B=(右上,左中,右下)
            return (side == 0 && leg != 1) || (side == 1 && leg == 1);
        }

        private bool IsTripodPhaseActive(bool groupA)
        {
            float s = MathF.Sin(_legTime * 0.12f);
            return groupA ? s > 0.15f : s < -0.15f;
        }

        private bool IsAnyTripodGroupStepping(bool groupA)
        {
            for (int side = 0; side < SideCount; side++)
            {
                for (int leg = 0; leg < LegsPerSide; leg++)
                {
                    if (IsTripodGroupA(side, leg) != groupA)
                        continue;
                    if (_stepping[Index(side, leg)])
                        return true;
                }
            }
            return false;
        }

        #endregion

        #region 自绘（几何占位）

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            Texture2D pixel = TextureAssets.MagicPixel.Value;

            Vector2 down = Vector2.UnitY;

            // 由步态决定的轻微起伏（可选）
            float lift = GetStepLiftAmount();
            Vector2 drawCenterWorld = NPC.Center - down * (lift * 2.0f);

            Vector2 bodySize = new Vector2(BodyWidthPx, BodyHeightPx);
            Vector2 headSize = new Vector2(40f, 40f);

            Vector2 bodyCenterWorld = drawCenterWorld;
            Vector2 headCenterWorld = drawCenterWorld - down * (BodyHeightPx * 0.25f);

            // 左侧腿（更暗）
            DrawLegSide(spriteBatch, pixel, screenPos, side: 0, new Color(18, 18, 18, 210), new Color(40, 40, 40, 170));

            DrawRect(spriteBatch, pixel, bodyCenterWorld - screenPos, bodySize, NPC.rotation, new Color(80, 30, 30, 220));
            DrawRect(spriteBatch, pixel, headCenterWorld - screenPos, headSize, NPC.rotation, new Color(120, 45, 45, 230));

            // 右侧腿（更亮）
            DrawLegSide(spriteBatch, pixel, screenPos, side: 1, new Color(30, 30, 30, 230), new Color(65, 65, 65, 200));

            if (DebugHop && _debugHopHasProbe)
            {
                DrawHopDebug(spriteBatch, pixel, screenPos);
            }

            return false;
        }

        private void DrawHopDebug(SpriteBatch spriteBatch, Texture2D pixel, Vector2 screenPos)
        {
            Color[] colors =
            {
                new Color(80, 220, 255, 230),
                new Color(255, 220, 80, 230),
                new Color(255, 160, 80, 230),
                new Color(255, 80, 80, 230)
            };

            for (int i = 0; i < _debugHopProbeWorld.Length; i++)
            {
                Vector2 world = _debugHopProbeWorld[i];
                Vector2 p = world - screenPos;
                spriteBatch.Draw(pixel, p, new Rectangle(0, 0, 1, 1), colors[i], 0f, new Vector2(0.5f, 0.5f), new Vector2(6f, 6f), SpriteEffects.None, 0f);
                DrawLine(spriteBatch, pixel, new Vector2(world.X, NPC.Center.Y) - screenPos, world - screenPos, 1f, new Color(colors[i].R, colors[i].G, colors[i].B, 120));
            }

            string text =
                $"hopT:{_hopTimer} cd:{_hopCooldown} stuck:{_stuckTimer}\n" +
                $"try:{_debugHopTryingMove} sup:{_debugHopHasSupport} below:{_debugHopTargetBelow}\n" +
                $"rise:{_debugHopRise:0} drop:{_debugHopDrop:0} rough:{_debugHopRough:0} hop?:{_debugHopShouldHop}";

            Vector2 pos = NPC.Center - screenPos + new Vector2(20f, -BodyHeightPx * 0.55f);
            Utils.DrawBorderString(spriteBatch, text, pos, Color.White, 0.75f);
        }

        private void DrawLegSide(SpriteBatch spriteBatch, Texture2D pixel, Vector2 screenPos, int side, Color upperColor, Color lowerColor)
        {
            float sideSign = side == 0 ? -1f : 1f;
            float upperThickness = 4f;
            float lowerThickness = 3f;

            for (int leg = 0; leg < LegsPerSide; leg++)
            {
                int index = Index(side, leg);

                Vector2 hipWorld = GetHipWorld(side, leg);
                Vector2 footWorld = _legsInitialized ? _footWorld[index] : FindDesiredFootSmart(side, leg, moveDir: 1f);

                // 由内到外：全长增大 + 小腿/大腿比例增大
                float upperScale = GetLegUpperScale(leg);
                float lowerScale = GetLegLowerScale(leg);

                // 膝盖尽量朝外（向左右张开），形成"高脚"折线
                SolveTwoBoneIKOutward(hipWorld, footWorld, LegUpperLength * upperScale, LegLowerLength * lowerScale, NPC.Center.X, sideSign, out Vector2 kneeWorld);

                DrawLine(spriteBatch, pixel, hipWorld - screenPos, kneeWorld - screenPos, upperThickness, upperColor);
                DrawLine(spriteBatch, pixel, kneeWorld - screenPos, footWorld - screenPos, lowerThickness, lowerColor);
            }
        }

        private float GetStepLiftAmount()
        {
            if (!_legsInitialized)
                return 0f;

            float sum = 0f;
            int count = 0;
            for (int i = 0; i < LegCount; i++)
            {
                if (_stepping[i])
                {
                    sum += MathF.Sin(MathHelper.Pi * _stepProgress[i]);
                    count++;
                }
            }

            if (count <= 0)
                return 0f;
            return sum / count;
        }

        private static void SolveTwoBoneIKOutward(Vector2 hip, Vector2 foot, float upperLen, float lowerLen, float bodyCenterX, float sideSign, out Vector2 knee)
        {
            SolveTwoBoneIKBoth(hip, foot, upperLen, lowerLen, out Vector2 kneeA, out Vector2 kneeB);

            float scoreA = (kneeA.X - bodyCenterX) * sideSign;
            float scoreB = (kneeB.X - bodyCenterX) * sideSign;

            knee = scoreA >= scoreB ? kneeA : kneeB;
        }

        private static void SolveTwoBoneIKBoth(Vector2 hip, Vector2 foot, float upperLen, float lowerLen, out Vector2 kneeA, out Vector2 kneeB)
        {
            Vector2 toTarget = foot - hip;
            float dist = toTarget.Length();
            if (dist < 0.001f)
            {
                kneeA = hip;
                kneeB = hip;
                return;
            }

            float max = upperLen + lowerLen - 0.001f;
            float min = MathF.Abs(upperLen - lowerLen) + 0.001f;
            dist = MathHelper.Clamp(dist, min, max);

            Vector2 dir = toTarget / toTarget.Length();
            float baseAngle = dir.ToRotation();

            float cos = (upperLen * upperLen + dist * dist - lowerLen * lowerLen) / (2f * upperLen * dist);
            cos = MathHelper.Clamp(cos, -1f, 1f);
            float ang = MathF.Acos(cos);

            float kneeAngleA = baseAngle + ang;
            float kneeAngleB = baseAngle - ang;

            kneeA = hip + new Vector2(MathF.Cos(kneeAngleA), MathF.Sin(kneeAngleA)) * upperLen;
            kneeB = hip + new Vector2(MathF.Cos(kneeAngleB), MathF.Sin(kneeAngleB)) * upperLen;
        }

        private static void SolveTwoBoneIK(Vector2 hip, Vector2 foot, float upperLen, float lowerLen, float bendSign, out Vector2 knee)
        {
            Vector2 toTarget = foot - hip;
            float dist = toTarget.Length();
            if (dist < 0.001f)
            {
                knee = hip;
                return;
            }

            float max = upperLen + lowerLen - 0.001f;
            float min = MathF.Abs(upperLen - lowerLen) + 0.001f;
            dist = MathHelper.Clamp(dist, min, max);

            Vector2 dir = toTarget / toTarget.Length();
            float baseAngle = dir.ToRotation();

            float cos = (upperLen * upperLen + dist * dist - lowerLen * lowerLen) / (2f * upperLen * dist);
            cos = MathHelper.Clamp(cos, -1f, 1f);
            float ang = MathF.Acos(cos);

            float kneeAngle = baseAngle + bendSign * ang;
            knee = hip + new Vector2(MathF.Cos(kneeAngle), MathF.Sin(kneeAngle)) * upperLen;
        }

        private static void DrawRect(SpriteBatch sb, Texture2D pixel, Vector2 center, Vector2 size, float rotation, Color color)
        {
            sb.Draw(pixel, center, new Rectangle(0, 0, 1, 1), color, rotation, new Vector2(0.5f, 0.5f), size, SpriteEffects.None, 0f);
        }

        private static void DrawLine(SpriteBatch sb, Texture2D pixel, Vector2 from, Vector2 to, float thickness, Color color)
        {
            Vector2 delta = to - from;
            float length = delta.Length();
            if (length <= 0.001f)
                return;

            float rotation = delta.ToRotation();
            Vector2 center = (from + to) * 0.5f;
            sb.Draw(pixel, center, new Rectangle(0, 0, 1, 1), color, rotation, new Vector2(0.5f, 0.5f), new Vector2(length, thickness), SpriteEffects.None, 0f);
        }

        private static Vector2 FindFootPoint(Vector2 startWorld, Vector2 dir, float maxDist)
        {
            // 旧版用 4px 步进会导致脚点/支撑高度被"量化"，身体就会跟着抖。
            // 改成按 tile 向下扫描，并按 slope/半砖计算精确表面高度，抖动会小很多。
            if (dir.Y <= 0f)
                return startWorld + dir * maxDist;

            float xWorld = startWorld.X;
            int tileX = (int)(xWorld / 16f);
            if (tileX < 0 || tileX >= Main.maxTilesX)
                return startWorld + dir * maxDist;

            int startTileY = Math.Clamp((int)(startWorld.Y / 16f), 0, Main.maxTilesY - 1);
            int maxTiles = (int)(maxDist / 16f) + 8;
            int endTileY = Math.Min(Main.maxTilesY - 1, startTileY + maxTiles);

            float localX = MathHelper.Clamp(xWorld - tileX * 16f, 0f, 15f);

            for (int tileY = startTileY; tileY <= endTileY; tileY++)
            {
                Tile tile = Framing.GetTileSafely(tileX, tileY);
                if (!tile.HasUnactuatedTile)
                    continue;

                int type = tile.TileType;
                bool isSolid = Main.tileSolid[type];
                bool isTopSolid = Main.tileSolidTop[type];
                if (!isSolid && !isTopSolid)
                    continue;

                float surfaceY = tileY * 16f;
                if (tile.IsHalfBlock)
                    surfaceY += 8f;

                if (isSolid)
                {
                    switch (tile.Slope)
                    {
                        case SlopeType.SlopeDownRight:
                        case SlopeType.SlopeUpLeft:
                            surfaceY += localX;
                            break;
                        case SlopeType.SlopeDownLeft:
                        case SlopeType.SlopeUpRight:
                            surfaceY += 15f - localX;
                            break;
                    }
                }

                return new Vector2(xWorld, surfaceY - 2f);
            }

            return startWorld + dir * maxDist;
        }

        #endregion

        #region 数学

        private static float Approach(float value, float target, float accel, float decel)
        {
            if (value < target)
                return MathF.Min(value + accel, target);
            if (value > target)
                return MathF.Max(value - decel, target);
            return value;
        }

        private static float SmoothStep(float t) => t * t * (3f - 2f * t);

        #endregion
    }
}

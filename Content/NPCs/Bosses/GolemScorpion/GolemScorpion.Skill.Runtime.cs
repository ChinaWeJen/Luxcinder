using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GolemScorpion
{
    // 技能调度：冷却、选点、起手。
    public partial class GolemScorpion : ModNPC
    {
        private bool IsPhase2Active => NPC.life > 0 && NPC.life <= NPC.lifeMax * Phase2LifeRatio;

        private void TryInitPhase2()
        {
            if (_phase2Initialized || !IsPhase2Active)
                return;

            _phase2Initialized = true;
            _burrowStrikeCooldown = RollBurrowStrikeCooldownTicks();
            NPC.netUpdate = true;
        }

        private int RollBurrowStrikeCooldownTicks()
        {
            float lifeRatio = NPC.lifeMax <= 0 ? 1f : NPC.life / (float)NPC.lifeMax;
            int steps = 0;
            if (lifeRatio < BurrowStrikeRageStartLifeRatio)
            {
                steps = (int)((BurrowStrikeRageStartLifeRatio - lifeRatio) / BurrowStrikeRageStepLifeRatio);
                if (steps < 0)
                    steps = 0;
            }

            int minTicks = BurrowStrikeCooldownMinTicks - steps * BurrowStrikeCooldownMinReducePerStepTicks;
            int maxTicks = BurrowStrikeCooldownMaxTicks - steps * BurrowStrikeCooldownMaxReducePerStepTicks;

            minTicks = System.Math.Max(minTicks, BurrowStrikeCooldownRageMinFloorTicks);
            maxTicks = System.Math.Max(maxTicks, BurrowStrikeCooldownRageMaxFloorTicks);
            if (maxTicks < minTicks)
                maxTicks = minTicks;

            // 30% 以下：额外 +50% 频率（冷却 /1.5），但要有更低的地板避免无限快。
            if (lifeRatio <= BurrowStrikeLowLifeExtraFrequencyLifeRatio)
            {
                minTicks = (int)System.MathF.Floor(minTicks / BurrowStrikeLowLifeCooldownDivisor);
                maxTicks = (int)System.MathF.Floor(maxTicks / BurrowStrikeLowLifeCooldownDivisor);

                minTicks = System.Math.Max(minTicks, BurrowStrikeCooldownLowLifeMinFloorTicks);
                maxTicks = System.Math.Max(maxTicks, BurrowStrikeCooldownLowLifeMaxFloorTicks);
                if (maxTicks < minTicks)
                    maxTicks = minTicks;
            }

            return Main.rand.Next(minTicks, maxTicks + 1);
        }

        private int RollBurrowWarningTicks()
            => Main.rand.Next(BurrowStrikeWarningMinTicks, BurrowStrikeWarningMaxTicks + 1);

        private void StartBurrowStrike(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            int baseWarningTicks = RollBurrowWarningTicks();
            _burrowStrikeWarningTotalTicks = ScaleBurrowWarningTicksByLife(baseWarningTicks);
            _burrowStrikeWarningSpreadX = BurrowStrikeWarningSpreadX * Main.rand.NextFloat(0.85f, 1.25f);
            _burrowStrikeWarningSpreadY = BurrowStrikeWarningSpreadY * Main.rand.NextFloat(0.80f, 1.45f);
            if (!TryPickBurrowStrikeWarningRings(target))
            {
                _burrowStrikeCooldown = 60;
                NPC.netUpdate = true;
                return;
            }

            _burrowRelocateMode = false;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            CurrentState = AIState.BurrowStrikeEnter;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private int ScaleBurrowWarningTicksByLife(int baseTicks)
        {
            baseTicks = System.Math.Max(1, baseTicks);

            // 需求：血量 <70% 后，每额外 -10% 血量预警越短，但最短不少于“本次基础值”的 30%
            float lifeRatio = GetLifeRatio();
            if (lifeRatio >= 0.70f)
                return baseTicks;

            // 70% -> 60% 记 1 档；60% -> 50% 记 2 档……（用 Ceiling 避免整档边界多算 1 次）
            int steps = (int)System.MathF.Ceiling((0.70f - lifeRatio) / 0.10f);
            steps = System.Math.Clamp(steps, 1, 16);

            float mul = 1f - 0.10f * steps;
            mul = System.MathF.Max(0.30f, mul);

            int minTicks = (int)System.MathF.Ceiling(baseTicks * 0.30f);
            int scaled = (int)System.MathF.Round(baseTicks * mul);
            scaled = System.Math.Clamp(scaled, minTicks, baseTicks);
            return System.Math.Max(1, scaled);
        }

        private void StartBurrowRelocate(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (target == null || !target.active || target.dead)
                return;

            // 选点失败就别硬钻：先给一点短冷却，避免疯狂尝试
            if (!TryPickBurrowRelocateTarget(target))
            {
                _offscreenRelocateCooldown = 45;
                NPC.netUpdate = true;
                return;
            }

            _burrowRelocateMode = true;
            _burrowStrikeWarningTotalTicks = 0;
            _burrowStrikeWarningRingCount = 0;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            CurrentState = AIState.BurrowStrikeEnter;
            StateTimer = 0;
            NPC.netUpdate = true;
        }

        private bool TryPickBurrowRelocateTarget(Player target)
        {
            // 目标：钻出点在玩家附近（但别贴脸），并且优先“地表可站立”
            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(8f, 18f);
            float baseY = target.Bottom.Y;

            for (int attempt = 0; attempt < 20; attempt++)
            {
                float sign = Main.rand.NextBool() ? 1f : -1f;
                float offTiles = Main.rand.NextFloat(6.0f, 12.0f) * sign;
                float jitter = Main.rand.NextFloat(-2.5f, 2.5f);
                float x = predictedX + (offTiles + jitter) * 16f;

                if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                    continue;

                _burrowStrikeSurfaceX = surfaceWorldX;
                _burrowStrikeSurfaceTopY = surfaceTopY;
                _burrowStrikeEmergeTargetY = emergeTargetY;
                _burrowStrikeEmergeStartY = emergeTargetY + BurrowStrikeRiseOffset;
                return true;
            }

            return false;
        }

        private int RollDashLeapCooldownTicks()
            => Main.rand.Next(DashLeapCooldownMinTicks, DashLeapCooldownMaxTicks + 1);

        private int RollLongArcDashCooldownTicks()
            => Main.rand.Next(LongArcDashCooldownMinTicks, LongArcDashCooldownMaxTicks + 1);

        private int RollHeavySmashCooldownTicks()
            => Main.rand.Next(HeavySmashCooldownMinTicks, HeavySmashCooldownMaxTicks + 1);

        private bool TryPickHeavySmashTarget(Player target, bool frenzy, out float surfaceWorldX, out float surfaceTopY)
        {
            surfaceWorldX = 0f;
            surfaceTopY = 0f;
            if (target == null || !target.active)
                return false;

            float hintY = target.Bottom.Y;
            float errMul = JumpAndSkillErrorMul;

            // “砸落在玩家位置”：以玩家当前位置为主，仅做轻微预判与少量抖动，保证可命中又不至于每次都砸脚下同一像素。
            float baseX = target.Center.X + target.velocity.X * Main.rand.NextFloat(6f, 14f);
            float maxDelta = 52f * 16f;
            float tightTiles = frenzy ? 1.35f : 2.2f;
            float looseTiles = frenzy ? 3.5f : 6.0f;
            int attempts = frenzy ? 24 : 20;

            for (int attempt = 0; attempt < attempts; attempt++)
            {
                float radiusTiles = attempt < 10 ? tightTiles : looseTiles;
                float offTiles = Main.rand.NextFloat(-radiusTiles, radiusTiles) * errMul;
                if (attempt < 6 && Main.rand.NextBool(2))
                    offTiles *= 0.35f;

                float x = baseX + offTiles * 16f;
                x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);

                if (!TryFindSurfaceTopY(x, hintY, out float sx, out float topY, out _))
                    continue;

                surfaceWorldX = sx;
                surfaceTopY = topY;
                return true;
            }

            return false;
        }

        private void StartHeavySmash(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (_heavySmashCooldown > 0)
                return;

            if (target == null || !target.active || target.dead)
                return;

            if (!TryPickHeavySmashTarget(target, frenzy: false, out float sx, out float topY))
            {
                _heavySmashCooldown = 60;
                NPC.netUpdate = true;
                return;
            }

            _heavySmashCooldown = RollHeavySmashCooldownTicks();
            _heavySmashTargetSurfaceX = sx;
            _heavySmashTargetSurfaceTopY = topY;
            _heavySmashHoverCenterY = topY - HeavySmashHoverHeight;

            // 兜底：别飞出玩家屏幕上沿（之前“尾杀飞出屏幕”已经吃过这个亏）
            GetApproxViewHalfExtentsPixels(out _, out float halfH);
            float viewTop = target.Center.Y - halfH;
            float minHoverCenterY = viewTop + 96f;
            float worldMinCenterY = 160f;
            _heavySmashHoverCenterY = System.MathF.Max(_heavySmashHoverCenterY, System.MathF.Max(minHoverCenterY, worldMinCenterY));

            _heavySmashJumpTotalTicks = 0;
            _heavySmashStartVelX = 0f;
            _heavySmashStartVelY = 0f;

            StartHeavySmashWindup(target);
        }

        private void StartHeavySmashFrenzy(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (target == null || !target.active || target.dead)
                return;

            if (!TryPickHeavySmashTarget(target, frenzy: true, out float sx, out float topY))
            {
                _frenzyRestTotalTicks = 30;
                CurrentState = AIState.FrenzyRest;
                StateTimer = 0f;
                NPC.netUpdate = true;
                return;
            }

            _heavySmashCooldown = 0; // 暴走循环中允许重复释放
            _heavySmashTargetSurfaceX = sx;
            _heavySmashTargetSurfaceTopY = topY;
            _heavySmashHoverCenterY = topY - HeavySmashHoverHeight;

            // 兜底：别飞出玩家屏幕上沿
            GetApproxViewHalfExtentsPixels(out _, out float halfH);
            float viewTop = target.Center.Y - halfH;
            float minHoverCenterY = viewTop + 96f;
            float worldMinCenterY = 160f;
            _heavySmashHoverCenterY = System.MathF.Max(_heavySmashHoverCenterY, System.MathF.Max(minHoverCenterY, worldMinCenterY));

            _heavySmashJumpTotalTicks = 0;
            _heavySmashStartVelX = 0f;
            _heavySmashStartVelY = 0f;

            StartHeavySmashWindup(target);
        }

        // 用于“回血后最后 5% 三连重击”这类需要快速衔接的场景：跳过前摇，直接起跳进入重击
        private void StartHeavySmashFrenzyInstant(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (target == null || !target.active || target.dead)
                return;

            if (!TryPickHeavySmashTarget(target, frenzy: true, out float sx, out float topY))
                return;

            _heavySmashCooldown = 0;
            _heavySmashTargetSurfaceX = sx;
            _heavySmashTargetSurfaceTopY = topY;
            _heavySmashHoverCenterY = topY - HeavySmashHoverHeight;

            GetApproxViewHalfExtentsPixels(out _, out float halfH);
            float viewTop = target.Center.Y - halfH;
            float minHoverCenterY = viewTop + 96f;
            float worldMinCenterY = 160f;
            _heavySmashHoverCenterY = System.MathF.Max(_heavySmashHoverCenterY, System.MathF.Max(minHoverCenterY, worldMinCenterY));

            _heavySmashJumpTotalTicks = 0;
            _heavySmashStartVelX = 0f;
            _heavySmashStartVelY = 0f;
            BeginHeavySmashJumpToQueuedTarget();
        }

        private void StartHeavySmashWindup(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            _heavySmashWindupMode = 0;
            _heavySmashWindupHopTotalTicks = 0;
            _heavySmashWindupHopTargetSurfaceTopY = 0f;
            _heavySmashWindupHopStartVelX = 0f;
            _heavySmashWindupHopStartVelY = 0f;

            // 50%：先后撤跳（像躲避），但仍面朝玩家
            if (Main.rand.NextBool(2))
            {
                if (TrySetupHeavySmashBackHop(target))
                    _heavySmashWindupMode = HeavySmashWindupMode_BackHop;
            }

            CurrentState = AIState.HeavySmashWindup;
            StateTimer = 0f;
            NPC.damage = 0;
            NPC.noTileCollide = _phaseWallTicks > 0;
            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        private bool TrySetupHeavySmashBackHop(Player target)
        {
            if (target == null || !target.active || target.dead)
                return false;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            if (faceDir == 0) faceDir = 1;
            int awayDir = -faceDir;

            float x = NPC.Center.X + awayDir * Main.rand.NextFloat(HeavySmashBackHopMinTiles, HeavySmashBackHopMaxTiles) * 16f;

            // 别跳出玩家屏幕外：否则“像瞬移”且压迫感丢失
            GetApproxViewHalfExtentsPixels(out float halfW, out _);
            float viewMinX = target.Center.X - halfW + 140f;
            float viewMaxX = target.Center.X + halfW - 140f;
            if (viewMinX < viewMaxX)
                x = MathHelper.Clamp(x, viewMinX, viewMaxX);

            float hintY = System.MathF.Max(NPC.Bottom.Y, target.Bottom.Y);
            if (!TryFindSurfaceTopY(x, hintY, out float sx, out float topY, out float emergeY))
                return false;

            Vector2 start = NPC.Center;
            Vector2 end = new Vector2(sx, emergeY + NPC.height * 0.5f);
            float dx = end.X - start.X;
            float dy = end.Y - start.Y;

            float speedMul = GetSpeedMultiplier();
            float g = DashLeapGravity * speedMul;

            float distX = System.MathF.Abs(dx);
            float desiredTicks = 22f + distX / 26f;
            float maxVx = DashLeapMaxHorizSpeed * speedMul;
            int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));
            int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, HeavySmashBackHopMinTicks, HeavySmashBackHopMaxTicks));
            if (totalTicks < minTicksByHoriz)
                totalTicks = minTicksByHoriz;
            totalTicks = System.Math.Clamp(totalTicks, HeavySmashBackHopMinTicks, HeavySmashBackHopMaxTicks);

            float vx = dx / System.Math.Max(1f, totalTicks);
            float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);

            // 后撤跳比常规小跳更“短促”，避免抢走重击的主节奏
            float minUp = -DashLeapMinUpSpeed * speedMul * 0.75f;
            float maxUp = -DashLeapMaxUpSpeed * speedMul * 0.75f;
            if (vy > minUp)
                vy = minUp;
            vy = System.Math.Max(vy, maxUp);

            _heavySmashWindupHopTotalTicks = totalTicks;
            _heavySmashWindupHopTargetSurfaceTopY = topY;
            _heavySmashWindupHopStartVelX = vx;
            _heavySmashWindupHopStartVelY = vy;
            return true;
        }

        private void BeginHeavySmashJumpToQueuedTarget()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            _heavySmashWindupMode = 0;
            _heavySmashWindupHopTotalTicks = 0;

            float speedMul = GetSpeedMultiplier();
            float g = HeavySmashGravity * speedMul;
            Vector2 start = NPC.Center;
            Vector2 end = new Vector2(_heavySmashTargetSurfaceX, _heavySmashHoverCenterY);
            float dx = end.X - start.X;
            float dy = end.Y - start.Y;

            int totalTicks = HeavySmashJumpTicks;
            float maxVx = HeavySmashMaxHorizSpeed * speedMul;
            int minTicksByHoriz = (int)System.MathF.Ceiling(System.MathF.Abs(dx) / System.Math.Max(0.01f, maxVx));
            if (totalTicks < minTicksByHoriz)
                totalTicks = minTicksByHoriz;
            totalTicks = System.Math.Clamp(totalTicks, 28, 90);

            float vx = dx / System.Math.Max(1f, totalTicks);
            float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);
            float minUp = -HeavySmashBaseUpSpeed * speedMul;
            float maxUp = -HeavySmashMaxUpSpeed * speedMul;
            if (vy > minUp)
                vy = minUp;
            vy = System.Math.Max(vy, maxUp);

            _heavySmashJumpTotalTicks = totalTicks;
            _heavySmashStartVelX = vx;
            _heavySmashStartVelY = vy;

            CurrentState = AIState.HeavySmashJump;
            StateTimer = 0f;
            NPC.velocity *= 0.20f;
            NPC.noTileCollide = true;
            NPC.velocity = new Vector2(_heavySmashStartVelX, _heavySmashStartVelY);
            NPC.netUpdate = true;
        }

        private void StartLongArcDash(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (_longArcDashCooldown > 0)
                return;

            if (target == null || !target.active || target.dead)
                return;

            if (!TryPickLongArcDashTarget(target, out float aimX, out float aimSurfaceTopY))
            {
                _longArcDashCooldown = 60;
                NPC.netUpdate = true;
                return;
            }

            // “每 10 秒左右一次”：开招即进入冷却，避免被其它状态打断后瞬间再次触发
            _longArcDashCooldown = RollLongArcDashCooldownTicks();

            // 先只存目标点；真正“冲出去”的速度在蓄力结束那一刻按当前高度重新计算
            _longArcDashAimSurfaceX = aimX;
            _longArcDashTargetSurfaceTopY = aimSurfaceTopY;
            _longArcDashFlightTotalTicks = 0;
            _longArcDashStartVelX = 0f;
            _longArcDashStartVelY = 0f;

            int faceDir = target.Center.X >= NPC.Center.X ? 1 : -1;
            NPC.direction = faceDir;
            NPC.spriteDirection = faceDir;

            CurrentState = AIState.LongArcDashWindup;
            StateTimer = 0f;
            NPC.velocity *= 0.25f;
            NPC.netUpdate = true;
        }

        private bool TryPickLongArcDashTarget(Player target, out float aimSurfaceWorldX, out float aimSurfaceTopY)
        {
            aimSurfaceWorldX = 0f;
            aimSurfaceTopY = 0f;

            if (target == null || !target.active)
                return false;

            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(10f, 24f);
            float baseY = target.Bottom.Y;
            float preciseChance = MathHelper.Clamp(LongArcDashPreciseChance * JumpAndSkillAccuracyMul, 0f, 0.90f); // 精准度 +30%
            float errMul = JumpAndSkillErrorMul;

            int dir = target.Center.X >= NPC.Center.X ? 1 : -1;
            float maxDelta = 52f * 16f; // 超远但仍以“玩家附近”落点为主，避免飞到天边看不到

            for (int attempt = 0; attempt < 28; attempt++)
            {
                bool precise = Main.rand.NextFloat() < preciseChance;
                float radius = (precise ? LongArcDashTargetPreciseRadiusTiles : LongArcDashTargetForgivingRadiusTiles) * errMul;
                float offTiles = Main.rand.NextFloat(-radius, radius);
                if (!precise && System.Math.Abs(offTiles) < LongArcDashTargetForgivingMinOffsetTiles * errMul)
                {
                    float sign = offTiles == 0f ? (Main.rand.NextBool() ? 1f : -1f) : System.MathF.Sign(offTiles);
                    offTiles = sign * (LongArcDashTargetForgivingMinOffsetTiles * errMul);
                }

                float crossX = predictedX + offTiles * 16f;
                crossX = MathHelper.Clamp(crossX, target.Center.X - maxDelta, target.Center.X + maxDelta);

                float overshoot = Main.rand.NextFloat(LongArcDashOvershootMinTiles, LongArcDashOvershootMaxTiles) * 16f;
                float aimX = crossX + dir * overshoot;
                aimX = MathHelper.Clamp(aimX, target.Center.X - maxDelta, target.Center.X + maxDelta);

                if (!TryFindSurfaceTopY(aimX, baseY, out float sx, out float topY, out _))
                    continue;

                aimSurfaceWorldX = sx;
                aimSurfaceTopY = topY;
                return true;
            }

            return false;
        }

        private void StartDashLeap(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            if (_dashLeapCooldown > 0)
                return;

            if (!TryPickDashLeapTarget(target))
            {
                _dashLeapCooldown = 60;
                NPC.netUpdate = true;
                return;
            }

            float speedMul = GetSpeedMultiplier();
            float g = DashLeapGravity * speedMul;

            Vector2 start = NPC.Center;
            Vector2 end = new Vector2(_dashLeapTargetCenterX, _dashLeapTargetCenterY);
            float dx = end.X - start.X;
            float dy = end.Y - start.Y;

            float distX = System.Math.Abs(dx);
            float desiredTicks = 36f + distX / 18f;
            float maxVx = DashLeapMaxHorizSpeed * speedMul;
            int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));
            int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, DashLeapMinFlightTicks, DashLeapMaxFlightTicks));
            if (totalTicks < minTicksByHoriz)
                totalTicks = minTicksByHoriz;
            totalTicks = System.Math.Clamp(totalTicks, DashLeapMinFlightTicks, DashLeapMaxFlightTicks);

            // 先保证横向能到，再反推 vx（避免“跳到一半然后瞬移到目标点”）
            float vx = dx / System.Math.Max(1f, totalTicks);

            float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);
            // 保证是“跳”：至少要有向上的初速度，同时限制过猛
            float minUp = -DashLeapMinUpSpeed * speedMul;
            float maxUp = -DashLeapMaxUpSpeed * speedMul;
            if (vy > minUp)
                vy = minUp;
            vy = System.Math.Max(vy, maxUp);

            _dashLeapFlightTotalTicks = totalTicks;
            _dashLeapStartVelX = vx;
            _dashLeapStartVelY = vy;

            CurrentState = AIState.DashLeapWindup;
            StateTimer = 0f;

            // 防止“前一状态的惯性”让起跳显得飘
            NPC.velocity *= 0.35f;
            NPC.netUpdate = true;
        }

        // 回血后最后 5%：三连重击之间的“短小跳过渡”（不走 DashLeapWindup，节奏更紧凑）
        private bool TryStartPostHealFinalSmashLinkHop(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return false;

            if (target == null || !target.active || target.dead)
                return false;

            // 目标点：以 Boss 当前点为基准，向玩家方向小幅跳跃（不做大位移，只做衔接/节奏感）
            int dir = target.Center.X >= NPC.Center.X ? 1 : -1;
            float offsetTiles = Main.rand.NextFloat(2.5f, 5.0f);
            float x = NPC.Center.X + dir * offsetTiles * 16f + Main.rand.NextFloat(-0.75f, 0.75f) * 16f;

            // 不要跳出玩家屏幕边缘：否则观感和压迫感都很差
            GetApproxViewHalfExtentsPixels(out float halfW, out _);
            float viewMinX = target.Center.X - halfW + 120f;
            float viewMaxX = target.Center.X + halfW - 120f;
            if (viewMinX < viewMaxX)
                x = MathHelper.Clamp(x, viewMinX, viewMaxX);

            float baseY = System.MathF.Max(NPC.Bottom.Y, target.Bottom.Y);
            if (!TryFindSurfaceTopY(x, baseY, out float sx, out float topY, out float emergeY))
            {
                // 兜底：直接以玩家脚下附近找一次
                if (!TryFindSurfaceTopY(target.Center.X, baseY, out sx, out topY, out emergeY))
                    return false;
            }

            _dashLeapTargetCenterX = sx;
            _dashLeapTargetCenterY = emergeY + NPC.height * 0.5f;
            _dashLeapTargetSurfaceTopY = topY;
            _dashLeapCooldown = 0;

            float speedMul = GetSpeedMultiplier();
            float g = DashLeapGravity * speedMul;

            Vector2 start = NPC.Center;
            Vector2 end = new Vector2(_dashLeapTargetCenterX, _dashLeapTargetCenterY);
            float dx = end.X - start.X;
            float dy = end.Y - start.Y;

            float distX = System.MathF.Abs(dx);
            float desiredTicks = 18f + distX / 28f;
            float maxVx = DashLeapMaxHorizSpeed * speedMul;
            int minTicksByHoriz = (int)System.MathF.Ceiling(distX / System.Math.Max(0.01f, maxVx));
            int totalTicks = (int)System.MathF.Round(MathHelper.Clamp(desiredTicks, 16f, 26f));
            if (totalTicks < minTicksByHoriz)
                totalTicks = minTicksByHoriz;
            totalTicks = System.Math.Clamp(totalTicks, 16, 30);

            float vx = dx / System.Math.Max(1f, totalTicks);
            float vy = (dy - 0.5f * g * totalTicks * totalTicks) / System.Math.Max(1f, totalTicks);

            float minUp = -DashLeapMinUpSpeed * speedMul;
            float maxUp = -DashLeapMaxUpSpeed * speedMul;
            if (vy > minUp)
                vy = minUp;
            vy = System.Math.Max(vy, maxUp);

            _dashLeapFlightTotalTicks = totalTicks;
            _dashLeapStartVelX = vx;
            _dashLeapStartVelY = vy;

            CurrentState = AIState.DashLeap;
            StateTimer = 0f;
            NPC.noTileCollide = true;
            NPC.rotation = BurrowStrikeTiltRadians * dir;
            NPC.velocity = new Vector2(_dashLeapStartVelX, _dashLeapStartVelY);
            NPC.netUpdate = true;
            return true;
        }

        private bool TryStartDashLeapForced(Player target)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return false;

            _dashLeapCooldown = 0;
            AIState before = CurrentState;
            StartDashLeap(target);
            return CurrentState != before && (CurrentState == AIState.DashLeapWindup || CurrentState == AIState.DashLeap);
        }

        private bool TryPickDashLeapTarget(Player target)
        {
            if (target == null || !target.active)
                return false;

            // 小跳不要太“精准”：以玩家附近随机落点为主（降低预判/降低命中确定性）
            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(4f, 10f);
            float baseY = target.Bottom.Y;
            float preciseChance = GetDualPeakPreciseChance();
            float errMul = JumpAndSkillErrorMul;
            float forgivingMinOffsetTiles = DualPeakForgivingMinOffsetTiles * errMul;

            for (int attempt = 0; attempt < 22; attempt++)
            {
                bool precise = Main.rand.NextFloat() < preciseChance;
                float radius = (precise ? DualPeakPreciseRadiusTiles : DualPeakForgivingRadiusTiles) * errMul;
                float offTiles = Main.rand.NextFloat(-radius, radius);
                if (!precise)
                {
                    if (System.Math.Abs(offTiles) < forgivingMinOffsetTiles)
                    {
                        float sign = offTiles == 0f ? (Main.rand.NextBool() ? 1f : -1f) : System.MathF.Sign(offTiles);
                        offTiles = sign * forgivingMinOffsetTiles;
                    }
                }
                else if (Main.rand.NextBool(6))
                {
                    offTiles += Main.rand.NextFloat(-0.60f, 0.60f) * errMul;
                }

                float x = predictedX + offTiles * 16f;
                float maxDelta = (BurrowStrikeTargetOffsetMaxTiles + 6.0f) * 16f;
                x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);

                // 允许“跳过玩家/落在玩家身后”：少量概率强制把落点放到玩家另一侧
                if (Main.rand.NextFloat() < JumpOvershootChance)
                {
                    float side = NPC.Center.X < target.Center.X ? 1f : -1f;
                    float overshootPx = Main.rand.NextFloat(JumpOvershootMinTiles, JumpOvershootMaxTiles) * 16f;
                    x = target.Center.X + side * overshootPx + Main.rand.NextFloat(-0.75f, 0.75f) * 16f * errMul;
                    x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                }

                if (!precise)
                {
                    float minOffsetPx = forgivingMinOffsetTiles * 16f;
                    float dx = x - target.Center.X;
                    if (System.Math.Abs(dx) < minOffsetPx)
                    {
                        x = target.Center.X + (dx >= 0f ? minOffsetPx : -minOffsetPx);
                        x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);
                    }
                }

                if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                    continue;

                _dashLeapTargetCenterX = surfaceWorldX;
                _dashLeapTargetCenterY = emergeTargetY + NPC.height * 0.5f;
                _dashLeapTargetSurfaceTopY = surfaceTopY;
                return true;
            }

            return false;
        }

        private bool TryPickBurrowStrikeTarget(Player target)
        {
            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(10f, 26f);
            float baseY = target.Bottom.Y;
            float errMul = JumpAndSkillErrorMul;

            for (int attempt = 0; attempt < 18; attempt++)
            {
                float sign = Main.rand.NextBool() ? 1f : -1f;
                float offsetTiles = Main.rand.NextFloat(BurrowStrikeTargetOffsetMinTiles, BurrowStrikeTargetOffsetMaxTiles) * sign;
                float jitterTiles = Main.rand.NextFloat(-2.25f, 2.25f) * errMul;
                if (Main.rand.NextBool(5))
                    jitterTiles += Main.rand.NextFloat(-3.5f, 3.5f) * errMul;

                float x = predictedX + (offsetTiles + jitterTiles) * 16f;

                // 不要离玩家太远：避免“出屏外砸人”的不公平
                float maxDelta = (BurrowStrikeTargetOffsetMaxTiles + 4.0f) * 16f;
                x = MathHelper.Clamp(x, target.Center.X - maxDelta, target.Center.X + maxDelta);

                if (TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                {
                    _burrowStrikeSurfaceX = surfaceWorldX;
                    _burrowStrikeSurfaceTopY = surfaceTopY;
                    _burrowStrikeEmergeTargetY = emergeTargetY;
                    _burrowStrikeEmergeStartY = emergeTargetY + BurrowStrikeRiseOffset;
                    return true;
                }
            }

            return false;
        }

        private bool TryPickBurrowStrikeWarningRings(Player target)
        {
            _burrowStrikeWarningRingCount = 0;
            _burrowStrikeWarningRingSurfaceX1 = 0f;
            _burrowStrikeWarningRingSurfaceTopY1 = 0f;
            _burrowStrikeWarningRingSurfaceX2 = 0f;
            _burrowStrikeWarningRingSurfaceTopY2 = 0f;
            _burrowStrikeWarningRingSurfaceX3 = 0f;
            _burrowStrikeWarningRingSurfaceTopY3 = 0f;
            _burrowStrikeWarningRingSurfaceX4 = 0f;
            _burrowStrikeWarningRingSurfaceTopY4 = 0f;

            if (target == null || !target.active || target.dead)
                return false;

            float predictedX = target.Center.X + target.velocity.X * Main.rand.NextFloat(10f, 26f);
            float baseY = target.Bottom.Y;

            float minX;
            float maxX;
            float zoom = 1f;
            if (Main.netMode != NetmodeID.Server)
            {
                zoom = System.Math.Max(0.01f, Main.GameViewMatrix.Zoom.X);
                float viewW = Main.screenWidth / zoom;
                minX = Main.screenPosition.X + BurrowStrikeWarningRingScreenMarginPixels;
                maxX = Main.screenPosition.X + viewW - BurrowStrikeWarningRingScreenMarginPixels;
            }
            else
            {
                // Dedicated server 没有“屏幕”概念：用“玩家附近一屏范围”的近似即可。
                float approxRange = (BurrowStrikeTargetOffsetMaxTiles + 10f) * 16f;
                minX = target.Center.X - approxRange;
                maxX = target.Center.X + approxRange;
            }

            // 再加一层“不要离玩家太远”的公平约束
            // 预警圈需要更“分散”，因此这里允许比真实破土范围略大一点（仍保证在屏幕内/玩家附近，且不会出屏砸人）。
            float maxDelta = (BurrowStrikeTargetOffsetMaxTiles + 12.0f) * 16f;
            minX = System.Math.Max(minX, target.Center.X - maxDelta);
            maxX = System.Math.Min(maxX, target.Center.X + maxDelta);
            if (maxX <= minX + 32f)
            {
                minX = target.Center.X - maxDelta;
                maxX = target.Center.X + maxDelta;
            }

            float minSepPx = BurrowStrikeWarningRingMinSeparationTiles * 16f;
            float minAwayFromPlayerPx = 3.0f * 16f;

            float ringX1 = 0f, ringTopY1 = 0f;
            float ringX2 = 0f, ringTopY2 = 0f;
            float ringX3 = 0f, ringTopY3 = 0f;
            float ringEmergeY1 = 0f, ringEmergeY2 = 0f, ringEmergeY3 = 0f;

            // 主方案：把可选范围分成三段（左/中/右），每段各取一个点，天然分散。
            int found = 0;
            float rangeW = System.Math.Max(0f, maxX - minX);
            bool useSegments = rangeW >= minSepPx * 2.35f;
            if (useSegments)
            {
                for (int seg = 0; seg < BurrowStrikeWarningRingCount; seg++)
                {
                    float segMin = MathHelper.Lerp(minX, maxX, seg / 3f);
                    float segMax = MathHelper.Lerp(minX, maxX, (seg + 1) / 3f);
                    if (segMax <= segMin + 32f)
                        continue;

                    bool got = false;
                    for (int attempt = 0; attempt < 26; attempt++)
                    {
                        float x = Main.rand.NextFloat(segMin, segMax);
                        if (Main.rand.NextBool(3))
                            x = MathHelper.Lerp(x, predictedX, 0.20f);

                        float dxFromPlayer = x - target.Center.X;
                        if (System.Math.Abs(dxFromPlayer) < minAwayFromPlayerPx)
                            x = target.Center.X + (dxFromPlayer >= 0f ? minAwayFromPlayerPx : -minAwayFromPlayerPx);

                        if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                            continue;

                        // 额外保险：如果地形导致三段最终落在很近的位置，再做一次分散检查
                        if (found >= 1 && System.Math.Abs(surfaceWorldX - ringX1) < minSepPx) continue;
                        if (found >= 2 && System.Math.Abs(surfaceWorldX - ringX2) < minSepPx) continue;

                        if (found == 0) { ringX1 = surfaceWorldX; ringTopY1 = surfaceTopY; ringEmergeY1 = emergeTargetY; }
                        else if (found == 1) { ringX2 = surfaceWorldX; ringTopY2 = surfaceTopY; ringEmergeY2 = emergeTargetY; }
                        else { ringX3 = surfaceWorldX; ringTopY3 = surfaceTopY; ringEmergeY3 = emergeTargetY; }

                        found++;
                        got = true;
                        break;
                    }

                    if (!got)
                        break;
                }
            }

            // 备用方案：随机取点 + 最小间距约束（适配极端小屏/高缩放导致范围很窄的情况）
            if (found < BurrowStrikeWarningRingCount)
            {
                found = 0;
                for (int attempt = 0; attempt < 120 && found < BurrowStrikeWarningRingCount; attempt++)
                {
                    float x = Main.rand.NextFloat(minX, maxX);
                    if (Main.rand.NextBool(2))
                        x = MathHelper.Lerp(x, predictedX, 0.55f);

                    float dxFromPlayer = x - target.Center.X;
                    if (System.Math.Abs(dxFromPlayer) < minAwayFromPlayerPx)
                        x = target.Center.X + (dxFromPlayer >= 0f ? minAwayFromPlayerPx : -minAwayFromPlayerPx);

                    if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                        continue;

                    if (found >= 1 && System.Math.Abs(surfaceWorldX - ringX1) < minSepPx) continue;
                    if (found >= 2 && System.Math.Abs(surfaceWorldX - ringX2) < minSepPx) continue;

                    if (found == 0) { ringX1 = surfaceWorldX; ringTopY1 = surfaceTopY; ringEmergeY1 = emergeTargetY; }
                    else if (found == 1) { ringX2 = surfaceWorldX; ringTopY2 = surfaceTopY; ringEmergeY2 = emergeTargetY; }
                    else { ringX3 = surfaceWorldX; ringTopY3 = surfaceTopY; ringEmergeY3 = emergeTargetY; }

                    found++;
                }
            }

            if (found < BurrowStrikeWarningRingCount)
            {
                // 兜底：至少保证能选到一个点，否则整招失效会很“抽搐”
                if (!TryPickBurrowStrikeTarget(target))
                    return false;

                ringX1 = _burrowStrikeSurfaceX;
                ringTopY1 = _burrowStrikeSurfaceTopY;
                ringEmergeY1 = _burrowStrikeEmergeTargetY;

                // 再补两个点（失败就用更近的随机偏移）
                found = 1;
                for (int attempt = 0; attempt < 60 && found < BurrowStrikeWarningRingCount; attempt++)
                {
                    float x = ringX1 + Main.rand.NextFloat(-maxDelta, maxDelta);
                    if (!TryFindSurfaceTopY(x, baseY, out float surfaceWorldX, out float surfaceTopY, out float emergeTargetY))
                        continue;
                    if (System.Math.Abs(surfaceWorldX - ringX1) < minSepPx) continue;
                    if (found >= 2 && System.Math.Abs(surfaceWorldX - ringX2) < minSepPx) continue;

                    if (found == 1) { ringX2 = surfaceWorldX; ringTopY2 = surfaceTopY; ringEmergeY2 = emergeTargetY; }
                    else { ringX3 = surfaceWorldX; ringTopY3 = surfaceTopY; ringEmergeY3 = emergeTargetY; }
                    found++;
                }

                if (found < BurrowStrikeWarningRingCount)
                    return false;
            }

            // 在三个圈里随机选择破土点，并尽量避免与上一次破土点过近
            int chosen = Main.rand.Next(0, BurrowStrikeWarningRingCount);
            float chosenX =
                chosen == 0 ? ringX1 :
                chosen == 1 ? ringX2 :
                ringX3;

            float minChangePx = BurrowStrikeWarningRingMinChangeFromLastTiles * 16f;
            if (!float.IsNaN(_burrowStrikeLastEmergeSurfaceX) &&
                System.Math.Abs(chosenX - _burrowStrikeLastEmergeSurfaceX) < minChangePx)
            {
                float d1 = System.Math.Abs(ringX1 - _burrowStrikeLastEmergeSurfaceX);
                float d2 = System.Math.Abs(ringX2 - _burrowStrikeLastEmergeSurfaceX);
                float d3 = System.Math.Abs(ringX3 - _burrowStrikeLastEmergeSurfaceX);
                if (d2 >= d1 && d2 >= d3) chosen = 1;
                else if (d3 >= d1 && d3 >= d2) chosen = 2;
                else chosen = 0;
            }

            _burrowStrikeLastEmergeSurfaceX =
                chosen == 0 ? ringX1 :
                chosen == 1 ? ringX2 :
                ringX3;

            // 存圈（客户端用于画预警）
            _burrowStrikeWarningRingCount = BurrowStrikeWarningRingCount;
            _burrowStrikeWarningRingSurfaceX1 = ringX1;
            _burrowStrikeWarningRingSurfaceTopY1 = ringTopY1;
            _burrowStrikeWarningRingSurfaceX2 = ringX2;
            _burrowStrikeWarningRingSurfaceTopY2 = ringTopY2;
            _burrowStrikeWarningRingSurfaceX3 = ringX3;
            _burrowStrikeWarningRingSurfaceTopY3 = ringTopY3;
            _burrowStrikeWarningRingSurfaceX4 = 0f;
            _burrowStrikeWarningRingSurfaceTopY4 = 0f;

            // 选真实破土点（用于后续破土/抛物线）
            if (chosen == 0)
            {
                _burrowStrikeSurfaceX = ringX1;
                _burrowStrikeSurfaceTopY = ringTopY1;
                _burrowStrikeEmergeTargetY = ringEmergeY1;
            }
            else if (chosen == 1)
            {
                _burrowStrikeSurfaceX = ringX2;
                _burrowStrikeSurfaceTopY = ringTopY2;
                _burrowStrikeEmergeTargetY = ringEmergeY2;
            }
            else
            {
                _burrowStrikeSurfaceX = ringX3;
                _burrowStrikeSurfaceTopY = ringTopY3;
                _burrowStrikeEmergeTargetY = ringEmergeY3;
            }

            _burrowStrikeEmergeStartY = _burrowStrikeEmergeTargetY + BurrowStrikeRiseOffset;
            return true;
        }

    }
}

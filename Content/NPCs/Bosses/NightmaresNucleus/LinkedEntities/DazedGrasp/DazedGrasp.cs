using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities
{
    /// <summary>
    /// 恍惚之握（V2 · 二阶段常驻 2 只）。
    /// <para>
    /// 不再是"从地底钻出来追人打"的蠕虫，而是**像小行星环一样绕本体做伪 3D 环绕**
    /// （做法参考 Catalyst · Astrageldon 的 <c>AstraRock</c> 轨道模式）：
    /// 环平面上的圆点其 Y 就是深度轴，深度轴按呼吸系数压扁 → 环在侧视/俯视之间呼吸，
    /// 整个椭圆再慢旋；投影在近侧时放大、变亮、画在其它 NPC 之上，远侧时缩小、压暗、
    /// 画到非实体物块之后的层，被本体挡住。
    /// </para>
    /// <para>
    /// 数值：HP 800（按人数小幅缩放）、接触伤害 50/80/110（经典/专家/大师，体节 25/40/55）；二阶段可被攻击（<see cref="NPC.dontTakeDamage"/> 只在入场 20f 内为真）。
    /// </para>
    /// </summary>
    public class NucleusDazedGrasp : BaseWormHead<NucleusDazedGraspBody, NucleusDazedGraspTail>
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";

        private const int SegmentCountNormal = 8;
        private const int SegmentCountExpert = 10;
        private const int SegmentCountMaster = 12;
        private const int ContactEnableTick = 20;

        internal new const float SegmentSpacingFactor = 0.38f;
        internal const float HeadWidth = 92f;
        internal const float BodyWidth = 22f;
        internal const float TailWidth = 108f;
        internal const float OrientationFlipThreshold = 0.15f;
        internal const float SegmentRigidity = 0.2f;
        internal const float SegmentMaxRotation = 0.5f;

        // ---- 小行星环式伪 3D 轨道（参考 Catalyst · Astrageldon 的 AstraRock）----
        /// <summary>环上角速度（弧度/tick）。0.0165 ≈ 6.4 秒一圈。</summary>
        private const float OrbitAngularSpeed = 0.0165f;
        /// <summary>
        /// 环半径（像素）——两只握错开半圈。
        /// 历史：320 几乎贴着 474px 高的本体、640 又太远挡不住子弹，取中间值当"贴身弹幕墙"。
        /// 上限受场地限制：本体锚点离场地底约 45 格（720px），再大椭圆转到竖直时会顶进地板。
        /// </summary>
        private const float OrbitRadius = 440f;
        /// <summary>环面在屏幕上的基础倾角（度）。</summary>
        private const float OrbitTiltDegrees = 18f;
        /// <summary>环面慢旋速度（度/tick），让椭圆长轴缓缓转。</summary>
        private const float RingSpinDegreesPerTick = 0.30f;
        /// <summary>呼吸压扁的周期（tick）：100 多帧一次"侧视↔俯视"。</summary>
        private const float BreathPeriodTicks = 120f;
        /// <summary>黄金比 φ（斐波那契数列相邻项比值的极限）。</summary>
        private const float GoldenRatio = 1.61803398875f;

        /// <summary>一阶段螺旋外扩：斐波那契半径基数、安全上限、转速与离场半径。</summary>
        private const float SpiralBaseRadius = 9f;
        private const float SpiralMaxRadius = 2800f;
        /// <summary>角速度：0.030 rad/t ⇒ 每 90° 约 52t，扫满半个场地约 10 秒（原来 0.045 太快）。</summary>
        private const float SpiralAngularSpeed = 0.030f;
        /// <summary>场地尺寸取不到时的兜底离场半径。</summary>
        private const float SpiralFallbackDespawnRadius = 1500f;
        /// <summary>呼吸压扁系数范围：越小越接近侧视一条线。</summary>
        private const float FlattenMin = 0.30f;
        private const float FlattenMax = 0.62f;
        private const float OrbitVerticalOffset = -26f;
        /// <summary>入场阶段时长：从传送门位置平滑并入轨道。</summary>
        private const int EntryTicks = 44;
        private const int FadeInTicks = 18;

        /// <summary>头颅血量基准：1000 / 1500 / 2000（按人数小幅放大）。</summary>
        private const int ClassicLifeMax = 1000;
        private const int ExpertLifeMax = 1500;
        private const int MasterLifeMax = 2000;

        private bool _segmentsSpawned;
        private int _verifyChainTimer;
        private int _fadeTicks;
        private float _heading = -MathHelper.PiOver2;
        private float _orbitDepth;
        private float _orbitRadius;
        private Vector2 _entryStart;

        internal float ChainHeading => _heading;
        internal int GraspSlot => (int)NPC.ai[0];
        private int BossId => (int)NPC.ai[1];

        /// <summary>轨道参数角（也决定伪 3D 深度），写进 ai[2] 随 NPC 同步。</summary>
        private float OrbitAngle
        {
            get => NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        /// <summary>0 = 入场中，≥1 = 已进入稳定环绕。</summary>
        private bool Entered => NPC.ai[3] >= 1f;

        private int EntryElapsed => Math.Min((int)NPC.localAI[1], EntryTicks);

        internal bool ContactActive => _fadeTicks >= ContactEnableTick;

        /// <summary>当前在轨道远侧（用于选择绘制层：远侧画在本体后面）。</summary>
        internal bool IsFarSide => _orbitDepth < -0.15f;

        internal static bool IsValidFollowingNPC(NPC following, NPC self)
        {
            if (following is null || !following.active)
                return false;
            if (following.type == ModContent.NPCType<NucleusDazedGrasp>())
                return true;
            if ((following.type == ModContent.NPCType<NucleusDazedGraspBody>()
                || following.type == ModContent.NPCType<NucleusDazedGraspTail>())
                && following.realLife == self.realLife)
                return true;
            return false;
        }

        public override void SetDefaults()
        {
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.aiStyle = -1;
            NPC.width = 92;
            NPC.height = 70;
            NPC.lavaImmune = true;
            NPC.knockBackResist = 0f;
            NPC.damage = 50;
            NPC.lifeMax = ClassicLifeMax;
            NPC.netAlways = true;
            NPC.dontTakeDamage = true;
            NPC.dontCountMe = true;
            NPC.hide = true;
            NPC.HitSound = SoundID.NPCHit3;
            NPC.DeathSound = SoundID.NPCDeath1;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
                NPC.damage = 110;
            else if (Main.expertMode)
                NPC.damage = 80;

            // 血量 1000/1500/2000 基准，按人数小幅缩放（与花圃同口径）
            int baseLife = Main.masterMode ? MasterLifeMax : Main.expertMode ? ExpertLifeMax : ClassicLifeMax;
            float playerMultiplier = 1f + MathHelper.Clamp(numPlayers - 1, 0, 4) * 0.15f;
            NPC.lifeMax = (int)MathF.Round(baseLife * playerMultiplier);
        }

        public override void AI()
        {
            NPC.localAI[0]++;
            _fadeTicks++;

            if (!TryGetBoss(out NPC boss))
            {
                NPC.active = false;
                return;
            }

            if (_fadeTicks == 1)
            {
                _entryStart = NPC.Center;
                // 两只错开半圈，并在不同轨道面上
                OrbitAngle = GraspSlot == 1 ? 0f : MathHelper.Pi;
                EmitTeleportArrival(NPC.Center);
            }

            Vector2 previousCenter = NPC.Center;

            NPC.dontTakeDamage = _fadeTicks < ContactEnableTick;
            NPC.timeLeft = 10;

            // 入场推进：每侧各自跑同一套确定性曲线，只影响表现
            if (!Entered)
            {
                NPC.localAI[1] = MathHelper.Clamp(NPC.localAI[1] + 1f, 0f, EntryTicks);
                if (Main.netMode != NetmodeID.MultiplayerClient && EntryElapsed >= EntryTicks)
                {
                    NPC.ai[3] = 1f;
                    NPC.netUpdate = true;
                }
            }

            if (Entered)
                OrbitAngle = MathHelper.WrapAngle(OrbitAngle + OrbitAngularSpeed);

            Vector2 orbitPos = ComputeOrbitPosition(boss);
            Vector2 targetPos = Entered
                ? orbitPos
                : Vector2.Lerp(_entryStart, orbitPos, EaseOutCubic(EntryElapsed / (float)EntryTicks));

            Vector2 motion = targetPos - NPC.Center;
            if (motion.LengthSquared() > 0.01f)
                _heading = motion.ToRotation();

            NPC.Center = targetPos;
            NPC.velocity = Vector2.Zero;

            // 一阶段的螺旋是「一次性外扩」：**先把整个场地扫一遍**再离场；
            // 环绕（小行星环）只属于二阶段，不能停在外圈继续转。
            if (Entered
                && boss.ModNPC is NightmaresNucleus nucleus
                && nucleus.IsFirstPhase
                && _orbitRadius >= GetSpiralDespawnRadius(boss))
            {
                if (Main.netMode != NetmodeID.MultiplayerClient)
                {
                    NPC.active = false;
                    NPC.netUpdate = true;
                }
                return;
            }

            if (!Entered)
                EmitTeleportThrustTrail(previousCenter, targetPos);

            UpdatePseudoDepth();

            if (!_segmentsSpawned && Main.netMode != NetmodeID.MultiplayerClient)
            {
                SpawnSegments();
                _segmentsSpawned = true;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient && ++_verifyChainTimer >= 30)
            {
                _verifyChainTimer = 0;
                VerifyChainIntegrity();
            }

            UpdateOrientation(_heading.ToRotationVector2());
            Lighting.AddLight(NPC.Center, new Vector3(0.26f, 0.04f, 0.38f) * NPC.Opacity);
        }

        /// <summary>
        /// 小行星环式投影（抄 Catalyst · Astrageldon 的 AstraRock 思路）：
        /// <list type="number">
        /// <item>先在"环平面"上取圆的点，圆点的 Y 就是**深度轴**；</item>
        /// <item>把深度轴按呼吸系数压扁 —— 环在屏幕上时宽时窄（侧视↔俯视之间呼吸）；</item>
        /// <item>整个椭圆再慢旋 —— 环的长轴缓缓转向；</item>
        /// <item>压扁前的 Y 归一化值就是深度，同时决定前后绘制层与缩放。</item>
        /// </list>
        /// 两只握错开半圈，同向绕行（就是同一只环上的两颗小行星）。
        /// </summary>
        private Vector2 ComputeOrbitPosition(NPC boss)
        {
            float age = (int)NPC.localAI[0];

            // 一阶段：螺旋外扩（半径按斐波那契数列递增）；二阶段：环绕本体
            bool spiral = boss.ModNPC is NightmaresNucleus nucleus && nucleus.IsFirstPhase;

            float radius = OrbitRadius;
            float ringAngle = OrbitAngle;
            if (spiral)
            {
                // 黄金螺旋（斐波那契方块里接四分之一圆）：每转 90° 半径 ×φ
                float swept = age * SpiralAngularSpeed;
                radius = MathF.Min(SpiralMaxRadius, GoldenSpiralRadius(swept, SpiralBaseRadius));
                ringAngle = MathHelper.WrapAngle(OrbitAngle + swept);
            }

            Vector2 ringPoint = new Vector2(radius, 0f).RotatedBy(ringAngle);
            _orbitRadius = radius;
            _orbitDepth = MathHelper.Clamp(ringPoint.Y / Math.Max(radius, 1f), -1f, 1f);

            float breathe = 0.5f + 0.5f * MathF.Cos(age / BreathPeriodTicks * MathHelper.Pi);
            float flatten = MathHelper.Lerp(FlattenMin, FlattenMax, breathe);

            Vector2 projected = new Vector2(ringPoint.X, ringPoint.Y * flatten);
            projected = projected.RotatedBy(MathHelper.ToRadians(OrbitTiltDegrees + age * RingSpinDegreesPerTick));

            return boss.Center + projected + new Vector2(0f, OrbitVerticalOffset);
        }

        /// <summary>
        /// 黄金螺旋半径：<c>r(θ) = R0 · φ^(θ / (π/2))</c>——每转 90° 半径乘 φ，
        /// 对应斐波那契方块里逐块内接的四分之一圆（φ 是相邻项比值极限）。
        /// </summary>
        /// <summary>
        /// 离场半径 = 场地包围盒四个角里离本体最远的那个距离（再留 5% 余量），
        /// 保证螺旋先把整个场地扫一遍；取不到场地尺寸时退回 1500。
        /// </summary>
        private static float GetSpiralDespawnRadius(NPC boss)
        {
            Rectangle bounds = Common.Systems.NightmarePlaceCorruptionGen.BuildingBounds;
            if (bounds == Rectangle.Empty || bounds.Width <= 8 || bounds.Height <= 8)
                return SpiralFallbackDespawnRadius;

            Vector2 center = boss.Center;
            float left = bounds.Left * 16f;
            float right = bounds.Right * 16f;
            float top = bounds.Top * 16f;
            float bottom = bounds.Bottom * 16f;

            float max = 0f;
            max = MathF.Max(max, Vector2.Distance(center, new Vector2(left, top)));
            max = MathF.Max(max, Vector2.Distance(center, new Vector2(right, top)));
            max = MathF.Max(max, Vector2.Distance(center, new Vector2(right, bottom)));
            max = MathF.Max(max, Vector2.Distance(center, new Vector2(left, bottom)));

            return MathHelper.Clamp(max * 1.05f, 900f, SpiralMaxRadius);
        }

        private static float GoldenSpiralRadius(float sweptAngle, float baseRadius)
            => baseRadius * MathF.Pow(GoldenRatio, sweptAngle / MathHelper.PiOver2);

        /// <summary>深度 → 缩放 / 透明度；远侧更小更暗（配合 <see cref="DrawBehind"/> 换层）。</summary>
        private void UpdatePseudoDepth()
        {
            float depth01 = _orbitDepth * 0.5f + 0.5f;

            NPC.scale = MathHelper.Lerp(0.74f, 1.08f, depth01);
            float fade = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(_fadeTicks / (float)FadeInTicks, 0f, 1f));
            NPC.Opacity = fade * MathHelper.Lerp(0.55f, 1f, depth01);
        }

        private static float EaseOutCubic(float t)
        {
            t = MathHelper.Clamp(t, 0f, 1f);
            float u = 1f - t;
            return 1f - u * u * u;
        }

        /// <summary>
        /// 传送落点的爆散（幽花式闪现）：一团虚空火花 + 一道纵向光柱 + 传送音效。
        /// 由 AI 在 <c>_fadeTicks == 1</c> 时客户端侧调用，多人下每个客户端各自看到。
        /// </summary>
        private static void EmitTeleportArrival(Vector2 center)
        {
            if (Main.dedServ)
                return;

            for (int i = 0; i < 26; i++)
            {
                Vector2 dir = Main.rand.NextVector2Circular(1f, 1f);
                Dust spark = Dust.NewDustPerfect(
                    center + dir * Main.rand.NextFloat(6f, 34f),
                    DustID.PortalBoltTrail,
                    dir * Main.rand.NextFloat(1.4f, 3.4f),
                    0,
                    new Color(196, 132, 255),
                    Main.rand.NextFloat(1.0f, 1.6f));
                spark.noGravity = true;
                spark.noLight = true;
            }

            // 纵向光柱：暗示"从上往下刺进来"
            for (int i = 0; i < 14; i++)
            {
                Vector2 pos = center + new Vector2(Main.rand.NextFloat(-14f, 14f), Main.rand.NextFloat(-96f, 18f));
                Dust beam = Dust.NewDustPerfect(
                    pos,
                    DustID.Shadowflame,
                    -Vector2.UnitY * Main.rand.NextFloat(2.2f, 5.2f),
                    90,
                    default,
                    Main.rand.NextFloat(1.1f, 1.7f));
                beam.noGravity = true;
            }

            SoundEngine.PlaySound(SoundID.Item8 with { Volume = 1.15f, Pitch = -0.18f }, center);
        }

        /// <summary>
        /// 入场突刺的尾迹：沿上一帧→当前帧的路径撒虚空火花（参考 Infernum 幽花传送轨迹）。
        /// 每帧最多 4 粒，避免 44t 入场把粒子池刷爆。
        /// </summary>
        private static void EmitTeleportThrustTrail(Vector2 previousCenter, Vector2 currentCenter)
        {
            if (Main.dedServ)
                return;

            Vector2 delta = currentCenter - previousCenter;
            if (delta.LengthSquared() < 1f)
                return;

            int steps = Math.Clamp((int)(delta.Length() / 16f), 1, 4);
            Vector2 backward = -delta.SafeNormalize(Vector2.UnitY) * Main.rand.NextFloat(0.4f, 1.2f);

            for (int i = 0; i < steps; i++)
            {
                Vector2 pos = Vector2.Lerp(previousCenter, currentCenter, (i + 1) / (float)steps)
                    + Main.rand.NextVector2Circular(8f, 8f);
                Dust trail = Dust.NewDustPerfect(
                    pos,
                    DustID.PortalBoltTrail,
                    backward + Main.rand.NextVector2Circular(0.5f, 0.5f),
                    0,
                    new Color(168, 96, 240),
                    Main.rand.NextFloat(0.8f, 1.25f));
                trail.noGravity = true;
                trail.noLight = true;
            }

            if (Main.rand.NextBool(2))
            {
                Dust glow = Dust.NewDustPerfect(
                    currentCenter + Main.rand.NextVector2Circular(18f, 18f),
                    DustID.Shadowflame,
                    Main.rand.NextVector2Circular(1.2f, 1.2f),
                    90,
                    default,
                    Main.rand.NextFloat(1.1f, 1.6f));
                glow.noGravity = true;
            }
        }

        private bool TryGetBoss(out NPC boss)
        {
            boss = null;
            if (BossId < 0 || BossId >= Main.maxNPCs)
                return false;

            NPC candidate = Main.npc[BossId];
            if (!candidate.active || candidate.type != ModContent.NPCType<NightmaresNucleus>())
                return false;

            boss = candidate;
            return true;
        }

        internal static float GetLinkDistance(int segmentIndex, bool isTail)
        {
            if (isTail)
                return SegmentSpacingFactor * (BodyWidth + TailWidth);
            if (segmentIndex <= 0)
                return SegmentSpacingFactor * (HeadWidth + BodyWidth);
            return SegmentSpacingFactor * BodyWidth * 2f;
        }

        internal static Vector2 MoveTowards(Vector2 current, Vector2 target, float maxAmount)
        {
            Vector2 difference = target - current;
            float distance = difference.Length();
            if (distance <= maxAmount || distance == 0f)
                return target;
            return current + difference / distance * maxAmount;
        }

        internal static float AngleLerp(float current, float target, float amount)
        {
            return current + MathHelper.WrapAngle(target - current) * amount;
        }

        private void SpawnSegments()
        {
            int bodyCount = Main.masterMode ? SegmentCountMaster : Main.expertMode ? SegmentCountExpert : SegmentCountNormal;
            int previousId = NPC.whoAmI;

            for (int i = 0; i < bodyCount; i++)
            {
                NPC body = NPC.NewNPCDirect(
                    NPC.GetSource_FromAI(),
                    NPC.Center,
                    ModContent.NPCType<NucleusDazedGraspBody>(),
                    previousId,
                    previousId);
                if (!body.active)
                    Mod.Logger.Warn($"[NucleusDazedGrasp] Body segment {i} failed to spawn (NPC slots exhausted?)");
                body.realLife = NPC.whoAmI;
                body.ai[2] = i;
                body.localAI[0] = 8f;
                body.localAI[1] = _heading;
                body.Opacity = NPC.Opacity;
                body.netUpdate = true;
                previousId = body.whoAmI;
            }

            NPC tail = NPC.NewNPCDirect(
                NPC.GetSource_FromAI(),
                NPC.Center,
                ModContent.NPCType<NucleusDazedGraspTail>(),
                previousId,
                previousId);
            if (!tail.active)
                Mod.Logger.Warn("[NucleusDazedGrasp] Tail segment failed to spawn (NPC slots exhausted?)");
            tail.realLife = NPC.whoAmI;
            tail.ai[2] = bodyCount;
            tail.localAI[0] = 8f;
            tail.localAI[1] = _heading;
            tail.Opacity = NPC.Opacity;
            tail.netUpdate = true;
            NPC.netUpdate = true;
        }

        private void VerifyChainIntegrity()
        {
            int bodyCount = Main.masterMode ? SegmentCountMaster : Main.expertMode ? SegmentCountExpert : SegmentCountNormal;
            int expectedTotal = bodyCount + 1;
            int bodyType = ModContent.NPCType<NucleusDazedGraspBody>();
            int tailType = ModContent.NPCType<NucleusDazedGraspTail>();

            var slots = new NPC[expectedTotal];
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.realLife != NPC.whoAmI)
                    continue;
                if (n.type != bodyType && n.type != tailType)
                    continue;

                slots[Math.Clamp((int)n.ai[2], 0, expectedTotal - 1)] = n;
            }

            int firstBroken = -1;
            for (int i = 0; i < expectedTotal; i++)
            {
                NPC s = slots[i];
                if (s is null)
                {
                    firstBroken = i;
                    break;
                }

                float expectedLinkId = i == 0 ? NPC.whoAmI : slots[i - 1].whoAmI;
                if (s.ai[0] != expectedLinkId || !IsValidFollowingNPC(Main.npc[(int)s.ai[0]], s))
                {
                    firstBroken = i;
                    break;
                }
            }

            if (firstBroken < 0)
                return;

            NPC previous = firstBroken == 0 ? NPC : slots[firstBroken - 1];
            for (int i = firstBroken; i < expectedTotal; i++)
            {
                if (slots[i] is { active: true } survivor)
                {
                    if (survivor.ai[0] != previous.whoAmI)
                    {
                        survivor.ai[0] = previous.whoAmI;
                        survivor.netUpdate = true;
                    }
                    previous = survivor;
                    continue;
                }

                int type = i == expectedTotal - 1 ? tailType : bodyType;
                NPC seg = NPC.NewNPCDirect(NPC.GetSource_FromAI(), previous.Center, type, previous.whoAmI, previous.whoAmI);
                seg.realLife = NPC.whoAmI;
                seg.ai[2] = i;
                seg.localAI[0] = 8f;
                seg.localAI[1] = _heading;
                seg.Opacity = NPC.Opacity;
                seg.netUpdate = true;
                previous = seg;
            }

            Mod.Logger.Warn($"[NucleusDazedGrasp] Repaired chain from segment {firstBroken}.");
        }

        private void UpdateOrientation(Vector2 direction)
        {
            direction = direction.SafeNormalize(-Vector2.UnitY);
            if (NPC.spriteDirection == -1)
            {
                if (direction.X >= OrientationFlipThreshold)
                    NPC.spriteDirection = 1;
            }
            else if (direction.X <= -OrientationFlipThreshold)
            {
                NPC.spriteDirection = -1;
            }

            if (NPC.spriteDirection == -1)
                NPC.rotation = direction.ToRotation();
            else
                NPC.rotation = (-direction).ToRotation();
        }

        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            cooldownSlot = 1;
            return ContactActive;
        }

        // ===== 共享碰撞箱（2026-12-14）=====
        // 头/身/尾是多个独立 NPC，但整条蠕虫只认头部 NPC.immune[] 这一份受击免疫窗口：
        // 任何一击（近战/穿透弹）命中任意一节后都写头部，其它节同时被挡住，等于"整条虫一个碰撞箱"。

        /// <summary>该玩家此刻是否还在整条虫共用的受击免疫窗口内。</summary>
        internal bool IsSharedImmune(int playerIndex)
            => playerIndex >= 0 && playerIndex < NPC.immune.Length && NPC.immune[playerIndex] > 0;

        /// <summary>给整条虫记一次受击免疫（取较长者，不缩短已有窗口）。</summary>
        internal void MarkSharedImmune(int playerIndex, int ticks)
        {
            if (ticks <= 0 || playerIndex < 0 || playerIndex >= NPC.immune.Length)
                return;
            if (ticks > NPC.immune[playerIndex])
                NPC.immune[playerIndex] = ticks;
        }

        public override bool? CanBeHitByItem(Player player, Item item)
            => NPC.dontTakeDamage || IsSharedImmune(player.whoAmI) ? false : null;

        public override bool? CanBeHitByProjectile(Projectile projectile)
        {
            if (NPC.dontTakeDamage)
                return false;
            // 单发弹（maxPenetrate == 1）按原版无视免疫：命中即消失，不会同一击重复结算
            if (projectile.maxPenetrate == 1 && !projectile.appliesImmunityTimeOnSingleHits)
                return null;
            return IsSharedImmune(projectile.owner) ? false : null;
        }

        public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            // 近战：和原版一致，免疫窗口 = 本次挥击剩余动画帧
            MarkSharedImmune(player.whoAmI, Math.Max(1, player.itemAnimation));
        }

        public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            // 补上 usesLocalNPCImmunity 弹（原版对它们不写 NPC.immune[]），否则同一发穿透弹还能顺路再打体节
            if (projectile.maxPenetrate == 1 && !projectile.appliesImmunityTimeOnSingleHits)
                return;
            int ticks = projectile.usesLocalNPCImmunity && projectile.localNPCHitCooldown > 0
                ? projectile.localNPCHitCooldown
                : 10;
            MarkSharedImmune(projectile.owner, ticks);
        }

        // 恍惚之握自己有独立血池（头的 NPC.life），给头挂回原版血条：受伤后自动在头顶显示，
        // 体节仍然 DrawHealthBar=false（它们只是共享碰撞箱的墙，血全扣在头上）。
        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
        {
            scale = 1.25f;
            return null;
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            GraspDraw.DrawSingle(NPC, verticalMirror: true);
            return false;
        }

        public override void DrawBehind(int index)
        {
            // 一阶段：跑到本体的图层后面（先用"物块之后"的层画，正常 NPC 层的本体自然盖住它）
            // 二阶段：保持原样，画在弹幕层最前面，避免被高大的本体整只挡住
            if (IsFirstPhaseBoss(BossId))
            {
                Main.instance.DrawCacheNPCsBehindNonSolidTiles.Add(index);
                return;
            }

            Main.instance.DrawCacheNPCProjectiles.Add(index);
        }

        /// <summary>本体是否处在一阶段（取不到本体就当二阶段处理）。</summary>
        internal static bool IsFirstPhaseBoss(int bossId)
        {
            if (bossId < 0 || bossId >= Main.maxNPCs)
                return false;

            NPC boss = Main.npc[bossId];
            return boss.active
                && boss.type == ModContent.NPCType<NightmaresNucleus>()
                && boss.ModNPC is NightmaresNucleus nucleus
                && nucleus.IsFirstPhase;
        }

        /// <summary>本头所属本体是否处于一阶段（体节用自己的 realLife 找头再问这里）。</summary>
        internal bool IsFirstPhaseOwner => IsFirstPhaseBoss(BossId);

        /// <summary>
        /// 头部血池归零时整条握一起消失——消失前先在链条上炸出一串尸块，
        /// 否则这只 800 HP 的弹幕墙死得像"凭空蒸发"。
        /// </summary>
        public override void OnKill()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            EmitDeathGibs();
        }

        private void EmitDeathGibs()
        {
            int headGore = ModContent.GoreType<Dead.DazedGraspHeadGore>();
            int bodyGore = ModContent.GoreType<Dead.DazedGraspBodyGore>();
            int tailGore = ModContent.GoreType<Dead.DazedGraspTailGore>();

            int bodyType = ModContent.NPCType<NucleusDazedGraspBody>();
            int tailType = ModContent.NPCType<NucleusDazedGraspTail>();

            // 头（整只手）先掉一块
            SpawnGib(NPC.Center, headGore, 1f + Main.rand.NextFloat(0.15f));

            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC segment = Main.npc[i];
                if (!segment.active || segment.realLife != NPC.whoAmI)
                    continue;
                if (segment.type != bodyType && segment.type != tailType)
                    continue;

                int goreType = segment.type == tailType ? tailGore : bodyGore;
                SpawnGib(segment.Center, goreType, 0.92f + Main.rand.NextFloat(0.22f));

                // 每节再补一小块碎肉（同贴图缩小），让爆散密度够
                if (Main.rand.NextBool(2))
                {
                    SpawnGib(segment.Center + Main.rand.NextVector2Circular(12f, 12f),
                        bodyGore, 0.55f + Main.rand.NextFloat(0.22f));
                }
            }

            // 虚空血雾：暗影焰 + 传送火花
            for (int i = 0; i < 26; i++)
            {
                Vector2 dir = Main.rand.NextVector2Circular(1f, 1f);
                Vector2 pos = NPC.Center + dir * Main.rand.NextFloat(10f, 70f);
                Vector2 vel = dir * Main.rand.NextFloat(1.6f, 4.6f) + new Vector2(0f, -1.2f);
                Dust dust = Dust.NewDustPerfect(pos, DustID.Shadowflame, vel, 90, default,
                    Main.rand.NextFloat(1.0f, 1.7f));
                dust.noGravity = true;
            }

            for (int i = 0; i < 18; i++)
            {
                Vector2 dir = Main.rand.NextVector2Circular(1f, 1f);
                Vector2 pos = NPC.Center + dir * Main.rand.NextFloat(6f, 54f);
                Dust spark = Dust.NewDustPerfect(pos, DustID.PortalBoltTrail,
                    dir * Main.rand.NextFloat(1.2f, 3.2f), 0, new Color(196, 132, 255),
                    Main.rand.NextFloat(0.9f, 1.5f));
                spark.noGravity = true;
                spark.noLight = true;
            }

            SoundEngine.PlaySound(SoundID.NPCDeath1 with { Volume = 0.9f, Pitch = -0.12f }, NPC.Center);
        }

        private void SpawnGib(Vector2 position, int goreType, float scale)
        {
            Vector2 velocity = Main.rand.NextVector2Circular(4.2f, 4.2f);
            velocity.Y -= Main.rand.NextFloat(1.4f, 3.4f);

            int id = Gore.NewGore(NPC.GetSource_Death(), position, velocity, goreType, scale);
            if ((uint)id < (uint)Main.maxGore)
            {
                Main.gore[id].timeLeft = 420;
                Main.gore[id].rotation = Main.rand.NextFloat(MathHelper.TwoPi);
            }
        }

        protected override int BodySegmentCount => Main.masterMode ? SegmentCountMaster : Main.expertMode ? SegmentCountExpert : SegmentCountNormal;
        protected override int BodyType => ModContent.NPCType<NucleusDazedGraspBody>();
        protected override int TailType => ModContent.NPCType<NucleusDazedGraspTail>();
        protected override bool IsAuthority => Main.netMode != NetmodeID.MultiplayerClient;
    }

    public class NucleusDazedGraspBody : BaseWormSegment
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspBody";

        private const int LostFollowingGraceTicks = 60;

        protected NPC Head => NPC.realLife >= 0 && NPC.realLife < Main.maxNPCs
            ? Main.npc[NPC.realLife]
            : null;

        private NPC FollowingSegment => NPC.ai[0] >= 0f && NPC.ai[0] < Main.maxNPCs
            ? Main.npc[(int)NPC.ai[0]]
            : null;

        public virtual bool VerticalMirror => false;

        protected override int HeadType => ModContent.NPCType<NucleusDazedGrasp>();

        private int _lostFollowingTicks;

        public override void SetDefaults()
        {
            NPC.CloneDefaults(ModContent.NPCType<NucleusDazedGrasp>());
            NPC.width = 22;
            NPC.height = 70;
            NPC.aiStyle = -1;
            NPC.damage = 25;   // 体节/尾：头 50/80/110 的一半；专家/大师在 ApplyDifficultyAndPlayerScaling 里写 40/55
            NPC.netAlways = false;
            // 体节是"挡弹幕的墙"：本身不掉血，所有命中伤害转给头（握本体 800 HP 池）
            NPC.lifeMax = int.MaxValue / 4;
            NPC.life = NPC.lifeMax;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
                NPC.damage = 55;
            else if (Main.expertMode)
                NPC.damage = 40;
        }

        public override void AI()
        {
            NPC head = Head;
            if (head is null
                || !head.active
                || head.type != ModContent.NPCType<NucleusDazedGrasp>()
                || head.ModNPC is not NucleusDazedGrasp grasp)
            {
                NPC.active = false;
                return;
            }

            NPC following = FollowingSegment;
            if (!NucleusDazedGrasp.IsValidFollowingNPC(following, NPC))
            {
                _lostFollowingTicks++;
                if (_lostFollowingTicks > LostFollowingGraceTicks)
                {
                    NPC.active = false;
                    return;
                }

                NPC.timeLeft = 10;
                NPC.dontTakeDamage = true;
                NPC.Opacity = head.Opacity * 0.85f;
                return;
            }

            _lostFollowingTicks = 0;

            NPC.timeLeft = 10;
            // 允许被玩家弹幕/近战命中（挡弹幕）；血量在头身上结算，这里每帧回满
            NPC.dontTakeDamage = false;
            NPC.life = NPC.lifeMax;
            NPC.scale = head.scale;

            float segmentDistance = NucleusDazedGrasp.GetLinkDistance((int)NPC.ai[2], this is NucleusDazedGraspTail);
            Vector2 aheadCenter = following.Center;
            float aheadHeading = grasp.ChainHeading;
            if (following.ModNPC is NucleusDazedGraspBody)
                aheadHeading = following.localAI[1];

            float thisHeading = NPC.localAI[1];

            Vector2 nextDir = aheadCenter - NPC.Center;
            if (nextDir.LengthSquared() < 0.001f)
                nextDir = aheadHeading.ToRotationVector2();

            float headingDif = MathHelper.WrapAngle(aheadHeading - thisHeading);
            if (headingDif != 0f)
            {
                nextDir = nextDir.RotatedBy(headingDif * NucleusDazedGrasp.SegmentRigidity);
                nextDir = NucleusDazedGrasp.MoveTowards(nextDir, headingDif.ToRotationVector2(), 0.5f);
            }

            float newHeading = nextDir.ToRotation();
            float angledif = MathHelper.WrapAngle(newHeading - aheadHeading);
            newHeading = NucleusDazedGrasp.AngleLerp(
                newHeading,
                aheadHeading + MathHelper.Clamp(angledif, -NucleusDazedGrasp.SegmentMaxRotation * 0.5f, NucleusDazedGrasp.SegmentMaxRotation * 0.5f),
                0.25f);

            const float MaxLinkBend = 1.1f;
            float finalOffset = MathHelper.WrapAngle(newHeading - aheadHeading);
            if (Math.Abs(finalOffset) > MaxLinkBend)
                newHeading = aheadHeading + Math.Sign(finalOffset) * MaxLinkBend;

            NPC.localAI[1] = newHeading;

            NPC.Center = aheadCenter - newHeading.ToRotationVector2() * segmentDistance;
            NPC.velocity = Vector2.Zero;

            NPC.localAI[0]++;
            NPC.Opacity = head.Opacity * MathHelper.Clamp(NPC.localAI[0] / 8f, 0f, 1f);
            NPC.rotation = newHeading;
            NPC.spriteDirection = 1;
            Lighting.AddLight(NPC.Center, new Vector3(0.17f, 0.025f, 0.25f) * NPC.Opacity);
        }

        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            cooldownSlot = 1;
            return Head?.ModNPC is NucleusDazedGrasp grasp && grasp.ContactActive && NPC.Opacity > 0.95f;
        }

        /// <summary>可共享受击的头部握（未过场 / 已失效时返回 null，体节不可被打）。</summary>
        private NucleusDazedGrasp HittableGrasp
            => Head?.ModNPC is NucleusDazedGrasp grasp && grasp.ContactActive ? grasp : null;

        public override bool? CanBeHitByItem(Player player, Item item)
        {
            NucleusDazedGrasp grasp = HittableGrasp;
            if (grasp is null)
                return false;
            // 共享碰撞箱：整条虫共用头部的那份免疫窗口，一次挥击只结算一次
            return grasp.IsSharedImmune(player.whoAmI) ? false : null;
        }

        public override bool? CanBeHitByProjectile(Projectile projectile)
        {
            NucleusDazedGrasp grasp = HittableGrasp;
            if (grasp is null)
                return false;
            // 单发弹按原版无视免疫（命中即消失，不会重复结算）；穿透弹走共享窗口
            if (projectile.maxPenetrate == 1 && !projectile.appliesImmunityTimeOnSingleHits)
                return null;
            return grasp.IsSharedImmune(projectile.owner) ? false : null;
        }

        public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
        {
            ForwardDamageToHead(damageDone);
            // 近战：和原版一致，免疫窗口 = 本次挥击剩余动画帧
            HittableGrasp?.MarkSharedImmune(player.whoAmI, Math.Max(1, player.itemAnimation));
        }

        public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
        {
            ForwardDamageToHead(damageDone);
            if (HittableGrasp is not NucleusDazedGrasp grasp)
                return;
            if (projectile.maxPenetrate == 1 && !projectile.appliesImmunityTimeOnSingleHits)
                return;
            int ticks = projectile.usesLocalNPCImmunity && projectile.localNPCHitCooldown > 0
                ? projectile.localNPCHitCooldown
                : 10;
            grasp.MarkSharedImmune(projectile.owner, ticks);
        }

        /// <summary>
        /// 体节只是碰撞墙：命中数值全部扣到头部（握本体）的血池上，体节自己靠每帧回满不死。
        /// </summary>
        private void ForwardDamageToHead(int damage)
        {
            if (damage <= 0 || Main.netMode == NetmodeID.MultiplayerClient)
                return;

            NPC head = Head;
            if (head is null || !head.active || head.type != ModContent.NPCType<NucleusDazedGrasp>())
                return;

            head.life = Math.Max(0, head.life - damage);
            head.netUpdate = true;
            if (head.life <= 0)
                head.checkDead();
        }

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            // 两只都按同一套绘制，不额外镜像（镜像会和头部 verticalMirror 打架，导致 180° 翻转）
            GraspDraw.DrawSingle(NPC, VerticalMirror, false);
            return false;
        }

        public override void DrawBehind(int index)
        {
            // 与头一致：一阶段跟着到头后面，二阶段画在前层避免被本体挡住
            bool firstPhase = NPC.realLife >= 0 && NPC.realLife < Main.maxNPCs
                && Main.npc[NPC.realLife].ModNPC is NucleusDazedGrasp head
                && head.IsFirstPhaseOwner;

            if (firstPhase)
            {
                Main.instance.DrawCacheNPCsBehindNonSolidTiles.Add(index);
                return;
            }

            Main.instance.DrawCacheNPCProjectiles.Add(index);
        }
    }

    public class NucleusDazedGraspTail : NucleusDazedGraspBody
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspTail";

        public override bool VerticalMirror => false;

        public override void SetDefaults()
        {
            base.SetDefaults();
            NPC.width = 108;
            NPC.height = 70;
        }
    }
}

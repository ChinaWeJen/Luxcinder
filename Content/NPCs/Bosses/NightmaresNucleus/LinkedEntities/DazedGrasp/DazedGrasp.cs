using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Common;
using Luxcinder.Content.NPCs;
using Luxcinder.Content.NPCs.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities
{
    public class NucleusDazedGrasp : BaseWormHead<NucleusDazedGraspBody, NucleusDazedGraspTail>
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";

        private const int SegmentCountNormal = 8;
        private const int SegmentCountExpert = 10;
        private const int SegmentCountMaster = 12;
        private const int ContactEnableTick = 20;
        private const float MaximumRiseSpeed = 13.5f;
        private const float RiseAcceleration = 0.35f;
        private const float RiseOvershoot = 180f;
        private const float ResetDepth = 900f;
        internal new const float SegmentSpacingFactor = 0.38f;
        internal const float HeadWidth = 92f;
        internal const float BodyWidth = 22f;
        internal const float TailWidth = 108f;
        internal const float OrientationFlipThreshold = 0.15f;
        internal const float SegmentRigidity = 0.2f;
        internal const float SegmentMaxRotation = 0.5f;

        private const float AimDamping = 0.82f;
        private const float AimPullStrength = 0.0015f;
        private const float StrikeTurnRate = 0.14f;
        private const float HeadingTurnRate = 0.1f;
        private const float MovementHeadingTurnRate = 0.3f;

        private const int WindUpTicksStraight = 40;
        private const float DashSpeed = 24f;
        private const float DashAcceleration = 0.9f;
        private const int DashStrikeTicks = 55;

        private const int WindUpTicksThrust = 22;
        private const int ThrustCount = 3;
        private const int ThrustStrikeTicks = 30;
        private const float ThrustSpeed = 22f;

        private const int SweepWindUpTicks = 30;
        private const float SweepStandoffDistance = 520f;
        private const float SweepSpeed = 28f;
        private const int SweepStrikeTicks = 60;

        private const int BurrowWindUpTicks = 12;
        private const int BurrowDescendTicks = 24;
        private const int BurrowTelegraphTicks = 35;
        private const float BurrowTrackStrength = 0.06f;
        private const float BurstSpeed = 26f;

        private const int PoisonFogWindUpTicks = 48;
        private const int PoisonFogSpitTicks = 240;
        private const int PoisonFogSpitInterval = 6;
        public static float SporeShootSpeedHook = 2.2f;
        public static int SporeShootTimeHook = 600;

        private const float RecoverDamping = 0.90f;
        private const float RecoverSpeedThreshold = 3f;
        private const float LateUnlockLifeRatio = 0.70f;

        private bool _segmentsSpawned;
        private int _verifyChainTimer;
        private int _fadeTicks;
        private int _aimTimer;
        private int _dashTimer;
        private int _thrustIndex;
        private float _sweepSide = 1f;
        private AttackMode _currentMode = AttackMode.StraightDash;
        private AttackMode _lastMode = (AttackMode)255;
        private Vector2 _dashDirection = Vector2.UnitY;
        private Vector2 _burrowTarget;
        private Vector2 _bezierStart;
        private Vector2 _bezierControl;
        private Vector2 _bezierEnd;
        private float _turnAngle = -MathHelper.PiOver2;
        private float _heading = -MathHelper.PiOver2;

        internal float ChainHeading => _heading;
        internal int GraspSlot => (int)NPC.ai[0];

        private int BossId => (int)NPC.ai[1];
        private float TargetHeight
        {
            get => NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        private MovementState State
        {
            get => (MovementState)(int)NPC.ai[3];
            set => NPC.ai[3] = (float)value;
        }

        private int Age => (int)NPC.localAI[0];
        internal bool ContactActive => _fadeTicks >= ContactEnableTick && State != MovementState.Burrow;

        internal static bool IsValidFollowingNPC(NPC following, NPC self)
        {
            if (following is null || !following.active)
                return false;
            if (following.type == ModContent.NPCType<NucleusDazedGrasp>())
                return true;
            if ((following.type == ModContent.NPCType<NucleusDazedGraspBody>()
                || following.type == ModContent.NPCType<NucleusDazedGraspTail>())
                && following.ai[3] == self.ai[3])
                return true;
            return false;
        }

        private enum MovementState
        {
            Initialize,
            Rising,
            WindUp,
            Strike,
            Burrow,
            Recover
        }

        private enum AttackMode : byte
        {
            StraightDash = 0,
            HorizontalSweep = 1,
            TripleThrust = 2,
            BurrowAmbush = 3,
            PoisonFogHands = 4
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
            NPC.damage = 28;
            NPC.lifeMax = 240;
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
            {
                NPC.damage = 48;
                NPC.lifeMax = 360;
            }
            else if (Main.expertMode)
            {
                NPC.damage = 38;
                NPC.lifeMax = 300;
            }
        }

        public override void SendExtraAI(BinaryWriter writer)
        {
            writer.Write((byte)_currentMode);
            writer.Write((byte)_thrustIndex);
            writer.Write(_sweepSide);
            writer.Write(_dashTimer);
            writer.Write(_heading);
            writer.Write((ushort)Math.Min(_fadeTicks, ushort.MaxValue));
        }

        public override void ReceiveExtraAI(BinaryReader reader)
        {
            _currentMode = (AttackMode)reader.ReadByte();
            _thrustIndex = reader.ReadByte();
            _sweepSide = reader.ReadSingle();
            _dashTimer = reader.ReadInt32();
            _heading = reader.ReadSingle();
            _fadeTicks = reader.ReadUInt16();
        }

        public override void AI()
        {
            NPC.localAI[0]++;
            _fadeTicks++;
            if (!TryGetBoss(out NPC boss))
            {
                NightmaresNucleusGrasp.RetireIfAuthoritative(NPC);
                return;
            }

            bool vulnerable = boss.ModNPC is NightmaresNucleus nucleus
                && nucleus.IsPastFirstCombatPhase
                && State != MovementState.Burrow;
            NPC.dontTakeDamage = !vulnerable;

            float baseOpacity = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(_fadeTicks / 18f, 0f, 1f));
            if (State == MovementState.Burrow)
                baseOpacity *= 0.82f;
            NPC.Opacity = baseOpacity;

            if (IsOtherGraspInPoisonFog() && _currentMode != AttackMode.PoisonFogHands)
            {
                _currentMode = AttackMode.PoisonFogHands;
                _aimTimer = 0;
                _dashTimer = 0;
                if (State != MovementState.WindUp && State != MovementState.Strike)
                    State = MovementState.WindUp;
                NPC.netUpdate = true;
            }

            NPCUtils.TargetIfRequired(this);
            Player target = NPCUtils.GetTargetPlayer(NPC.target);
            if (target is null)
                return;

            UpdateMovement(target, boss);

            Vector2 headingIntent;
            float headingTurnRate;
            bool canIdleSweep = State == MovementState.Recover;
            if (NPC.velocity.LengthSquared() > 1f)
            {
                headingIntent = NPC.velocity;
                headingTurnRate = MovementHeadingTurnRate;
            }
            else if (canIdleSweep)
            {
                headingIntent = target.Center - NPC.Center;
                headingTurnRate = HeadingTurnRate;
            }
            else
            {
                headingIntent = _heading.ToRotationVector2();
                headingTurnRate = HeadingTurnRate;
            }
            _heading = _heading.AngleTowards(headingIntent.ToRotation(), headingTurnRate);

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
            if (!Main.dedServ)
                Lighting.AddLight(NPC.Center, new Vector3(0.26f, 0.04f, 0.38f) * NPC.Opacity);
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

        private bool IsOtherGraspInPoisonFog()
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || n.type != ModContent.NPCType<NucleusDazedGrasp>() || n.whoAmI == NPC.whoAmI)
                    continue;
                if ((int)n.ai[1] != BossId)
                    continue;
                if (n.ModNPC is NucleusDazedGrasp other && other._currentMode == AttackMode.PoisonFogHands && (other.State == MovementState.WindUp || other.State == MovementState.Strike))
                    return true;
            }
            return false;
        }

        private void UpdateMovement(Player target, NPC boss)
        {
            switch (State)
            {
                case MovementState.Initialize:
                {
                    float horizontalDirection = Math.Sign(NPC.Center.X - target.Center.X);
                    if (horizontalDirection == 0f)
                        horizontalDirection = NPC.whoAmI % 2 == 0 ? 1f : -1f;
                    NPC.velocity.X = horizontalDirection * 0.6f;
                    TargetHeight = target.Center.Y;
                    _aimTimer = 0;
                    _dashTimer = 0;
                    _thrustIndex = 0;
                    if (Main.netMode != NetmodeID.MultiplayerClient)
                    {
                        _currentMode = PickAttackMode(boss);
                        _sweepSide = GraspSlot == 1 ? -1f : 1f;
                        NPC.netUpdate = true;
                    }
                    _lastMode = _currentMode;
                    State = MovementState.Rising;
                    break;
                }

                case MovementState.Rising:
                {
                    TargetHeight = MathHelper.Lerp(TargetHeight, target.Center.Y, 0.035f);
                    Vector2 desiredVelocity = new Vector2(
                        target.velocity.X * 0.3f + MathF.Sin(Age * 0.05f) * 2.5f,
                        -MaximumRiseSpeed);
                    NPC.velocity = Approach(NPC.velocity, desiredVelocity, RiseAcceleration);
                    if (NPC.Center.Y < TargetHeight - RiseOvershoot)
                    {
                        _aimTimer = 0;
                        State = MovementState.WindUp;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                case MovementState.WindUp:
                    UpdateWindUp(target);
                    break;

                case MovementState.Strike:
                    UpdateStrike(target);
                    break;

                case MovementState.Burrow:
                    UpdateBurrow(target);
                    break;

                case MovementState.Recover:
                {
                    NPC.velocity *= RecoverDamping;
                    if (NPC.velocity.LengthSquared() < RecoverSpeedThreshold * RecoverSpeedThreshold)
                    {
                        State = MovementState.Initialize;
                        NPC.netUpdate = true;
                    }
                    break;
                }
            }
        }

        private AttackMode PickAttackMode(NPC boss)
        {
            if (boss.ModNPC is NightmaresNucleus nucleus && !nucleus.IsPastFirstCombatPhase)
                return AttackMode.StraightDash;

            if (IsOtherGraspInPoisonFog())
                return AttackMode.PoisonFogHands;

            float lifeRatio = boss.lifeMax > 0 ? boss.life / (float)boss.lifeMax : 1f;
            int poolSize = lifeRatio <= LateUnlockLifeRatio ? 5 : 2;

            AttackMode choice = AttackMode.StraightDash;
            for (int guard = 0; guard < 10; guard++)
            {
                choice = Main.rand.Next(poolSize) switch
                {
                    1 => AttackMode.HorizontalSweep,
                    2 => AttackMode.TripleThrust,
                    3 => AttackMode.BurrowAmbush,
                    4 => AttackMode.PoisonFogHands,
                    _ => AttackMode.StraightDash
                };

                if (choice != _lastMode || poolSize <= 1)
                    break;
            }

            return choice;
        }

        private void UpdateWindUp(Player target)
        {
            _aimTimer++;

            switch (_currentMode)
            {
                case AttackMode.TripleThrust:
                case AttackMode.StraightDash:
                {
                    int ticks = _currentMode == AttackMode.StraightDash ? WindUpTicksStraight : WindUpTicksThrust;
                    NPC.velocity *= AimDamping;
                    NPC.velocity += (target.Center + new Vector2(0f, -120f) - NPC.Center) * AimPullStrength;
                    if (_aimTimer >= ticks)
                    {
                        _dashDirection = (target.Center + target.velocity * 15f - NPC.Center)
                            .SafeNormalize(Vector2.UnitY);
                        _turnAngle = NPC.velocity.LengthSquared() > 4f
                            ? NPC.velocity.ToRotation()
                            : _dashDirection.ToRotation();
                        _dashTimer = 0;
                        State = MovementState.Strike;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                case AttackMode.HorizontalSweep:
                {
                    Vector2 standoff = target.Center + new Vector2(_sweepSide * SweepStandoffDistance, 0f);
                    Vector2 toStandoff = standoff - NPC.Center;
                    NPC.velocity = Vector2.Lerp(NPC.velocity, toStandoff * 0.08f, 0.18f);
                    if (_aimTimer >= SweepWindUpTicks || toStandoff.Length() < 60f)
                    {
                        _dashDirection = new Vector2(-_sweepSide, 0f);
                        _turnAngle = NPC.velocity.LengthSquared() > 4f
                            ? NPC.velocity.ToRotation()
                            : _dashDirection.ToRotation();
                        _dashTimer = 0;
                        State = MovementState.Strike;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                case AttackMode.BurrowAmbush:
                {
                    NPC.velocity *= AimDamping;
                    if (_aimTimer >= BurrowWindUpTicks)
                    {
                        _burrowTarget = GroundSnapper.TryFindGroundBelow(target.Center, 80, out Vector2 groundPos)
                            ? groundPos
                            : target.Center + new Vector2(0f, 600f);
                        _dashTimer = 0;
                        State = MovementState.Burrow;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                case AttackMode.PoisonFogHands:
                {
                    if (TryGetBoss(out NPC boss))
                    {
                        float side = GraspSlot == 1 ? -1f : 1f;
                        Vector2 palmAnchor = boss.Center + new Vector2(side * 48f, 165f);
                        if (_aimTimer == 1)
                        {
                            _bezierStart = NPC.Center;
                            _bezierEnd = palmAnchor;
                            Vector2 mid = (_bezierStart + _bezierEnd) * 0.5f;
                            _bezierControl = mid + new Vector2(side * 22f, -58f);
                        }
                        else
                        {
                            _bezierEnd = palmAnchor;
                        }
                        float prog = MathHelper.Clamp(_aimTimer / (float)PoisonFogWindUpTicks, 0f, 1f);
                        float eased = prog * prog * (3f - 2f * prog);
                        Vector2 next = QuadraticBezier(_bezierStart, _bezierControl, _bezierEnd, eased);
                        NPC.velocity = next - NPC.Center;
                        float windUpTarget = MathHelper.PiOver2 - side * MathHelper.ToRadians(9f);
                        float along = (next - NPC.Center).SafeNormalize(Vector2.UnitY).ToRotation();
                        float blended = MathHelper.WrapAngle(windUpTarget - along) * eased + along;
                        _heading = _heading.AngleTowards(blended, 0.28f);
                        Vector2 fromStart = NPC.Center - _bezierStart;
                        if (fromStart.LengthSquared() < 1f) NPC.velocity *= 0.6f;
                    }
                    else
                    {
                        NPC.velocity *= AimDamping;
                    }
                    if (_aimTimer >= PoisonFogWindUpTicks)
                    {
                        _dashDirection = Vector2.UnitY;
                        _turnAngle = MathHelper.PiOver2;
                        _dashTimer = 0;
                        State = MovementState.Strike;
                        NPC.netUpdate = true;
                    }
                    break;
                }
            }
        }

        private void UpdateStrike(Player target)
        {
            switch (_currentMode)
            {
                case AttackMode.StraightDash:
                case AttackMode.TripleThrust:
                {
                    _dashTimer++;
                    float speedCap = _currentMode == AttackMode.StraightDash ? DashSpeed : ThrustSpeed;
                    int tickLimit = _currentMode == AttackMode.StraightDash ? DashStrikeTicks : ThrustStrikeTicks;
                    float speed = Math.Min(speedCap, NPC.velocity.Length() + DashAcceleration);
                    _turnAngle = _turnAngle.AngleTowards(_dashDirection.ToRotation(), StrikeTurnRate);
                    NPC.velocity = _turnAngle.ToRotationVector2() * speed;

                    bool finished = _dashTimer >= tickLimit || NPC.Center.Y > target.Center.Y + ResetDepth;
                    if (!finished)
                        break;

                    if (_currentMode == AttackMode.TripleThrust && ++_thrustIndex < ThrustCount)
                    {
                        _aimTimer = 0;
                        State = MovementState.WindUp;
                    }
                    else
                    {
                        State = MovementState.Recover;
                    }
                    NPC.netUpdate = true;
                    break;
                }

                case AttackMode.HorizontalSweep:
                {
                    _dashTimer++;
                    _turnAngle = _turnAngle.AngleTowards(_dashDirection.ToRotation(), StrikeTurnRate);
                    NPC.velocity = _turnAngle.ToRotationVector2() * SweepSpeed;
                    if (_dashTimer >= SweepStrikeTicks
                        || Math.Abs(NPC.Center.X - target.Center.X) > SweepStandoffDistance * 1.4f)
                    {
                        State = MovementState.Recover;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                case AttackMode.BurrowAmbush:
                {
                    _dashTimer++;
                    float speed = Math.Min(BurstSpeed, NPC.velocity.Length() + DashAcceleration * 1.5f);
                    _turnAngle = _turnAngle.AngleTowards(_dashDirection.ToRotation(), StrikeTurnRate);
                    NPC.velocity = _turnAngle.ToRotationVector2() * speed;
                    if (_dashTimer >= DashStrikeTicks || NPC.Center.Y < target.Center.Y - RiseOvershoot)
                    {
                        State = MovementState.Recover;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                case AttackMode.PoisonFogHands:
                {
                    _dashTimer++;
                    if (TryGetBoss(out NPC boss))
                    {
                        float side = GraspSlot == 1 ? -1f : 1f;
                        Vector2 palmAnchor = boss.Center + new Vector2(side * 48f, 165f);
                        Vector2 toAnchor = palmAnchor - NPC.Center;
                        NPC.velocity = Vector2.Lerp(NPC.velocity, toAnchor * 0.35f, 0.5f);
                        float strikeTarget = MathHelper.PiOver2 - side * MathHelper.ToRadians(9f);
                        _heading = _heading.AngleTowards(strikeTarget, 0.3f);
                        _turnAngle = _heading;
                    }
                    else
                    {
                        NPC.velocity *= 0.88f;
                    }

                    if (Main.netMode != NetmodeID.MultiplayerClient && _dashTimer % PoisonFogSpitInterval == 0)
                    {
                        Vector2 mouth = NPC.Center + _heading.ToRotationVector2() * 46f;
                        float baseDir = _dashTimer % (PoisonFogSpitInterval * 2) == 0 ? 1f : -1f;
                        if (Main.rand.NextBool(2)) baseDir = Main.rand.NextFloat(-1f, 1f) > 0 ? 1f : -1f;
                        for (int k = 0; k < 2; k++)
                        {
                            Vector2 offset = new Vector2(k == 0 ? -24f : 24f, 0f);
                            float dir = k == 0 ? -Math.Abs(baseDir) : Math.Abs(baseDir);
                            int roll = Main.rand.Next(100);
                            int sporeType = roll < 55 ? ProjectileID.SporeGas : roll < 85 ? ProjectileID.SporeGas2 : ProjectileID.SporeGas3;
                            int dmg = Main.masterMode ? 8 : Main.expertMode ? 6 : 4;
                            int who = Projectile.NewProjectile(NPC.GetSource_FromAI(), mouth + offset, new Vector2(dir * SporeShootSpeedHook, 0.15f), sporeType, dmg, 0f, Main.myPlayer);
                            if (who >= 0 && who < Main.maxProjectiles)
                            {
                                Main.projectile[who].hostile = true;
                                Main.projectile[who].friendly = false;
                                Main.projectile[who].tileCollide = false;
                                Main.projectile[who].ignoreWater = true;
                                Main.projectile[who].timeLeft = SporeShootTimeHook;
                                Main.projectile[who].scale *= Main.rand.NextFloat(0.92f, 1.18f);
                                if (Main.projectile[who].TryGetGlobalProjectile(out Common.SporeGasPurpleTint g))
                                    g.IsPurple = true;
                            }
                        }
                    }

                    if (_dashTimer >= PoisonFogSpitTicks)
                    {
                        State = MovementState.Recover;
                        NPC.netUpdate = true;
                    }
                    break;
                }
            }
        }

        private void UpdateBurrow(Player target)
        {
            _dashTimer++;

            if (_dashTimer <= BurrowDescendTicks)
            {
                Vector2 toTarget = _burrowTarget - NPC.Center;
                NPC.velocity = toTarget / Math.Max(1f, BurrowDescendTicks - _dashTimer + 1);
                return;
            }

            float trackedX = MathHelper.Lerp(_burrowTarget.X, target.Center.X, BurrowTrackStrength);
            _burrowTarget = new Vector2(trackedX, _burrowTarget.Y);
            NPC.Center = _burrowTarget;
            NPC.velocity = Vector2.Zero;

            if (Main.rand.NextBool(3))
            {
                Dust dust = Dust.NewDustDirect(
                    _burrowTarget + new Vector2(-14f, -22f), 28, 10, DustID.Corruption);
                dust.velocity = new Vector2(Main.rand.NextFloat(-0.8f, 0.8f), -2.4f);
                dust.noGravity = true;
                dust.fadeIn = 1.2f;
            }

            if (_dashTimer >= BurrowDescendTicks + BurrowTelegraphTicks)
            {
                _dashDirection = -Vector2.UnitY;
                _turnAngle = MathHelper.PiOver2;
                _dashTimer = 0;
                State = MovementState.Strike;
                NPC.netUpdate = true;
            }
        }

        private static Vector2 Approach(Vector2 current, Vector2 target, float acceleration)
        {
            float x = current.X < target.X
                ? Math.Min(current.X + acceleration, target.X)
                : Math.Max(current.X - acceleration, target.X);
            float y = current.Y < target.Y
                ? Math.Min(current.Y + acceleration, target.Y)
                : Math.Max(current.Y - acceleration, target.Y);
            return new Vector2(x, y);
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

        private static Vector2 QuadraticBezier(Vector2 a, Vector2 b, Vector2 c, float t)
        {
            float u = 1f - t;
            return u * u * a + 2f * u * t * b + t * t * c;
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
                body.ai[3] = NPC.whoAmI;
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
            tail.ai[3] = NPC.whoAmI;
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
                if (!n.active || (int)n.ai[3] != NPC.whoAmI)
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
                seg.ai[3] = NPC.whoAmI;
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

        public override bool CheckActive() => false;

        public override bool? CanBeHitByItem(Player player, Item item)
            => NPC.dontTakeDamage ? false : null;

        public override bool? CanBeHitByProjectile(Projectile projectile)
            => NPC.dontTakeDamage ? false : null;

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            NightmaresNucleusGrasp.DrawSingle(NPC, verticalMirror: true);
            return false;
        }

        public override void DrawBehind(int index)
        {
            Main.instance.DrawCacheNPCProjectiles.Add(index);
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

        protected NPC Head => NPC.ai[3] >= 0 && NPC.ai[3] < Main.maxNPCs
            ? Main.npc[(int)NPC.ai[3]]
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
            NPC.damage = 20;
            NPC.netAlways = false;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
                NPC.damage = 36;
            else if (Main.expertMode)
                NPC.damage = 28;
        }

        public override void AI()
        {
            NPC head = Head;
            if (head is null
                || !head.active
                || head.type != ModContent.NPCType<NucleusDazedGrasp>()
                || head.ModNPC is not NucleusDazedGrasp grasp)
            {
                NightmaresNucleusGrasp.RetireIfAuthoritative(NPC);
                return;
            }

            NPC following = FollowingSegment;
            if (!NucleusDazedGrasp.IsValidFollowingNPC(following, NPC))
            {
                _lostFollowingTicks++;
                if (Main.netMode != NetmodeID.MultiplayerClient && _lostFollowingTicks > LostFollowingGraceTicks)
                {
                    NightmaresNucleusGrasp.RetireIfAuthoritative(NPC);
                    return;
                }

                NPC.velocity = Vector2.Zero;
                NPC.dontTakeDamage = true;
                NPC.Opacity = 0f;
                return;
            }

            _lostFollowingTicks = 0;

            NPC.realLife = head.whoAmI;
            NPC.dontTakeDamage = true;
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
            if (!Main.dedServ)
                Lighting.AddLight(NPC.Center, new Vector3(0.17f, 0.025f, 0.25f) * NPC.Opacity);
        }

        private void UpdateOrientation(Vector2 directionToHead)
        {
            NPC.rotation = directionToHead.ToRotation();
            NPC.spriteDirection = 1;
        }

        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            cooldownSlot = 1;
            return Head?.ModNPC is NucleusDazedGrasp grasp && grasp.ContactActive && NPC.Opacity > 0.95f;
        }

        public override bool? CanBeHitByItem(Player player, Item item) => false;

        public override bool CheckActive() => false;

        public override bool? CanBeHitByProjectile(Projectile projectile) => false;

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            NightmaresNucleusGrasp.DrawSingle(NPC, VerticalMirror);
            return false;
        }

        public override void DrawBehind(int index)
        {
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

using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities
{
    public class NucleusDazedGrasp : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";

        private const int SegmentCountNormal = 8;
        private const int SegmentCountExpert = 10;
        private const int SegmentCountMaster = 12;
        private const int LifetimeTicks = 8 * 60;
        private const int ContactEnableTick = 20;
        private const float MaximumRiseSpeed = 13.5f;
        private const float RiseAcceleration = 0.35f;
        private const float RiseOvershoot = 180f;
        private const float ResetDepth = 900f;
        private const int AimTicks = 40;
        private const float AimDamping = 0.82f;
        private const float AimPullStrength = 0.0015f;
        private const float DashSpeed = 24f;
        private const float DashAcceleration = 0.9f;
        private const int DashMaxTicks = 55;
        private const float RecoverDamping = 0.90f;
        private const float RecoverSpeedThreshold = 3f;
        internal const float SegmentSpacingFactor = 0.38f;

        private bool _segmentsSpawned;
        private int _verifyChainTimer;
        private int _aimTimer;
        private int _dashTimer;
        private Vector2 _dashDirection = Vector2.UnitY;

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
        internal bool ContactActive => Age >= ContactEnableTick;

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

        private enum MovementState
        {
            Initialize,
            Rising,
            Aim,
            Dash,
            Recover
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

        public override void AI()
        {
            NPC.localAI[0]++;
            if (!TryGetBoss(out NPC boss))
            {
                NPC.active = false;
                return;
            }

            if (Main.netMode != NetmodeID.MultiplayerClient && Age >= LifetimeTicks)
            {
                NPC.active = false;
                NPC.netUpdate = true;
                return;
            }

            bool vulnerable = boss.ModNPC is NightmaresNucleus nucleus && nucleus.IsPastFirstCombatPhase;
            NPC.dontTakeDamage = !vulnerable;
            NPC.timeLeft = 10;
            NPC.Opacity = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Age / 18f, 0f, 1f));

            NPCUtils.TargetIfRequired(this);
            Player target = NPCUtils.GetTargetPlayer(NPC.target);
            if (target is null)
                return;

            UpdateMovement(target);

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

            Vector2 facingDirection = State == MovementState.Aim
                ? target.Center - NPC.Center
                : NPC.velocity;
            UpdateOrientation(facingDirection);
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

        private void UpdateMovement(Player target)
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
                    State = MovementState.Rising;
                    NPC.netUpdate = true;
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
                        State = MovementState.Aim;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                case MovementState.Aim:
                {
                    _aimTimer++;
                    NPC.velocity *= AimDamping;
                    NPC.velocity += (target.Center + new Vector2(0f, -120f) - NPC.Center) * AimPullStrength;
                    if (_aimTimer >= AimTicks)
                    {
                        _dashDirection = (target.Center + target.velocity * 15f - NPC.Center)
                            .SafeNormalize(Vector2.UnitY);
                        _dashTimer = 0;
                        State = MovementState.Dash;
                        NPC.netUpdate = true;
                    }
                    break;
                }

                case MovementState.Dash:
                {
                    _dashTimer++;
                    float speed = Math.Min(DashSpeed, NPC.velocity.Length() + DashAcceleration);
                    NPC.velocity = _dashDirection * speed;
                    if (_dashTimer >= DashMaxTicks || NPC.Center.Y > target.Center.Y + ResetDepth)
                    {
                        State = MovementState.Recover;
                        NPC.netUpdate = true;
                    }
                    break;
                }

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
                body.Opacity = 0f;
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
            tail.Opacity = 0f;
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
                seg.Opacity = 0f;
                seg.netUpdate = true;
                previous = seg;
            }

            Mod.Logger.Warn($"[NucleusDazedGrasp] Repaired chain from segment {firstBroken}.");
        }

        private void UpdateOrientation(Vector2 direction)
        {
            direction = direction.SafeNormalize(-Vector2.UnitY);
            if (direction.X <= -0.08f)
                NPC.spriteDirection = -1;
            else if (direction.X >= 0.08f)
                NPC.spriteDirection = 1;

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
    }

    public class NucleusDazedGraspBody : ModNPC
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
                || head.ModNPC is not NucleusDazedGrasp)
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
                NPC.Opacity = 0f;
                return;
            }

            _lostFollowingTicks = 0;

            NPC.timeLeft = 10;
            NPC.dontTakeDamage = true;
            NPC.scale = head.scale;

            Vector2 toFollowing = following.Center - NPC.Center;
            float length = toFollowing.Length();
            if (length > 0.001f)
            {
                float spacing = NucleusDazedGrasp.SegmentSpacingFactor * (following.width + NPC.width);
                if (length > spacing)
                    NPC.Center += toFollowing * ((length - spacing) / length);
            }

            NPC.velocity = Vector2.Zero;

            NPC.localAI[0]++;
            NPC.Opacity = head.Opacity * MathHelper.Clamp(NPC.localAI[0] / 8f, 0f, 1f);
            UpdateOrientation(toFollowing);
            Lighting.AddLight(NPC.Center, new Vector3(0.17f, 0.025f, 0.25f) * NPC.Opacity);
        }

        private void UpdateOrientation(Vector2 directionToHead)
        {
            if (directionToHead.X <= -0.08f)
                NPC.spriteDirection = -1;
            else if (directionToHead.X >= 0.08f)
                NPC.spriteDirection = 1;

            if (NPC.spriteDirection == -1)
                NPC.rotation = directionToHead.ToRotation();
            else
                NPC.rotation = (-directionToHead).ToRotation();
        }

        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            cooldownSlot = 1;
            return Head?.ModNPC is NucleusDazedGrasp grasp && grasp.ContactActive && NPC.Opacity > 0.95f;
        }

        public override bool? CanBeHitByItem(Player player, Item item) => false;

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

        public override bool VerticalMirror => true;

        public override void SetDefaults()
        {
            base.SetDefaults();
            NPC.width = 108;
            NPC.height = 70;
        }
    }
}

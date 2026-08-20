using System;
using System.Collections.Generic;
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
        private const int LifetimeTicks = 6 * 60;
        private const int ContactEnableTick = 20;
        private const float RiseAcceleration = 0.42f;
        private const float MaximumRiseSpeed = 13.5f;
        private const float DiveAcceleration = 0.34f;
        private const float MaximumDiveSpeed = 15.5f;
        private const float TurnRate = 0.075f;
        private const float RiseOvershoot = 180f;
        private const float ResetDepth = 900f;
        private const float MaximumTrailLength = 820f;

        private readonly List<Vector2> _trailPoints = new(160);
        private bool _segmentsSpawned;
        private float _recordedTrailLength;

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

        private enum MovementState
        {
            Initialize,
            Rising,
            Diving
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
            if (!TryGetBoss(out _))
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

            NPC.timeLeft = 10;
            NPC.dontTakeDamage = true;
            NPC.Opacity = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Age / 18f, 0f, 1f));

            NPCUtils.TargetIfRequired(this);
            Player target = NPCUtils.GetTargetPlayer(NPC.target);
            if (target is null)
                return;

            if (_trailPoints.Count == 0)
                _trailPoints.Add(NPC.Center);

            UpdateMovement(target);
            RecordTrailPoint(NPC.Center);

            if (!_segmentsSpawned && Main.netMode != NetmodeID.MultiplayerClient)
            {
                SpawnSegments();
                _segmentsSpawned = true;
            }

            UpdateOrientation(NPC.velocity);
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
                    float horizontalDirection = Math.Sign(NPC.Center.X - target.Center.X);
                    if (horizontalDirection == 0f)
                        horizontalDirection = NPC.whoAmI % 2 == 0 ? 1f : -1f;
                    NPC.velocity = new Vector2(horizontalDirection * 0.6f, -3f);
                    TargetHeight = target.Center.Y;
                    State = MovementState.Rising;
                    NPC.netUpdate = true;
                    break;

                case MovementState.Rising:
                    TargetHeight = MathHelper.Lerp(TargetHeight, target.Center.Y, 0.035f);
                    NPC.velocity.Y = Math.Max(NPC.velocity.Y - RiseAcceleration, -MaximumRiseSpeed);
                    NPC.velocity.X = MathHelper.Lerp(NPC.velocity.X, target.velocity.X * 0.3f, 0.025f);
                    if (NPC.Center.Y < TargetHeight - RiseOvershoot)
                    {
                        State = MovementState.Diving;
                        NPC.netUpdate = true;
                    }
                    break;

                case MovementState.Diving:
                    Vector2 desiredDirection = (target.Center + target.velocity * 12f - NPC.Center)
                        .SafeNormalize(Vector2.UnitY);
                    float desiredAngle = desiredDirection.ToRotation();
                    float currentAngle = NPC.velocity.SafeNormalize(Vector2.UnitY).ToRotation();
                    float newAngle = currentAngle.AngleTowards(desiredAngle, TurnRate);
                    float speed = Math.Min(MaximumDiveSpeed, NPC.velocity.Length() + DiveAcceleration);
                    NPC.velocity = newAngle.ToRotationVector2() * speed;

                    if (NPC.Center.Y > target.Center.Y + ResetDepth && NPC.velocity.Y > 0f)
                    {
                        State = MovementState.Initialize;
                        NPC.netUpdate = true;
                    }
                    break;
            }
        }

        private void RecordTrailPoint(Vector2 point)
        {
            if (_trailPoints.Count == 0)
            {
                _trailPoints.Add(point);
                return;
            }

            float newDistance = Vector2.Distance(_trailPoints[0], point);
            if (newDistance < 0.5f)
                return;

            _trailPoints.Insert(0, point);
            _recordedTrailLength += newDistance;

            float accumulatedDistance = 0f;
            for (int i = 1; i < _trailPoints.Count; i++)
            {
                accumulatedDistance += Vector2.Distance(_trailPoints[i - 1], _trailPoints[i]);
                if (accumulatedDistance <= MaximumTrailLength)
                    continue;

                for (int removedIndex = i + 1; removedIndex < _trailPoints.Count; removedIndex++)
                    _recordedTrailLength -= Vector2.Distance(_trailPoints[removedIndex - 1], _trailPoints[removedIndex]);
                _trailPoints.RemoveRange(i + 1, _trailPoints.Count - i - 1);
                break;
            }

            _recordedTrailLength = Math.Max(0f, _recordedTrailLength);
        }

        internal bool TrySampleTrail(float distance, out Vector2 position, out Vector2 directionToHead)
        {
            position = NPC.Center;
            directionToHead = NPC.velocity.SafeNormalize(-Vector2.UnitY);
            if (_trailPoints.Count == 0 || distance > _recordedTrailLength + 0.5f)
                return false;

            float remaining = Math.Max(0f, distance);
            for (int i = 1; i < _trailPoints.Count; i++)
            {
                Vector2 newer = _trailPoints[i - 1];
                Vector2 older = _trailPoints[i];
                float segmentLength = Vector2.Distance(newer, older);
                if (segmentLength <= 0.001f)
                    continue;

                if (remaining <= segmentLength)
                {
                    position = Vector2.Lerp(newer, older, remaining / segmentLength);
                    directionToHead = (newer - older).SafeNormalize(directionToHead);
                    return true;
                }

                remaining -= segmentLength;
            }

            return false;
        }

        private void SpawnSegments()
        {
            int bodyCount = Main.masterMode ? SegmentCountMaster : Main.expertMode ? SegmentCountExpert : SegmentCountNormal;
            int previousId = NPC.whoAmI;
            float trailDistance = NPC.width * 0.5f;

            for (int i = 0; i < bodyCount; i++)
            {
                NPC body = NPC.NewNPCDirect(
                    NPC.GetSource_FromAI(),
                    NPC.Center,
                    ModContent.NPCType<NucleusDazedGraspBody>(),
                    previousId,
                    previousId);
                trailDistance += body.width * 0.5f;
                body.realLife = NPC.whoAmI;
                body.ai[1] = trailDistance;
                body.Opacity = 0f;
                body.netUpdate = true;
                previousId = body.whoAmI;
                trailDistance += body.width * 0.5f;
            }

            NPC tail = NPC.NewNPCDirect(
                NPC.GetSource_FromAI(),
                NPC.Center,
                ModContent.NPCType<NucleusDazedGraspTail>(),
                previousId,
                previousId);
            trailDistance += tail.width * 0.5f;
            tail.realLife = NPC.whoAmI;
            tail.ai[1] = trailDistance;
            tail.Opacity = 0f;
            tail.netUpdate = true;
            NPC.netUpdate = true;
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

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            NightmaresNucleusGrasp.DrawSingle(NPC, Type);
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

        protected NPC Head => NPC.realLife >= 0 && NPC.realLife < Main.maxNPCs
            ? Main.npc[NPC.realLife]
            : null;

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
                NPC.active = false;
                return;
            }

            NPC.timeLeft = 10;
            NPC.dontTakeDamage = true;
            NPC.scale = head.scale;
            if (!grasp.TrySampleTrail(NPC.ai[1], out Vector2 position, out Vector2 directionToHead))
            {
                NPC.localAI[0] = 0f;
                NPC.Opacity = 0f;
                return;
            }

            NPC.localAI[0]++;
            NPC.Opacity = head.Opacity * MathHelper.Clamp(NPC.localAI[0] / 8f, 0f, 1f);
            NPC.Center = position;
            NPC.velocity = Vector2.Zero;
            UpdateOrientation(directionToHead);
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

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            NightmaresNucleusGrasp.DrawSingle(NPC, ModContent.NPCType<NucleusDazedGrasp>());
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

        public override void SetDefaults()
        {
            base.SetDefaults();
            NPC.width = 108;
            NPC.height = 70;
        }
    }
}

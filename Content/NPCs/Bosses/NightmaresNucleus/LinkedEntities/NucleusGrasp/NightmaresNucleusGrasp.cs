using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities
{
    public class NightmaresNucleusGrasp : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";

        private const int SegmentCountNormal = 8;
        private const int SegmentCountExpert = 10;
        private const int SegmentCountMaster = 12;
        private const int EmergenceTicks = 30;
        private const int PathJoinTicks = 45;
        private const int ContactEnableTick = 32;
        private const float SquareSideTiles = 60f;
        private const float SquareCornerRadius = 80f;
        private const float SquareSpeed = 6f;
        private const float EmergenceDistance = 190f;
        private const float MaximumTrailLength = 760f;

        private readonly List<Vector2> _trailPoints = new(128);
        private float _recordedTrailLength;
        private bool _segmentsSpawned;

        private int BossId => (int)NPC.ai[0];

        private float PathDistance
        {
            get => NPC.ai[1];
            set => NPC.ai[1] = value;
        }

        private float TravelDirection => NPC.ai[2] < 0f ? -1f : 1f;
        private int VariantIndex => Math.Clamp((int)Math.Abs(NPC.ai[2]) - 1, 0, 2);
        private float OrbitScale => NPC.ai[3] > 0.01f ? NPC.ai[3] : 1f;
        private int Age => (int)NPC.localAI[0];
        internal bool ContactActive => Age >= ContactEnableTick;

        internal static float GetPathLength(float orbitScale = 1f)
        {
            GetPathGeometry(orbitScale, out _, out float radius, out float edgeLength, out float arcLength);
            return edgeLength * 4f + arcLength * 4f;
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
            NPC.damage = 38;
            NPC.lifeMax = 260;
            NPC.HitSound = SoundID.NPCHit3;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.hide = true;
            NPC.netAlways = true;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
            {
                NPC.damage = 66;
                NPC.lifeMax = 440;
            }
            else if (Main.expertMode)
            {
                NPC.damage = 52;
                NPC.lifeMax = 340;
            }
        }

        public override void AI()
        {
            if (!TryGetBoss(out NPC boss))
            {
                NPC.active = false;
                return;
            }

            NPC.localAI[0]++;
            NPC.timeLeft = 10;
            NPC.dontTakeDamage = !ContactActive;
            NPC.Opacity = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Age / (float)EmergenceTicks, 0f, 1f));
            NPC.scale = MathHelper.Lerp(0.56f, 1f, NPC.Opacity);

            if (_trailPoints.Count == 0)
                _trailPoints.Add(boss.Center);

            UpdateHeadMovement(boss);
            RecordTrailPoint(NPC.Center);

            if (!_segmentsSpawned && Main.netMode != NetmodeID.MultiplayerClient)
            {
                SpawnSegments();
                _segmentsSpawned = true;
            }

            Lighting.AddLight(NPC.Center, new Vector3(0.33f, 0.06f, 0.48f) * NPC.Opacity);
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

        private void UpdateHeadMovement(NPC boss)
        {
            GetPathGeometry(OrbitScale, out float half, out float radius, out float edgeLength, out float arcLength);
            float totalLength = GetPathLength(OrbitScale);
            float speedVariation = VariantIndex switch
            {
                1 => 1.045f,
                2 => 0.965f,
                _ => 1f
            };
            float pathSpeed = SquareSpeed * speedVariation;

            PathDistance = PositiveModulo(PathDistance + pathSpeed * TravelDirection, totalLength);
            Vector2 pathOffset = GetRoundedSquareOffset(PathDistance, half, radius, edgeLength, arcLength);
            float nextDistance = PositiveModulo(PathDistance + pathSpeed * TravelDirection, totalLength);
            Vector2 nextOffset = GetRoundedSquareOffset(nextDistance, half, radius, edgeLength, arcLength);
            Vector2 pathTangent = (nextOffset - pathOffset).SafeNormalize(Vector2.UnitX);
            Vector2 pathNormal = pathTangent.RotatedBy(MathHelper.PiOver2);
            float weaveAmplitude = MathHelper.Lerp(18f, 29f, OrbitScale);
            float weave = MathF.Sin(PathDistance * 0.018f + VariantIndex * 2.15f) * weaveAmplitude;
            Vector2 orbitTarget = boss.Center + pathOffset + pathNormal * weave;

            Vector2 previousCenter = NPC.Center;
            if (Age <= EmergenceTicks)
            {
                float progress = MathHelper.Clamp(Age / (float)EmergenceTicks, 0f, 1f);
                Vector2 streamEnd = boss.Center + GetSpawnDirection(VariantIndex) * EmergenceDistance;
                NPC.Center = Vector2.SmoothStep(boss.Center, streamEnd, progress);
                NPC.velocity = NPC.Center - previousCenter;
            }
            else if (Age <= EmergenceTicks + PathJoinTicks)
            {
                float progress = (Age - EmergenceTicks) / (float)PathJoinTicks;
                float easedProgress = MathHelper.SmoothStep(0f, 1f, progress);
                Vector2 streamEnd = boss.Center + GetSpawnDirection(VariantIndex) * EmergenceDistance;
                NPC.Center = Vector2.Lerp(streamEnd, orbitTarget, easedProgress);
                NPC.velocity = NPC.Center - previousCenter;
            }
            else
            {
                Vector2 toTarget = orbitTarget - NPC.Center;
                Vector2 desiredVelocity = pathTangent * pathSpeed + toTarget * 0.14f;
                float maximumSpeed = 15f;
                if (desiredVelocity.LengthSquared() > maximumSpeed * maximumSpeed)
                    desiredVelocity = desiredVelocity.SafeNormalize(Vector2.UnitX) * maximumSpeed;

                NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, 0.22f);
            }

            UpdateOrientation(NPC.velocity.LengthSquared() > 0.01f ? NPC.velocity : pathTangent);
        }

        private void UpdateOrientation(Vector2 direction)
        {
            direction = direction.SafeNormalize(Vector2.UnitX);
            if (direction.X <= -0.08f)
                NPC.spriteDirection = -1;
            else if (direction.X >= 0.08f)
                NPC.spriteDirection = 1;

            if (NPC.spriteDirection == -1)
                NPC.rotation = direction.ToRotation();
            else
                NPC.rotation = (-direction).ToRotation();
        }

        private void RecordTrailPoint(Vector2 point)
        {
            if (_trailPoints.Count == 0)
            {
                _trailPoints.Add(point);
                return;
            }

            if (Vector2.DistanceSquared(_trailPoints[0], point) < 0.25f)
                return;

            _trailPoints.Insert(0, point);
            _recordedTrailLength += Vector2.Distance(_trailPoints[0], _trailPoints[1]);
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
            directionToHead = NPC.velocity.SafeNormalize(Vector2.UnitX);
            if (_trailPoints.Count == 0)
                return false;

            if (distance > _recordedTrailLength + 0.5f)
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

            position = _trailPoints[^1];
            if (_trailPoints.Count > 1)
                directionToHead = (_trailPoints[^2] - _trailPoints[^1]).SafeNormalize(directionToHead);
            return true;
        }

        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            cooldownSlot = 1;
            return ContactActive;
        }

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            DrawSingle(NPC, Type);
            return false;
        }

        public override void DrawBehind(int index)
        {
            Main.instance.DrawCacheNPCProjectiles.Add(index);
        }

        internal static void DrawSingle(NPC npc, int headType)
        {
            Texture2D texture = TextureAssets.Npc[npc.type].Value;
            Rectangle frame = npc.frame.Width > 0 && npc.frame.Height > 0
                ? npc.frame
                : new Rectangle(0, 0, texture.Width, texture.Height);
            Vector2 origin = frame.Size() * 0.5f;
            Vector2 position = npc.Center - Main.screenPosition;
            SpriteEffects effects = npc.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            if (npc.type == headType)
            {
                effects ^= SpriteEffects.FlipHorizontally;
                effects ^= SpriteEffects.FlipVertically;
            }

            Color lightColor = Lighting.GetColor((int)(npc.Center.X / 16f), (int)(npc.Center.Y / 16f));
            Color glowColor = new Color(108, 24, 166, 0) * (npc.Opacity * 0.34f);
            Main.EntitySpriteDraw(texture, position, frame, glowColor, npc.rotation, origin, npc.scale * 1.08f, effects, 0f);
            Main.EntitySpriteDraw(texture, position, frame, npc.GetAlpha(lightColor), npc.rotation, origin, npc.scale, effects, 0f);
        }

        private void SpawnSegments()
        {
            int bodyCount = Main.masterMode ? SegmentCountMaster : Main.expertMode ? SegmentCountExpert : SegmentCountNormal;
            int previousId = NPC.whoAmI;
            float trailDistance = NPC.width * 0.5f;

            for (int i = 0; i < bodyCount; i++)
            {
                int bodyType = ModContent.NPCType<NightmaresNucleusGraspBody>();
                NPC body = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center, bodyType, previousId, previousId);
                trailDistance += body.width * 0.5f;
                body.realLife = NPC.whoAmI;
                body.ai[1] = trailDistance;
                body.ai[2] = i;
                body.Opacity = 0f;
                body.netUpdate = true;
                previousId = body.whoAmI;
                trailDistance += body.width * 0.5f;
            }

            int tailType = ModContent.NPCType<NightmaresNucleusGraspTail>();
            NPC tail = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center, tailType, previousId, previousId);
            trailDistance += tail.width * 0.5f;
            tail.realLife = NPC.whoAmI;
            tail.ai[1] = trailDistance;
            tail.ai[2] = bodyCount;
            tail.Opacity = 0f;
            tail.netUpdate = true;
            NPC.netUpdate = true;
        }

        private static void GetPathGeometry(
            float orbitScale,
            out float half,
            out float radius,
            out float edgeLength,
            out float arcLength)
        {
            float side = SquareSideTiles * 16f * orbitScale;
            half = side * 0.5f;
            radius = MathHelper.Clamp(SquareCornerRadius * orbitScale, 1f, half - 1f);
            edgeLength = side - 2f * radius;
            arcLength = MathHelper.PiOver2 * radius;
        }

        private static Vector2 GetRoundedSquareOffset(float distance, float half, float radius, float edgeLength, float arcLength)
        {
            float d = distance;
            if (d <= edgeLength)
                return new Vector2(-half + radius + d, -half);
            d -= edgeLength;

            if (d <= arcLength)
            {
                float angle = -MathHelper.PiOver2 + d / arcLength * MathHelper.PiOver2;
                return new Vector2(half - radius, -half + radius) + angle.ToRotationVector2() * radius;
            }
            d -= arcLength;

            if (d <= edgeLength)
                return new Vector2(half, -half + radius + d);
            d -= edgeLength;

            if (d <= arcLength)
            {
                float angle = d / arcLength * MathHelper.PiOver2;
                return new Vector2(half - radius, half - radius) + angle.ToRotationVector2() * radius;
            }
            d -= arcLength;

            if (d <= edgeLength)
                return new Vector2(half - radius - d, half);
            d -= edgeLength;

            if (d <= arcLength)
            {
                float angle = MathHelper.PiOver2 + d / arcLength * MathHelper.PiOver2;
                return new Vector2(-half + radius, half - radius) + angle.ToRotationVector2() * radius;
            }
            d -= arcLength;

            if (d <= edgeLength)
                return new Vector2(-half, half - radius - d);
            d -= edgeLength;

            float finalAngle = MathHelper.Pi + d / arcLength * MathHelper.PiOver2;
            return new Vector2(-half + radius, -half + radius) + finalAngle.ToRotationVector2() * radius;
        }

        private static float PositiveModulo(float value, float modulus)
        {
            float result = value % modulus;
            return result < 0f ? result + modulus : result;
        }

        private static Vector2 GetSpawnDirection(int variantIndex)
        {
            return MathHelper.ToRadians(-90f + variantIndex * 120f).ToRotationVector2();
        }
    }

    public class NightmaresNucleusGraspBody : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspBody";

        protected NPC Head => NPC.realLife >= 0 && NPC.realLife < Main.maxNPCs
            ? Main.npc[NPC.realLife]
            : null;

        public override void SetDefaults()
        {
            NPC.CloneDefaults(ModContent.NPCType<NightmaresNucleusGrasp>());
            NPC.width = 22;
            NPC.height = 70;
            NPC.aiStyle = -1;
            NPC.damage = 24;
            NPC.hide = true;
            NPC.netAlways = false;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
                NPC.damage = 44;
            else if (Main.expertMode)
                NPC.damage = 34;
        }

        public override void AI()
        {
            NPC head = Head;
            if (head is null
                || !head.active
                || head.type != ModContent.NPCType<NightmaresNucleusGrasp>()
                || head.ModNPC is not NightmaresNucleusGrasp grasp)
            {
                NPC.active = false;
                return;
            }

            NPC.timeLeft = 10;
            NPC.dontTakeDamage = head.dontTakeDamage;
            NPC.scale = head.scale;

            if (!grasp.TrySampleTrail(NPC.ai[1], out Vector2 position, out Vector2 directionToHead))
            {
                NPC.localAI[0] = 0f;
                NPC.Opacity = 0f;
                return;
            }

            NPC.localAI[0]++;
            NPC.Opacity = head.Opacity * MathHelper.Clamp(NPC.localAI[0] / 8f, 0f, 1f);
            Vector2 previousCenter = NPC.Center;
            NPC.Center = position;
            NPC.velocity = position - previousCenter;
            UpdateOrientation(directionToHead);
            Lighting.AddLight(NPC.Center, new Vector3(0.2f, 0.03f, 0.3f) * NPC.Opacity);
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
            NPC head = Head;
            return head?.ModNPC is NightmaresNucleusGrasp grasp
                && grasp.ContactActive
                && NPC.Opacity > 0.95f;
        }

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            NightmaresNucleusGrasp.DrawSingle(NPC, ModContent.NPCType<NightmaresNucleusGrasp>());
            return false;
        }

        public override void DrawBehind(int index)
        {
            Main.instance.DrawCacheNPCProjectiles.Add(index);
        }
    }

    public class NightmaresNucleusGraspTail : NightmaresNucleusGraspBody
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

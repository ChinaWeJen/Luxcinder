using System;
using System.IO;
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
        private const int ContactEnableTick = EmergenceTicks + PathJoinTicks;
        private const float SquareSideTiles = 60f;
        private const float SquareCornerRadius = 80f;
        private const float SquareSpeed = 6f;
        private const float EmergenceDistance = 190f;
        internal const float SegmentSpacingFactor = 0.38f;
        private const int BodyWidth = 22;
        private const int PoseHistoryCapacity = 256;

        private int _segmentCheckTimer;
        private Vector2[] _poseHistory;
        private int _poseIndex = -1;
        private int _poseCount;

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
            NPC.damage = 32;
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
                NPC.damage = 56;
                NPC.lifeMax = 440;
            }
            else if (Main.expertMode)
            {
                NPC.damage = 44;
                NPC.lifeMax = 340;
            }
        }

        public override void AI()
        {
            if (!TryGetBoss(out NPC boss))
            {
                RetireIfAuthoritative(NPC);
                return;
            }

            NPC.localAI[0]++;
            NPC.dontTakeDamage = !ContactActive;
            NPC.Opacity = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Age / (float)EmergenceTicks, 0f, 1f));
            NPC.scale = MathHelper.Lerp(0.56f, 1f, NPC.Opacity);

            UpdateHeadMovement(boss);
            RecordPose(NPC.Center + NPC.velocity);

            if (Main.netMode != NetmodeID.MultiplayerClient && _segmentCheckTimer-- <= 0)
            {
                _segmentCheckTimer = 29;
                EnsureSegments();
            }

            if (!Main.dedServ)
                Lighting.AddLight(NPC.Center, new Vector3(0.33f, 0.06f, 0.48f) * NPC.Opacity);
        }

        public override bool CheckActive() => false;

        public override void SendExtraAI(BinaryWriter writer) => writer.Write(Age);

        public override void ReceiveExtraAI(BinaryReader reader) => NPC.localAI[0] = reader.ReadInt32();

        internal static void RetireIfAuthoritative(NPC npc)
        {
            npc.velocity = Vector2.Zero;
            npc.Opacity = 0f;
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;
            npc.active = false;
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.SyncNPC, number: npc.whoAmI);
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

            if (Age <= EmergenceTicks)
            {
                float progress = MathHelper.Clamp(Age / (float)EmergenceTicks, 0f, 1f);
                Vector2 streamEnd = boss.Center + GetSpawnDirection(VariantIndex) * EmergenceDistance;
                NPC.velocity = Vector2.SmoothStep(boss.Center, streamEnd, progress) - NPC.Center;
            }
            else if (Age <= EmergenceTicks + PathJoinTicks)
            {
                float progress = (Age - EmergenceTicks) / (float)PathJoinTicks;
                float easedProgress = MathHelper.SmoothStep(0f, 1f, progress);
                Vector2 streamEnd = boss.Center + GetSpawnDirection(VariantIndex) * EmergenceDistance;
                NPC.velocity = Vector2.Lerp(streamEnd, orbitTarget, easedProgress) - NPC.Center;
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

        private void RecordPose(Vector2 position)
        {
            _poseHistory ??= new Vector2[PoseHistoryCapacity];
            if (_poseCount > 0)
            {
                float travel = Vector2.DistanceSquared(_poseHistory[_poseIndex], position);
                if (travel < 1f)
                    return;
                if (travel > 96f * 96f)
                    _poseCount = 0;
            }
            _poseIndex = (_poseIndex + 1) % PoseHistoryCapacity;
            _poseHistory[_poseIndex] = position;
            _poseCount = Math.Min(_poseCount + 1, PoseHistoryCapacity);
        }

        internal bool TryGetSegmentPose(int segmentIndex, int segmentWidth, out Vector2 center, out Vector2 tangent)
        {
            float remaining = SegmentSpacingFactor * (NPC.width + segmentWidth + 2 * BodyWidth * segmentIndex);
            int index = _poseIndex;
            for (int i = 1; i < _poseCount; i++)
            {
                int next = (index - 1 + PoseHistoryCapacity) % PoseHistoryCapacity;
                Vector2 newer = _poseHistory[index];
                Vector2 older = _poseHistory[next];
                float distance = Vector2.Distance(older, newer);
                if (remaining <= distance)
                {
                    center = Vector2.Lerp(newer, older, remaining / distance);
                    tangent = (newer - older) / distance;
                    return true;
                }
                remaining -= distance;
                index = next;
            }

            center = NPC.Center;
            tangent = Vector2.UnitX;
            return false;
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

        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            cooldownSlot = ImmunityCooldownID.Bosses;
            return ContactActive;
        }

        internal static bool IntersectsPose(NPC segment, Rectangle victimHitbox, float thickness)
        {
            Vector2 axis = segment.rotation.ToRotationVector2() * (segment.width * segment.scale * 0.42f);
            float point = 0f;
            return Collision.CheckAABBvLineCollision(victimHitbox.TopLeft(), victimHitbox.Size(),
                segment.Center - axis, segment.Center + axis, thickness * segment.scale, ref point);
        }

        public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
            ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
        {
            immunityCooldownSlot = ImmunityCooldownID.Bosses;
            npcHitbox = ContactActive && IntersectsPose(NPC, victimHitbox, 45f) ? victimHitbox : Rectangle.Empty;
            return false;
        }

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            DrawSingle(NPC, verticalMirror: true, nightmare: true);
            return false;
        }

        public override void DrawBehind(int index)
        {
            Main.instance.DrawCacheNPCProjectiles.Add(index);
        }

        internal static void DrawSingle(NPC npc, bool verticalMirror, bool nightmare = false)
        {
            Texture2D texture = TextureAssets.Npc[npc.type].Value;
            Rectangle frame = npc.frame.Width > 0 && npc.frame.Height > 0
                ? npc.frame
                : new Rectangle(0, 0, texture.Width, texture.Height);
            Vector2 origin = frame.Size() * 0.5f;
            Vector2 position = npc.Center - Main.screenPosition;
            SpriteEffects effects = npc.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            if (verticalMirror)
            {
                effects ^= SpriteEffects.FlipHorizontally;
                effects ^= SpriteEffects.FlipVertically;
            }

            Color lightColor = Lighting.GetColor((int)(npc.Center.X / 16f), (int)(npc.Center.Y / 16f));
            Color glowColor = nightmare ? new Color(166, 78, 136, 0) : new Color(108, 24, 166, 0);
            if (nightmare)
                lightColor = new Color(Math.Max((int)lightColor.R, 163), Math.Max((int)lightColor.G, 112), Math.Max((int)lightColor.B, 172));
            Main.EntitySpriteDraw(texture, position, frame, glowColor * (npc.Opacity * 0.30f),
                npc.rotation, origin, npc.scale * 1.045f, effects, 0f);
            Main.EntitySpriteDraw(texture, position, frame, npc.GetAlpha(lightColor), npc.rotation, origin, npc.scale, effects, 0f);
        }

        private void EnsureSegments()
        {
            int bodyCount = Main.masterMode ? SegmentCountMaster : Main.expertMode ? SegmentCountExpert : SegmentCountNormal;
            int expectedTotal = bodyCount + 1;
            int bodyType = ModContent.NPCType<NightmaresNucleusGraspBody>();
            int tailType = ModContent.NPCType<NightmaresNucleusGraspTail>();

            Span<bool> occupied = stackalloc bool[expectedTotal];
            occupied.Clear();
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC n = Main.npc[i];
                if (!n.active || (int)n.ai[0] != NPC.whoAmI)
                    continue;
                if (n.type != bodyType && n.type != tailType)
                    continue;

                int segmentIndex = (int)n.ai[2];
                if ((uint)segmentIndex < (uint)expectedTotal)
                    occupied[segmentIndex] = true;
            }

            for (int i = 0; i < expectedTotal; i++)
            {
                if (occupied[i])
                    continue;

                int type = i == expectedTotal - 1 ? tailType : bodyType;
                int index = NPC.NewNPC(NPC.GetSource_FromAI(), (int)NPC.Center.X, (int)NPC.Center.Y,
                    type, NPC.whoAmI, ai0: NPC.whoAmI, ai2: i);
                if (index >= Main.maxNPCs)
                    return;
                NPC segment = Main.npc[index];
                segment.Opacity = 0f;
                segment.netUpdate = true;
            }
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

        protected NPC Head => NPC.ai[0] >= 0 && NPC.ai[0] < Main.maxNPCs
            ? Main.npc[(int)NPC.ai[0]]
            : null;

        public override void SetDefaults()
        {
            NPC.CloneDefaults(ModContent.NPCType<NightmaresNucleusGrasp>());
            NPC.width = 22;
            NPC.height = 70;
            NPC.aiStyle = -1;
            NPC.damage = 20;
            NPC.hide = true;
            NPC.netAlways = false;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
                NPC.damage = 38;
            else if (Main.expertMode)
                NPC.damage = 28;
        }

        public override void AI()
        {
            NPC head = Head;
            if (head is null
                || !head.active
                || head.type != ModContent.NPCType<NightmaresNucleusGrasp>()
                || head.ModNPC is not NightmaresNucleusGrasp grasp)
            {
                NightmaresNucleusGrasp.RetireIfAuthoritative(NPC);
                return;
            }

            NPC.velocity = Vector2.Zero;
            NPC.dontTakeDamage = true;
            NPC.scale = head.scale;
            if (!grasp.TryGetSegmentPose((int)NPC.ai[2], NPC.width, out Vector2 center, out Vector2 tangent))
            {
                NPC.Opacity = 0f;
                NPC.localAI[0] = 0f;
                return;
            }

            NPC.Center = center;
            NPC.localAI[0]++;
            NPC.Opacity = head.Opacity * MathHelper.Clamp(NPC.localAI[0] / 8f, 0f, 1f);
            UpdateOrientation(tangent);
            if (!Main.dedServ)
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

        public override bool CheckActive() => false;

        private bool ContactActive => Head is { active: true, ModNPC: NightmaresNucleusGrasp grasp }
            && grasp.ContactActive && NPC.Opacity > 0.95f;

        public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        {
            cooldownSlot = ImmunityCooldownID.Bosses;
            return ContactActive;
        }

        public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
            ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
        {
            immunityCooldownSlot = ImmunityCooldownID.Bosses;
            npcHitbox = ContactActive && NightmaresNucleusGrasp.IntersectsPose(NPC, victimHitbox, 38f)
                ? victimHitbox : Rectangle.Empty;
            return false;
        }

        public override bool? CanBeHitByItem(Player player, Item item) => false;

        public override bool? CanBeHitByProjectile(Projectile projectile) => false;

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position) => false;

        public virtual bool VerticalMirror => false;

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            NightmaresNucleusGrasp.DrawSingle(NPC, VerticalMirror, nightmare: true);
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

        public override bool VerticalMirror => true;

        public override void SetDefaults()
        {
            base.SetDefaults();
            NPC.width = 108;
            NPC.height = 70;
        }
    }
}

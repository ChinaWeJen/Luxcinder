using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities
{
    // 沿梦魇核心周围的圆角方形轨道移动。
    public class NightmaresNucleusGrasp : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";
        private const int SegmentCountNormal = 12;
        private const int SegmentCountExpert = 16;
        private const int SegmentCountMaster = 20;
        private const float SquareSideTiles = 60f;
        private const float SquareCornerRadius = 80f;
        private const float SquareSpeed = 6f;

        private bool _segmentsSpawned;

        private int BossId
        {
            get => (int)NPC.ai[0];
            set => NPC.ai[0] = value;
        }

        private float PathDistance
        {
            get => NPC.ai[1];
            set => NPC.ai[1] = value;
        }

        public override void SetDefaults()
        {
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.aiStyle = -1;
            NPC.width = 92;
            NPC.height = 70;
            NPC.lavaImmune = true;
            NPC.knockBackResist = 0;
            NPC.damage = 120;
            NPC.lifeMax = 500;
            NPC.HitSound = SoundID.NPCHit3;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.hide = true;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
            {
                NPC.damage = 240;
                NPC.lifeMax = 1000;
            }
            else if (Main.expertMode)
            {
                NPC.damage = 180;
                NPC.lifeMax = 700;
            }
        }

        public override void AI()
        {
            if (!_segmentsSpawned && Main.netMode != NetmodeID.MultiplayerClient)
            {
                SpawnSegments();
                _segmentsSpawned = true;
            }

            if (BossId < 0 || BossId >= Main.maxNPCs)
            {
                NPC.active = false;
                return;
            }

            NPC boss = Main.npc[BossId];
            if (!boss.active || boss.type != ModContent.NPCType<NightmaresNucleus>())
            {
                NPC.active = false;
                return;
            }

            float side = SquareSideTiles * 16f;
            float half = side * 0.5f;
            float radius = MathHelper.Clamp(SquareCornerRadius, 1f, half - 1f);
            float edgeLen = side - 2f * radius;
            float arcLen = MathHelper.PiOver2 * radius;
            float totalLen = edgeLen * 4f + arcLen * 4f;

            PathDistance += SquareSpeed;
            if (PathDistance >= totalLen)
                PathDistance -= totalLen;

            Vector2 offset = GetRoundedSquareOffset(PathDistance, half, radius, edgeLen, arcLen);
            Vector2 target = boss.Center + offset;
            NPC.Center = target;

            Vector2 nextOffset = GetRoundedSquareOffset(PathDistance + SquareSpeed, half, radius, edgeLen, arcLen);
            Vector2 dir = (nextOffset - offset).SafeNormalize(Vector2.UnitX);
            if (dir.X <= -0.01f)
            {
                NPC.spriteDirection = -1;
                NPC.rotation = (float)Math.Atan2(dir.Y, dir.X);
            }
            else
            {
                NPC.spriteDirection = 1;
                NPC.rotation = (float)Math.Atan2(-dir.Y, -dir.X);
            }
        }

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
            Vector2 pos = npc.Center - Main.screenPosition;
            SpriteEffects effects = npc.spriteDirection == -1 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
            if (npc.type == headType)
            {
                effects ^= SpriteEffects.FlipHorizontally;
                effects ^= SpriteEffects.FlipVertically;
            }
            Color lightColor = Lighting.GetColor((int)(npc.Center.X / 16f), (int)(npc.Center.Y / 16f));
            Main.spriteBatch.Draw(texture, pos, frame, npc.GetAlpha(lightColor), npc.rotation, origin, npc.scale, effects, 0f);
        }

        private static Vector2 GetRoundedSquareOffset(float distance, float half, float radius, float edgeLen, float arcLen)
        {
            float d = distance;

            // Top edge: left -> right
            if (d <= edgeLen)
                return new Vector2(-half + radius + d, -half);
            d -= edgeLen;

            // Top-right corner (arc)
            if (d <= arcLen)
            {
                float t = d / arcLen;
                float ang = -MathHelper.PiOver2 + t * MathHelper.PiOver2;
                Vector2 center = new Vector2(half - radius, -half + radius);
                return center + ang.ToRotationVector2() * radius;
            }
            d -= arcLen;

            // Right edge: top -> bottom
            if (d <= edgeLen)
                return new Vector2(half, -half + radius + d);
            d -= edgeLen;

            // Bottom-right corner (arc)
            if (d <= arcLen)
            {
                float t = d / arcLen;
                float ang = 0f + t * MathHelper.PiOver2;
                Vector2 center = new Vector2(half - radius, half - radius);
                return center + ang.ToRotationVector2() * radius;
            }
            d -= arcLen;

            // Bottom edge: right -> left
            if (d <= edgeLen)
                return new Vector2(half - radius - d, half);
            d -= edgeLen;

            // Bottom-left corner (arc)
            if (d <= arcLen)
            {
                float t = d / arcLen;
                float ang = MathHelper.PiOver2 + t * MathHelper.PiOver2;
                Vector2 center = new Vector2(-half + radius, half - radius);
                return center + ang.ToRotationVector2() * radius;
            }
            d -= arcLen;

            // Left edge: bottom -> top
            if (d <= edgeLen)
                return new Vector2(-half, half - radius - d);
            d -= edgeLen;

            // Top-left corner (arc)
            {
                float t = d / arcLen;
                float ang = MathHelper.Pi + t * MathHelper.PiOver2;
                Vector2 center = new Vector2(-half + radius, -half + radius);
                return center + ang.ToRotationVector2() * radius;
            }
        }

        private void SpawnSegments()
        {
            int num = Main.masterMode ? SegmentCountMaster : Main.expertMode ? SegmentCountExpert : SegmentCountNormal;
            int last = NPC.whoAmI;
            for (int i = 1; i < num; i++)
            {
                var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center,
                    ModContent.NPCType<NightmaresNucleusGraspBody>(), last, last);
                npc.realLife = NPC.whoAmI;
                npc.netUpdate = true;
                npc.alpha = 255 * i / (num + 1);
                last = npc.whoAmI;
            }

            var tail = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center,
                ModContent.NPCType<NightmaresNucleusGraspTail>(), last, last);
            tail.realLife = NPC.whoAmI;
            tail.netUpdate = true;
            tail.alpha = 255 * num / (num + 1);
            NPC.netUpdate = true;
        }
    }

    public class NightmaresNucleusGraspBody : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspBody";
        protected NPC Head => NPC.realLife >= 0 && NPC.realLife < Main.maxNPCs
            ? Main.npc[NPC.realLife]
            : null;
        protected NPC Following => (int)NPC.ai[0] >= 0 && (int)NPC.ai[0] < Main.maxNPCs
            ? Main.npc[(int)NPC.ai[0]]
            : null;

        public override void SetDefaults()
        {
            NPC.CloneDefaults(ModContent.NPCType<NightmaresNucleusGrasp>());
            NPC.width = 22;
            NPC.height = 70;
            NPC.aiStyle = -1;
            NPC.damage = 70;
            NPC.hide = true;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
            {
                NPC.damage = 180;
            }
            else if (Main.expertMode)
            {
                NPC.damage = 120;
            }
        }

        public override void AI()
        {
            NPC head = Head;
            if (head is null || !head.active || head.type != ModContent.NPCType<NightmaresNucleusGrasp>())
            {
                NPC.active = false;
                return;
            }

            NPC following = Following;
            bool followsSameGrasp = following is not null
                && following.active
                && (following.whoAmI == NPC.realLife || following.realLife == NPC.realLife);
            if (followsSameGrasp)
            {
                NPC.velocity = Vector2.Zero;

                Vector2 toFollowing = following.Center - NPC.Center;
                float dist = toFollowing.Length();
                Vector2 direction = toFollowing.SafeNormalize(Vector2.Zero);

                float spacing = (following.width + NPC.width) / 2f;
                NPC.Center += direction * Math.Max(0f, dist - spacing);

                if (direction.X < -0.01f)
                    NPC.spriteDirection = -1;
                else if (direction.X > 0.01f)
                    NPC.spriteDirection = 1;

                if (NPC.spriteDirection == -1)
                    NPC.rotation = (float)Math.Atan2(direction.Y, direction.X);
                else
                    NPC.rotation = (float)Math.Atan2(-direction.Y, -direction.X);
            }
            else
            {
                NPC.active = false;
            }
        }


        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
        {
            return false;
        }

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
            NPC.hide = true;
        }
    }
}

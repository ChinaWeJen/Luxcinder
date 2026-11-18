using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang
{
    public class FleshSacrificedFang : ModNPC
    {
        public static bool TemporarilyDisabled = false;

        private const string TexRoot = "Luxcinder/Content/NPCs/Bosses/FleshSacrificedFang/";

        // ── 身体参数 ──
        private static readonly Vector2 BodyOrigin = new Vector2(38f, 131f);
        private const float BodyScale = 3.36f;
        private const float ThighScale = 3.21f;
        private const float ShinScale = 3.36f;

        private static readonly int[][] TexDims = new int[][]
        {
            new[] { 28, 24, 72, 147 },
            new[] { 34, 18, 103, 58 },
            new[] { 30, 30, 81, 44 },
        };

        private static readonly Vector2[] LegAnchor = new Vector2[]
        {
            // leg 0 (first/前)
            new Vector2(-41.1f, -17.2f),   // [0] L-thigh
            new Vector2(-97.4f, 57.8f),    // [1] L-shin
            new Vector2(41.1f, -17.2f),    // [2] R-thigh
            new Vector2(97.4f, 57.8f),     // [3] R-shin
            // leg 1 (middle/中)
            new Vector2(-47.4f, -33.9f),   // [4] L-thigh
            new Vector2(-139.4f, -55.3f),  // [5] L-shin
            new Vector2(47.4f, -33.9f),    // [6] R-thigh
            new Vector2(139.4f, -55.3f),   // [7] R-shin
            // leg 2 (last/后)
            new Vector2(-45.9f, -47.6f),   // [8] L-thigh
            new Vector2(-115.9f, -72.6f),  // [9] L-shin
            new Vector2(45.9f, -47.6f),    // [10] R-thigh
            new Vector2(115.9f, -72.6f),   // [11] R-shin
        };

        // ── 旋转角度（body-local 弧度） ──
        private static readonly float[] LegRotation = new float[]
        {
            // leg 0 (first/前)
            -0.1257f,  // [0] L-thigh
            -0.0838f,  // [1] L-shin
             0.1257f,  // [2] R-thigh
             0.0838f,  // [3] R-shin
            // leg 1 (middle/中)
             0.0175f,  // [4] L-thigh
             0.4363f,  // [5] L-shin
            -0.0175f,  // [6] R-thigh
            -0.4363f,  // [7] R-shin
            // leg 2 (last/后)
            -0.0872f,  // [8] L-thigh
             0.0000f,  // [9] L-shin
             0.0872f,  // [10] R-thigh
            -0.0000f,  // [11] R-shin
        };

        private float _animTimer;

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
            NPCID.Sets.MPAllowedEnemies[Type] = true;
        }

        public override void SetDefaults()
        {
            NPC.width = 77;
            NPC.height = 207;
            NPC.damage = 40;
            NPC.defense = 20;
            NPC.lifeMax = 40000;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.knockBackResist = 0f;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.boss = true;
            NPC.aiStyle = -1;
            NPC.scale = 1f;
        }

        public override void AI()
        {
            NPC.rotation = 0f;
            _animTimer += 1f;
        }

        public override void OnKill()
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            // 猩红世界二选一 Boss 的击杀旗标：任务 Rania_ChaseFlash 的 WorldEvilWorldFlagCondition 靠它判定。
            LuxcinderWorld.downedFleshSacrificedFang = true;

            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        public override bool PreDraw(SpriteBatch sb, Vector2 screenPos, Color drawColor)
        {
            Texture2D bodyTex = TextureAssets.Npc[Type].Value;
            if (bodyTex == null) return false;

            Vector2 bodyPos = NPC.Center - screenPos;
            float bodyRot = NPC.rotation;

            sb.Draw(bodyTex, bodyPos, null, Color.White, 0f, BodyOrigin, NPC.scale * BodyScale, SpriteEffects.None, 0f);

            // leg 2 (后)：小腿先画
            DrawLegPiece(sb, bodyPos, bodyRot, 2, 0, false);
            DrawLegPiece(sb, bodyPos, bodyRot, 2, 1, false);
            DrawLegPiece(sb, bodyPos, bodyRot, 2, 0, true);
            DrawLegPiece(sb, bodyPos, bodyRot, 2, 1, true);
            // leg 1 (中)：小腿先画
            DrawLegPiece(sb, bodyPos, bodyRot, 1, 0, false);
            DrawLegPiece(sb, bodyPos, bodyRot, 1, 1, false);
            DrawLegPiece(sb, bodyPos, bodyRot, 1, 0, true);
            DrawLegPiece(sb, bodyPos, bodyRot, 1, 1, true);
            // leg 0 (前)：大腿先画
            DrawLegPiece(sb, bodyPos, bodyRot, 0, 0, true);
            DrawLegPiece(sb, bodyPos, bodyRot, 0, 1, true);
            DrawLegPiece(sb, bodyPos, bodyRot, 0, 0, false);
            DrawLegPiece(sb, bodyPos, bodyRot, 0, 1, false);

            return false;
        }

        private void DrawLegPiece(SpriteBatch sb, Vector2 bodyPos, float bodyRot, int leg, int side, bool drawThigh)
        {
            bool isRight = side == 1;
            int part = drawThigh ? 0 : 1;
            int idx = leg * 4 + side * 2 + part;

            string legName = leg == 0 ? "first" : leg == 1 ? "middle" : "last";
            string texPath = drawThigh
                ? TexRoot + $"Leg1_Base_Jnt_left_{legName}"
                : TexRoot + $"Leg1_Hip_Jnt_left_{legName}";
            Texture2D tex = ModContent.Request<Texture2D>(texPath).Value;
            if (tex == null) return;

            Vector2 anchor = LegAnchor[idx];
            float rotation = LegRotation[idx];

            float scale = drawThigh ? ThighScale : ShinScale;
            float originX = isRight ? tex.Width : 0f;
            Vector2 origin = new Vector2(originX, tex.Height * 0.5f);
            SpriteEffects effect = isRight ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

            Vector2 worldPos = bodyPos + RotateVec(anchor, bodyRot) * NPC.scale * BodyScale;
            sb.Draw(tex, worldPos, null, Color.White, rotation, origin, NPC.scale * scale, effect, 0f);
        }

        private static Vector2 RotateVec(Vector2 v, float angle)
        {
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);
            return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
        }
    }
}
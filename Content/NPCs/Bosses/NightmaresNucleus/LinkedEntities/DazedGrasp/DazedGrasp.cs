using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs;
using Spine;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities
{
    // 蠕虫类敌人：NucleusDazedGrasp (眩晕之握)
    public class NucleusDazedGrasp : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGrasp";
        private bool _segmentsSpawned;

        // 头部索引（虽然这是头部本身，但也存储这里作为参考或用于 Body）
        private int CentralSegment
        {
            get => (int)NPC.ai[0];
            set => NPC.ai[0] = value;
        }

        // 目标期望高度
        private float ExpectedHeight
        {
            get => NPC.ai[2];
            set => NPC.ai[2] = value;
        }

        // 行为状态枚举
        private enum ActionState
        {
            Teleporting, // 传送
            Marching,    // 行进
            Diving,      // 俯冲
        }

        // 当前状态
        private ActionState CurrentState
        {
            get => (ActionState)NPC.ai[3];
            set => NPC.ai[3] = (float)value;
        }

        // 常量定义
        // private const int AlphaFadeSpeed = 10;
        // private const int BaseAlpha = 255;

        // 移动与行为参数
        private const float DefaultTeleportOffsetY = 1000f;
        private const float DefaultMarchingHorizontalSpeed = 0.01f;
        private const float MaxMarchingVerticalSpeed = 12.0f;
        private const float MarchingVerticalAccel = 0.1f;

        private const float DivingTriggerDistance = 160f; // 距离目标多高时开始俯冲
        private const float DivingResetDistance = 1000f;  // 冲过目标多远后重置
        private const float TurnSpeedOmega = 0.07f;       // 转向角速度

        // 渲染偏移量 (基于贴图的具体偏移)
        public static readonly Vector2 DrawOffset = new Vector2(18, 40);

        public override void SetDefaults()
        {
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.aiStyle = -1;
            NPC.width = 92;
            NPC.height = 70;
            NPC.lavaImmune = true;
            NPC.knockBackResist = 0;
            NPC.damage = 32;
            NPC.lifeMax = 500;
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
                NPC.damage = 64;
                NPC.lifeMax = 1000;
            }
            else if (Main.expertMode)
            {
                NPC.damage = 48;
                NPC.lifeMax = 700;
            }
        }

        public override void AI()
        {
            if (Main.netMode != Terraria.ID.NetmodeID.MultiplayerClient)
            {
                NPC.localAI[0]++;
                int bossId = (int)NPC.ai[1];
                bool ownerInvalid = bossId < 0
                    || bossId >= Main.maxNPCs
                    || !Main.npc[bossId].active
                    || Main.npc[bossId].type != ModContent.NPCType<NightmaresNucleus>();
                if (ownerInvalid || NPC.localAI[0] >= 6 * 60)
                {
                    NPC.active = false;
                    NPC.netUpdate = true;
                    if (Main.netMode == Terraria.ID.NetmodeID.Server)
                        NetMessage.SendData(Terraria.ID.MessageID.SyncNPC, -1, -1, null, NPC.whoAmI);
                    return;
                }
            }

            // 初始化生成体节
            if (!_segmentsSpawned && Main.netMode != Terraria.ID.NetmodeID.MultiplayerClient)
            {
                SpawnSegments();
                _segmentsSpawned = true;
            }

            NPCUtils.TargetIfRequired(this);
            var target = NPCUtils.GetTargetPlayer(NPC.target);
            if (!NPC.HasValidTarget)
            {
                return;
            }

            switch (CurrentState)
            {
                case ActionState.Teleporting:
                    //NPC.alpha += AlphaFadeSpeed;
                    // if (NPC.alpha >= BaseAlpha)
                    // {
                    var toTarget = target.Center - NPC.Center;
                    var pos = target.Center;
                    pos.Y += DefaultTeleportOffsetY; // 传送到目标下方
                    NPC.Center = pos;
                    // NPC.alpha = BaseAlpha;

                    NPC.velocity.Y = -0.5f; // 初始向上速度
                    NPC.velocity.X = Math.Sign(toTarget.X) * DefaultMarchingHorizontalSpeed; // 水平微调

                    CurrentState = ActionState.Marching;
                    ExpectedHeight = target.Center.Y;
                    NPC.netUpdate = true;
                    //}
                    break;

                case ActionState.Marching:
                    {
                        // NPC.alpha = Math.Max(0, NPC.alpha - AlphaFadeSpeed);
                        // 当高度高于目标一定距离（NPC.Center.Y < TargetY - Distance）时，开始向下俯冲
                        // 注意坐标系：Y越小越高
                        if (NPC.Center.Y < ExpectedHeight - DivingTriggerDistance)
                        {
                            CurrentState = ActionState.Diving;
                            NPC.netUpdate = true;
                        }
                        else
                        {
                            // 向上加速（减小 Y 值）。在 Terraria 坐标系中，Y 轴向下为正。
                            NPC.velocity.Y = Math.Min(NPC.velocity.Y - MarchingVerticalAccel, MaxMarchingVerticalSpeed);
                        }
                    }
                    break;

                case ActionState.Diving:
                    // 俯冲超过目标下方一定距离，且速度向下（>0）时，重置
                    if (NPC.Center.Y > ExpectedHeight + DivingResetDistance && NPC.velocity.Y >= 0.0f)
                    {
                        CurrentState = ActionState.Teleporting;
                        NPC.netUpdate = true;
                    }
                    else
                    {
                        // 追踪转向逻辑
                        var angle = NPC.velocity.AngleTo(Vector2.UnitY); // 指向下方
                        if (Math.Abs(angle) > TurnSpeedOmega)
                        {
                            angle = Math.Sign(angle) * TurnSpeedOmega;
                            NPC.velocity = NPC.velocity.RotatedBy(angle);
                        }
                    }
                    break;

                default:
                    CurrentState = ActionState.Teleporting;
                    break;
            }

            // 更新朝向和旋转
            // 贴图朝上、左手样式，需要根据速度方向计算旋转
            var direction = NPC.velocity.SafeNormalize(Vector2.Zero);
            // 阈值判断朝向
            if (NPC.velocity.X <= -0.005f)
            {
                NPC.spriteDirection = -1; // 向左
                NPC.rotation = (float)Math.Atan2(direction.Y, direction.X);
            }
            else
            {
                NPC.spriteDirection = 1; // 向右
                NPC.rotation = (float)Math.Atan2(-direction.Y, -direction.X);
            }
        }

        private void SpawnSegments()
        {
            int last = NPC.whoAmI;
            int num = Main.masterMode ? 20 : Main.expertMode ? 16 : 12;
            for (int i = 1; i < num; ++i)
            {
                var npc = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center,
                    ModContent.NPCType<NucleusDazedGraspBody>(), last, last);
                npc.realLife = NPC.whoAmI;
                npc.netUpdate = true;
                npc.alpha = 255 * i / (num + 1);

                last = npc.whoAmI;

                if (i == num / 2)
                {
                    CentralSegment = npc.whoAmI;
                }
            }
            var tail = NPC.NewNPCDirect(NPC.GetSource_FromAI(), NPC.Center,
                    ModContent.NPCType<NucleusDazedGraspTail>(), last, last);
            tail.realLife = NPC.whoAmI; // 确保尾部也关联 realLife
            tail.netUpdate = true;
            tail.alpha = 255 * num / (num + 1);
            NPC.netUpdate = true;
        }

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
        {
            // 血条显示在中间体节
            return false;
        }

        public override void DrawBehind(int index)
        {
            Main.instance.DrawCacheNPCProjectiles.Add(index);
        }

        // public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        // {
        //     var texture = TextureAssets.Npc[NPC.type].Value;
        //     var offset = DrawOffset;
        //     var spriteEffect = SpriteEffects.None;

        //     // 处理水平翻转
        //     if (NPC.spriteDirection == -1)
        //     {
        //         spriteEffect = SpriteEffects.FlipHorizontally;
        //         offset.X = NPC.width - offset.X; // 翻转偏移
        //     }

        //     // 使用自定义偏移绘制
        //     spriteBatch.Draw(texture, NPC.position - screenPos + offset, null, drawColor, NPC.rotation,
        //         offset, NPC.scale, spriteEffect, 0.0f);
        //     return false;
        // }
    }

    public class NucleusDazedGraspBody : ModNPC
    {
        public override string Texture => "Luxcinder/Content/NPCs/Bosses/NightmaresNucleus/LinkedEntities/DazedGrasp/NucleusDazedGraspBody";

        protected NPC Head => NPC.realLife >= 0 && NPC.realLife < Main.maxNPCs
            ? Main.npc[NPC.realLife]
            : null;
        protected NPC Following => (int)NPC.ai[0] >= 0 && (int)NPC.ai[0] < Main.maxNPCs
            ? Main.npc[(int)NPC.ai[0]]
            : null; // 跟随的前一个体节

        // 身体偏移常量
        private readonly Vector2 BodyOffset = new Vector2(16, 40);

        public override void SetDefaults()
        {
            NPC.CloneDefaults(ModContent.NPCType<NucleusDazedGrasp>());
            NPC.width = 22;
            NPC.height = 70;
            NPC.aiStyle = -1;
            NPC.damage = 70;
        }

        public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
        {
            if (Main.masterMode)
            {
                NPC.damage = 48;
            }
            else if (Main.expertMode)
            {
                NPC.damage = 40;
            }
        }

        public override void AI()
        {
            NPC head = Head;
            if (head is null || !head.active || head.type != ModContent.NPCType<NucleusDazedGrasp>())
            {
                NPC.active = false;
                return;
            }
            // 同步透明度
            // NPC.alpha = Head.alpha;

            // 身体的朝向应该由自身的移动方向决定，否则在转弯时会导致翻转 + 旋转 = 上下颠倒

            NPC following = Following;
            bool followsSameGrasp = following is not null &&
                                    following.active &&
                                    (following.whoAmI == NPC.realLife || following.realLife == NPC.realLife);
            if (followsSameGrasp)
            {
                NPC.velocity = Vector2.Zero;

                // 普通体节跟随
                Vector2 toFollowing = following.Center - NPC.Center;
                var dist = toFollowing.Length();
                var direction = toFollowing.SafeNormalize(Vector2.Zero);

                // 保持距离
                float spacing = (following.width + NPC.width) / 2;
                NPC.Center += direction * Math.Max(0.0f, dist - spacing);

                // 自身朝向根据移动方向（朝向 Head 的方向）决定
                if (direction.X < -0.01f)
                {
                    NPC.spriteDirection = -1;
                }
                else if (direction.X > 0.01f)
                {
                    NPC.spriteDirection = 1;
                }
                // 否则保持原样 (direction.X 近似 0)

                // 计算旋转，保持与 Head 相同的旋转逻辑以支持翻转
                if (NPC.spriteDirection == -1)
                {
                    NPC.rotation = (float)Math.Atan2(direction.Y, direction.X);
                }
                else
                {
                    NPC.rotation = (float)Math.Atan2(-direction.Y, -direction.X);
                }
            }
            else
            {
                // 如果失去跟随目标，则掉落消失
                NPC.velocity = -10.0f * Vector2.UnitY;
                NPC.active = false; // 也可以选择直接消失
            }
        }

        public override bool? DrawHealthBar(byte hbPosition, ref float scale, ref Vector2 position)
        {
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

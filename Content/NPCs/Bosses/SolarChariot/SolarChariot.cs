using Terraria;
using Terraria.Audio;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot
{
    public class SolarChariot : ModNPC
    {
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[NPC.type] = 1; // 设置动画帧数
        }

        public override void SetDefaults()
        {
            Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/TYSC/TheMelodyOfTheBlazingSun"); 
            NPC.width = 100; // BOSS宽度
            NPC.height = 100; // BOSS高度
            NPC.lifeMax = 5000; // 最大生命值
            NPC.damage = 50; // 伤害值
            NPC.defense = 50; // 防御值
            NPC.HitSound = SoundID.NPCHit4; // 受击音效
            NPC.DeathSound = SoundID.NPCDeath14; // 死亡音效
            NPC.value = 10000; // 掉落金币
            NPC.knockBackResist = 0f; // 击退抗性
            NPC.noGravity = true; // 无重力
            NPC.noTileCollide = true; // 无视地形碰撞
            NPC.boss = true; // 标记为BOSS
        }

        private enum AIState
        {
            Phase1,
            Phase2,
            Phase3
        }

        public override void AI()
        {
            // 获取玩家目标
            Player player = Main.player[NPC.target];
            if (NPC.target < 0 || NPC.target == 255 || player.dead || !player.active)
            {
                NPC.TargetClosest();
                player = Main.player[NPC.target];
            }

            // 根据血量切换阶段
            float lifeRatio = (float)NPC.life / NPC.lifeMax;
            AIState currentState = lifeRatio > 0.5f ? AIState.Phase1 : (lifeRatio > 0.25f ? AIState.Phase2 : AIState.Phase3);

            // 阶段逻辑
            switch (currentState)
            {
                case AIState.Phase1:
                    ExecutePhase1Behavior(player);
                    break;
                case AIState.Phase2:
                    ExecutePhase2Behavior(player);
                    break;
                case AIState.Phase3:
                    ExecutePhase3Behavior(player);
                    break;
            }
        }

        private void ExecutePhase1Behavior(Player player)
        {
            // 基础移动模式
            float cachedScreenHeight = Main.screenHeight;
            float screenEdgeOffset = 55f;
            Vector2 targetPosition = new Vector2(
                player.Center.X,
                player.position.Y - cachedScreenHeight / 4 * 0.7f + screenEdgeOffset);

            float moveSpeed = 0.08f; // 移动速度提升
            float acceleration = 0.05f; // 加速度提升
            Vector2 desiredVelocity = (targetPosition - NPC.Center) * moveSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);

            // 金色漩涡技能
            if (Main.rand.NextBool(150))
            {
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 1.2f }, NPC.Center);
                for (int i = 0; i < 6; i++)
                {
                    Vector2 spawnPos = NPC.Center + new Vector2(0, 200f).RotatedBy(MathHelper.TwoPi / 6 * i);
                    Vector2 velocity = (NPC.Center - spawnPos).SafeNormalize(Vector2.Zero) * 5f;
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), spawnPos, velocity, 
                        ProjectileID.VortexBeaterRocket, 35, 3f, Main.myPlayer);
                }
            }

            // 弹幕风暴
            if (Main.rand.NextBool(100))
            {
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 1.5f }, NPC.Center);
                for (int i = 0; i < 12; i++)
                {
                    Vector2 shootDirection = new Vector2(0, 8f).RotatedBy(MathHelper.TwoPi / 12 * i);
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, 
                        shootDirection, ProjectileID.GoldenShowerFriendly, 40, 4f, Main.myPlayer);
                }
            }

            // 金属粒子效果（增强）
            if (Main.rand.NextBool(5))
            {
                Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 150, default, 3f);
                dust.noGravity = true;
            }

            // 环境色调调整（金橙色）
            Lighting.AddLight(NPC.Center, 1f, 0.6f, 0.1f);
        }

        private void ExecutePhase2Behavior(Player player)
        {
            // 更快的移动模式
            float cachedScreenHeight = Main.screenHeight;
            float screenEdgeOffset = 55f;
            Vector2 targetPosition = new Vector2(
                player.Center.X,
                player.position.Y - cachedScreenHeight / 4 * 0.7f + screenEdgeOffset);

            float moveSpeed = 0.08f;
            float acceleration = 0.05f;
            Vector2 desiredVelocity = (targetPosition - NPC.Center) * moveSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);

            // 召唤小怪
            if (Main.rand.NextBool(300))
            {
                Vector2 spawnPos = NPC.Center + new Vector2(Main.rand.Next(-200, 200), -50f);
                NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<RadiantSunFrigateA>());
                NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<RadiantSunFrigateB>());
                NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<RadiantSunFrigateC>());
            }

            // 环形弹幕
            if (Main.rand.NextBool(250))
            {
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 1f }, NPC.Center);
                for (int i = 0; i < 8; i++)
                {
                    Vector2 shootDirection = new Vector2(0, 10f).RotatedBy(MathHelper.TwoPi / 8 * i);
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center,
                        shootDirection, ProjectileID.Fireball, 30, 5f, Main.myPlayer);
                }
            }

            // 金属粒子效果
            if (Main.rand.NextBool(8))
            {
                Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 100, default, 2.5f);
                dust.noGravity = true;
            }
        }

        private void ExecutePhase3Behavior(Player player)
        {
            // 狂暴模式 - 高速移动
            float cachedScreenHeight = Main.screenHeight;
            float screenEdgeOffset = 55f;
            Vector2 targetPosition = new Vector2(
                player.Center.X,
                player.position.Y - cachedScreenHeight / 4 * 0.7f + screenEdgeOffset);

            float moveSpeed = 0.12f;
            float acceleration = 0.08f;
            Vector2 desiredVelocity = (targetPosition - NPC.Center) * moveSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);

            // 全屏弹幕
            if (Main.rand.NextBool(150))
            {
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 1.2f }, NPC.Center);
                for (int i = 0; i < 12; i++)
                {
                    Vector2 shootDirection = new Vector2(0, 15f).RotatedBy(MathHelper.TwoPi / 12 * i);
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center,
                        shootDirection, ProjectileID.LaserMachinegunLaser, 50, 3f, Main.myPlayer);
                }
            }

            // 金属粒子效果
            if (Main.rand.NextBool(5))
            {
                Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 100, default, 3f);
                dust.noGravity = true;
            }
        }
    }
}
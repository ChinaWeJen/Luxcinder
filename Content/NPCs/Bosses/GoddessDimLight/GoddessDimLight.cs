using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.GoddessDimLight
{
    public class GoddessDimLight : ModNPC
    {
        public override void SetStaticDefaults()
        {

            Main.npcFrameCount[NPC.type] = 1;
        }

        public override void SetDefaults()
        {
            NPC.width = 80;
            NPC.height = 80;
            NPC.damage = 50;
            NPC.defense = 20;
            NPC.lifeMax = 5000;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.value = 10000f;
            NPC.knockBackResist = 0f;
            NPC.aiStyle = -1;
            NPC.boss = true;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
        }

        private enum AIState
        {
            Spawn,
            Phase1,
            Phase2,
            Phase3,
            Enraged
        }

        public override void AI()
        {
            Player player = Main.player[NPC.target];
            if (NPC.target < 0 || NPC.target == 255 || player.dead || !player.active)
            {
                NPC.TargetClosest();
                player = Main.player[NPC.target];
            }

            // 根据玩家位置翻转贴图，使Boss始终面向玩家
            if (player.Center.X > NPC.Center.X)
            {
                NPC.spriteDirection = -1;
            }
            else
            {
                NPC.spriteDirection = 1;
            }

            // 状态机控制
            AIState currentState = (AIState)NPC.ai[0];
            float lifeRatio = (float)NPC.life / NPC.lifeMax;

            switch (currentState)
            {
                case AIState.Spawn:
                    // 震撼出场效果
                    NPC.position.X = player.Center.X - Main.screenWidth / 2;
                    NPC.position.Y = player.Center.Y - Main.screenHeight / 2;

                    for (int i = 0; i < 50; i++)
                    {
                        Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.IceTorch, 0f, 0f, 100, default, 2f);
                        dust.velocity *= 3f;
                        dust.noGravity = true;
                    }

                    NPC.ai[0] = (float)AIState.Phase1;
                    break;

                case AIState.Phase1:
                    ExecutePhase1Behavior(player);
                    if (lifeRatio < 0.75f) NPC.ai[0] = (float)AIState.Phase2;
                    break;

                case AIState.Phase2:
                    ExecutePhase2Behavior(player);
                    if (lifeRatio < 0.5f) NPC.ai[0] = (float)AIState.Phase3;
                    break;

                case AIState.Phase3:
                    ExecutePhase3Behavior(player);
                    if (lifeRatio < 0.25f) NPC.ai[0] = (float)AIState.Enraged;
                    break;

                case AIState.Enraged:
                    ExecuteEnragedBehavior(player);
                    break;
            }
        }

        private void ExecutePhase1Behavior(Player player)
        {
            // 基础移动模式
            if (NPC.ai[1] == 0)
            {
                // 增加随机偏移和惯性效果
                Vector2 targetPos = new Vector2(
                    player.Center.X + Main.screenWidth / 6 - 30 + Main.rand.Next(-20, 20),
                    player.Center.Y - Main.screenHeight / 6 * 1.15f + 30 + Main.rand.Next(-10, 10)
                );
                NPC.position += (targetPos - NPC.position) * 0.08f;
                NPC.velocity = (targetPos - NPC.position) * 0.03f;
            }
            else
            {
                // 增加随机偏移和惯性效果
                Vector2 targetPos = new Vector2(
                    player.Center.X + Main.screenWidth / 6 - 30 + Main.rand.Next(-20, 20),
                    player.Center.Y - Main.screenHeight / 6 * 1.15f + 30 + Main.rand.Next(-10, 10)
                );
                NPC.position += (targetPos - NPC.position) * 0.08f;
                NPC.velocity = (targetPos - NPC.position) * 0.03f;
            }

            // 简单攻击模式
            if (Main.rand.NextBool(120))
            {
                LaunchProjectile(player, ProjectileID.DemonScythe, 10f, NPC.damage / 2);
            }
        }

        private void ExecutePhase2Behavior(Player player)
        {
            // 更复杂的移动模式
            float sinValue = (float)Math.Sin(Main.GameUpdateCount * 0.05f);
            Vector2 targetPos = new Vector2(player.Center.X + (Main.screenWidth / 10 * sinValue), player.Center.Y - Main.screenHeight / 10 * 1.15f + 45);
            NPC.position += (targetPos - NPC.position) * 0.1f;
            NPC.velocity = (targetPos - NPC.position) * 0.05f;

            // 组合攻击
            if (Main.rand.NextBool(80))
            {
                LaunchProjectile(player, ProjectileID.DemonScythe, 12f, NPC.damage / 2);
            }
            if (Main.rand.NextBool(150))
            {
                LaunchHomingProjectile(player, ProjectileID.DeathSickle, 8f, NPC.damage / 3);
            }
        }

        private void ExecutePhase3Behavior(Player player)
        {
            // 快速移动模式
            float cosValue = (float)Math.Cos(Main.GameUpdateCount * 0.08f);
            Vector2 targetPos = new Vector2(player.Center.X + (Main.screenWidth / 8f * cosValue), player.Center.Y - Main.screenHeight / 10 * 1.15f + 30);
            NPC.position += (targetPos - NPC.position) * 0.1f;
            NPC.velocity = (targetPos - NPC.position) * 0.05f;

            // 高强度攻击
            if (Main.rand.NextBool(60))
            {
                LaunchProjectile(player, ProjectileID.DemonScythe, 15f, NPC.damage / 2);
            }
            if (Main.rand.NextBool(100))
            {
                LaunchHomingProjectile(player, ProjectileID.DeathSickle, 10f, NPC.damage / 3);
            }
            if (Main.rand.NextBool(200))
            {
                LaunchCircularProjectiles(8, ProjectileID.DemonScythe, 8f, NPC.damage / 4);
            }
        }

        private void ExecuteEnragedBehavior(Player player)
        {
            // 狂暴模式 - 不可预测的移动
            float sinValue = (float)Math.Sin(Main.GameUpdateCount * 0.1f);
            float cosValue = (float)Math.Cos(Main.GameUpdateCount * 0.07f);
            Vector2 targetPos = new Vector2(player.Center.X + (Main.screenWidth / 8 * sinValue), player.Center.Y - Main.screenHeight / 10 * 1.15f + (60 * cosValue));
            NPC.position += (targetPos - NPC.position) * 0.1f;
            NPC.velocity = (targetPos - NPC.position) * 0.05f;

            // 狂暴攻击模式
            if (Main.rand.NextBool(40))
            {
                LaunchProjectile(player, ProjectileID.DemonScythe, 18f, NPC.damage / 2);
            }
            if (Main.rand.NextBool(80))
            {
                LaunchHomingProjectile(player, ProjectileID.DeathSickle, 12f, NPC.damage / 3);
            }
            if (Main.rand.NextBool(150))
            {
                LaunchCircularProjectiles(12, ProjectileID.DemonScythe, 10f, NPC.damage / 4);
            }
        }

        private void LaunchProjectile(Player target, int type, float speed, int damage)
        {
            Vector2 velocity = target.Center - NPC.Center;
            velocity.Normalize();
            velocity *= speed;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity, type, damage, 5f, Main.myPlayer);
        }

        private void LaunchHomingProjectile(Player target, int type, float speed, int damage)
        {
            Vector2 velocity = target.Center - NPC.Center;
            velocity.Normalize();
            velocity *= speed;
            int p = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity, type, damage, 3f, Main.myPlayer);
            Main.projectile[p].tileCollide = false;
            Main.projectile[p].hostile = true;
            Main.projectile[p].friendly = false;
        }

        private void LaunchCircularProjectiles(int count, int type, float speed, int damage)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 velocity = new Vector2(0, speed).RotatedBy(MathHelper.TwoPi / count * i);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity, type, damage, 4f, Main.myPlayer);
            }
        }
    }
}

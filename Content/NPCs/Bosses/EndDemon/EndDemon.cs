using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.EndDemon
{
    public class EndDemon : ModNPC
    {
        public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.EndDemon;

        private const float Phase1HorizontalOffset = 300f;
        private const float Phase1VerticalOffset = -180f;
        private const float Phase2HorizontalOffset = 190f;
        private const float Phase2VerticalOffset = -105f;
        private const float Phase3HorizontalOffset = 240f;
        private const float Phase3VerticalOffset = -80f;

        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[NPC.type] = Main.npcFrameCount[NPCID.SkeletronHead];
        }

        public override void SetDefaults()
        {
             Music = MusicLoader.GetMusicSlot(Mod, "Assets/Music/Boss/EndDemon/DenonSing");
            NPC.width = 100;
            NPC.height = 100;
            NPC.damage = 50;
            NPC.defense = 30;
            NPC.lifeMax = 5000;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.value = 10000f;
            NPC.knockBackResist = 0f;
            NPC.aiStyle = -1;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.boss = true;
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
            if (!NPC.HasValidTarget)
                NPC.TargetClosest();

            if (!NPC.HasValidTarget || (uint)NPC.target >= Main.maxPlayers)
            {
                NPC.velocity *= 0.98f;
                NPC.velocity.Y -= 0.1f;
                if (NPC.timeLeft > 30)
                    NPC.timeLeft = 30;
                return;
            }

            Player player = Main.player[NPC.target];

            // 状态机控制
            AIState currentState = (AIState)NPC.ai[0];
            float lifeRatio = (float)NPC.life / NPC.lifeMax;

            switch (currentState)
            {
                case AIState.Spawn:
                    // 震撼出场效果
                    NPC.Center = player.Center + new Vector2(-480f, -270f);

                    for (int i = 0; i < 50; i++)
                    {
                        Dust dust = Dust.NewDustDirect(NPC.position, NPC.width, NPC.height, DustID.RedTorch, 0f, 0f, 100, default, 2f);
                        dust.velocity *= 3f;
                        dust.noGravity = true;
                    }

                    NPC.ai[0] = (float)AIState.Phase1;
                    NPC.netUpdate = true;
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
                Vector2 targetPos = new Vector2(player.Center.X - Phase1HorizontalOffset, player.Center.Y + Phase1VerticalOffset);
                NPC.position += (targetPos - NPC.position) * 0.1f;
                NPC.velocity = (targetPos - NPC.position) * 0.05f;
            }
            else
            {
                Vector2 targetPos = new Vector2(player.Center.X + Phase1HorizontalOffset, player.Center.Y + Phase1VerticalOffset);
                NPC.position += (targetPos - NPC.position) * 0.1f;
                NPC.velocity = (targetPos - NPC.position) * 0.05f;
            }

            // 简单攻击模式
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(120))
            {
                LaunchProjectile(player, ProjectileID.DemonScythe, 10f, NPC.damage / 2);
            }
        }

        private void ExecutePhase2Behavior(Player player)
        {
            // 更复杂的移动模式
            float sinValue = (float)Math.Sin(Main.GameUpdateCount * 0.05f);
            Vector2 targetPos = new Vector2(player.Center.X + Phase2HorizontalOffset * sinValue, player.Center.Y + Phase2VerticalOffset);
            NPC.position += (targetPos - NPC.position) * 0.1f;
            NPC.velocity = (targetPos - NPC.position) * 0.05f;

            // 组合攻击
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(80))
            {
                LaunchProjectile(player, ProjectileID.DemonScythe, 12f, NPC.damage / 2);
            }
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(150))
            {
                LaunchHomingProjectile(player, ProjectileID.DeathSickle, 8f, NPC.damage / 3);
            }
        }

        private void ExecutePhase3Behavior(Player player)
        {
            // 快速移动模式
            float cosValue = (float)Math.Cos(Main.GameUpdateCount * 0.08f);
            Vector2 targetPos = new Vector2(player.Center.X + Phase3HorizontalOffset * cosValue, player.Center.Y + Phase3VerticalOffset);
            NPC.position += (targetPos - NPC.position) * 0.1f;
            NPC.velocity = (targetPos - NPC.position) * 0.05f;

            // 高强度攻击
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(60))
            {
                LaunchProjectile(player, ProjectileID.DemonScythe, 15f, NPC.damage / 2);
            }
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(100))
            {
                LaunchHomingProjectile(player, ProjectileID.DeathSickle, 10f, NPC.damage / 3);
            }
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(200))
            {
                LaunchCircularProjectiles(8, ProjectileID.DemonScythe, 8f, NPC.damage / 4);
            }
        }

        private void ExecuteEnragedBehavior(Player player)
        {
            // 狂暴模式 - 不可预测的移动
            float sinValue = (float)Math.Sin(Main.GameUpdateCount * 0.1f);
            float cosValue = (float)Math.Cos(Main.GameUpdateCount * 0.07f);
            Vector2 targetPos = new Vector2(player.Center.X + Phase3HorizontalOffset * sinValue, player.Center.Y + Phase3VerticalOffset + 60f * cosValue);
            NPC.position += (targetPos - NPC.position) * 0.1f;
            NPC.velocity = (targetPos - NPC.position) * 0.05f;

            // 狂暴攻击模式
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(40))
            {
                LaunchProjectile(player, ProjectileID.DemonScythe, 18f, NPC.damage / 2);
            }
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(80))
            {
                LaunchHomingProjectile(player, ProjectileID.DeathSickle, 12f, NPC.damage / 3);
            }
            if (Main.netMode != NetmodeID.MultiplayerClient && Main.rand.NextBool(150))
            {
                LaunchCircularProjectiles(12, ProjectileID.DemonScythe, 10f, NPC.damage / 4);
            }
        }

        private void LaunchProjectile(Player target, int type, float speed, int damage)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            Vector2 velocity = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY) * speed;
            Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity, type, damage, 5f, Main.maxPlayers);
        }

        private void LaunchHomingProjectile(Player target, int type, float speed, int damage)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            Vector2 velocity = (target.Center - NPC.Center).SafeNormalize(Vector2.UnitY) * speed;
            int p = Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity, type, damage, 3f, Main.maxPlayers);
            if ((uint)p >= Main.maxProjectiles)
                return;

            Main.projectile[p].tileCollide = false;
            Main.projectile[p].hostile = true;
            Main.projectile[p].friendly = false;
        }

        private void LaunchCircularProjectiles(int count, int type, float speed, int damage)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
                return;

            for (int i = 0; i < count; i++)
            {
                Vector2 velocity = new Vector2(0, speed).RotatedBy(MathHelper.TwoPi / count * i);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, velocity, type, damage, 4f, Main.maxPlayers);
            }
        }
    }
}

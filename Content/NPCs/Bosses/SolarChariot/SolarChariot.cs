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

        public override void AI()
        {
            // 开局召唤3个小弟
            if (NPC.localAI[0] == 0f)
            {
                NPC.localAI[0] = 1f;
                for (int i = 0; i < 3; i++)
                {
                    Vector2 spawnPos = NPC.Center + new Vector2((i - 1) * 200f, -50f);
                    NPC.NewNPC(NPC.GetSource_FromAI(), (int)spawnPos.X, (int)spawnPos.Y, ModContent.NPCType<RadiantSunFrigate>());
                }
            }
            // 获取玩家目标
            Player player = Main.player[NPC.target];
            if (NPC.target < 0 || NPC.target == 255 || player.dead || !player.active)
            {
                NPC.TargetClosest();
                player = Main.player[NPC.target];
            }

            // 缓存屏幕高度
            float cachedScreenHeight = Main.screenHeight;
            float screenEdgeOffset = 55f;
            Vector2 targetPosition = new Vector2(
                player.Center.X,
                player.position.Y - cachedScreenHeight/4 * 0.7f + screenEdgeOffset);
            
            // 减速40%的移动
            float moveSpeed = 0.06f;
            float acceleration = 0.03f;
            Vector2 desiredVelocity = (targetPosition - NPC.Center) * moveSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);
            
            // 攻击音效
            if (Main.rand.NextBool(200)) { // 频率减半
                SoundEngine.PlaySound(SoundID.Item12 with { Volume = 0.8f }, NPC.Center);
            }
            
            // 移动音效(基于速度)
            if (Main.rand.NextBool(30) && NPC.velocity.Length() > 0.5f) {
                SoundEngine.PlaySound(SoundID.Item24 with { 
                    Volume = 0.5f + NPC.velocity.Length() * 0.01f,
                    Pitch = -0.2f + NPC.velocity.Length() * 0.02f 
                }, NPC.Center);
            }

            // 安全的攻击逻辑
            if (Main.rand.NextBool(200) && player.active && !player.dead) {
                Vector2 shootDirection = player.Center - NPC.Center;
                if (shootDirection != Vector2.Zero) {
                    shootDirection.Normalize();
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, 
                        shootDirection * 10f, ProjectileID.Fireball, 30, 5f, Main.myPlayer);
                }
            }
        }
    }
}
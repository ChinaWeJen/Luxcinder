using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.Audio;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot
{
    public class RadiantSunFrigateB : ModNPC
    {
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[NPC.type] = 1;
            NPCID.Sets.TrailCacheLength[NPC.type] = 5;
            NPCID.Sets.TrailingMode[NPC.type] = 0;
        }

        public override void SetDefaults()
        {
            NPC.width = 60;
            NPC.height = 60;
            NPC.damage = 30;
            NPC.defense = 15;
            NPC.lifeMax = 300;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.value = 0f;
            NPC.knockBackResist = 0f;
            NPC.aiStyle = -1;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
        }

        public override void AI()
        {
            // 基础移动逻辑（与A相同）
            NPC.TargetClosest(true);
            Player player = Main.player[NPC.target];
            Vector2 targetPos = player.Center - new Vector2(0, 200f);
            Vector2 moveDir = targetPos - NPC.Center;
            if (moveDir.Length() > 10f)
            {
                moveDir.Normalize();
                NPC.velocity = moveDir * 5f;
            }

            // 扇形弹幕攻击
            if (Main.rand.NextBool(120))
            {
                SoundEngine.PlaySound(SoundID.Item12, NPC.Center);
                for (int i = 0; i < 8; i++)
                {
                    Vector2 shootDir = new Vector2(0, 8f).RotatedBy(MathHelper.ToRadians(i * 45));
                    Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, shootDir, 
                        ProjectileID.GoldenShowerFriendly, 25, 3f, Main.myPlayer, 0, 0);
                }
            }

            // 金色粒子效果
            if (Main.rand.NextBool(10))
            {
                Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 100, default, 2f);
            }
        }
    }
}
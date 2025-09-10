using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Microsoft.Xna.Framework;
using Terraria.Audio;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot
{
    public class RadiantSunFrigateC : ModNPC
    {
        private float rotationAngle = 0f;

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
            NPC.damage = 35;
            NPC.defense = 20;
            NPC.lifeMax = 350;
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
                NPC.velocity = moveDir * 6f;
            }

            // 螺旋弹幕攻击
            if (Main.rand.NextBool(100))
            {
                SoundEngine.PlaySound(SoundID.Item8, NPC.Center);
                Vector2 shootDir = new Vector2(0, 10f).RotatedBy(rotationAngle);
                Projectile.NewProjectile(NPC.GetSource_FromAI(), NPC.Center, shootDir, 
                    ProjectileID.GoldenShowerHostile, 30, 4f, Main.myPlayer, 0, 0);
                rotationAngle += MathHelper.ToRadians(20);
            }

            // 金色粒子效果
            if (Main.rand.NextBool(8))
            {
                Dust.NewDust(NPC.position, NPC.width, NPC.height, DustID.GoldFlame, 0f, 0f, 150, default, 2.5f);
            }
        }
    }
}
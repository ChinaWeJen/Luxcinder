using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot
{
    public class RadiantSunFrigateA : ModNPC
    {
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[Type] = 1;
        }

        public override void SetDefaults()
        {
            NPC.width = 80;
            NPC.height = 60;
            NPC.lifeMax = 1000;
            NPC.defense = 20;
            NPC.damage = 40;
            NPC.HitSound = SoundID.NPCHit4;
            NPC.DeathSound = SoundID.NPCDeath14;
            NPC.noGravity = true;
            NPC.noTileCollide = true;
            NPC.knockBackResist = 0f;
        }

        public override void AI()
        {
            // 寻找主BOSS
            NPC parent = FindParent();
            if (parent == null || !parent.active) {
                NPC.active = false;
                return;
            }

            // 圆周运动参数
            float rotationRadius = 200f;
            float rotationSpeed = 0.03f;
            
            // 使用NPC.ai[0]存储当前角度
            if (NPC.ai[0] == 0f) NPC.ai[0] = Main.rand.NextFloat(0, MathHelper.TwoPi);
            NPC.ai[0] += rotationSpeed;
            
            // 计算圆周位置
            Vector2 targetPos = parent.Center + new Vector2(
                (float)Math.Cos(NPC.ai[0]) * rotationRadius,
                (float)Math.Sin(NPC.ai[0]) * rotationRadius);
            
            // 平滑移动
            float moveSpeed = 0.15f;
            float acceleration = 0.05f;
            Vector2 desiredVelocity = (targetPos - NPC.Center) * moveSpeed;
            NPC.velocity = Vector2.Lerp(NPC.velocity, desiredVelocity, acceleration);
            
            // 随机轻微偏移
            if (Main.rand.NextBool(120)) {
                NPC.velocity += new Vector2(Main.rand.NextFloat(-1f, 1f), Main.rand.NextFloat(-0.5f, 0.5f));
            }
            
            // 移动音效
            if (Main.rand.NextBool(60) && NPC.velocity.Length() > 0.5f) {
                SoundEngine.PlaySound(SoundID.Item24 with { Volume = 0.4f, Pitch = -0.1f }, NPC.Center);
            }
        }
        
        private NPC FindParent()
        {
            foreach (NPC npc in Main.npc) {
                if (npc.active && npc.type == ModContent.NPCType<SolarChariot>()) {
                    return npc;
                }
            }
            return null;
        }
    }
}
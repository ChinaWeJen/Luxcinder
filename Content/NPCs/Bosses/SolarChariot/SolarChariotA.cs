using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.SolarChariot
{
    public class SolarChariotA : ModNPC
    {
        public override void SetStaticDefaults()
        {
            Main.npcFrameCount[NPC.type] = 1; // 单帧动画
            NPCID.Sets.TrailCacheLength[NPC.type] = 5;
            NPCID.Sets.TrailingMode[NPC.type] = 0;
        }

        public override void SetDefaults()
        {
            NPC.width = 80;
            NPC.height = 80;
            NPC.damage = 50; // 无攻击力
            NPC.defense = 100;
            NPC.lifeMax = 20;
            NPC.HitSound = SoundID.NPCHit1;
            NPC.DeathSound = SoundID.NPCDeath1;
            NPC.value = 0f;
            NPC.knockBackResist = 0f;
            NPC.aiStyle = -1;
            NPC.noGravity = true; // 漂浮在空中
            NPC.noTileCollide = true;
        }

        public override void AI()
        {
            // 发光效果
            Lighting.AddLight(NPC.Center, 1f, 0.9f, 0.1f); // 金光

            // 浮动动画（上下正弦波动 + 轻微左右偏移）
            float floatSpeed = 0.05f; // 浮动速度
            float floatRange = 2f;    // 浮动幅度
            float offsetX = (float)Main.rand.Next(-10, 10) * 0.01f; // 随机左右偏移
            
            NPC.position.Y += (float)Math.Sin(Main.GameUpdateCount * floatSpeed) * floatRange;
            NPC.position.X += offsetX;
            
            // 底部金色粒子效果
            if (Main.rand.NextBool(8))
            {
                Vector2 dustPosition = new Vector2(NPC.position.X + Main.rand.Next(NPC.width), NPC.position.Y + NPC.height);
                Dust dust = Dust.NewDustPerfect(dustPosition, DustID.GoldFlame, new Vector2(0, Main.rand.Next(1, 3)), 0, default, 1.5f);
                dust.noGravity = true;
            }
            
            // 保持原有悬浮行为
            NPC.velocity *= 0.95f;
        }

        public override void HitEffect(NPC.HitInfo hit)
        {
            if (NPC.life <= 0)
            {
                // 死亡时召唤SolarChariot
                NPC.NewNPC(NPC.GetSource_Death(), (int)NPC.Center.X, (int)NPC.Center.Y, ModContent.NPCType<SolarChariot>());
            }
        }

        public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
        {
            // 绘制发光效果
            Texture2D texture = ModContent.Request<Texture2D>("Luxcinder/Content/NPCs/Bosses/SolarChariot/SolarChariotA").Value;
            Vector2 drawOrigin = new Vector2(texture.Width * 0.5f, texture.Height * 0.5f);
            Main.EntitySpriteDraw(texture, NPC.Center - screenPos, null, Color.White, NPC.rotation, drawOrigin, NPC.scale, SpriteEffects.None, 0);
            return false;
        }
    }
}
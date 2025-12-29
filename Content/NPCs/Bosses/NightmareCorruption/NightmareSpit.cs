using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    // 腐化唾沫投射物
    public class NightmareSpit : ModNPC
    {
        public override string Texture => "Terraria/Images/NPC_" + NPCID.VileSpit;

        public override void SetDefaults()
        {
            NPC.CloneDefaults(NPCID.VileSpit);
            NPC.damage = 32;
            NPC.aiStyle = -1;
        }

        public override void AI()
        {
            // 随机生成粒子
            if (Main.rand.NextBool(3))
            {
                Dust.NewDust(NPC.Center, 0, 0, DustID.CorruptGibs);
            }

            // 碰撞检测
            if (NPC.collideX || NPC.collideY)
            {
                for (int i = 0; i < 3; ++i)
                {
                    Dust.NewDust(NPC.Center, 0, 0, DustID.CorruptGibs);
                }
                NPC.active = false;
                NPC.netUpdate = true;
            }
        }
    }
}

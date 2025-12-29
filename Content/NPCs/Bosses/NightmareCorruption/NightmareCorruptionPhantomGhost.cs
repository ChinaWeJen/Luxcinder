using Microsoft.Xna.Framework;
using Terraria;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCorruption
{
    // 幻影的残影特效
    public class NightmareCorruptionPhantomGhost : NightmareCorruptionGhost
    {
        public override void SetDefaults()
        {
            base.SetDefaults();
            Projectile.alpha = 255;
            Projectile.scale = 2.0f;
        }

        public override void AI()
        {
            // 跟随关联 NPC
            Projectile.Center = Main.npc[(int)Projectile.ai[0]].Center;

            // 逐渐显现并缩小
            Projectile.alpha -= (255 - NightmareCorruptionPhantom.BaseAlpha) / Life;
            Projectile.scale -= 1.0f / Life;
        }
    }
}

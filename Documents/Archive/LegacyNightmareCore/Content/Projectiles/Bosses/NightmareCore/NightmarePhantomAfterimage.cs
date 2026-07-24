using Microsoft.Xna.Framework;
using Terraria;

using Luxcinder.Content.NPCs.Bosses.NightmareCore.LinkedEntities;

namespace Luxcinder.Content.Projectiles.Bosses.NightmareCore
{
    // 幻影的残影特效
    public class NightmarePhantomAfterimage : NightmareAfterimage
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
            Projectile.alpha -= (255 - NightmarePhantom.BaseAlpha) / Life;
            Projectile.scale -= 1.0f / Life;
        }
    }
}

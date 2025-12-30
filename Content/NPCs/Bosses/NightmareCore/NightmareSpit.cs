using Microsoft.Build.Evaluation;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.NightmareCore
{
    // 腐化唾沫投射物
    public class NightmareSpit : ModProjectile
    {
        public override string Texture => "Terraria/Images/NPC_" + NPCID.VileSpit;
        private bool _isBeam => ((int)Projectile.ai[0]) != 0;

        public override void SetDefaults()
        {
            Projectile.aiStyle = -1;
            Projectile.width = 16;
            Projectile.height = 16;
            Projectile.friendly = false;
            Projectile.hostile = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 600;
            Projectile.ignoreWater = true;
            Projectile.tileCollide = false;
            Projectile.extraUpdates = 1;
        }

        public override void AI()
        {
            // 随机生成粒子
            int factor = _isBeam ? 14 : 3;
            if (Main.rand.NextBool(factor))
            {
                Color[] colors = [new Color(18, 118, 166), new Color(128, 0, 128)];
                Dust.NewDust(Projectile.Center, 0, 0, DustID.TintableDustLighted, newColor: colors[Main.rand.Next(colors.Length)]);
            }
        }

        public override void OnHitPlayer(Player target, Player.HurtInfo info)
        {
            if (_isBeam)
            {
                target.AddBuff(BuffID.Darkness, 180);
            }
        }
    }
}

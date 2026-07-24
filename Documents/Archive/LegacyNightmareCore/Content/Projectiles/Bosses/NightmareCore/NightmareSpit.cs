using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.NightmareCore
{
    // 腐化唾沫投射物
    public class NightmareSpit : ModProjectile
    {
        public override string Texture => "Terraria/Images/NPC_" + NPCID.VileSpit;
        private bool _isBeam => ((int)Projectile.ai[0]) != 0;
        private bool _isSnipeHoming => Projectile.ai[1] > 0f;
        private const float SnipeHomingStrength = 0.2f;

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
            if (_isSnipeHoming)
                ApplySnipeHoming();

            // 随机生成粒子
            int factor = _isBeam ? 14 : 3;
            if (Main.rand.NextBool(factor))
            {
                Color[] colors = [new Color(18, 118, 166), new Color(128, 0, 128)];
                Dust.NewDust(Projectile.Center, 0, 0, DustID.TintableDustLighted, newColor: colors[Main.rand.Next(colors.Length)]);
            }
        }

        private void ApplySnipeHoming()
        {
            Player target = Main.player[Player.FindClosest(Projectile.Center, 1, 1)];
            if (target == null || !target.active || target.dead)
                return;

            Vector2 toTarget = target.Center - Projectile.Center;
            if (toTarget.LengthSquared() < 1f)
                return;

            float speed = Projectile.velocity.Length();
            if (speed < 0.1f)
                speed = 0.1f;

            Vector2 desired = toTarget.SafeNormalize(Projectile.velocity.SafeNormalize(Vector2.UnitX)) * speed;
            float lerp = SnipeHomingStrength / (1 + Projectile.extraUpdates);
            Projectile.velocity = Vector2.Lerp(Projectile.velocity, desired, lerp);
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

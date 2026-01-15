#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.FleshSacrificedFang;

public class FleshIchorBubbleExplosion : ModProjectile
{
    private bool _initialized;

    public override string Texture => "Terraria/Images/Projectile_" + ProjectileID.None;

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = 2;
        Projectile.alpha = 255;
    }

    public override void AI()
    {
        if (!_initialized)
        {
            _initialized = true;

            float radiusPx = MathHelper.Clamp(Projectile.ai[0], 16f, 30f * 16f);
            int w = (int)MathF.Round(radiusPx * 2f);
            Vector2 c = Projectile.Center;
            Projectile.width = w;
            Projectile.height = w;
            Projectile.Center = c;

            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Item14, Projectile.Center);

            for (int i = 0; i < 22; i++)
            {
                Vector2 v = Main.rand.NextVector2CircularEdge(1f, 1f) * Main.rand.NextFloat(2.5f, 7.5f);
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.IchorTorch, v, Alpha: 150, Scale: Main.rand.NextFloat(1.1f, 1.8f));
                d.noGravity = true;
            }
        }
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo info)
    {
        int seconds = (int)MathHelper.Clamp(Projectile.ai[1], 0f, 60f);
        if (seconds > 0)
            target.AddBuff(BuffID.Ichor, seconds * 60);
    }
}


using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles
{
    public abstract class StoneDebisBarrageBase : ModProjectile
    {
        protected abstract string TexturePath { get; }
        public override string Texture => TexturePath;

        public override void SetDefaults()
        {
            Projectile.width = 12;
            Projectile.height = 22;
            Projectile.aiStyle = -1;
            Projectile.friendly = false;
            Projectile.hostile = true;
            Projectile.tileCollide = true;
            Projectile.ignoreWater = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 240;
        }

        public override void AI()
        {
            float fallMul = Projectile.ai[0];
            if (fallMul <= 0.01f)
                fallMul = 1f;

            fallMul = MathHelper.Clamp(fallMul, 0.15f, 2.0f);

            Projectile.rotation += Projectile.velocity.X * 0.05f;

            Projectile.velocity.Y += 0.35f * fallMul;
            float terminal = 18f * fallMul;
            if (Projectile.velocity.Y > terminal)
                Projectile.velocity.Y = terminal;

            if (Main.rand.NextBool(3))
            {
                Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Stone,
                    Projectile.velocity.X * 0.10f, Projectile.velocity.Y * 0.10f, 180, default, Main.rand.NextFloat(0.9f, 1.2f));
                d.noGravity = true;
            }

            if (Main.rand.NextBool(10))
            {
                Dust s = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Smoke,
                    Projectile.velocity.X * 0.05f, Projectile.velocity.Y * 0.05f, 220, default, Main.rand.NextFloat(0.8f, 1.1f));
                s.noGravity = true;
            }
        }

        public override bool OnTileCollide(Vector2 oldVelocity)
        {
            Projectile.Kill();
            return false;
        }

        public override void OnKill(int timeLeft)
        {
            if (Main.netMode != NetmodeID.Server)
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.25f, Pitch = Main.rand.NextFloat(-0.2f, 0.25f) }, Projectile.Center);

            for (int i = 0; i < 10; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(2.2f, 1.6f) + new Vector2(0f, Main.rand.NextFloat(-1.8f, 0.2f));
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.Stone, v, 160, default, Main.rand.NextFloat(0.9f, 1.2f));
                d.noGravity = true;
            }
        }
    }

    public sealed class StoneDebisBarrage1 : StoneDebisBarrageBase
    {
        protected override string TexturePath
            => "Luxcinder/Content/Projectiles/Bosses/GolemScorpionProjectiles/StoneDebisBarrage1";
    }

    public sealed class StoneDebisBarrage2 : StoneDebisBarrageBase
    {
        protected override string TexturePath
            => "Luxcinder/Content/Projectiles/Bosses/GolemScorpionProjectiles/StoneDebisBarrage2";
    }

    public sealed class StoneDebisBarrage3 : StoneDebisBarrageBase
    {
        protected override string TexturePath
            => "Luxcinder/Content/Projectiles/Bosses/GolemScorpionProjectiles/StoneDebisBarrage3";
    }
}

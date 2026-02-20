using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.GolemScorpionProjectiles
{
    public sealed class OrbitingStoneShard : ModProjectile
    {
        public override string Texture
            => "Luxcinder/Content/Projectiles/Bosses/GolemScorpionProjectiles/StoneDebisBarrage3";

        private const float OrbitRadiusMin = 46f;
        private const float OrbitRadiusMax = 82f;
        private const float OrbitAngularSpeedRadPerTick = 0.072f;

        private const float TrailDustChance = 0.25f;

        private static int GetOwnerIndex(float ai0)
            => (int)System.Math.Abs(ai0) - 1;

        private static bool IsReleased(float ai0)
            => ai0 < 0f;

        public override void SetDefaults()
        {
            Projectile.width = 14;
            Projectile.height = 14;
            Projectile.aiStyle = -1;
            Projectile.friendly = false;
            Projectile.hostile = true;
            Projectile.tileCollide = false; // 穿墙
            Projectile.ignoreWater = true;
            Projectile.penetrate = 1;
            Projectile.timeLeft = 240;
        }

        public override void AI()
        {
            int ownerIndex = GetOwnerIndex(Projectile.ai[0]);
            if (ownerIndex < 0 || ownerIndex >= Main.maxNPCs)
            {
                Projectile.Kill();
                return;
            }

            NPC owner = Main.npc[ownerIndex];
            if (!owner.active)
            {
                Projectile.Kill();
                return;
            }

            // 伏地/渐隐时：环绕弹幕要跟着 Boss 一起隐形，否则会“露馅”。
            // 同时避免“不可见但有伤害”的不人性化情况：完全隐形时禁用伤害。
            Projectile.alpha = owner.alpha;
            if (owner.alpha >= 250)
                Projectile.damage = 0;
            else if (Projectile.damage <= 0 && Projectile.originalDamage > 0)
                Projectile.damage = Projectile.originalDamage;

            if (!IsReleased(Projectile.ai[0]))
            {
                if (Projectile.localAI[0] == 0f)
                    Projectile.localAI[0] = Projectile.ai[1];

                Projectile.localAI[0] += OrbitAngularSpeedRadPerTick;
                float baseAngle = Projectile.localAI[0];

                float radius01 = (float)System.Math.Abs(System.Math.Sin(Projectile.ai[1] * 1.71f + 0.83f));
                float radius = MathHelper.Lerp(OrbitRadiusMin, OrbitRadiusMax, radius01);

                Vector2 offset = baseAngle.ToRotationVector2() * radius;
                Projectile.Center = owner.Center + offset;
                Projectile.velocity = Vector2.Zero;
                Projectile.rotation = baseAngle + MathHelper.PiOver2;

                if (Projectile.localAI[1] == 0f)
                {
                    Projectile.localAI[1] = 1f;
                    for (int i = 0; i < 12; i++)
                    {
                        Vector2 p = Projectile.Center + new Vector2(Main.rand.NextFloat(-10f, 10f), Main.rand.NextFloat(6f, 18f));
                        Vector2 v = new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), Main.rand.NextFloat(-4.8f, -1.8f));
                        Dust d = Dust.NewDustPerfect(p, DustID.Stone, v, 160, default, Main.rand.NextFloat(0.95f, 1.35f));
                        d.noGravity = true;
                    }
                }

                // 让环绕弹幕不会因 timeLeft 到 0 自杀（Boss 维护生命周期）
                if (Projectile.timeLeft < 20)
                    Projectile.timeLeft = 20;
            }
            else
            {
                Projectile.rotation += Projectile.velocity.X * 0.05f;

                if (Main.rand.NextFloat() < TrailDustChance)
                {
                    Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Stone,
                        Projectile.velocity.X * 0.12f, Projectile.velocity.Y * 0.12f, 170, default, Main.rand.NextFloat(0.9f, 1.2f));
                    d.noGravity = true;
                }
            }
        }

        public override void OnKill(int timeLeft)
        {
            for (int i = 0; i < 8; i++)
            {
                Vector2 v = Main.rand.NextVector2Circular(2.2f, 2.2f);
                Dust d = Dust.NewDustPerfect(Projectile.Center, DustID.Stone, v, 160, default, Main.rand.NextFloat(0.95f, 1.25f));
                d.noGravity = true;
            }
        }
    }
}

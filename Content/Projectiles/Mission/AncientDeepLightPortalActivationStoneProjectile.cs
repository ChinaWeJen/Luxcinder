#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

namespace Luxcinder.Content.Projectiles.Mission;

public sealed class AncientDeepLightPortalActivationStoneProjectile : ModProjectile
{
    public override string Texture => "Luxcinder/Content/Items/Mission/StrangeStone";

    public override void SetDefaults()
    {
        Projectile.width = 24;
        Projectile.height = 24;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = AncientDeepLightPortalActivationSystem.ActivationFlightTicks;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
        Projectile.alpha = 0;
    }

    public override void AI()
    {
        Point topLeft = new Point((int)Projectile.ai[0], (int)Projectile.ai[1]);
        Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);

        float t = 1f - Projectile.timeLeft / (float)AncientDeepLightPortalActivationSystem.ActivationFlightTicks;
        t = MathHelper.Clamp(t, 0f, 1f);

        Projectile.velocity = Vector2.Lerp(
            Projectile.velocity,
            new Vector2(Projectile.direction * 0.55f, -1.35f),
            0.035f);

        float damp = MathHelper.Lerp(0.975f, 0.90f, t);
        Projectile.velocity *= damp;

        Projectile.rotation += 0.08f * Projectile.direction;

        if (Main.rand.NextBool(2))
            SpawnTrailDust();

        if (Projectile.timeLeft % 18 == 0)
        {
            float r = MathHelper.Lerp(12f, 72f, t);
            SpawnDustRing(portalCenter, r, points: 24, outwardSpeed: 1.6f, smokeFirst: true);
        }

        Lighting.AddLight(Projectile.Center, 0.18f, 0.16f, 0.30f);
    }

    public override void OnKill(int timeLeft)
    {
        Point topLeft = new Point((int)Projectile.ai[0], (int)Projectile.ai[1]);
        Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);

        for (int k = 0; k < 3; k++)
        {
            float r = 26f + k * 26f;
            SpawnDustRing(portalCenter, r, points: 32, outwardSpeed: 2.35f + k * 0.25f, smokeFirst: k % 2 == 0);
        }

        if (Main.netMode != NetmodeID.Server)
        {
            ScreenShakeSystem.ShakeAt(portalCenter, strength: 14f, radius: 980f);

            SoundStyle s = SoundID.DD2_EtherianPortalOpen;
            s = s with { Volume = 0.95f, Pitch = -0.10f };
            SoundEngine.PlaySound(s, portalCenter);
        }

        AncientDeepLightPortalActivationSystem.StartAnimation(topLeft);
    }

    private void SpawnTrailDust()
    {
        Vector2 pos = Projectile.Center + Main.rand.NextVector2Circular(7f, 7f);
        Vector2 vel = -Projectile.velocity * 0.15f + Main.rand.NextVector2Circular(0.6f, 0.6f);

        bool smoke = Main.rand.NextBool(3);
        int type = smoke ? DustID.Smoke : DustID.BlueCrystalShard;
        Dust d = Dust.NewDustPerfect(pos, type, vel, AlphaForDust(), default, smoke ? 1.05f : 0.95f);
        d.noGravity = true;
        d.fadeIn = smoke ? 0.4f : 0.8f;
        d.color = smoke ? new Color(160, 160, 160) : new Color(110, 150, 255);
    }

    private int AlphaForDust()
    {
        float t = 1f - Projectile.timeLeft / (float)AncientDeepLightPortalActivationSystem.ActivationFlightTicks;
        return (int)MathHelper.Lerp(70f, 130f, t);
    }

    private static void SpawnDustRing(Vector2 center, float radius, int points, float outwardSpeed, bool smokeFirst)
    {
        points = Utils.Clamp(points, 8, 80);
        for (int i = 0; i < points; i++)
        {
            float ang = MathHelper.TwoPi * (i / (float)points);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 pos = center + dir * radius;
            Vector2 vel = dir * outwardSpeed + new Vector2(0f, -0.15f);

            int typeA = smokeFirst ? DustID.Smoke : DustID.BlueCrystalShard;
            int typeB = smokeFirst ? DustID.BlueCrystalShard : DustID.Smoke;

            Dust a = Dust.NewDustPerfect(pos, typeA, vel, 120, default, 1.05f);
            a.noGravity = true;
            a.fadeIn = 0.55f;
            a.color = typeA == DustID.Smoke ? new Color(160, 160, 160) : new Color(110, 150, 255);

            if (i % 2 == 0)
            {
                Dust b = Dust.NewDustPerfect(pos, typeB, vel * 0.85f, 140, default, 0.95f);
                b.noGravity = true;
                b.fadeIn = 0.7f;
                b.color = typeB == DustID.Smoke ? new Color(160, 160, 160) : new Color(110, 150, 255);
            }
        }
    }
}

#nullable enable
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Effects;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

namespace Luxcinder.Content.Projectiles.Mission;

public sealed class AncientDeepLightPortalActivationStoneProjectile : ModProjectile
{
    private bool _flightInitialized;
    private bool _activationSoundPlayed;
    private Vector2 _flightStart;

    public override string Texture => "Luxcinder/Content/Items/Mission/Zero/StrangeStone";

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

    public override bool ShouldUpdatePosition() => false;

    public override void AI()
    {
        Point topLeft = new Point((int)Projectile.ai[0], (int)Projectile.ai[1]);
        Vector2 apertureCenter = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);

        if (!_flightInitialized)
        {
            _flightInitialized = true;
            _flightStart = Projectile.Center;
            if (Main.netMode != NetmodeID.MultiplayerClient)
                Projectile.netUpdate = true;
        }

        float linearProgress = (AncientDeepLightPortalActivationSystem.ActivationFlightTicks - Projectile.timeLeft) /
            (float)System.Math.Max(1, AncientDeepLightPortalActivationSystem.ActivationFlightTicks - 1);
        linearProgress = MathHelper.Clamp(linearProgress, 0f, 1f);
        float progress = SmoothStep(linearProgress);

        Vector2 previousCenter = Projectile.Center;
        Vector2 controlPoint = Vector2.Lerp(_flightStart, apertureCenter, 0.5f) - Vector2.UnitY * 132f;
        Projectile.Center = QuadraticBezier(_flightStart, controlPoint, apertureCenter, progress);
        Projectile.velocity = Projectile.Center - previousCenter;

        if (Projectile.velocity.LengthSquared() > 0.001f)
            Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Projectile.scale = MathHelper.Lerp(1f, 0.88f, progress);

        if (!_activationSoundPlayed &&
            Projectile.timeLeft <= AncientDeepLightPortalActivationSystem.ActivationSoundLeadTicks)
        {
            _activationSoundPlayed = true;
            AncientDeepLightPortalSounds.PlayActivation(topLeft);
        }

        if (Main.netMode != NetmodeID.Server)
        {
            if (Main.rand.NextBool(2))
                SpawnTrailDust();

            if (Projectile.timeLeft % 18 == 0)
            {
                float radius = MathHelper.Lerp(72f, 14f, progress);
                SpawnDustRing(apertureCenter, radius, points: 24, outwardSpeed: 1.6f, smokeFirst: true);
            }

            Lighting.AddLight(Projectile.Center, 0.18f, 0.16f, 0.30f);
        }
    }

    public override void OnKill(int timeLeft)
    {
        Point topLeft = new Point((int)Projectile.ai[0], (int)Projectile.ai[1]);
        bool completedFlight = timeLeft <= 0 &&
            AncientDeepLightPortalShared.TryGetTopLeft(
                topLeft.X,
                topLeft.Y,
                AncientDeepLightPortalShared.RepairedTileType,
                out Point actualTopLeft) &&
            actualTopLeft == topLeft;
        if (!completedFlight)
        {
            AncientDeepLightPortalActivationSystem.Reset(topLeft);
            return;
        }

        Vector2 apertureCenter = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);

        if (Main.netMode != NetmodeID.Server)
        {
            for (int k = 0; k < 3; k++)
            {
                float radius = 26f + k * 26f;
                SpawnDustRing(
                    apertureCenter,
                    radius,
                    points: 32,
                    outwardSpeed: 2.35f + k * 0.25f,
                    smokeFirst: k % 2 == 0);
            }

            ScreenShakeSystem.ShakeAt(apertureCenter, strength: 14f, radius: 980f);

        }

        AncientDeepLightPortalActivationSystem.StartAnimation(topLeft);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(_flightInitialized);
        if (!_flightInitialized)
            return;

        writer.Write(_flightStart.X);
        writer.Write(_flightStart.Y);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        _flightInitialized = reader.ReadBoolean();
        if (!_flightInitialized)
            return;

        _flightStart = new Vector2(reader.ReadSingle(), reader.ReadSingle());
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

    private static Vector2 QuadraticBezier(Vector2 start, Vector2 control, Vector2 end, float progress)
    {
        float inverse = 1f - progress;
        return inverse * inverse * start + 2f * inverse * progress * control + progress * progress * end;
    }

    private static float SmoothStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * (3f - 2f * value);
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

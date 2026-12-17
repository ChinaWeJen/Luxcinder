using Luxcinder.Content.NPCs.Enemies.GoldenGuards;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles;

public sealed class GoldenLaser : ModProjectile
{
    internal const float GuardLaunchSpeed = 15.2f;
    // A 1280-pixel reference viewport keeps the range consistent for every player.
    private const float GuardFadeStart = 1920f;
    private const float GuardFadeDistance = 224f;
    private const float GuardRange = GuardFadeStart + GuardFadeDistance;
    private const float GuardCruiseSpeed = 11.5f;

    private static Asset<Texture2D> _bolts;
    private bool SentinelBolt => Projectile.ai[0] == 1f;
    private float GuardFade => MathHelper.Clamp((Projectile.ai[2] - GuardFadeStart) / GuardFadeDistance, 0f, 1f);
    private float VisibleStrength => SentinelBolt ? 1f : 1f - MathHelper.SmoothStep(0f, 1f, GuardFade);

    public override void Load()
    {
        if (!Main.dedServ)
            _bolts = ModContent.Request<Texture2D>("Luxcinder/Content/Projectiles/GoldenLaserBolts");
    }

    public override void Unload() => _bolts = null;

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 8;
        ProjectileID.Sets.TrailingMode[Type] = 0;
    }

    public override void SetDefaults()
    {
        Projectile.width = 16;
        Projectile.height = 16;
        Projectile.hostile = true;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 300;
        Projectile.ignoreWater = true;
        Projectile.tileCollide = true;
    }

    public override void AI()
    {
        if (SentinelBolt)
            Projectile.timeLeft = System.Math.Min(Projectile.timeLeft, 180);
        else
        {
            float distance = Projectile.ai[2];
            if (distance >= GuardRange)
            {
                Projectile.Kill();
                return;
            }

            float speed = distance < GuardFadeStart
                ? MathHelper.SmoothStep(GuardLaunchSpeed, GuardCruiseSpeed, MathHelper.Clamp(distance / 240f, 0f, 1f))
                : MathHelper.SmoothStep(GuardCruiseSpeed, 2f, GuardFade);
            speed = MathHelper.Min(speed, GuardRange - distance);
            Projectile.velocity = Projectile.velocity.SafeNormalize(Vector2.UnitX) * speed;
            Projectile.ai[2] = distance + speed;
        }

        Projectile.rotation = Projectile.velocity.ToRotation();
        if (!Main.dedServ)
        {
            float opacity = VisibleStrength;
            Lighting.AddLight(Projectile.Center, (SentinelBolt ? .38f : .46f) * opacity, .23f * opacity, .07f * opacity);
        }
    }

    public override bool CanHitPlayer(Player target) => SentinelBolt || VisibleStrength > .18f;

    public override bool PreDraw(ref Color lightColor)
    {
        if (_bolts is not { IsLoaded: true })
            return true;

        SpriteBatch batch = Main.spriteBatch;
        Vector2 front = Projectile.Center;
        Vector2 previous = front;
        int count = 7;
        float opacity = VisibleStrength;
        for (int i = 0; i < count; i++)
        {
            Vector2 position = Projectile.oldPos[i];
            if (position == Vector2.Zero)
                break;

            Vector2 back = position + Projectile.Size * .5f;
            float fade = (1f - i / (float)count) * opacity;
            GoldenAttackEffects.Stroke(batch, Main.screenPosition, previous, back,
                (SentinelBolt ? 7f : 5f) * fade, GoldenAttackEffects.Copper * (.58f * fade));
            if (i < 4)
                GoldenAttackEffects.Stroke(batch, Main.screenPosition, previous, back, 2f, GoldenAttackEffects.Amber * (.59f * fade));

            previous = back;
        }

        Rectangle source = new(0, SentinelBolt ? 16 : 0, 48, 16);
        batch.Draw(_bolts.Value, front - Main.screenPosition, source, Color.White * opacity,
            Projectile.rotation, new Vector2(38, 8), 1f, SpriteEffects.None, 0f);
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.dedServ || timeLeft <= 0 || !SentinelBolt && Projectile.ai[2] >= GuardRange)
            return;

        Vector2 forward = Projectile.velocity.SafeNormalize(Vector2.UnitX);
        Vector2 contact = Projectile.Center + forward * 5f;
        int count = SentinelBolt ? 9 : 6;
        for (int i = 0; i < count; i++)
        {
            float spread = MathHelper.Lerp(-1.04f, 1.04f, i / (float)(count - 1));
            Vector2 velocity = (-forward).RotatedBy(spread) * Main.rand.NextFloat(1.45f, 3.5f);
            int dustType = i % 3 == 0 ? DustID.GoldFlame : DustID.GemTopaz;
            Dust spark = Dust.NewDustPerfect(contact, dustType, velocity, 30, default, i % 3 == 0 ? 1.08f : .76f);
            spark.noGravity = true;
        }

        SoundEngine.PlaySound(SoundID.Item10 with { Volume = .19f, Pitch = SentinelBolt ? .28f : .55f }, contact);
    }
}

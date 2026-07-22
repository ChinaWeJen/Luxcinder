using Luxcinder.Content.NPCs.Bosses.GoddessDimLight;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses;

public sealed class GoddessDimLightAttack : ModProjectile
{
    private const float BladeReach = 142f;
    private const float BladeWidth = 40f;

    private int OwnerNpcIndex => (int)Projectile.ai[0];
    private float BaseAngle => Projectile.ai[1];

    public override void SetStaticDefaults()
    {
        ProjectileID.Sets.TrailCacheLength[Type] = 8;
        ProjectileID.Sets.TrailingMode[Type] = 2;
    }

    public override void SetDefaults()
    {
        Projectile.width = 12;
        Projectile.height = 12;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.penetrate = 1;
        Projectile.timeLeft = 2;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.aiStyle = -1;
    }

    public override void AI()
    {
        if (!TryGetOwner(out NPC owner))
        {
            Projectile.Kill();
            return;
        }

        if (owner.ModNPC is not GoddessDimLight goddess ||
            (!goddess.IsFrostMoonSlashWindup && !goddess.IsFrostMoonSlashDash))
        {
            Projectile.Kill();
            return;
        }

        Projectile.timeLeft = 2;
        float sweepDirection = owner.spriteDirection == 1 ? 1f : -1f;
        float swingAngle;
        if (goddess.IsFrostMoonSlashWindup)
        {
            float progress = goddess.CurrentStateTimer / GoddessDimLight.FrostMoonSlashWindupDuration;
            swingAngle = BaseAngle + MathHelper.Lerp(-2.70f, -1.10f, EaseSmooth(progress)) * sweepDirection;
        }
        else
        {
            float progress = goddess.CurrentStateTimer / GoddessDimLight.FrostMoonSlashDashDuration;
            swingAngle = BaseAngle + MathHelper.Lerp(-1.10f, 0.75f, EaseOutCubic(progress)) * sweepDirection;
        }

        Projectile.Center = owner.Center + swingAngle.ToRotationVector2() * BladeReach;
        Projectile.rotation = swingAngle;
        Projectile.velocity = Vector2.Zero;

        if (Main.netMode == NetmodeID.Server || !Main.rand.NextBool(2))
            return;

        Vector2 frostVelocity = swingAngle.ToRotationVector2().RotatedByRandom(0.42f) * Main.rand.NextFloat(1.5f, 4f);
        Dust dust = Dust.NewDustPerfect(Projectile.Center, DustID.IceTorch, frostVelocity, 90, new Color(135, 215, 255), Main.rand.NextFloat(0.95f, 1.45f));
        dust.noGravity = true;
    }

    public override bool? CanDamage()
    {
        if (!TryGetOwner(out NPC owner) || owner.ModNPC is not GoddessDimLight goddess)
            return false;

        return goddess.IsFrostMoonSlashDash && goddess.CurrentStateTimer >= 2f;
    }

    public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
    {
        if (!TryGetOwner(out NPC owner))
            return false;

        float collisionPoint = 0f;
        return Collision.CheckAABBvLineCollision(
            targetHitbox.TopLeft(),
            targetHitbox.Size(),
            owner.Center,
            Projectile.Center,
            BladeWidth,
            ref collisionPoint);
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Vector2 origin = texture.Size() * 0.5f;

        if (TryGetOwner(out NPC owner))
        {
            for (int i = 1; i <= 14; i++)
            {
                float along = i / 14f;
                Vector2 position = Vector2.Lerp(owner.Center, Projectile.Center, along) - Main.screenPosition;
                float pulse = 0.85f + 0.15f * (float)System.Math.Sin(Main.GlobalTimeWrappedHourly * 18f + i * 0.8f);
                Color bladeColor = Color.Lerp(new Color(92, 193, 255, 0), new Color(232, 251, 255, 0), along);
                Main.EntitySpriteDraw(texture, position, null, bladeColor * pulse, Projectile.rotation, origin, 0.70f + along * 1.05f, SpriteEffects.None);
            }
        }

        for (int i = Projectile.oldPos.Length - 1; i >= 0; i--)
        {
            if (Projectile.oldPos[i] == Vector2.Zero)
                continue;

            float progress = 1f - i / (float)Projectile.oldPos.Length;
            Color trailColor = new Color(92, 193, 255, 0) * (progress * progress * 0.38f);
            Vector2 position = Projectile.oldPos[i] + Projectile.Size * 0.5f - Main.screenPosition;
            Main.EntitySpriteDraw(texture, position, null, trailColor, Projectile.oldRot[i], origin, 1.42f * progress, SpriteEffects.None);
        }

        Main.EntitySpriteDraw(
            texture,
            Projectile.Center - Main.screenPosition,
            null,
            new Color(210, 246, 255, 0),
            Projectile.rotation,
            origin,
            1.52f,
            SpriteEffects.None);
        return false;
    }

    private bool TryGetOwner(out NPC owner)
    {
        owner = null;
        if (OwnerNpcIndex < 0 || OwnerNpcIndex >= Main.maxNPCs)
            return false;

        owner = Main.npc[OwnerNpcIndex];
        return owner.active && owner.type == ModContent.NPCType<GoddessDimLight>();
    }

    private static float EaseOutCubic(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return 1f - (float)System.Math.Pow(1f - value, 3f);
    }

    private static float EaseSmooth(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * (3f - 2f * value);
    }
}

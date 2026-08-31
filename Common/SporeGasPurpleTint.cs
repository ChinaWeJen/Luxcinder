using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Common;

public class SporeGasPurpleTint : GlobalProjectile
{
    public bool IsPurple;

    public override bool InstancePerEntity => true;

    public override bool AppliesToEntity(Projectile entity, bool lateInstantiation) => entity.type == ProjectileID.SporeGas || entity.type == ProjectileID.SporeGas2 || entity.type == ProjectileID.SporeGas3;

    public override bool PreAI(Projectile projectile)
    {
        if (!IsPurple)
            return true;
        if (projectile.velocity.LengthSquared() < 0.04f)
            return true;
        float target = Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities.NucleusDazedGrasp.SporeShootSpeedHook * Math.Sign(projectile.velocity.X == 0f ? 1f : projectile.velocity.X);
        projectile.velocity.X = MathHelper.Lerp(projectile.velocity.X, target, 0.18f);
        projectile.velocity.Y = MathHelper.Lerp(projectile.velocity.Y, 0.12f, 0.06f);
        return true;
    }

    public override bool PreDraw(Projectile projectile, ref Color lightColor)
    {
        if (!IsPurple)
            return true;

        Texture2D tex = Terraria.GameContent.TextureAssets.Projectile[projectile.type].Value;
        Vector2 pos = projectile.Center - Main.screenPosition;
        Rectangle frame = tex.Frame();
        Vector2 origin = frame.Size() * 0.5f;
        Color halo = new Color(170, 90, 255, 0) * projectile.Opacity * 0.38f;
        Main.EntitySpriteDraw(tex, pos, frame, halo, projectile.rotation, origin, projectile.scale * 1.32f, SpriteEffects.None, 0);
        Color purple = new Color(150, 60, 255) * projectile.Opacity;
        Main.EntitySpriteDraw(tex, pos, frame, purple, projectile.rotation, origin, projectile.scale, SpriteEffects.None, 0);
        return false;
    }
}

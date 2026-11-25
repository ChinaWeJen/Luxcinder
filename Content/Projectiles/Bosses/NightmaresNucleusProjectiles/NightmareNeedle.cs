using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

/// <summary>被扫射到的花反击：细针形弹幕（直线飞行，可穿物块）。</summary>
public sealed class NightmareNeedle : ModProjectile
{
    public override string Texture => "Luxcinder/Assets/Textures/Particles/Particle_SharpTearClean";

    /// <summary>自绘残影：记录最近几帧中心，画成逐级变淡的幽灵针。</summary>
    private const int AfterimageCount = 7;

    private readonly Vector2[] _afterimages = new Vector2[AfterimageCount];
    private int _afterimageIndex;
    private int _afterimageFilled;

    public override void SetDefaults()
    {
        Projectile.width = 10;
        Projectile.height = 10;
        Projectile.hostile = true;
        Projectile.friendly = false;
        Projectile.tileCollide = false;   // 米字弹幕贯穿物块
        Projectile.penetrate = 1;
        Projectile.timeLeft = 180;
        Projectile.ignoreWater = true;
        Projectile.aiStyle = -1;
    }

    public override void AI()
    {
        Projectile.rotation = Projectile.velocity.ToRotation() + MathHelper.PiOver2;
        Lighting.AddLight(Projectile.Center, 0.30f, 0.05f, 0.42f);

        _afterimages[_afterimageIndex] = Projectile.Center;
        _afterimageIndex = (_afterimageIndex + 1) % AfterimageCount;
        if (_afterimageFilled < AfterimageCount)
            _afterimageFilled++;

        if (Main.rand.NextBool(3))
        {
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center,
                DustID.PurpleTorch,
                -Projectile.velocity * 0.12f + Main.rand.NextVector2Circular(0.6f, 0.6f),
                120,
                default,
                0.9f);
            dust.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        Texture2D texture = TextureAssets.Projectile[Type].Value;
        Vector2 origin = texture.Size() * 0.5f;

        for (int age = _afterimageFilled - 1; age >= 0; age--)
        {
            int idx = (_afterimageIndex - 1 - age + AfterimageCount * 2) % AfterimageCount;
            Vector2 pos = _afterimages[idx] - Main.screenPosition;
            float t = 1f - age / (float)AfterimageCount;
            float alpha = 0.30f * t * t;
            if (alpha <= 0.003f)
                continue;

            Main.EntitySpriteDraw(
                texture,
                pos,
                null,
                new Color(186, 96, 255) * alpha,
                Projectile.rotation,
                origin,
                Projectile.scale * MathHelper.Lerp(0.72f, 0.95f, t),
                SpriteEffects.None,
                0);
        }

        Main.EntitySpriteDraw(
            texture,
            Projectile.Center - Main.screenPosition,
            null,
            lightColor,
            Projectile.rotation,
            origin,
            Projectile.scale,
            SpriteEffects.None,
            0);
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        for (int i = 0; i < 6; i++)
        {
            Dust dust = Dust.NewDustPerfect(
                Projectile.Center,
                DustID.PurpleTorch,
                Main.rand.NextVector2Circular(2.4f, 2.4f),
                100,
                default,
                1.1f);
            dust.noGravity = true;
        }
    }
}

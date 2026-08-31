using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles;

public class PoisonFogCloud : ModProjectile
{
    public override string Texture => "Terraria/Images/Projectile_0";

    private const int LifeTime = 480;
    private const float FallSpeed = 3.5f;
    private const float SpreadSpeed = 1.2f;
    private const int DotInterval = 20;
    private const float FallDistanceTiles = 50f;
    private const float SpreadDistanceTiles = 6f;
    private ref float State => ref Projectile.ai[0];
    private ref float Timer => ref Projectile.ai[1];
    private ref float Direction => ref Projectile.ai[2];
    private float _spawnY;
    private float _groundX;

    public override void SetStaticDefaults()
    {
        Main.projFrames[Type] = 1;
    }

    public override void SetDefaults()
    {
        Projectile.width = 60;
        Projectile.height = 24;
        Projectile.hostile = false;
        Projectile.friendly = false;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.penetrate = -1;
        Projectile.timeLeft = LifeTime;
        Projectile.alpha = 255;
        Projectile.hide = true;
    }

    public override void AI()
    {
        if (Timer == 0f)
            _spawnY = Projectile.Center.Y;

        Timer++;

        if (State == 0f)
        {
            Projectile.velocity.Y = FallSpeed;
            Projectile.velocity.X = Direction * SpreadSpeed * 0.1f;

            if (TryFindGroundLimited(out float groundY))
            {
                if (Projectile.Center.Y + Projectile.height / 2f >= groundY - 4f)
                {
                    State = 1f;
                    _groundX = Projectile.Center.X;
                    Projectile.Center = new Vector2(Projectile.Center.X, groundY - Projectile.height / 2f);
                    Projectile.velocity.Y = 0f;
                    Projectile.velocity.X = Direction * SpreadSpeed + Main.rand.NextFloat(-0.4f, 0.4f);
                }
            }

            if (State == 0f && Projectile.Center.Y - _spawnY > FallDistanceTiles * 16f)
            {
                if (TryFindGroundLimited(out float gY))
                {
                    State = 1f;
                    _groundX = Projectile.Center.X;
                    Projectile.Center = new Vector2(Projectile.Center.X, gY - Projectile.height / 2f);
                }
                else
                {
                    State = 1f;
                    _groundX = Projectile.Center.X;
                }
                Projectile.velocity.Y = 0f;
                Projectile.velocity.X = Direction * SpreadSpeed;
            }
        }
        else
        {
            float maxSpread = SpreadDistanceTiles * 16f;
            if (Math.Abs(Projectile.Center.X - _groundX) > maxSpread)
            {
                Projectile.velocity.X *= -0.4f;
                Direction *= -1f;
            }

            float wobble = MathF.Sin(Timer * 0.04f) * 0.4f;
            Projectile.velocity.X = Direction * SpreadSpeed + wobble;
            Projectile.Center = new Vector2(Projectile.Center.X + Projectile.velocity.X * 0.08f, Projectile.Center.Y);
            if (Timer % 2 == 0)
            {
                for (int i = 0; i < 4; i++)
                {
                    Dust d = Dust.NewDustDirect(Projectile.position, Projectile.width, Projectile.height, DustID.Smoke, Projectile.velocity.X * 0.08f, -0.15f, 200, default, 0.55f);
                    d.noGravity = true;
                    d.velocity *= 0.2f;
                    d.color = new Color(150, 60, 255) * Projectile.Opacity;
                    d.alpha = (int)MathHelper.Clamp(Projectile.alpha + 80, 0, 255);
                }
            }
        }

        float lifeRatio = 1f - Timer / LifeTime;
        float fade = MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(Timer / 60f, 0f, 1f)) * MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp(lifeRatio, 0f, 1f));
        Projectile.alpha = (int)MathHelper.Lerp(60, 255, 1f - fade);
        Projectile.Opacity = fade * 0.85f;
        Projectile.scale = MathHelper.Lerp(0.95f, 1.35f, MathHelper.Clamp(Timer / 60f, 0f, 1f));

        Lighting.AddLight(Projectile.Center, new Vector3(0.18f, 0.05f, 0.32f) * Projectile.Opacity * 0.6f);

        if (State == 1f)
        {
            foreach (Player p in Main.player)
            {
                if (!p.active || p.dead || p.ghost)
                    continue;
                if (Vector2.DistanceSquared(p.Center, Projectile.Center) > 48f * 48f)
                    continue;
                if (Timer % DotInterval == 0)
                {
                    int dmg = Main.masterMode ? 8 : Main.expertMode ? 6 : 4;
                    p.Hurt(Terraria.DataStructures.PlayerDeathReason.ByProjectile(p.whoAmI, Projectile.whoAmI), dmg, 0);
                    p.AddBuff(BuffID.Poisoned, 60, true);
                }
            }
        }

        Projectile.rotation = Projectile.velocity.X * 0.02f;
    }

    private bool TryFindGroundLimited(out float groundY)
    {
        Vector2 pos = Projectile.Center;
        Point tilePos = pos.ToTileCoordinates();
        int maxY = (int)(_spawnY / 16f + FallDistanceTiles);
        maxY = Math.Min(maxY, Main.maxTilesY - 10);
        for (int y = tilePos.Y; y <= maxY; y++)
        {
            if (y < 0 || y >= Main.maxTilesY) continue;
            Tile t = Main.tile[tilePos.X, y];
            if (t != null && t.HasTile && Main.tileSolid[t.TileType] && !Main.tileSolidTop[t.TileType])
            {
                groundY = y * 16f;
                return true;
            }
        }
        groundY = 0f;
        return false;
    }

    public override bool PreDraw(ref Color lightColor) => false;
}

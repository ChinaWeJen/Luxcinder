using System;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Players;
using Luxcinder.Functions.Net;
using Luxcinder.Functions.PlotSectionUI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission;

public sealed class LuxMysticScrollAscensionProjectile : ModProjectile
{
    private const int Lifetime = LuxMysticScrollCinematicSystem.CinematicDuration;
    private const int RiseTime = 238;
    private const int LargeGlowFadeStart = 356;
    private const int LargeGlowFadeTime = 150;

    private Vector2 _startPosition;
    private bool _initialized;
    private bool _ownerCinematicObserved;

    public override string Texture => "Luxcinder/Content/Items/Mission/LuxMysticScroll";

    public override void SetDefaults()
    {
        Projectile.width = 60;
        Projectile.height = 42;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = Lifetime;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
    }

    public override void AI()
    {
        if (Projectile.owner == Main.myPlayer)
        {
            if (LuxMysticScrollCinematicSystem.IsActive)
                _ownerCinematicObserved = true;
            else if (_ownerCinematicObserved)
            {
                Projectile.Kill();
                return;
            }
        }

        if (!_initialized)
        {
            _initialized = true;
            _startPosition = Projectile.Center;
        }

        float elapsed = Lifetime - Projectile.timeLeft;
        float rise = EaseSmoother(MathHelper.Clamp(elapsed / RiseTime, 0f, 1f));
        Vector2 target = _startPosition - Vector2.UnitY * 220f;
        Projectile.Center = Vector2.Lerp(_startPosition, target, rise);
        Projectile.Center += Vector2.UnitY * ((float)Math.Sin(elapsed * 0.042f) * 5f * rise);
        Projectile.velocity = Vector2.Zero;
        Projectile.rotation = (float)Math.Sin(elapsed * 0.025f) * 0.055f;

        float charge = EaseSmoother(MathHelper.Clamp((elapsed - 50f) / 212f, 0f, 1f));
        float largeGlow = 1f - EaseSmoother(MathHelper.Clamp((elapsed - LargeGlowFadeStart) / LargeGlowFadeTime, 0f, 1f));
        Lighting.AddLight(Projectile.Center, new Vector3(1f, 0.70f, 0.20f) * (0.20f + charge * (0.20f + largeGlow * 0.65f)));

        if (Main.netMode != NetmodeID.Server && largeGlow > 0.02f && charge > 0.08f && Main.rand.NextBool(3))
        {
            Vector2 dustPosition = Projectile.Center + Main.rand.NextVector2Circular(68f, 48f);
            Vector2 dustVelocity = (Projectile.Center - dustPosition).SafeNormalize(Vector2.UnitY) * Main.rand.NextFloat(0.15f, 0.65f);
            Dust dust = Dust.NewDustPerfect(dustPosition, DustID.GoldFlame, dustVelocity, 80, new Color(255, 196, 72), Main.rand.NextFloat(0.75f, 1.25f));
            dust.noGravity = true;
        }
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.owner == Main.myPlayer && LuxMysticScrollCinematicSystem.IsActive)
            return false;

        float elapsed = Lifetime - Projectile.timeLeft;
        float appearance = EaseSmoother(MathHelper.Clamp(elapsed / 32f, 0f, 1f));
        float opacity = appearance;
        float charge = EaseSmoother(MathHelper.Clamp((elapsed - 50f) / 212f, 0f, 1f));
        float largeGlow = 1f - EaseSmoother(MathHelper.Clamp((elapsed - LargeGlowFadeStart) / LargeGlowFadeTime, 0f, 1f));
        float scale = MathHelper.Lerp(1f, 1.58f, charge);
        Vector2 screenPosition = Projectile.Center - Main.screenPosition;

        Texture2D scroll = TextureAssets.Projectile[Type].Value;
        Texture2D glow = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_CrossGlow").Value;
        Texture2D ring = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_Ring").Value;
        Vector2 scrollOrigin = scroll.Size() * 0.5f;
        Vector2 glowOrigin = glow.Size() * 0.5f;
        Vector2 ringOrigin = ring.Size() * 0.5f;
        Color gold = new(255, 198, 72, 0);
        float breathe = 1f + (float)Math.Sin(elapsed * 0.061f) * 0.08f;

        Main.EntitySpriteDraw(glow, screenPosition, null, gold * (charge * opacity * 0.34f), -elapsed * 0.005f, glowOrigin, 0.62f * breathe, SpriteEffects.None);
        Main.EntitySpriteDraw(glow, screenPosition, null, gold * (charge * largeGlow * opacity * 0.62f), elapsed * 0.0033f, glowOrigin, 1.9f * breathe, SpriteEffects.None);
        Main.EntitySpriteDraw(ring, screenPosition, null, gold * (charge * largeGlow * opacity * 0.42f), elapsed * 0.0067f, ringOrigin, 1.35f + charge * 0.55f, SpriteEffects.None);
        Main.EntitySpriteDraw(scroll, screenPosition, null, Color.White * opacity, Projectile.rotation, scrollOrigin, scale, SpriteEffects.None);
        Main.EntitySpriteDraw(scroll, screenPosition, null, new Color(255, 220, 112, 0) * (charge * opacity * 0.55f), -Projectile.rotation, scrollOrigin, scale * 1.07f, SpriteEffects.None);
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.gameMenu)
            return;

        int owner = Projectile.owner;
        if (owner < 0 || owner >= Main.maxPlayers || Main.player[owner] == null || !Main.player[owner].active)
            return;

        int itemIndex = Item.NewItem(
            Projectile.GetSource_Death(),
            Projectile.getRect(),
            ModContent.ItemType<LuxMysticScroll>());
        if (itemIndex < 0 || itemIndex >= Main.maxItems)
            return;

        Item returnedScroll = Main.item[itemIndex];
        returnedScroll.velocity = new Vector2(0f, 2.8f);
        if (returnedScroll.ModItem is LuxMysticScroll scroll)
            scroll.MarkAsRead();

        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.SyncItem, number: itemIndex);
            LuxNet.SendMysticScrollReturnCompleted(Mod, owner);
        }
        else
        {
            Main.player[owner].GetModPlayer<LuxMysticScrollPlayer>().CompleteCinematicReturn();
        }
    }

    private static float EaseSmoother(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}

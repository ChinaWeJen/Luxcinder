using System;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Players;
using Luxcinder.Functions.Networking;
using Luxcinder.Functions.Features.Cinematics.MysticScroll;
using Luxcinder.Functions.Features.LockedItems;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Projectiles.Mission;

public sealed class LuxMysticScrollAscensionProjectile : ModProjectile
{
    private const int MaximumLifetime = int.MaxValue;
    private const int CinematicStartGraceTime = 120;
    internal const int RiseTime = 238;
    internal const float DroppedItemVisualMaxPixels = 64f;
    internal const float ReturnFallSpeed = 2.8f;
    private const float RiseHeight = 220f;
    private const int LargeGlowFadeStart = 356;
    private const int LargeGlowFadeTime = 150;

    private bool _ownerCinematicObserved;
    private bool _returnCompletedVisual;
    private int _cinematicStartTimer;

    private ref float ElapsedTime => ref Projectile.ai[0];
    private Vector2 StartPosition => new(Projectile.ai[1], Projectile.ai[2]);

    public override string Texture => "Luxcinder/Content/Items/Mission/Zero/LuxMysticScroll";

    public override void SetDefaults()
    {
        Projectile.width = 60;
        Projectile.height = 42;
        Projectile.friendly = false;
        Projectile.hostile = false;
        Projectile.penetrate = -1;
        Projectile.timeLeft = MaximumLifetime;
        Projectile.tileCollide = false;
        Projectile.ignoreWater = true;
        Projectile.netImportant = true;
    }

    public override void AI()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient && !HasActiveOwner())
        {
            Projectile.Kill();
            return;
        }

        if (Projectile.owner == Main.myPlayer)
        {
            if (LuxMysticScrollCinematicSystem.IsActive)
            {
                _ownerCinematicObserved = true;
                _cinematicStartTimer = 0;
            }
            else if (_ownerCinematicObserved || ++_cinematicStartTimer >= CinematicStartGraceTime)
            {
                Projectile.Kill();
                return;
            }
        }

        float elapsed = ElapsedTime++;

        if (Projectile.owner == Main.myPlayer &&
            LuxMysticScrollCinematicSystem.TryGetScrollReturnWorldPose(
                out Vector2 returnCenter,
                out float returnRotation,
                out float returnProgress))
        {
            Projectile.Center = returnCenter;
            Projectile.velocity = Vector2.Zero;
            Projectile.rotation = returnRotation;
            _returnCompletedVisual = returnProgress >= 0.995f;
            if ((Main.GameUpdateCount % 4UL) == 0UL || returnProgress >= 0.995f)
                Projectile.netUpdate = true;

            float returnLight = 1f - returnProgress;
            Lighting.AddLight(
                Projectile.Center,
                new Vector3(1f, 0.70f, 0.20f) * (0.18f + returnLight * 0.42f));
            return;
        }

        Projectile.Center = GetWorldCenter(StartPosition, elapsed);
        Projectile.velocity = Vector2.Zero;
        Projectile.rotation = GetRotation(elapsed);

        float charge = EaseSmoother(MathHelper.Clamp((elapsed - 50f) / 212f, 0f, 1f));
        float largeGlow = 1f - EaseSmoother(MathHelper.Clamp((elapsed - LargeGlowFadeStart) / LargeGlowFadeTime, 0f, 1f));
        Lighting.AddLight(Projectile.Center, new Vector3(1f, 0.70f, 0.20f) * (0.20f + charge * (0.20f + largeGlow * 0.65f)));
    }

    private bool HasActiveOwner()
    {
        int owner = Projectile.owner;
        return owner >= 0 && owner < Main.maxPlayers && Main.player[owner] != null && Main.player[owner].active;
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Projectile.owner == Main.myPlayer && LuxMysticScrollCinematicSystem.IsActive)
        {
            return false;
        }

        float elapsed = ElapsedTime;
        float appearance = EaseSmoother(MathHelper.Clamp(elapsed / 32f, 0f, 1f));
        float opacity = appearance;
        float charge = _returnCompletedVisual
            ? 0f
            : EaseSmoother(MathHelper.Clamp((elapsed - 50f) / 212f, 0f, 1f));
        float structuredGlowOpacity = 1f - EaseSmoother(MathHelper.Clamp((elapsed - LargeGlowFadeStart) / LargeGlowFadeTime, 0f, 1f));
        float scale = MathHelper.Lerp(1f, 1.58f, charge);
        Vector2 screenPosition = Projectile.Center - Main.screenPosition;

        bool showReward = Projectile.owner == Main.myPlayer && _ownerCinematicObserved;
        Texture2D displayedItem = showReward
            ? ModContent.Request<Texture2D>("Luxcinder/Content/Items/Mission/Zero/WitheredStrangePlant").Value
            : TextureAssets.Projectile[Type].Value;
        if (_returnCompletedVisual)
        {
            scale = Math.Min(
                1f,
                DroppedItemVisualMaxPixels / Math.Max(1f, Math.Max(displayedItem.Width, displayedItem.Height)));
        }
        Texture2D glow = ModContent.Request<Texture2D>("Luxcinder/Assets/Textures/Particles/Particle_CrossGlow").Value;
        Vector2 displayedItemOrigin = displayedItem.Size() * 0.5f;
        Vector2 glowOrigin = glow.Size() * 0.5f;
        Color gold = new(255, 198, 72, 0);
        float breathe = 1f + (float)Math.Sin(elapsed * 0.061f) * 0.08f;

        Main.EntitySpriteDraw(glow, screenPosition, null, gold * (charge * structuredGlowOpacity * opacity * 0.34f), -elapsed * 0.005f, glowOrigin, 0.62f * breathe, SpriteEffects.None);
        Main.EntitySpriteDraw(glow, screenPosition, null, gold * (charge * structuredGlowOpacity * opacity * 0.62f), elapsed * 0.0033f, glowOrigin, 1.9f * breathe, SpriteEffects.None);

        for (int i = 0; i < 28; i++)
        {
            float seed = i * 2.399963f;
            float orbit = 46f + (i % 7) * 9f + charge * 34f;
            float angle = seed + elapsed * (0.008f + (i % 4) * 0.002f);
            Vector2 particlePosition = screenPosition + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * orbit;
            float twinkle = 0.5f + 0.5f * (float)Math.Sin(elapsed * 0.13f + seed * 3f);
            float particleScale = 0.10f + twinkle * 0.13f;
            Main.EntitySpriteDraw(glow, particlePosition, null, gold * (charge * opacity * (0.25f + twinkle * 0.45f)), angle, glowOrigin, particleScale, SpriteEffects.None);
        }

        Main.EntitySpriteDraw(displayedItem, screenPosition, null, Color.White * opacity, Projectile.rotation, displayedItemOrigin, scale, SpriteEffects.None);
        Main.EntitySpriteDraw(displayedItem, screenPosition, null, new Color(255, 220, 112, 0) * (charge * opacity * 0.55f), -Projectile.rotation, displayedItemOrigin, scale * 1.07f, SpriteEffects.None);
        return false;
    }

    public override void OnKill(int timeLeft)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || Main.gameMenu)
            return;

        int owner = Projectile.owner;
        if (owner < 0 || owner >= Main.maxPlayers || Main.player[owner] == null || !Main.player[owner].active)
            return;

        Player ownerPlayer = Main.player[owner];
        LuxLockedItemPlayer lockedItemPlayer = ownerPlayer.GetModPlayer<LuxLockedItemPlayer>();
        if (lockedItemPlayer.TryGiveToMainInventory(
                new Item(ModContent.ItemType<WitheredStrangePlant>())))
        {
            if (Main.netMode == NetmodeID.Server)
            {
                LuxNet.SendMysticScrollReturnCompleted(Mod, owner);
            }
            else
            {
                ownerPlayer.GetModPlayer<LuxMysticScrollPlayer>().CompleteCinematicReturn();
            }

            return;
        }

        int itemIndex = Item.NewItem(
            Projectile.GetSource_Death(),
            Projectile.getRect(),
            ModContent.ItemType<WitheredStrangePlant>());
        if (itemIndex < 0 || itemIndex >= Main.maxItems)
            return;

        Item reward = Main.item[itemIndex];
        reward.velocity = new Vector2(0f, ReturnFallSpeed);

        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.SyncItem, number: itemIndex);
            LuxNet.SendMysticScrollReturnCompleted(Mod, owner);
        }
        else
        {
            ownerPlayer.GetModPlayer<LuxMysticScrollPlayer>().CompleteCinematicReturn();
        }
    }

    internal static Vector2 GetWorldCenter(Vector2 startPosition, float elapsed)
    {
        float rise = EaseSmoother(MathHelper.Clamp(elapsed / RiseTime, 0f, 1f));
        Vector2 target = startPosition - Vector2.UnitY * RiseHeight;
        Vector2 center = Vector2.Lerp(startPosition, target, rise);
        center.Y += (float)Math.Sin(elapsed * 0.042f) * 5f * rise;
        return center;
    }

    internal static float GetRotation(float elapsed)
        => (float)Math.Sin(elapsed * 0.025f) * 0.055f;

    private static float EaseSmoother(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}

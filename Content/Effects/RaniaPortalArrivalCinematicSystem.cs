#nullable enable
using System;
using System.Collections.Generic;
using Luxcinder.Content.Projectiles.Mission;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.Effects;

public sealed class RaniaPortalArrivalCinematicSystem : ModSystem
{
    private const float MaximumLetterboxScreenRatio = 0.115f;
    private const int LetterboxEdgeFeatherPixels = 10;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    internal static bool IsActiveFor(Player? player)
    {
        return player != null &&
            player.active &&
            TryFindArrivalProjectile(player, out _);
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        Player player = Main.LocalPlayer;
        if (!TryFindArrivalProjectile(player, out Projectile arrival))
            return;

        float tick = arrival.ai[2];
        float cameraBlend = GetCinematicBlend(arrival);
        Vector2 target = arrival.Center;
        if (arrival.ModProjectile is RaniaPortalArrivalProjectile cinematic && cinematic.ArrivalNpc is NPC rania)
        {
            float followBlend = SmootherStep((tick - RaniaPortalArrivalProjectile.LaunchTick) / 45f);
            target = Vector2.Lerp(target, rania.Center, followBlend);
        }
        Vector2 targetScreenPosition = target - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;
        Main.screenPosition = Vector2.Lerp(Main.screenPosition, targetScreenPosition, cameraBlend);

        float distanceFactor = 1f - MathHelper.Clamp(
            Vector2.Distance(player.Center, arrival.Center) /
            RaniaPortalArrivalProjectile.CinematicParticipationRadius,
            0f,
            1f);
        float shake = GetCinematicShake(tick) * distanceFactor;
        if (shake > 0.01f)
            Main.screenPosition += Main.rand.NextVector2Circular(shake, shake);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (!IsActiveFor(Main.LocalPlayer))
            return;

        layers.Add(new LegacyGameInterfaceLayer(
            "Luxcinder: Rania Portal Arrival Letterbox",
            DrawLetterbox,
            InterfaceScaleType.None));
    }

    private static bool DrawLetterbox()
    {
        if (!TryFindArrivalProjectile(Main.LocalPlayer, out Projectile arrival))
            return true;

        float blend = GetCinematicBlend(arrival);
        if (blend <= 0.001f)
            return true;

        Texture2D pixel = TextureAssets.MagicPixel.Value;
        int barHeight = (int)MathF.Ceiling(Main.screenHeight * MaximumLetterboxScreenRatio * blend);
        int featherHeight = Math.Max(1, (int)MathF.Ceiling(LetterboxEdgeFeatherPixels * blend));
        SpriteBatch spriteBatch = Main.spriteBatch;

        spriteBatch.Draw(pixel, new Rectangle(0, 0, Main.screenWidth, barHeight), Color.Black);
        spriteBatch.Draw(pixel, new Rectangle(0, Main.screenHeight - barHeight, Main.screenWidth, barHeight), Color.Black);
        spriteBatch.Draw(
            pixel,
            new Rectangle(0, barHeight, Main.screenWidth, featherHeight),
            Color.Black * (0.42f * blend));
        spriteBatch.Draw(
            pixel,
            new Rectangle(0, Main.screenHeight - barHeight - featherHeight, Main.screenWidth, featherHeight),
            Color.Black * (0.42f * blend));
        return true;
    }

    private static float GetCinematicBlend(Projectile arrival)
    {
        float tick = arrival.ai[2];
        int restoreStart = arrival.ModProjectile is RaniaPortalArrivalProjectile cinematic
            ? cinematic.CameraRestoreTick : RaniaPortalArrivalProjectile.CameraRestoreStartTick;
        if (tick < RaniaPortalArrivalProjectile.CameraEnterEndTick)
        {
            return SmootherStep(tick / RaniaPortalArrivalProjectile.CameraEnterEndTick);
        }

        if (tick < restoreStart)
            return 1f;

        return 1f - SmootherStep(
            (tick - restoreStart) / RaniaPortalArrivalProjectile.CameraRestoreDurationTicks);
    }

    private static float GetCinematicShake(float tick)
    {
        float openingShake = 0f;
        if (tick < RaniaPortalArrivalProjectile.OpeningShakeEndTick)
        {
            float progress = MathHelper.Clamp(
                tick / RaniaPortalArrivalProjectile.OpeningShakeEndTick,
                0f,
                1f);
            float enter = SmootherStep(MathHelper.Clamp(tick / 12f, 0f, 1f));
            float exit = 1f - SmootherStep(MathHelper.Clamp(
                (tick - (RaniaPortalArrivalProjectile.OpeningShakeEndTick - 48f)) / 48f,
                0f,
                1f));
            float pulse = 0.82f + MathF.Sin(tick * 0.31f) * 0.18f;
            openingShake = MathHelper.Lerp(11.5f, 3.2f, progress) * enter * exit * pulse;
        }

        float deepRumble = tick >= RaniaPortalArrivalProjectile.OpeningShakeEndTick &&
            tick < RaniaPortalArrivalProjectile.LaunchTick
            ? 0.38f + MathF.Sin(tick * 0.075f) * 0.16f
            : 0f;

        float launchElapsed = tick - RaniaPortalArrivalProjectile.LaunchTick;
        float launchImpact = launchElapsed >= 0f
            ? 22f * MathF.Pow(0.88f, launchElapsed)
            : 0f;
        return Math.Max(openingShake, Math.Max(deepRumble, launchImpact));
    }

    private static bool TryFindArrivalProjectile(Player? player, out Projectile projectile)
    {
        projectile = null!;
        if (player == null || !player.active)
            return false;

        int type = ModContent.ProjectileType<RaniaPortalArrivalProjectile>();
        float maximumDistanceSquared =
            RaniaPortalArrivalProjectile.CinematicParticipationRadius *
            RaniaPortalArrivalProjectile.CinematicParticipationRadius;
        float nearestDistanceSquared = maximumDistanceSquared;

        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile candidate = Main.projectile[i];
            if (candidate == null || !candidate.active || candidate.type != type)
                continue;

            float distanceSquared = Vector2.DistanceSquared(player.Center, candidate.Center);
            if (distanceSquared > nearestDistanceSquared)
                continue;

            nearestDistanceSquared = distanceSquared;
            projectile = candidate;
        }

        return projectile != null;
    }

    private static float SmootherStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}

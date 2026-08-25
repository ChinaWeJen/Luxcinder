using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

namespace Luxcinder.Content.Effects;

public sealed class NightmareAwakeningCinematicSystem : ModSystem
{
    private const float ParticipationRadius = 1100f;
    private const float ZoomFactor = 1.18f;
    private const float BlendApproachSpeed = 0.08f;

    private static float _blend;
    private static bool _zoomActive;
    private static float _baseZoom = 1f;
    private static Vector2 _lockTarget;

    public override bool IsLoadingEnabled(Mod mod) => !Main.dedServ;

    public override void OnWorldUnload()
    {
        ResetState();
    }

    public override void Unload()
    {
        ResetState();
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ || Main.gameMenu)
            return;

        NPC boss = FindAwakeningBoss();
        float targetBlend = boss != null ? 1f : 0f;
        _blend = MathHelper.Lerp(_blend, targetBlend, BlendApproachSpeed);
        if (_blend <= 0.001f)
        {
            ResetState();
            return;
        }

        if (boss != null)
            _lockTarget = boss.Center - new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f;

        ApplyZoom();
    }

    public static void ApplyScreenLock()
    {
        if (_blend <= 0f || Main.dedServ || Main.gameMenu)
            return;

        float eased = SmootherStep(_blend);
        Main.screenPosition = Vector2.Lerp(Main.screenPosition, _lockTarget, eased);
    }

    private void ApplyZoom()
    {
        if (!_zoomActive)
        {
            _zoomActive = true;
            _baseZoom = Main.GameViewMatrix.Zoom.X;
            if (_baseZoom <= 0f)
                _baseZoom = 1f;
        }

        float eased = SmootherStep(_blend);
        float zoom = MathHelper.Lerp(_baseZoom, _baseZoom * ZoomFactor, eased);
        Main.GameViewMatrix.Zoom = new Vector2(zoom, zoom);
    }

    private void ResetState()
    {
        _blend = 0f;
        _zoomActive = false;
    }

    private static NPC FindAwakeningBoss()
    {
        Player player = Main.LocalPlayer;
        if (player == null || !player.active || player.dead)
            return null;

        NPC nearest = null;
        float nearestDistanceSquared = ParticipationRadius * ParticipationRadius;
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is not NightmaresNucleus nucleus || !nucleus.IsAwakeningCinematicActive)
                continue;

            float distanceSquared = Vector2.DistanceSquared(player.Center, npc.Center);
            if (distanceSquared >= nearestDistanceSquared)
                continue;

            nearestDistanceSquared = distanceSquared;
            nearest = npc;
        }

        return nearest;
    }

    private static float SmootherStep(float value)
    {
        value = MathHelper.Clamp(value, 0f, 1f);
        return value * value * value * (value * (value * 6f - 15f) + 10f);
    }
}

#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

public sealed class RaniaSanctuaryHomeGlobalNPC : GlobalNPC
{
    private const float RoamRadiusTiles = 28f;
    private const float ReturnRadiusTiles = 42f;
    private const float EmergencyRadiusTiles = 110f;
    private const float ArrivalHoldPlayerRadiusTiles = 50f;
    private const int ReturnTimeoutTicks = 240;
    private const int StuckTimeoutTicks = 150;

    private int _outsideTicks;
    private int _stuckTicks;
    private Vector2 _lastCenter;

    public override bool InstancePerEntity => true;

    public override void PostAI(NPC npc)
    {
        if (npc == null || !npc.active || npc.type != ModContent.NPCType<Rania>())
            return;
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;
        if (npc.ModNPC is Rania rania && rania.IsPortalEjectionActive)
        {
            ResetMovementTracking(npc);
            return;
        }

        if (!global::Luxcinder.LuxcinderWorld.TryGetDimLightSanctuaryAnchorTile(out int anchorTileX, out int anchorTileY))
        {
            ClearVanillaHome(npc);
            ResetMovementTracking(npc);
            return;
        }

        BindHomeToSanctuary(npc, anchorTileX, anchorTileY);

        if (npc.ModNPC is Rania raniaMod && raniaMod.IsHoldingAfterArrival)
        {
            if (!IsAnyPlayerWithinRange(npc.Center, ArrivalHoldPlayerRadiusTiles * 16f))
            {
                raniaMod.EndPostArrivalHold();
                ReturnToSanctuary(npc, anchorTileX, anchorTileY);
            }
            return;
        }

        Vector2 anchorWorld = new(anchorTileX * 16f + 8f, anchorTileY * 16f);
        float distanceTiles = Vector2.Distance(npc.Bottom, anchorWorld) / 16f;
        if (distanceTiles <= RoamRadiusTiles)
        {
            ResetMovementTracking(npc);
            return;
        }

        _outsideTicks++;
        float moved = Vector2.DistanceSquared(npc.Center, _lastCenter);
        _stuckTicks = moved < 0.12f ? _stuckTicks + 1 : 0;
        _lastCenter = npc.Center;

        SteerTowardSanctuary(npc, anchorWorld, distanceTiles);
        if (_outsideTicks % 20 == 1)
            npc.netUpdate = true;

        bool emergencyReturn = distanceTiles >= EmergencyRadiusTiles;
        bool failedToReturn = distanceTiles >= ReturnRadiusTiles && _outsideTicks >= ReturnTimeoutTicks;
        bool stuckOutside = distanceTiles >= ReturnRadiusTiles && _stuckTicks >= StuckTimeoutTicks;
        if (emergencyReturn || failedToReturn || stuckOutside)
            ReturnToSanctuary(npc, anchorTileX, anchorTileY);
    }

    private static void BindHomeToSanctuary(NPC npc, int anchorTileX, int anchorTileY)
    {
        bool changed = npc.homeless || npc.homeTileX != anchorTileX || npc.homeTileY != anchorTileY;
        npc.homeless = false;
        npc.homeTileX = anchorTileX;
        npc.homeTileY = anchorTileY;
        if (changed)
            npc.netUpdate = true;
    }

    private static void ClearVanillaHome(NPC npc)
    {
        bool changed = !npc.homeless || npc.homeTileX != -1 || npc.homeTileY != -1;
        npc.homeless = true;
        npc.homeTileX = -1;
        npc.homeTileY = -1;
        if (changed)
            npc.netUpdate = true;
    }

    private static bool IsAnyPlayerWithinRange(Vector2 center, float rangePixels)
    {
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player == null || !player.active || player.dead)
                continue;

            if (Vector2.Distance(player.Center, center) < rangePixels)
                return true;
        }

        return false;
    }

    private static void SteerTowardSanctuary(NPC npc, Vector2 anchorWorld, float distanceTiles)
    {
        float dx = anchorWorld.X - npc.Center.X;
        if (Math.Abs(dx) < 4f)
            return;

        int direction = dx > 0f ? 1 : -1;
        float strength = MathHelper.Clamp((distanceTiles - RoamRadiusTiles) / 24f, 0f, 1f);
        float acceleration = MathHelper.Lerp(0.08f, 0.20f, strength);
        float maxSpeed = MathHelper.Lerp(1.15f, 2.10f, strength);
        npc.velocity.X = MathHelper.Clamp(npc.velocity.X + direction * acceleration, -maxSpeed, maxSpeed);
        npc.direction = direction;
    }

    private void ReturnToSanctuary(NPC npc, int anchorTileX, int anchorTileY)
    {
        Vector2 bottomCenter = RaniaSpawnUtil.FindReasonableSpawnPosBottomCenter(
            anchorTileX,
            anchorTileY,
            npc.width,
            npc.height);

        npc.Bottom = bottomCenter;
        npc.velocity = Vector2.Zero;
        npc.netUpdate = true;
        ResetMovementTracking(npc);
    }

    private void ResetMovementTracking(NPC npc)
    {
        _outsideTicks = 0;
        _stuckTicks = 0;
        _lastCenter = npc.Center;
    }
}

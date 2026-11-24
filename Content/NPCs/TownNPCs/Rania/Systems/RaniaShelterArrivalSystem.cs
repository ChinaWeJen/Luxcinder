#nullable enable
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Projectiles.Mission;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

internal sealed class RaniaShelterArrivalSystem : ModSystem
{
    private const int CheckIntervalTicks = 30;
    private const float RequiredPlayerDistancePixels = 50f * 16f;

    private int _cooldown;

    public override void OnWorldUnload()
    {
        _cooldown = 0;
    }

    public override void PostUpdateWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return;

        if (Main.gameMenu)
            return;

        if (!Main.dedServ && (Main.gamePaused || !Main.hasFocus))
            return;

        if (_cooldown > 0)
        {
            _cooldown--;
            return;
        }

        _cooldown = CheckIntervalTicks;

        if (!global::Luxcinder.LuxcinderWorld.IsRaniaArrivalPending)
            return;

        if (global::Luxcinder.LuxcinderWorld.raniaArrived)
            return;

        if (!global::Luxcinder.LuxcinderWorld.TryGetAncientDeepLightPortalTopLeft(out int topLeftX, out int topLeftY))
            return;

        if (!AncientDeepLightPortalShared.TryGetTopLeft(
                topLeftX,
                topLeftY,
                AncientDeepLightPortalShared.RepairedTileType,
                out Point topLeft) || topLeft.X != topLeftX || topLeft.Y != topLeftY)
            return;

        // The active cinematic owns the visible launch. This system only recovers pending arrivals.
        if (AncientDeepLightPortalActivationSystem.IsAnimating(topLeft) ||
            AncientDeepLightPortalActivationStoneProjectile.TryGet(topLeft, out _))
            return;

        int raniaType = ModContent.NPCType<Rania>();
        Vector2 apertureCenter = AncientDeepLightPortalShared.GetApertureWorldCenter(topLeft);
        if (IsRaniaPresent(raniaType))
        {
            if (RaniaArrivalService.SpawnEjectedRania(topLeft, apertureCenter))
                global::Luxcinder.LuxcinderWorld.ClearRaniaArrivalPending();
            return;
        }

        if (IsAnyPlayerWithinRange(apertureCenter, RequiredPlayerDistancePixels))
        {
            RaniaArrivalService.BeginPortalArrival(topLeft);
            return;
        }

        if (!RaniaArrivalService.SpawnEjectedRania(topLeft, apertureCenter))
            return;

        global::Luxcinder.LuxcinderWorld.ClearRaniaArrivalPending();
    }

    private static bool IsRaniaPresent(int raniaType)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc != null && npc.active && npc.type == raniaType)
                return true;
        }

        return false;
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
}

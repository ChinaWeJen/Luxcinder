#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Functions.Networking;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalActivationActions
{
    public static bool TryActivate(Player player, Point topLeft)
    {
        if (player == null || !player.active)
            return false;

        // The server is authoritative for item consumption and projectile creation.
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        if (LuxcinderWorld.ancientDeepLightPortalActivated || LuxcinderWorld.raniaArrived)
            return false;

        if (!AncientDeepLightPortalShared.TryGetTopLeft(
                topLeft.X,
                topLeft.Y,
                AncientDeepLightPortalShared.RepairedTileType,
                out Point actualTopLeft) || actualTopLeft != topLeft)
            return false;

        if (AncientDeepLightPortalShared.DistanceToBounds(topLeft, player.Center) > AncientDeepLightPortalShared.InteractionRangePixels)
            return false;

        int keyType = ModContent.ItemType<StrangeStone>();
        Item held = player.HeldItem;
        if (held == null || held.type != keyType || held.stack <= 0)
            return false;

        if (!AncientDeepLightPortalActivationSystem.TryBeginActivation(topLeft))
            return false;

        Vector2 spawnPos = player.RotatedRelativePoint(player.MountedCenter, true) + new Vector2(player.direction * 10f, -8f);
        Vector2 velocity = new Vector2(player.direction * 0.9f, -2.2f);
        int projType = ModContent.ProjectileType<AncientDeepLightPortalActivationStoneProjectile>();

        int projId = Projectile.NewProjectile(
            new EntitySource_TileInteraction(player, topLeft.X, topLeft.Y),
            spawnPos,
            velocity,
            projType,
            0,
            0f,
            player.whoAmI,
            topLeft.X,
            topLeft.Y);

        if (projId >= 0 && projId < Main.maxProjectiles)
        {
            Projectile proj = Main.projectile[projId];
            proj.direction = player.direction >= 0 ? 1 : -1;
            proj.netUpdate = true;
        }
        else
        {
            // Projectile creation is part of the activation transaction. Do not leave
            // the portal busy or consume the key if the authoritative spawn failed.
            AncientDeepLightPortalActivationSystem.Reset(topLeft);
            return false;
        }

        LuxcinderWorld.portalRepaired = true;
        LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
        LuxcinderWorld.ancientDeepLightPortalTopLeftX = topLeft.X;
        LuxcinderWorld.ancientDeepLightPortalTopLeftY = topLeft.Y;
        LuxNet.ConsumeInventorySlot(player, player.selectedItem, 1);
        LuxcinderWorld.MarkRaniaArrivalPending();

        if (Main.netMode == NetmodeID.Server)
        {
            if (projId >= 0)
                NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, projId);
        }

        return true;
    }

}

#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Projectiles.Mission;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalActivationActions
{
    public static bool TryActivate(Player player, Point topLeft)
    {
        if (player == null || !player.active)
            return false;

        // 权威：消耗物品 / 生成弹幕必须由单人或服务器执行。
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        int keyType = ModContent.ItemType<StrangeStone>();
        Item held = player.HeldItem;
        if (held == null || held.type != keyType || held.stack <= 0)
            return false;

        if (!AncientDeepLightPortalActivationSystem.TryBeginActivation(topLeft))
            return false;

        ConsumeHeldKey(player);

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

        if (Main.netMode == NetmodeID.Server)
        {
            NetMessage.SendData(MessageID.SyncPlayer, -1, -1, null, player.whoAmI);
            if (projId >= 0)
                NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, projId);
        }

        return true;
    }

    private static void ConsumeHeldKey(Player player)
    {
        Item held = player.HeldItem;
        if (held == null || held.stack <= 0)
            return;

        held.stack--;
        if (held.stack <= 0)
            held.TurnToAir();
    }
}

#nullable enable
using Luxcinder.Functions.Features.LockedItems;
using Luxcinder.Content.NPCs.Bosses.GolemScorpion;
using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Functions.Features.Missions.Runtime;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalAwakeningSequence
{
    public static bool IsActive
    {
        get
        {
            int sequenceType = ModContent.ProjectileType<AncientDeepLightPortalAwakeningProjectile>();
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile projectile = Main.projectile[i];
                if (projectile != null && projectile.active && projectile.type == sequenceType)
                    return true;
            }

            return false;
        }
    }

    public static bool TryBegin(Player player, Point topLeft)
    {
        if (player == null || !player.active || Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        if (NPC.AnyNPCs(ModContent.NPCType<GolemScorpion>()) || IsActive || !CanSummonAt(topLeft) ||
            AncientDeepLightPortalShared.DistanceToBounds(topLeft, player.Center) > AncientDeepLightPortalShared.InteractionRangePixels ||
            LuxLockedItemPlayer.HasRelicOrInventoryItem(player, ModContent.ItemType<StrangeStone>()))
            return false;

        bool firstContact = !LuxcinderWorld.ancientDeepLightPortalFirstContactSeen;
        int projectileIndex = Projectile.NewProjectile(
            player.GetSource_FromThis(),
            player.Center,
            Vector2.Zero,
            ModContent.ProjectileType<AncientDeepLightPortalAwakeningProjectile>(),
            0,
            0f,
            player.whoAmI,
            firstContact ? 1f : 0f,
            topLeft.X,
            topLeft.Y);

        if (projectileIndex < 0 || projectileIndex >= Main.maxProjectiles)
            return false;

        Projectile sequence = Main.projectile[projectileIndex];
        sequence.timeLeft = firstContact
            ? AncientDeepLightPortalAwakeningProjectile.FirstContactDurationTicks
            : AncientDeepLightPortalAwakeningProjectile.RepeatContactDurationTicks;
        sequence.netUpdate = true;

        if (firstContact)
        {
            LuxcinderWorld.ancientDeepLightPortalFirstContactSeen = true;
            ModContent.GetInstance<MissionWorldSystem>().MarkStoryStarted();
            if (Main.netMode == NetmodeID.Server)
                NetMessage.SendData(MessageID.WorldData);
        }

        return true;
    }

    internal static bool TryGetSummoningPortal(int x, int y, out Point topLeft)
        => AncientDeepLightPortalShared.TryGetTopLeft(x, y, AncientDeepLightPortalShared.BrokenTileType, out topLeft) ||
           AncientDeepLightPortalShared.TryGetTopLeft(x, y, AncientDeepLightPortalShared.RepairedTileType, out topLeft);

    public static bool CanSummonAt(Point topLeft)
    {
        if (!TryGetSummoningPortal(topLeft.X, topLeft.Y, out Point actualTopLeft) || actualTopLeft != topLeft)
            return false;

        return Main.tile[topLeft.X, topLeft.Y].TileType == AncientDeepLightPortalShared.BrokenTileType ||
            (Main.tile[topLeft.X, topLeft.Y].TileType == AncientDeepLightPortalShared.RepairedTileType &&
             !LuxcinderWorld.ancientDeepLightPortalActivated && !LuxcinderWorld.raniaArrived &&
             !LuxcinderWorld.IsRaniaArrivalPending && !AncientDeepLightPortalActivationSystem.IsAnimating(topLeft));
    }
}

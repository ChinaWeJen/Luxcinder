#nullable enable
using Luxcinder.Content.NPCs.Bosses.GolemScorpion;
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

        if (NPC.AnyNPCs(ModContent.NPCType<GolemScorpion>()) || IsActive || !IsBrokenPortalAt(topLeft))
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

    public static bool IsBrokenPortalAt(Point topLeft)
    {
        if (topLeft.X < 0 || topLeft.X >= Main.maxTilesX || topLeft.Y < 0 || topLeft.Y >= Main.maxTilesY)
            return false;

        Tile tile = Main.tile[topLeft.X, topLeft.Y];
        if (tile == null || !tile.HasTile)
            return false;

        return tile.TileType == AncientDeepLightPortalShared.BrokenTileType;
    }
}

#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Projectiles.Mission;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay;

internal static class SiayArrivalService
{
    public static bool BeginPortalArrival(Point portalTopLeft)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        int arrivalType = ModContent.ProjectileType<SiayPortalArrivalProjectile>();
        if (FindArrivalProjectile(arrivalType, portalTopLeft) != null)
            return true;

        Vector2 apertureCenter = AncientDeepLightPortalShared.GetApertureWorldCenter(portalTopLeft);
        int projectileIndex = Projectile.NewProjectile(
            new EntitySource_WorldEvent(),
            apertureCenter,
            Vector2.Zero,
            arrivalType,
            0,
            0f,
            Main.myPlayer,
            portalTopLeft.X,
            portalTopLeft.Y);
        if (projectileIndex < 0 || projectileIndex >= Main.maxProjectiles)
            return false;

        Main.projectile[projectileIndex].netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, projectileIndex);
        return true;
    }

    internal static bool SpawnEjectedSiay(Point portalTopLeft, Vector2 apertureCenter)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        if (!AncientDeepLightPortalShared.TryGetTopLeft(
                portalTopLeft.X,
                portalTopLeft.Y,
                AncientDeepLightPortalShared.RepairedTileType,
                out Point actualTopLeft) || actualTopLeft != portalTopLeft)
            return false;

        int siayType = ModContent.NPCType<Siay>();
        NPC? existing = FindActiveSiay(siayType);
        if (existing != null)
        {
            PrepareEjectedSiay(existing, apertureCenter);
            RecordArrival(existing);
            SyncNpc(existing);
            SyncWorld();
            return true;
        }

        int npcIndex = NPC.NewNPC(new EntitySource_WorldEvent(), (int)apertureCenter.X, (int)apertureCenter.Y, siayType);
        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
            return false;

        NPC siay = Main.npc[npcIndex];
        PrepareEjectedSiay(siay, apertureCenter);
        RecordArrival(siay);
        SyncNpc(siay);
        SyncWorld();
        return true;
    }

    private static void PrepareEjectedSiay(NPC siay, Vector2 apertureCenter)
    {
        siay.Center = apertureCenter + new Vector2(-8f, 2f);
        siay.life = Math.Max(1, siay.lifeMax / 2);
        if (siay.ModNPC is Siay siayModNpc)
            siayModNpc.BeginPortalEjection(Siay.PortalEjectionVelocity);
        else
            siay.velocity = Siay.PortalEjectionVelocity;
        siay.netUpdate = true;
    }

    private static Projectile? FindArrivalProjectile(int projectileType, Point portalTopLeft)
    {
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile projectile = Main.projectile[i];
            if (projectile == null || !projectile.active || projectile.type != projectileType)
                continue;
            if ((int)projectile.ai[0] == portalTopLeft.X && (int)projectile.ai[1] == portalTopLeft.Y)
                return projectile;
        }

        return null;
    }

    private static NPC? FindActiveSiay(int siayType)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc != null && npc.active && npc.type == siayType)
                return npc;
        }
        return null;
    }

    private static void RecordArrival(NPC siay)
    {
        LuxcinderWorld.ancientDeepLightPortalActivated = true;
        LuxcinderWorld.siayArrived = true;
        SiayPersistenceSystem.ExistsInWorld = true;
        SiayPersistenceSystem.LastTileX = (int)(siay.Center.X / 16f);
        SiayPersistenceSystem.LastTileY = (int)(siay.Center.Y / 16f);
    }

    private static void SyncWorld()
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.WorldData);
    }

    private static void SyncNpc(NPC npc)
    {
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npc.whoAmI);
    }
}

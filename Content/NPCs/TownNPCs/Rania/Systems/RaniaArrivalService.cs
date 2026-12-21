#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Content.Projectiles.Mission;
using Luxcinder.Content.Achievements;

namespace Luxcinder.Content.NPCs.TownNPCs.Rania;

internal static class RaniaArrivalService
{
    public static bool BeginPortalArrival(Point portalTopLeft, float initialTick = 0f)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        int arrivalType = ModContent.ProjectileType<RaniaPortalArrivalProjectile>();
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
            portalTopLeft.Y,
            Math.Max(0f, initialTick));
        if (projectileIndex < 0 || projectileIndex >= Main.maxProjectiles)
            return false;

        Main.projectile[projectileIndex].netUpdate = true;
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncProjectile, -1, -1, null, projectileIndex);
        return true;
    }

    internal static bool SpawnEjectedRania(Point portalTopLeft, Vector2 apertureCenter)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        if (!AncientDeepLightPortalShared.TryGetTopLeft(
                portalTopLeft.X,
                portalTopLeft.Y,
                AncientDeepLightPortalShared.RepairedTileType,
                out Point actualTopLeft) || actualTopLeft != portalTopLeft)
            return false;

        int raniaType = ModContent.NPCType<Rania>();
        NPC? existing = FindActiveRania(raniaType);
        if (existing != null)
        {
            PrepareEjectedRania(existing, apertureCenter);
            RecordArrival(existing);
            SyncNpc(existing);
            SyncWorld();
            return true;
        }

        int npcIndex = NPC.NewNPC(new EntitySource_WorldEvent(), (int)apertureCenter.X, (int)apertureCenter.Y, raniaType);
        if (npcIndex < 0 || npcIndex >= Main.maxNPCs)
            return false;

        NPC rania = Main.npc[npcIndex];
        PrepareEjectedRania(rania, apertureCenter);
        RecordArrival(rania);
        SyncNpc(rania);
        SyncWorld();
        return true;
    }

    private static void PrepareEjectedRania(NPC rania, Vector2 apertureCenter)
    {
        rania.Center = apertureCenter + new Vector2(-8f, 2f);
        rania.life = Math.Max(1, rania.lifeMax / 2);
        if (rania.ModNPC is Rania raniaModNpc)
            raniaModNpc.BeginPortalEjection(Rania.PortalEjectionVelocity);
        else
            rania.velocity = Rania.PortalEjectionVelocity;
        rania.netUpdate = true;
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

    private static NPC? FindActiveRania(int raniaType)
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc != null && npc.active && npc.type == raniaType)
                return npc;
        }
        return null;
    }

    private static void RecordArrival(NPC rania)
    {
        LuxcinderWorld.ancientDeepLightPortalActivated = true;
        LuxcinderWorld.raniaArrived = true;
        RaniaPersistenceSystem.ExistsInWorld = true;
        RaniaPersistenceSystem.LastTileX = (int)(rania.Center.X / 16f);
        RaniaPersistenceSystem.LastTileY = (int)(rania.Center.Y / 16f);
        LuxAchievementProgress.RaniaArrived(rania.Center);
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

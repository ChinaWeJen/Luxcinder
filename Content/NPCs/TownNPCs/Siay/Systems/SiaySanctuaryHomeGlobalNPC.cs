#nullable enable
using System;
using Luxcinder;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.TownNPCs.Siay;

public sealed class SiaySanctuaryHomeGlobalNPC : GlobalNPC
{
    private const float SoftRadiusTiles = 60f;

    public override void PostAI(NPC npc)
    {
        if (npc == null || !npc.active)
            return;

        if (Main.netMode == Terraria.ID.NetmodeID.MultiplayerClient)
            return;

        if (npc.type != ModContent.NPCType<Siay>())
            return;

        if (npc.ModNPC is Siay siay && siay.IsPortalEjectionActive)
            return;

        if (!LuxcinderWorld.TryGetDimLightSanctuaryAnchorTile(out int anchorTileX, out int anchorTileY))
            return;

        Vector2 npcTile = npc.Center / 16f;
        Vector2 anchorTile = new Vector2(anchorTileX, anchorTileY);
        float distTiles = Vector2.Distance(npcTile, anchorTile);

        if (distTiles <= SoftRadiusTiles)
            return;

        float dx = anchorTile.X - npcTile.X;
        if (Math.Abs(dx) < 0.01f)
            return;

        int desiredDir = dx > 0 ? 1 : -1;

        const float Accel = 0.10f;
        const float MaxSpeed = 1.20f;
        npc.velocity.X = MathHelper.Clamp(npc.velocity.X + desiredDir * Accel, -MaxSpeed, MaxSpeed);
    }
}

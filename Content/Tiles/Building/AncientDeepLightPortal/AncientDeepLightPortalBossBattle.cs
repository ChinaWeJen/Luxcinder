#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalBossBattle
{
    private static int BossType => ModContent.NPCType<Content.NPCs.Bosses.GolemScorpion.GolemScorpion>();

    public static bool CanStart() => !NPC.AnyNPCs(BossType);

    public static bool TrySpawnAfterAwakening(Player player, Point topLeft)
    {
        if (player == null || !player.active || Main.netMode == NetmodeID.MultiplayerClient || !CanStart())
            return false;

        Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);
        Vector2 spawnPos = RollSummonPositionAroundPlayer(player, portalCenter);
        int npcIndex = NPC.NewNPC(player.GetSource_FromThis(), (int)spawnPos.X, (int)spawnPos.Y, BossType);

        if (npcIndex >= 0 && npcIndex < Main.maxNPCs && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);

        return npcIndex >= 0;
    }

    private static Vector2 RollSummonPositionAroundPlayer(Player player, Vector2 portalCenter)
    {
        int width = 80;
        int height = 80;
        try
        {
            var sample = new NPC();
            sample.SetDefaults(BossType);
            width = Math.Max(16, sample.width);
            height = Math.Max(16, sample.height);
        }
        catch
        {
            // Keep the conservative fallback when NPC defaults are unavailable.
        }

        Vector2 anchor = player.Center;
        const float minDistance = 220f;
        const float maxDistance = 420f;
        const float maxVerticalOffset = 140f;
        const float minHorizontalOffset = 180f;

        for (int attempt = 0; attempt < 50; attempt++)
        {
            Vector2 direction = Main.rand.NextFloat(MathHelper.TwoPi).ToRotationVector2();
            direction.Y *= 0.55f;
            direction = direction.SafeNormalize(Vector2.UnitX);

            Vector2 offset = direction * Main.rand.NextFloat(minDistance, maxDistance);
            offset.Y = MathHelper.Clamp(offset.Y, -maxVerticalOffset, maxVerticalOffset);
            if (Math.Abs(offset.X) < minHorizontalOffset)
                offset.X = minHorizontalOffset * (offset.X >= 0f ? 1f : -1f);

            Vector2 position = anchor + offset;
            if (Vector2.Distance(position, anchor) < minDistance * 0.85f)
                continue;
            if (position.X < 32f || position.X > Main.maxTilesX * 16f - 32f ||
                position.Y < 32f || position.Y > Main.maxTilesY * 16f - 32f)
                continue;
            if (Vector2.Distance(position, portalCenter) > 760f)
                continue;

            Rectangle npcRect = new(
                (int)(position.X - width * 0.5f),
                (int)(position.Y - height * 0.5f),
                width,
                height);
            if (npcRect.Intersects(player.Hitbox) ||
                Collision.SolidCollision(npcRect.TopLeft(), npcRect.Width, npcRect.Height))
                continue;

            return position;
        }

        return anchor + new Vector2(player.direction >= 0 ? minDistance : -minDistance, -120f);
    }
}

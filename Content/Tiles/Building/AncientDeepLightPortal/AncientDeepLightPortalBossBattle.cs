#nullable enable
using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Chat;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalBossBattle
{
    private const string BossSummonTextKey = "Mods.Luxcinder.World.AncientDeepLightPortal.BossSummon";

    private static int BossType => ModContent.NPCType<Content.NPCs.Bosses.GolemScorpion.GolemScorpion>();

    public static bool CanStart() => !NPC.AnyNPCs(BossType);

    public static bool TrySummonFromBrokenPortal(Player player, Point topLeft)
    {
        if (player == null || !player.active)
            return false;

        // 权威：只允许单人/服务器生成 Boss
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        if (!CanStart())
            return false;

        Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);
        Vector2 spawnPos = RollSummonPositionAroundPlayer(player, portalCenter);

        int npcIndex = NPC.NewNPC(player.GetSource_FromThis(), (int)spawnPos.X, (int)spawnPos.Y, BossType);
        if (npcIndex >= 0 && npcIndex < Main.maxNPCs && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);

        return npcIndex >= 0;
    }

    public static bool TryStartAfterRepair(Player player, Point topLeft)
    {
        if (player == null || !player.active)
            return false;

        // 权威：只允许单人/服务器生成 Boss
        if (Main.netMode == NetmodeID.MultiplayerClient)
            return false;

        if (!CanStart())
            return false;

        Vector2 portalCenter = AncientDeepLightPortalShared.GetWorldCenterFromTopLeft(topLeft);
        Vector2 spawnPos = RollSummonPositionAroundPlayer(player, portalCenter);

        int npcIndex = NPC.NewNPC(player.GetSource_FromThis(), (int)spawnPos.X, (int)spawnPos.Y, BossType);
        if (npcIndex >= 0 && npcIndex < Main.maxNPCs && Main.netMode == NetmodeID.Server)
            NetMessage.SendData(MessageID.SyncNPC, -1, -1, null, npcIndex);

        bool isZh = Language.ActiveCulture.Name.StartsWith("zh");
        string msg = Language.GetTextValue(BossSummonTextKey);
        if (string.IsNullOrWhiteSpace(msg) || string.Equals(msg, BossSummonTextKey, StringComparison.Ordinal))
            msg = isZh
                ? "传送门的裂隙在修复的瞬间轰鸣作响——有什么东西被唤醒了。"
                : "As the portal is repaired, the rift roars to life—something has been awakened.";
        Color color = Color.MediumPurple;
        if (Main.netMode == NetmodeID.Server)
            ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(msg), color);
        else
            Main.NewText(msg, color);

        return true;
    }

    private static Vector2 RollSummonPositionAroundPlayer(Player player, Vector2 portalCenter)
    {
        // 诉求：Boss 出现在玩家周围，但不能直接刷在脚下（否则秒贴脸造成不公平伤害）。
        // 这里用“侧向偏移 + 最小距离 + 体积碰撞检查”的方式，保证手感稳定。

        int w = 80;
        int h = 80;
        try
        {
            var sample = new NPC();
            sample.SetDefaults(BossType);
            w = System.Math.Max(16, sample.width);
            h = System.Math.Max(16, sample.height);
        }
        catch
        {
            // fallback：用默认 80x80 做碰撞检查
        }

        Vector2 anchor = player.Center;

        const float minDist = 220f;
        const float maxDist = 420f;
        const float maxAbsY = 140f;
        const float minAbsX = 180f;

        for (int attempt = 0; attempt < 50; attempt++)
        {
            float angle = Main.rand.NextFloat(MathHelper.TwoPi);
            Vector2 dir = angle.ToRotationVector2();

            // 让出生点更偏“左右两侧”，避免出现在脚下/正上方
            dir.Y *= 0.55f;
            if (dir.LengthSquared() < 0.001f)
                dir = Vector2.UnitX;
            dir = dir.SafeNormalize(Vector2.UnitX);

            float dist = Main.rand.NextFloat(minDist, maxDist);
            Vector2 offset = dir * dist;
            offset.Y = MathHelper.Clamp(offset.Y, -maxAbsY, maxAbsY);
            if (System.Math.Abs(offset.X) < minAbsX)
                offset.X = minAbsX * (offset.X >= 0f ? 1f : -1f);

            Vector2 pos = anchor + offset;

            // 别刷在玩家身上
            if (Vector2.Distance(pos, anchor) < minDist * 0.85f)
                continue;

            // 世界边界
            if (pos.X < 32f || pos.X > Main.maxTilesX * 16f - 32f || pos.Y < 32f || pos.Y > Main.maxTilesY * 16f - 32f)
                continue;

            // 尽量别刷在完全离开遗迹太远的地方（保持“从遗迹召唤”的语义）。
            if (Vector2.Distance(pos, portalCenter) > 760f)
                continue;

            Rectangle npcRect = new Rectangle((int)(pos.X - w * 0.5f), (int)(pos.Y - h * 0.5f), w, h);
            if (npcRect.Intersects(player.Hitbox))
                continue;

            if (Collision.SolidCollision(npcRect.TopLeft(), npcRect.Width, npcRect.Height))
                continue;

            return pos;
        }

        // 实在找不到：强制刷在侧上方
        return anchor + new Vector2(player.direction >= 0 ? minDist : -minDist, -120f);
    }
}

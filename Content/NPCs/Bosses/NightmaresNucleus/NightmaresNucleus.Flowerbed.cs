using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;

namespace Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;

/// <summary>
/// 梦魇核心 V2 · 花圃联动（设计案 §1 / §9.2-13 / §9.1-1）：
/// 存活花 ≥5 时本体受伤 ×0.7；玩家全部离开建筑黑框则立即脱战。
/// </summary>
public partial class NightmaresNucleus
{
    private const int FlowerDrThreshold = 5;
    private const float FlowerDrMultiplier = 0.7f;

    private void ApplyFlowerDamageReduction(ref NPC.HitModifiers modifiers)
    {
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (npc.ModNPC is RottenLair && (int)npc.ai[1] == NPC.whoAmI
                && RottenLair.CountAliveFlowers(npc.whoAmI) >= FlowerDrThreshold)
            {
                modifiers.FinalDamage *= FlowerDrMultiplier;
                return;
            }
        }
    }

    /// <summary>
    /// 严格黑框：玩家全部跑到建筑外（哪怕还在 100 格检测圈内）就脱战。
    /// 返回 true 表示本帧已脱战，AI 应立刻返回。
    /// </summary>
    private bool EnforceArenaBounds()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || _deathSequenceStarted)
            return false;

        Rectangle bounds = NightmarePlaceCorruptionGen.BuildingBounds;
        if (bounds == Rectangle.Empty)
            return false;

        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player player = Main.player[i];
            if (player == null || !player.active || player.dead || player.ghost)
                continue;

            float tileX = player.Center.X / 16f;
            float tileY = player.Center.Y / 16f;
            // 2 格容差：贴边/半只脚在外不算脱战，避免刚召唤就消失
            const float margin = 2f;
            if (tileX >= bounds.Left - margin && tileX <= bounds.Right + margin
                && tileY >= bounds.Top - margin && tileY <= bounds.Bottom + margin)
                return false;
        }

        // 脱战：本体直接消失（不算击杀），巢穴/花会在 HasAliveBoss 失效后自行清理
        DespawnAfterPartyWipe();
        return true;
    }
}

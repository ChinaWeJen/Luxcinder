#nullable enable
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Luxcinder.Content.Items.Mission;

namespace Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;

internal static class AncientDeepLightPortalActions
{
    /// <summary>
    /// 尝试从任意一格（通常是鼠标指向的那格）修复破损传送门。
    /// <para>返回 true 表示：成功放置修复后的多格 Tile，并消耗了修复材料。</para>
    /// <para>返回 false 表示：条件不满足或放置失败（不会消耗材料）。</para>
    /// </summary>
    public static bool TryRepairFromAnyTile(Player player, int tileX, int tileY, out Point topLeft)
    {
        topLeft = default;

        if (player == null)
            return false;

        // 解析多格结构左上角，确保“清空区域 / 放置物体 / 联机同步”都以同一个锚点为准。
        int brokenType = AncientDeepLightPortalShared.BrokenTileType;
        if (!AncientDeepLightPortalShared.TryGetTopLeft(tileX, tileY, brokenType, out topLeft))
            return false;

        // 与 UI 的交互距离保持一致，避免出现“提示显示了但点不到 / 提示没显示却能修复”的割裂体验。
        if (AncientDeepLightPortalShared.DistanceToBounds(topLeft, player.Center) > AncientDeepLightPortalShared.InteractionRangePixels)
            return false;

        // 修复钥匙：必须持有 StrangeStone（不消耗）。
        if (!player.HasItem(ModContent.ItemType<StrangeStone>()))
            return false;

        // Never clear a footprint unless every tile belongs to the same ruins object.
        // This prevents a damaged or partially synced structure from deleting player blocks.
        if (!HasCompleteFootprint(topLeft, brokenType))
            return false;

        // 材料不足直接失败；缺口展示由 UI 或 RightClick 文案负责。
        if (!HasRepairMaterials(player, out _, out _))
            return false;

        // 先清空破损结构占用区域，再放置修复后的多格结构。
        ClearArea(topLeft);

        int repairedType = AncientDeepLightPortalShared.RepairedTileType;
        int placeX = topLeft.X + AncientDeepLightPortalShared.OriginX;
        int placeY = topLeft.Y + AncientDeepLightPortalShared.OriginY;

        bool placed = WorldGen.PlaceObject(placeX, placeY, repairedType);
        if (!placed)
        {
            // 回滚：至少把遗迹放回去，避免“清空结构后放置失败”导致世界被挖空。
            WorldGen.PlaceObject(placeX, placeY, brokenType);
            return false;
        }

        // 只有成功放置后才消耗材料，避免放置失败也扣材料的糟糕体验。
        TryConsumeRepairMaterials(player);
        LuxcinderWorld.portalRepaired = true;
        LuxcinderWorld.ancientDeepLightPortalActivated = false;
        PortalCollapseSystem.Reset();
        LuxcinderWorld.raniaArrived = false;
        LuxcinderWorld.ancientDeepLightPortalHasTopLeft = true;
        LuxcinderWorld.ancientDeepLightPortalTopLeftX = topLeft.X;
        LuxcinderWorld.ancientDeepLightPortalTopLeftY = topLeft.Y;
        AncientDeepLightPortalActivationSystem.Reset(topLeft);
        return true;
    }

    /// <summary>
    /// 检查修复材料是否齐全，并返回缺口数量（0 表示不缺）。
    /// <para>该函数只负责材料数量本身，不做“是否持有钥匙/是否在距离内”的判断。</para>
    /// </summary>
    public static bool HasRepairMaterials(Player player, out int missingStone, out int missingWood)
    {
        int stone = player?.CountItem(ItemID.StoneBlock) ?? 0;
        int wood = player?.CountItem(ItemID.Wood) ?? 0;

        missingStone = System.Math.Max(0, AncientDeepLightPortalShared.RequiredStone - stone);
        missingWood = System.Math.Max(0, AncientDeepLightPortalShared.RequiredWood - wood);

        return missingStone <= 0 && missingWood <= 0;
    }

    private static void TryConsumeRepairMaterials(Player player)
    {
        // 材料消耗：直接遍历背包扣 stack（不包含猪猪存钱罐/保险箱等容器）。
        ConsumeItemStack(player, ItemID.StoneBlock, AncientDeepLightPortalShared.RequiredStone);
        ConsumeItemStack(player, ItemID.Wood, AncientDeepLightPortalShared.RequiredWood);
    }

    private static void ConsumeItemStack(Player player, int itemType, int amount)
    {
        // 这个扣除逻辑假设：修复材料来自玩家背包（player.inventory）。
        int remaining = amount;
        for (int i = 0; i < player.inventory.Length && remaining > 0; i++)
        {
            Item item = player.inventory[i];
            if (item == null || item.type != itemType || item.stack <= 0)
                continue;

                int take = remaining < item.stack ? remaining : item.stack;
                item.stack -= take;
                remaining -= take;

                if (item.stack <= 0)
                    item.TurnToAir();

                if (Main.netMode == NetmodeID.Server)
                    NetMessage.SendData(MessageID.SyncEquipment, -1, -1, null, player.whoAmI, i);
            }
        }

    private static void ClearArea(Point topLeft)
    {
        // 清空区域必须与 AncientDeepLightPortalShared.Width/Height 匹配，否则会留下残块或误删周围方块。
        for (int x = topLeft.X; x < topLeft.X + AncientDeepLightPortalShared.Width; x++)
        {
            for (int y = topLeft.Y; y < topLeft.Y + AncientDeepLightPortalShared.Height; y++)
            {
                if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                    continue;

                Tile tile = Main.tile[x, y];
                if (tile != null && tile.HasTile && tile.TileType == AncientDeepLightPortalShared.BrokenTileType)
                    tile.ClearTile();
            }
        }
    }

    private static bool HasCompleteFootprint(Point topLeft, int tileType)
    {
        for (int x = topLeft.X; x < topLeft.X + AncientDeepLightPortalShared.Width; x++)
        {
            for (int y = topLeft.Y; y < topLeft.Y + AncientDeepLightPortalShared.Height; y++)
            {
                if (x < 0 || x >= Main.maxTilesX || y < 0 || y >= Main.maxTilesY)
                    return false;

                Tile tile = Main.tile[x, y];
                if (tile == null || !tile.HasTile || tile.TileType != tileType)
                    return false;
            }
        }

        return true;
    }
}

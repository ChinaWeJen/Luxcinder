using Luxcinder.Content.Items.Mission;
using Luxcinder.Content.Tiles.Building.AncientDeepLightPortal;
using Luxcinder.Functions.Features.GloomMessenger;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Items.Debug;

/// <summary>
/// 调试道具：将传送门重置到激活前状态（compositor 未启用）。
/// - 使用后重置所有 portal 相关 world flag + compositor 状态 + 动画
/// </summary>
public sealed class PortalResetDebugItem : ModItem
{
    public override string Texture => "Terraria/Images/Item_" + ItemID.Lens;

    public override void SetDefaults()
    {
        Item.width = 24;
        Item.height = 24;
        Item.maxStack = 1;
        Item.rare = ItemRarityID.Expert;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 12;
        Item.useAnimation = 12;
        Item.UseSound = SoundID.Tink;
    }

    public override bool? UseItem(Player player)
    {
        if (player == null || player.whoAmI != Main.myPlayer)
            return true;

        if (LuxcinderWorld.ancientDeepLightPortalHasTopLeft)
        {
            var topLeft = new Point(
                LuxcinderWorld.ancientDeepLightPortalTopLeftX,
                LuxcinderWorld.ancientDeepLightPortalTopLeftY);
            AncientDeepLightPortalActivationSystem.Reset(topLeft);
        }

        LuxcinderWorld.ancientDeepLightPortalActivated = false;
        LuxcinderWorld.ancientDeepLightPortalHasTopLeft = false;
        LuxcinderWorld.ancientDeepLightPortalTopLeftX = 0;
        LuxcinderWorld.ancientDeepLightPortalTopLeftY = 0;
        LuxcinderWorld.raniaArrived = false;
        LuxcinderWorld.raniaSummonDebugActivated = false;
        LuxcinderWorld.ancientDeepLightPortalFirstContactSeen = false;

        player.GetModPlayer<GloomMessengerPlayer>().DebugResetGloomMessenger();
        GiveDebugItemIfMissing(player, ModContent.ItemType<StrangeStone>());
        GiveDebugItemIfMissing(player, ModContent.ItemType<WitheredStrangePlant>());

        AncientDeepLightPortalMaskSystem.DebugForceDisableCompositor = false;
        ModContent.GetInstance<AncientDeepLightPortalMaskSystem>()?.ResetCompositorState();

        Main.NewText("[Debug] 传送门已重置到激活前状态。", Color.Cyan);
        return true;
    }

    private void GiveDebugItemIfMissing(Player player, int itemType)
    {
        if (!player.HasItem(itemType))
            player.QuickSpawnItem(player.GetSource_ItemUse(Item), itemType);
    }
}

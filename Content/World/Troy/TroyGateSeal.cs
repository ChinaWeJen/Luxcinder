#if !LUXCINDER_PRODUCTION
using Luxcinder.Common.GlobalInstance.Items;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.Troy;

public sealed class TroyGateSeal : ModItem
{
    public override void SetStaticDefaults() => Item.ResearchUnlockCount = 1;

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 36;
        Item.maxStack = 1;
        Item.consumable = false;
        Item.useStyle = ItemUseStyleID.HoldUp;
        Item.useTime = 24;
        Item.useAnimation = 24;
        Item.rare = ItemRarityID.Blue;
    }

    public override bool AltFunctionUse(Player player) => TroySubworld.CanTravel(player, returning: true);

    public override bool CanUseItem(Player player) => TroySubworld.CanTravel(player, returning: player.altFunctionUse == 2);

    public override bool? UseItem(Player player) => player.altFunctionUse == 2
        ? TroySubworld.TryTravel(player, returning: true)
        : TroySubworld.CanTravel(player, returning: false) && ModContent.GetInstance<TroyDepartureSystem>().TryStart(player);

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(LuxRecipeGroup.AnyCopperBar, 3)
            .AddTile(TileID.WorkBenches)
            .Register();
    }
}
#endif

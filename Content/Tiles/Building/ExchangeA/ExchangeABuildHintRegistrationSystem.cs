#nullable enable
using Microsoft.Xna.Framework;
using Luxcinder.Functions.Features.BuildingHints;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.ExchangeA;

public sealed class ExchangeABuildHintRegistrationSystem : ModSystem
{
    public override void PostSetupContent()
    {
        LuxBuildHintRequirement[] requirements =
        {
            new LuxBuildHintRequirement(ItemID.Wood, 20),
        };

        Register(ModContent.TileType<ExchangeA01>(), requirements);
        Register(ModContent.TileType<ExchangeA02>(), requirements);
        Register(ModContent.TileType<ExchangeA03>(), requirements);
    }

    private static void Register(int tileType, LuxBuildHintRequirement[] requirements)
    {
        LuxBuildHintRegistry.RegisterTile(tileType, new LuxBuildHintDefinition
        {
            TryGetTopLeft = (int x, int y, out Point topLeft) => ExchangeAShared.TryGetTopLeft(x, y, tileType, out topLeft),
            WidthTiles = ExchangeAShared.Width,
            HeightTiles = ExchangeAShared.Height,
            InteractionRangePixels = ExchangeAShared.InteractionRangePixels,
            IsUnlocked = static _ => true,
            Requirements = requirements,
        });
    }
}


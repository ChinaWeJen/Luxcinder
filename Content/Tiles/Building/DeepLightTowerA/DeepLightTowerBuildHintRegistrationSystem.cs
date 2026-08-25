#nullable enable
using Microsoft.Xna.Framework;
using Luxcinder.Functions.Features.BuildingHints;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.Tiles.Building.DeepLightTowerA;

public sealed class DeepLightTowerBuildHintRegistrationSystem : ModSystem
{
    public override void PostSetupContent()
    {
        Register(
            ModContent.TileType<DeepLightTowerPhase01>(),
            new[]
            {
                new LuxBuildHintRequirement(ItemID.StoneBlock, 20),
                new LuxBuildHintRequirement(ItemID.Wood, 10),
            }
        );

        Register(
            ModContent.TileType<DeepLightTowerPhase02>(),
            new[]
            {
                new LuxBuildHintRequirement(ItemID.StoneBlock, 30),
                new LuxBuildHintRequirement(ItemID.IronBar, 10, ItemID.LeadBar),
                new LuxBuildHintRequirement(ItemID.Wood, 50),
            }
        );

        Register(
            ModContent.TileType<DeepLightTowerPhase03>(),
            new[]
            {
                new LuxBuildHintRequirement(ItemID.StoneBlock, 50),
                new LuxBuildHintRequirement(ItemID.GoldBar, 10, ItemID.PlatinumBar),
            }
        );
    }

    private static void Register(int tileType, LuxBuildHintRequirement[] requirements)
    {
        LuxBuildHintRegistry.RegisterTile(tileType, new LuxBuildHintDefinition
        {
            TryGetTopLeft = (int x, int y, out Point topLeft) => DeepLightTowerShared.TryGetTopLeft(x, y, tileType, out topLeft),
            WidthTiles = DeepLightTowerShared.Width,
            HeightTiles = DeepLightTowerShared.Height,
            InteractionRangePixels = DeepLightTowerShared.InteractionRangePixels,
            IsUnlocked = static _ => true,
            Requirements = requirements,
        });
    }
}


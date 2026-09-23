using Microsoft.Xna.Framework;
using Luxcinder.Content.Tiles.Building.DimLightSanctuary;
using Luxcinder.Content.Tiles.Building.DimLightStoneTabletA;
using Luxcinder.Content.Tiles.Building.ExchangeA;
using Terraria.ModLoader;

namespace Luxcinder.Functions.Features.Blueprints;

public sealed class BlueprintRegistrationSystem : ModSystem
{
    public override void OnModLoad()
    {
        BlueprintRegistry.Register(new BlueprintDefinition
        {
            Id = BlueprintIds.DimLightSanctuary,
            TileType = ModContent.TileType<DimLightSanctuary>(),
            WidthTiles = 34,
            HeightTiles = 26,
            ThemeColor = new Color(169, 140, 255),
            TileFrameStridePixels = 18,
            AnimationFrameHeightPixels = 26 * 18,
            PreviewFrameIndex = 0,
            DisplayNameKey = "Mods.Luxcinder.Tiles.DimLightSanctuary.MapEntry",
            DescriptionKey = "Mods.Luxcinder.MissionSystem.Blueprint.Descriptions.DimLightSanctuary",
            BuildCondition = static _ => !global::Luxcinder.LuxcinderWorld.dimLightSanctuaryPlaced,
            OnBuilt = static origin => global::Luxcinder.LuxcinderWorld.NotifyDimLightSanctuaryPlacedAt(origin.X, origin.Y),
        });

        BlueprintRegistry.Register(new BlueprintDefinition
        {
            Id = BlueprintIds.DimLightStoneTablet,
            TileType = ModContent.TileType<DimLightStoneTablet>(),
            WidthTiles = 15,
            HeightTiles = 26,
            ThemeColor = new Color(85, 232, 255),
            TileFrameStridePixels = 18,
            AnimationFrameHeightPixels = 26 * 18,
            PreviewFrameIndex = 0,
            DisplayNameKey = "Mods.Luxcinder.Tiles.DimLightStoneTablet.MapEntry",
            DescriptionKey = "Mods.Luxcinder.MissionSystem.Blueprint.Descriptions.DimLightStoneTablet",
        });

        BlueprintRegistry.Register(new BlueprintDefinition
        {
            Id = BlueprintIds.ExchangeA,
            TileType = ModContent.TileType<ExchangeA01>(),
            WidthTiles = ExchangeAShared.Width,
            HeightTiles = ExchangeAShared.Height,
            ThemeColor = new Color(255, 198, 92),
            TileFrameStridePixels = ExchangeAShared.FrameStep,
            AnimationFrameHeightPixels = ExchangeAShared.Height * ExchangeAShared.FrameStep,
            PreviewFrameIndex = 0,
            DisplayNameKey = "Mods.Luxcinder.Tiles.ExchangeA01.MapEntry",
            DescriptionKey = "Mods.Luxcinder.MissionSystem.Blueprint.Descriptions.ExchangeA",
        });
    }

    public override void OnModUnload() => BlueprintRegistry.Clear();
}

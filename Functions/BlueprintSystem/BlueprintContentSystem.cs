using Luxcinder.Content.Tiles.Building.DimLightSanctuary;
using Luxcinder.Content.Tiles.Building.DimLightStoneTabletA;
using Terraria.ModLoader;

namespace Luxcinder.Functions.BlueprintSystem;

public sealed class BlueprintContentSystem : ModSystem
{
    public override void OnModLoad()
    {
        BlueprintRegistry.Register(new BlueprintDefinition
        {
            Id = BlueprintIds.DimLightSanctuary,
            TileType = ModContent.TileType<DimLightSanctuary>(),
            WidthTiles = 34,
            HeightTiles = 26,
            TileFrameStridePixels = 18,
            AnimationFrameHeightPixels = 26 * 18,
            PreviewFrameIndex = 0,
            DisplayNameKey = "Mods.Luxcinder.Tiles.DimLightSanctuary.MapEntry",
            DescriptionKey = "Mods.Luxcinder.MissionSystem.Blueprint.Descriptions.DimLightSanctuary",
        });

        BlueprintRegistry.Register(new BlueprintDefinition
        {
            Id = BlueprintIds.DimLightStoneTablet,
            TileType = ModContent.TileType<DimLightStoneTablet>(),
            WidthTiles = 15,
            HeightTiles = 26,
            TileFrameStridePixels = 18,
            AnimationFrameHeightPixels = 26 * 18,
            PreviewFrameIndex = 0,
            DisplayNameKey = "Mods.Luxcinder.Tiles.DimLightStoneTablet.MapEntry",
            DescriptionKey = "Mods.Luxcinder.MissionSystem.Blueprint.Descriptions.DimLightStoneTablet",
        });
    }

    public override void OnModUnload() => BlueprintRegistry.Clear();
}

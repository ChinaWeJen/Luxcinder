using System.IO;
using Terraria.ModLoader;

namespace Luxcinder.Content.World;

internal static class BuildingStudioIntegrations
{
    internal static void Apply(string name, Rectangle area, bool mirrored = false, Func<Point, bool> preserveBlock = null)
    {
        Mod mod = ModContent.GetInstance<Luxcinder>();
        string asset = $"Content/Buildings/{name}.luxbuilding";
        if (!WorldGen.InWorld(area.Left, area.Top, 1) || !WorldGen.InWorld(area.Right - 1, area.Bottom - 1, 1)) return;

        try
        {
            string previewDirectory = Environment.GetEnvironmentVariable("LUX_BUILDING_PREVIEW_DIR");
            if (!string.IsNullOrWhiteSpace(previewDirectory))
            {
                Directory.CreateDirectory(previewDirectory);
                BuildingBlueprint.CapturePreview(Path.Combine(previewDirectory, name + ".luxbase"), area, mirrored);
            }
            BuildingBlueprint.Apply(mod, asset, area.Location, mirrored, preserveBlock);
        }
        catch (Exception exception) when (exception is IOException or ArgumentException or KeyNotFoundException or
            InvalidDataException or FormatException or OverflowException or System.Text.Json.JsonException)
        {
            mod.Logger.Warn($"[BuildingStudio] {name}: {exception.Message}");
        }
    }
}

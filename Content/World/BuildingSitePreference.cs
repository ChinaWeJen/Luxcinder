using System.Text.Json;
using Terraria.ModLoader;

namespace Luxcinder.Content.World;

internal static class BuildingSitePreference
{
    internal static Point? Read(Mod mod, string building)
    {
        using var stream = mod.GetFileStream("Content/World/BuildingSites.json");
        using var json = JsonDocument.Parse(stream);
        if (!json.RootElement.TryGetProperty(building, out var point)) return null;
        return new Point((int)Math.Round(point[0].GetDouble() * (Main.maxTilesX - 1)),
            (int)Math.Round(point[1].GetDouble() * (Main.maxTilesY - 1)));
    }

    internal static int Distance(Point? target, int x, int y) =>
        target is Point p ? Math.Abs(p.X - x) + Math.Abs(p.Y - y) : 0;
}

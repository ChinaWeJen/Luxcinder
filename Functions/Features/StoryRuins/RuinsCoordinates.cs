using Microsoft.Xna.Framework;

namespace Luxcinder.Content.Tiles.Building.StoryRuins;

// World anchors never contain render-target padding. Only tile draw hooks add that padding.
internal static class RuinsCoordinates
{
    internal static Point PlacementOrigin(int width, int height) => new(width / 2, height - 1);
    internal static Rectangle WorldBounds(Point topLeft, int width, int height)
        => new(topLeft.X * 16, topLeft.Y * 16, width * 16, height * 16);
    internal static Vector2 GroundCenter(Point topLeft, int width, int height)
        => new((topLeft.X + width * 0.5f) * 16, (topLeft.Y + height) * 16);
    internal static Vector2 WorldToScreen(Vector2 world, Vector2 camera) => world - camera;
    internal static bool MatchesFrame(int frameX, int frameY, int x, int y, int width, int height)
        => frameX >= 0 && frameY >= 0 && frameX % (width * 18) == x * 18 && frameY % (height * 18) == y * 18;
}

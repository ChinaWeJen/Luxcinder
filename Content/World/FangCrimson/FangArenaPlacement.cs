using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.FangCrimson;

internal readonly struct FangArenaPlacement
{
    internal Point Origin { get; }
    internal bool Mirrored { get; }
    internal FangArenaPlacement(Point mouth, bool mirrored)
    {
        Mirrored = mirrored;
        int x = mirrored ? FangArenaLayout.Width - 1 - FangArenaLayout.Mouth.X : FangArenaLayout.Mouth.X;
        Origin = new Point(mouth.X - x, mouth.Y - FangArenaLayout.Mouth.Y);
    }
    internal Point World(Point p) => new(Origin.X + (Mirrored ? FangArenaLayout.Width - 1 - p.X : p.X), Origin.Y + p.Y);
    internal Rectangle World(Rectangle r) => new(Origin.X + (Mirrored ? FangArenaLayout.Width - r.Right : r.X), Origin.Y + r.Y, r.Width, r.Height);
}

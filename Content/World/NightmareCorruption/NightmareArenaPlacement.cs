using Microsoft.Xna.Framework;

namespace Luxcinder.Content.World.NightmareCorruption;

internal readonly struct NightmareArenaPlacement
{
    internal readonly Point Origin;
    internal readonly bool Mirrored;
    internal NightmareArenaPlacement(Point mouth, bool mirrored)
    {
        Mirrored = mirrored;
        int mouthX = mirrored ? NightmareArenaLayout.Width - 1 - NightmareArenaLayout.Mouth.X : NightmareArenaLayout.Mouth.X;
        Origin = new Point(mouth.X - mouthX, mouth.Y - NightmareArenaLayout.Mouth.Y);
    }
    internal Point World(Point p) => new(Origin.X + (Mirrored ? NightmareArenaLayout.Width - 1 - p.X : p.X), Origin.Y + p.Y);
    internal Point Local(Point p) => new(Mirrored ? NightmareArenaLayout.Width - 1 - (p.X - Origin.X) : p.X - Origin.X, p.Y - Origin.Y);
    internal Rectangle World(Rectangle r) => new(Origin.X + (Mirrored ? NightmareArenaLayout.Width - r.Right : r.X), Origin.Y + r.Y, r.Width, r.Height);
}
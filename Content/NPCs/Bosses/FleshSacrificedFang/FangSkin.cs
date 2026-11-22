using Microsoft.Xna.Framework;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

/// <summary>Authored 2x PNG bindings. Coordinates are measured in PNG pixels, including the baked-in 2x pixels.</summary>
internal static class FangSkin
{
    internal const string Root = "Luxcinder/Content/NPCs/Bosses/FleshSacrificedFang/";
    internal const string BodyTexture = Root + "FleshSacrificedFang_Body2x";
    internal const int SegmentCount = 3;
    internal const int BodyPartCount = 3;
    // Head is under both the abdomen and thorax, including while looking into a turn.
    internal static readonly int[] BodyDrawOrder = { 2, 0, 1 };
    internal static readonly Vector2 BodySize = new(154f, 414f);
    internal static readonly Vector2 BodyOrigin = BodySize * 0.5f;

    private static readonly FangSegmentBinding[] segments =
    {
        new("Limbs/Spider appendage segments1", new(114f, 74f), new(96f, 22f), new(12f, 62f)),
        new("Limbs/Spider appendage segments12", new(108f, 108f), new(94f, 16f), new(10f, 98f)),
        new("Limbs/Spider appendage segments3", new(56f, 94f), new(46f, 10f), new(4f, 90f)),
    };

    // Overlapping hinges reproduce the assembled body without separating at the neck or abdomen.
    private static readonly FangBodyBinding[] bodyParts =
    {
        new("Limbs/SpiderAbdomen", new(154f, 210f), new(77f, 202f), new(0f, -5f)),
        new("Limbs/SpiderThorax", new(126f, 118f), new(63f, 11f), Vector2.Zero),
        new("Limbs/SpiderHead", new(106f, 138f), new(53f, 12f), new(0f, 81f)),
    };

    internal static FangSegmentBinding Segment(int index) => segments[index];
    internal static FangBodyBinding BodyPart(int index) => bodyParts[index];
}

internal readonly struct FangBodyBinding
{
    internal readonly string Texture;
    internal readonly Vector2 Size, Origin, Attachment;
    internal FangBodyBinding(string texture, Vector2 size, Vector2 origin, Vector2 attachment)
        => (Texture, Size, Origin, Attachment) = (texture, size, origin, attachment);
}

internal readonly struct FangSegmentBinding
{
    internal readonly string Texture;
    internal readonly Vector2 Size;
    internal readonly Vector2 Origin;
    internal readonly Vector2 End;
    internal Vector2 Axis => End - Origin;
    internal float Length => Axis.Length();

    internal FangSegmentBinding(string texture, Vector2 size, Vector2 origin, Vector2 end)
        => (Texture, Size, Origin, End) = (texture, size, origin, end);

    internal Vector2 MirroredOrigin(bool right) => right ? new(Size.X - Origin.X, Origin.Y) : Origin;
    internal Vector2 MirroredAxis(bool right) => right ? new(-Axis.X, Axis.Y) : Axis;
}

using System;
using Microsoft.Xna.Framework;

namespace Luxcinder.Common.Graphics.Vfx;

internal static class VfxGeometry
{
    internal static float ShadingCost(VfxKind kind,int detailLayers) => kind switch
    {
        VfxKind.CurveBeam => 2.5f,
        VfxKind.ForkBeam => 1f + detailLayers * 1.5f,
        VfxKind.Barrier => 1.5f,
        VfxKind.Sigil => 1.4f,
        _ => 1f
    };
    internal static Rectangle Bounds(in VfxInstance item, VfxFrame frame, float resolution)
    {
        Vector2 center = Vector2.Transform(item.Position - frame.Camera, frame.View);
        float zoom = Math.Max(0.01f, frame.Zoom);
        Vector2 extent;
        if (item.Preset.Kind is VfxKind.CurveBeam or VfxKind.ForkBeam)
        {
            Matrix local = Matrix.CreateRotationZ(item.Options.Rotation) * frame.View;
            Vector2 a = Vector2.TransformNormal(item.Options.Beam.Start * item.Options.Scale, local);
            Vector2 b = Vector2.TransformNormal(item.Options.Beam.Control * item.Options.Scale, local);
            Vector2 c = Vector2.TransformNormal(item.Options.Beam.End * item.Options.Scale, local);
            Vector2 min = Vector2.Min(a, Vector2.Min(b,c)), max = Vector2.Max(a,Vector2.Max(b,c));
            float softness=item.Options.Surface.Enabled?Math.Max(1,item.Options.Surface.EdgeSoftness):1;
            float margin = (item.Options.Beam.Width * 10 * softness + item.Options.Beam.Spread * 1.4f) * zoom * item.Options.Scale + 3;
            return RectangleAt((center+min-new Vector2(margin))*resolution-new Vector2(3),
                (center+max+new Vector2(margin))*resolution+new Vector2(3));
        }
        if (item.Preset.Kind is VfxKind.Dissolve or VfxKind.Reassemble)
        {
            Matrix local = Matrix.CreateRotationZ(item.Options.Rotation) * frame.View;
            Vector2 x = Vector2.TransformNormal(new Vector2(item.Options.SpriteSize.X,0)*item.Options.Scale*0.5f,local);
            Vector2 y = Vector2.TransformNormal(new Vector2(0,item.Options.SpriteSize.Y)*item.Options.Scale*0.5f,local);
            extent = new Vector2(Math.Abs(x.X)+Math.Abs(y.X), Math.Abs(x.Y)+Math.Abs(y.Y)) + new Vector2(3);
        }
        else extent = new Vector2(item.Preset.Radius * item.Options.Scale * zoom * 1.35f + 2);
        return RectangleAt((center-extent)*resolution,(center+extent)*resolution);
    }
    private static Rectangle RectangleAt(Vector2 min, Vector2 max)
    {
        if (!VfxMath.Finite(min) || !VfxMath.Finite(max)) return Rectangle.Empty;
        int x = (int)MathF.Floor(Math.Clamp(min.X,-20_000_000,20_000_000));
        int y = (int)MathF.Floor(Math.Clamp(min.Y,-20_000_000,20_000_000));
        return new Rectangle(x,y,(int)MathF.Ceiling(Math.Clamp(max.X,-20_000_000,20_000_000))-x,
            (int)MathF.Ceiling(Math.Clamp(max.Y,-20_000_000,20_000_000))-y);
    }
}

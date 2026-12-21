using System.Collections.Generic;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Spine;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusSoundingRig : IDisposable
{
    internal const int ArtWidth = 2048;
    internal const int ArtHeight = 680;
    internal const int HeadWidth = 384;
    private const int CellSize = 16;

    private enum Joint { Body, Dorsal, DorsalTip, Ventral, VentralTip, Tail, TailUpper, TailLower }

    private readonly record struct SkinVertex(Vector2 Position, Vector2 Uv, float BodyPosition,
        Joint Base, float BaseWeight, Joint Tip, float TipWeight, float LowerTailWeight);

    private readonly Vector2[] _pivots = new Vector2[8];
    private readonly Skeleton _skeleton;
    private readonly SkinVertex[] _skin;
    private readonly VertexPositionColorTexture[] _vertices;
    private readonly short[] _indices;
    private readonly BasicEffect _effect;

    internal OlympusSoundingRig(GraphicsDevice device, Texture2D texture)
    {
        SkeletonData data = new();
        AddBone(data, Joint.Body, Vector2.Zero);
        AddBone(data, Joint.Dorsal, new Vector2(820, 122));
        AddBone(data, Joint.DorsalTip, new Vector2(982, 139), Joint.Dorsal);
        AddBone(data, Joint.Ventral, new Vector2(854, 470));
        AddBone(data, Joint.VentralTip, new Vector2(1013, 561), Joint.Ventral);
        AddBone(data, Joint.Tail, new Vector2(1632, 307));
        AddBone(data, Joint.TailUpper, new Vector2(1781, 207), Joint.Tail);
        AddBone(data, Joint.TailLower, new Vector2(1824, 348), Joint.Tail);
        _skeleton = new Skeleton(data);

        List<SkinVertex> skin = new();
        List<short> indices = new();
        // Bounds use original art coordinates; the atlas holds the fin crops below the body.
        AddPatch(new Rectangle(HeadWidth, 0, ArtWidth - HeadWidth, ArtHeight), new Point(HeadWidth, 0), Joint.Body);
        AddPatch(new Rectangle(672, 32, 576, 192), new Point(2, 706), Joint.Dorsal);
        AddPatch(new Rectangle(736, 416, 576, 256), new Point(584, 706), Joint.Ventral);
        AddPatch(new Rectangle(1632, 32, 416, 384), new Point(1428, 706), Joint.Tail);
        _skin = skin.ToArray();
        _indices = indices.ToArray();
        _vertices = new VertexPositionColorTexture[_skin.Length];
        _effect = new BasicEffect(device) { Texture = texture, TextureEnabled = true, VertexColorEnabled = true };

        void AddPatch(Rectangle bounds, Point atlas, Joint joint)
        {
            int start = skin.Count;
            int columns = (bounds.Width + CellSize - 1) / CellSize + 1;
            int rows = (bounds.Height + CellSize - 1) / CellSize + 1;
            for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                int x = Math.Min(column * CellSize, bounds.Width);
                int y = Math.Min(row * CellSize, bounds.Height);
                Vector2 position = new(bounds.X + x, bounds.Y + y);
                Vector2 uv = new((atlas.X + x) / (float)texture.Width, (atlas.Y + y) / (float)texture.Height);
                skin.Add(Bind(position, uv, joint));
                if (row == 0 || column == 0)
                    continue;

                short lowerRight = (short)(start + row * columns + column);
                short lowerLeft = (short)(lowerRight - 1);
                short upperRight = (short)(lowerRight - columns);
                short upperLeft = (short)(upperRight - 1);
                indices.Add(upperLeft);
                indices.Add(upperRight);
                indices.Add(lowerRight);
                indices.Add(upperLeft);
                indices.Add(lowerRight);
                indices.Add(lowerLeft);
            }
        }
    }

    private void AddBone(SkeletonData data, Joint id, Vector2 pivot, Joint parent = Joint.Body)
    {
        _pivots[(int)id] = pivot;
        Vector2 local = pivot - _pivots[(int)parent];
        BoneData parentData = id == Joint.Body ? null : data.Bones.Items[(int)parent];
        data.Bones.Add(new BoneData((int)id, id.ToString(), parentData) { X = local.X, Y = local.Y });
    }

    private static SkinVertex Bind(Vector2 position, Vector2 uv, Joint joint)
    {
        float x = position.X;
        float y = position.Y;
        float body = (x - HeadWidth) / (ArtWidth - HeadWidth);
        float backX = x - 704f;
        // The joint collars share the body's deformation along the atlas cuts.
        return joint switch
        {
            Joint.Dorsal => new(position, uv, body, joint,
                Ease(MathF.Min(212f, 112f + .014f * backX + .00054f * backX * backX) - y, 35f, 82f),
                Joint.DorsalTip, Ease(x, 918f, 1065f), 0f),
            Joint.Ventral => new(position, uv, body, joint,
                Ease(y - MathF.Max(456f, 490f - .19f * (x - 768f)), 34f, 116f),
                Joint.VentralTip, Ease(x, 925f, 1142f), 0f),
            Joint.Tail => new(position, uv, body, joint,
                Ease(x, 1664f, 1732f), Joint.TailUpper, Ease(x, 1730f, 1895f), Ease(y, 284f, 340f)),
            _ => new(position, uv, body, Joint.Body, 0f, Joint.Body, 0f, 0f)
        };
    }

    private static float Ease(float v, float start, float end) => MathHelper.SmoothStep(0f, 1f, (v - start) / (end - start));

    private void Pose(float phase)
    {
        var bones = _skeleton.Bones.Items;
        // The atlas is authored in screen coordinates regardless of other Spine renderers.
        _skeleton.ScaleY = Bone.yDown ? -1f : 1f;
        bones[(int)Joint.Dorsal].Rotation = MathF.Sin(phase - .75f) * 3.2f;
        bones[(int)Joint.DorsalTip].Rotation = MathF.Sin(phase - 1.25f) * 1.8f;
        bones[(int)Joint.Ventral].Rotation = -MathF.Sin(phase - .96f) * 3.5f;
        bones[(int)Joint.VentralTip].Rotation = -MathF.Sin(phase - 1.52f) * 2.4f;
        bones[(int)Joint.Tail].Rotation = MathF.Sin(phase - 2.02f) * 3.4f;
        bones[(int)Joint.TailUpper].Rotation = MathF.Sin(phase - 2.55f) * 2.3f;
        bones[(int)Joint.TailLower].Rotation = MathF.Sin(phase - 2.84f) * 2.6f;
        _skeleton.UpdateWorldTransform();
    }

    private Vector2 Skin(Vector2 position, Joint joint)
    {
        Vector2 local = position - _pivots[(int)joint];
        _skeleton.Bones.Items[(int)joint].LocalToWorld(local.X, local.Y, out float x, out float y);
        return new Vector2(x, y);
    }

    internal void Draw(Vector2 origin, Matrix view, float seconds, bool mirrored, Color tint)
    {
        float phase = seconds * .67f;
        Pose(phase);
        for (int i = 0; i < _vertices.Length; i++)
        {
            SkinVertex vertex = _skin[i];
            Vector2 position = vertex.Position;
            if (vertex.BaseWeight > 0f)
            {
                Vector2 basePose = Skin(position, vertex.Base);
                Vector2 tipPose = Skin(position, vertex.Tip);
                if (vertex.LowerTailWeight > 0f)
                    tipPose = Vector2.Lerp(tipPose, Skin(position, Joint.TailLower), vertex.LowerTailWeight);
                position = Vector2.Lerp(position, Vector2.Lerp(basePose, tipPose, vertex.TipWeight), vertex.BaseWeight);
            }

            float body = vertex.BodyPosition;
            position.Y += MathF.Sin(phase - body * 2.15f) * (28f * body * body);
            _vertices[i] = new VertexPositionColorTexture(new Vector3(position, 0f), tint, vertex.Uv);
        }

        GraphicsDevice device = _effect.GraphicsDevice;
        using var state = new VfxDeviceState(device, targets: false);
        device.BlendState = BlendState.AlphaBlend;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        _effect.World = Matrix.CreateScale(mirrored ? -1f : 1f, 1f, 1f)
            * Matrix.CreateTranslation(origin.X + (mirrored ? ArtWidth : 0f), origin.Y, 0f);
        _effect.View = view;
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0, device.Viewport.Width, device.Viewport.Height, 0, 0, 1);
        _effect.CurrentTechnique.Passes[0].Apply();
        device.SamplerStates[0] = SamplerState.PointClamp;
        device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList,
            _vertices, 0, _vertices.Length, _indices, 0, _indices.Length / 3);
    }

    public void Dispose() => _effect.Dispose();
}

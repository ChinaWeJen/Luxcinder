using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Luxcinder.Common.Graphics.Vfx;

namespace Luxcinder.Common.Graphics
{
    public sealed class LuxPrimitiveTrail
    {
        public readonly struct VertexPosition2DColorTexture(Vector2 position, Color color, Vector2 textureCoordinates, float widthCorrectionFactor) : IVertexType
        {
            public readonly Vector2 Position = position;
            public readonly Color Color = color;
            public readonly Vector3 TextureCoordinates = new(textureCoordinates, widthCorrectionFactor);

            public VertexDeclaration VertexDeclaration => VertexDeclaration2D;

            public static readonly VertexDeclaration VertexDeclaration2D = new(
            [
                new(0, VertexElementFormat.Vector2, VertexElementUsage.Position, 0),
                new(8, VertexElementFormat.Color, VertexElementUsage.Color, 0),
                new(12, VertexElementFormat.Vector3, VertexElementUsage.TextureCoordinate, 0)
            ]);
        }

        public delegate float VertexWidthFunction(float completionRatio);
        public delegate Color VertexColorFunction(float completionRatio);

        private readonly VertexWidthFunction _widthFunction;
        private readonly VertexColorFunction _colorFunction;
        private readonly Effect _effect;
        private readonly int _smootheningPointCount;
        private readonly bool _useSmoothening;

        public LuxPrimitiveTrail(VertexWidthFunction widthFunction, VertexColorFunction colorFunction, Effect effect, int smootheningPointCount = 26, bool useSmoothening = true)
        {
            _widthFunction = widthFunction ?? throw new ArgumentNullException(nameof(widthFunction));
            _colorFunction = colorFunction ?? throw new ArgumentNullException(nameof(colorFunction));
            _effect = effect ?? throw new ArgumentNullException(nameof(effect));
            _smootheningPointCount = smootheningPointCount;
            _useSmoothening = useSmoothening;
        }

        public void Draw(IEnumerable<Vector2> originalPositions, Vector2 generalOffset, Texture2D noiseTexture, float time, bool closed = false)
        {
            if (Main.dedServ || originalPositions == null || noiseTexture?.IsDisposed != false || _effect.IsDisposed)
                return;

            List<Vector2> controlPoints = [];
            foreach (Vector2 position in originalPositions)
            {
                if (position == Vector2.Zero)
                    continue;
                controlPoints.Add(position + generalOffset);
            }

            if (controlPoints.Count <= 2)
                return;

            List<Vector2> trailPoints = _useSmoothening
                ? SmoothPoints(controlPoints)
                : controlPoints;

            if (trailPoints.Count <= 2)
                return;

            foreach (Vector2 point in trailPoints)
            {
                if (!float.IsFinite(point.X) || !float.IsFinite(point.Y))
                    return;
            }

            List<VertexPosition2DColorTexture> vertices = GetVerticesFromTrailPoints(trailPoints);
            if (vertices.Count <= 3)
                return;

            short[] indices = GetIndicesFromTrailPoints(vertices.Count, closed);

            GraphicsDevice device = Main.instance.GraphicsDevice;

            int height = device.Viewport.Height;
            Vector2 zoom = Main.GameViewMatrix.Zoom;
            Matrix zoomScale = Matrix.CreateScale(zoom.X, zoom.Y, 1f);
            Matrix view = Matrix.CreateLookAt(Vector3.Zero, Vector3.UnitZ, Vector3.Up);
            view *= Matrix.CreateTranslation(0f, -height, 0f);
            view *= Matrix.CreateRotationZ(MathHelper.Pi);
            if (Main.LocalPlayer.gravDir == -1f)
                view *= Matrix.CreateScale(1f, -1f, 1f) * Matrix.CreateTranslation(0f, height, 0f);
            view *= zoomScale;
            Matrix projection = Matrix.CreateOrthographicOffCenter(0f, Main.screenWidth * zoom.X, 0f, Main.screenHeight * zoom.Y, 0f, 1f) * zoomScale;

            if (!VfxMaterials.TryConfigurePrimitive(_effect,view * projection,time)) return;
            using var state = new VfxDeviceState(device,false);
            device.RasterizerState = RasterizerState.CullNone;
            device.BlendState = BlendState.Additive;
            device.DepthStencilState = DepthStencilState.None;
            device.Textures[1] = noiseTexture;
            // 噪声必须线性过滤：默认 SamplerStates[1] 是 Point，高频重复采样会出方块的"台阶"硬边
            device.SamplerStates[1] = SamplerState.LinearWrap;

            _effect.CurrentTechnique.Passes[0].Apply();

            device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList, vertices.ToArray(), 0, vertices.Count, indices, 0, indices.Length / 3);

            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
        }

        private List<Vector2> SmoothPoints(List<Vector2> controlPoints)
        {
            List<Vector2> points = [];
            if (controlPoints.Count <= 4)
                return controlPoints;

            for (int j = 0; j < _smootheningPointCount; j++)
            {
                float splineInterpolant = j / (float)_smootheningPointCount;
                float localSplineInterpolant = splineInterpolant * (controlPoints.Count - 1f) % 1f;
                int localSplineIndex = (int)(splineInterpolant * (controlPoints.Count - 1f));

                Vector2 left = controlPoints[localSplineIndex];
                Vector2 right = controlPoints[localSplineIndex + 1];
                Vector2 farLeft = localSplineIndex <= 0 ? left * 2f - right : controlPoints[localSplineIndex - 1];
                Vector2 farRight = localSplineIndex >= controlPoints.Count - 2 ? right * 2f - left : controlPoints[localSplineIndex + 2];

                points.Add(Vector2.CatmullRom(farLeft, left, right, farRight, localSplineInterpolant));
            }

            points.Insert(0, controlPoints[0]);
            points.Add(controlPoints[^1]);
            return points;
        }

        private List<VertexPosition2DColorTexture> GetVerticesFromTrailPoints(List<Vector2> trailPoints)
        {
            List<VertexPosition2DColorTexture> vertices = [];

            for (int i = 0; i < trailPoints.Count - 1; i++)
            {
                float completionRatio = i / (float)(trailPoints.Count - 1);
                float widthAtVertex = _widthFunction(completionRatio);
                Color vertexColor = _colorFunction(completionRatio);
                byte alpha = vertexColor.A;
                vertexColor *= VfxSystem.Settings.Intensity;
                vertexColor.A = alpha;

                Vector2 currentPosition = trailPoints[i];
                Vector2 positionAhead = trailPoints[i + 1];
                Vector2 directionToAhead = (positionAhead - currentPosition).SafeNormalize(Vector2.Zero);
                Vector2 sideDirection = new(-directionToAhead.Y, directionToAhead.X);

                Vector2 leftTextureCoord = new(completionRatio, 0.5f - widthAtVertex * 0.5f);
                Vector2 rightTextureCoord = new(completionRatio, 0.5f + widthAtVertex * 0.5f);

                vertices.Add(new VertexPosition2DColorTexture(currentPosition - sideDirection * widthAtVertex, vertexColor, leftTextureCoord, widthAtVertex));
                vertices.Add(new VertexPosition2DColorTexture(currentPosition + sideDirection * widthAtVertex, vertexColor, rightTextureCoord, widthAtVertex));
            }

            return vertices;
        }

        private static short[] GetIndicesFromTrailPoints(int vertexCount, bool closed = false)
        {
            int segmentCount = vertexCount / 2;
            int quadCount = closed ? segmentCount : segmentCount - 1;
            if (quadCount <= 0) return [];
            short[] indices = new short[quadCount * 6];
            for (int i = 0; i < quadCount; i++)
            {
                int baseIndex = i * 6;
                int v0 = i * 2;
                int v2 = (v0 + 2) % vertexCount;
                int v3 = (v0 + 3) % vertexCount;
                indices[baseIndex] = (short)v0;
                indices[baseIndex + 1] = (short)(v0 + 1);
                indices[baseIndex + 2] = (short)v2;
                indices[baseIndex + 3] = (short)v2;
                indices[baseIndex + 4] = (short)(v0 + 1);
                indices[baseIndex + 5] = (short)v3;
            }

            return indices;
        }
    }
}

using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Luxcinder.Common.Graphics.Vfx;

namespace Luxcinder.Common.Graphics
{
    /// <summary>
    /// 拖尾入口：几何与提交交给 <see cref="LuxTrailBridge"/>（装了 LuxSR 走无分配批次，没装走本地回退）。
    /// 调用签名保持不变。
    /// </summary>
    public sealed class LuxPrimitiveTrail
    {
        /// <summary>兼容保留：部分调用点会自己拼顶点（如花丛场）。</summary>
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

        private readonly LuxTrailBridge.WidthFunction _widthAdapter;
        private readonly LuxTrailBridge.ColorFunction _colorAdapter;
        private readonly List<Vector2> _materialized = new();

        public LuxPrimitiveTrail(VertexWidthFunction widthFunction, VertexColorFunction colorFunction, Effect effect, int smootheningPointCount = 26, bool useSmoothening = true)
        {
            _widthFunction = widthFunction ?? throw new ArgumentNullException(nameof(widthFunction));
            _colorFunction = colorFunction ?? throw new ArgumentNullException(nameof(colorFunction));
            _effect = effect ?? throw new ArgumentNullException(nameof(effect));
            _smootheningPointCount = smootheningPointCount;
            _useSmoothening = useSmoothening;

            _widthAdapter = ratio => _widthFunction(ratio);
            _colorAdapter = ratio =>
            {
                Color color = _colorFunction(ratio);
                byte alpha = color.A;
                color *= VfxSystem.Settings.Intensity;
                color.A = alpha;
                return color;
            };
        }

        public void Draw(IEnumerable<Vector2> originalPositions, Vector2 generalOffset, Texture2D noiseTexture, float time, bool closed = false)
        {
            Draw(originalPositions, generalOffset, noiseTexture, null, time, closed);
        }

        /// <summary>双纹理入口：noiseTexture 绑 s1，extraTexture 绑 s2（需要 shader 声明 register(s2)）。</summary>
        public void Draw(IEnumerable<Vector2> originalPositions, Vector2 generalOffset, Texture2D noiseTexture, Texture2D extraTexture, float time, bool closed = false)
        {
            if (Main.dedServ || originalPositions is null || noiseTexture?.IsDisposed != false || _effect.IsDisposed)
                return;

            IReadOnlyList<Vector2> points;
            if (originalPositions is IReadOnlyList<Vector2> list)
            {
                points = list;
            }
            else
            {
                _materialized.Clear();
                _materialized.AddRange(originalPositions);
                points = _materialized;
            }

            if (extraTexture is { IsDisposed: false })
                LuxTrailBridge.Draw(points, generalOffset, _widthAdapter, _colorAdapter, _effect, noiseTexture, extraTexture,
                    time, _smootheningPointCount, _useSmoothening, closed);
            else
                LuxTrailBridge.Draw(points, generalOffset, _widthAdapter, _colorAdapter, _effect, noiseTexture,
                    time, _smootheningPointCount, _useSmoothening, closed);
        }
    }
}

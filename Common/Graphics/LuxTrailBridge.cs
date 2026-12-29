using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Luxcinder.Common.Graphics
{
    /// <summary>
    /// 拖尾绘制桥：装了 LuxSR 就交给它的无分配批次（合并 draw call），
    /// 没装则退回本地逐条绘制实现。
    /// <para>
    /// LuxSR 调用集中在带 JIT 守卫的私有方法中。
    /// </para>
    /// </summary>
    public static class LuxTrailBridge
    {
        public delegate float WidthFunction(float completionRatio);
        public delegate Color ColorFunction(float completionRatio);

        private static bool _checked;
        private static bool _useLib;

        private static bool UseLib
        {
            get
            {
                if (!_checked)
                {
                    _checked = true;
                    _useLib = ModLoader.HasMod("LuxSR");
                }

                return _useLib;
            }
        }

        public static bool LibEnabled => UseLib;

        public static void ResetStats()
        {
            if (UseLib)
                LibResetStats();
            else
            {
                _fallbackTrails = 0;
                _fallbackTriangles = 0;
            }
        }

        public static int LastTrailCount => UseLib ? LibTrailCount() : _fallbackTrails;
        public static int LastTriangleCount => UseLib ? LibTriangleCount() : _fallbackTriangles;

        public static void Begin(Effect effect, Texture2D noise, float time)
        {
            if (UseLib)
                LibBegin(effect, noise, time);
        }

        public static void End()
        {
            if (UseLib)
                LibEnd();
        }

        public static void DrawLinear(IReadOnlyList<Vector2> points, Vector2 offset,
            float widthStart, float widthEnd, Color colorStart, Color colorEnd,
            Effect effect, Texture2D noise, float time,
            int smootheningPointCount = 26, bool useSmoothening = true, bool closed = false)
        {
            if (UseLib)
            {
                LibDrawLinear(points, offset, widthStart, widthEnd, colorStart, colorEnd,
                    effect, noise, time, smootheningPointCount, useSmoothening, closed);
                return;
            }

            DrawFallback(points, offset,
                t => MathHelper.Lerp(widthStart, widthEnd, t),
                t => Color.Lerp(colorStart, colorEnd, t),
                effect, noise, null, time, smootheningPointCount, useSmoothening, closed);
        }

        public static void Draw(IReadOnlyList<Vector2> points, Vector2 offset,
            WidthFunction width, ColorFunction color,
            Effect effect, Texture2D noise, float time,
            int smootheningPointCount = 26, bool useSmoothening = true, bool closed = false)
        {
            if (UseLib)
            {
                LibDraw(points, offset, width, color, effect, noise, time,
                    smootheningPointCount, useSmoothening, closed);
                return;
            }

            DrawFallback(points, offset, width, color, effect, noise, null, time,
                smootheningPointCount, useSmoothening, closed);
        }

        /// <summary>双纹理入口（noise→s1，extraNoise→s2）：走本地设备槽绑定，避免 LuxSR 批次丢第二层纹理。</summary>
        public static void Draw(IReadOnlyList<Vector2> points, Vector2 offset,
            WidthFunction width, ColorFunction color,
            Effect effect, Texture2D noise, Texture2D extraNoise, float time,
            int smootheningPointCount = 26, bool useSmoothening = true, bool closed = false)
        {
            DrawFallback(points, offset, width, color, effect, noise, extraNoise, time,
                smootheningPointCount, useSmoothening, closed);
        }

        #region LuxSR 路径（弱引用 JIT 守卫）

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LibResetStats() => LuxSR.Common.Rendering.LuxTrailBatch.ResetStats();

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int LibTrailCount() => LuxSR.Common.Rendering.LuxTrailBatch.LastTrailCount;

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int LibTriangleCount() => LuxSR.Common.Rendering.LuxTrailBatch.LastTriangleCount;

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LibBegin(Effect effect, Texture2D noise, float time)
            => LuxSR.Common.Rendering.LuxTrailBatch.Begin(effect, noise, time);

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LibEnd() => LuxSR.Common.Rendering.LuxTrailBatch.End();

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LibDrawLinear(IReadOnlyList<Vector2> points, Vector2 offset,
            float widthStart, float widthEnd, Color colorStart, Color colorEnd,
            Effect effect, Texture2D noise, float time,
            int smootheningPointCount, bool useSmoothening, bool closed)
        {
            LuxSR.Common.Rendering.LuxTrailBatch.DrawLinear(points, offset, widthStart, widthEnd,
                colorStart, colorEnd, effect, noise, time, smootheningPointCount, useSmoothening, closed);
        }

        [JITWhenModsEnabled("LuxSR")]
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void LibDraw(IReadOnlyList<Vector2> points, Vector2 offset,
            WidthFunction width, ColorFunction color,
            Effect effect, Texture2D noise, float time,
            int smootheningPointCount, bool useSmoothening, bool closed)
        {
            LuxSR.Common.Rendering.LuxTrailBatch.Draw(points, offset,
                t => width(t), t => color(t),
                effect, noise, time, smootheningPointCount, useSmoothening, closed);
        }

        #endregion

        #region 本地回退实现（未安装 LuxSR）

        private static int _fallbackTrails;
        private static int _fallbackTriangles;

        private static void DrawFallback(IReadOnlyList<Vector2> originalPositions, Vector2 generalOffset,
            WidthFunction widthFunction, ColorFunction colorFunction,
            Effect effect, Texture2D noiseTexture, Texture2D extraTexture, float time,
            int smootheningPointCount, bool useSmoothening, bool closed)
        {
            if (Main.dedServ || originalPositions is null || originalPositions.Count <= 2 || effect.IsDisposed)
                return;

            var control = new List<Vector2>(originalPositions.Count);
            for (int i = 0; i < originalPositions.Count; i++)
            {
                Vector2 position = originalPositions[i];
                if (position != Vector2.Zero)
                    control.Add(position + generalOffset);
            }

            if (control.Count <= 2)
                return;

            List<Vector2> trail = useSmoothening ? Smooth(control, smootheningPointCount) : control;
            if (trail.Count <= 2)
                return;

            var vertices = new List<LuxPrimitiveTrail.VertexPosition2DColorTexture>(trail.Count * 2);
            for (int i = 0; i < trail.Count - 1; i++)
            {
                float ratio = i / (float)(trail.Count - 1);
                float halfWidth = widthFunction(ratio);
                Color color = colorFunction(ratio);

                Vector2 current = trail[i];
                Vector2 ahead = trail[i + 1];
                Vector2 direction = (ahead - current).SafeNormalize(Vector2.Zero);
                Vector2 side = new(-direction.Y, direction.X);

                vertices.Add(new LuxPrimitiveTrail.VertexPosition2DColorTexture(
                    current - side * halfWidth, color, new Vector2(ratio, 0.5f - halfWidth * 0.5f), halfWidth));
                vertices.Add(new LuxPrimitiveTrail.VertexPosition2DColorTexture(
                    current + side * halfWidth, color, new Vector2(ratio, 0.5f + halfWidth * 0.5f), halfWidth));
            }

            int segmentCount = vertices.Count / 2;
            int quadCount = closed ? segmentCount : segmentCount - 1;
            if (quadCount <= 0)
                return;

            var indices = new List<short>(quadCount * 6);
            for (int i = 0; i < quadCount; i++)
            {
                int v0 = i * 2;
                int v2 = (v0 + 2) % vertices.Count;
                int v3 = (v0 + 3) % vertices.Count;
                indices.Add((short)v0);
                indices.Add((short)(v0 + 1));
                indices.Add((short)v2);
                indices.Add((short)v2);
                indices.Add((short)(v0 + 1));
                indices.Add((short)v3);
            }

            _fallbackTrails++;
            _fallbackTriangles += quadCount * 2;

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
            Matrix projection = Matrix.CreateOrthographicOffCenter(
                0f, Main.screenWidth * zoom.X, 0f, Main.screenHeight * zoom.Y, 0f, 1f) * zoomScale;

            EffectParameter wvp = effect.Parameters["uWorldViewProjection"];
            EffectParameter timeParam = effect.Parameters["uTime"];
            if (wvp is null)
                return;

            RasterizerState prevRaster = device.RasterizerState;
            BlendState prevBlend = device.BlendState;
            DepthStencilState prevDepth = device.DepthStencilState;
            Texture prevTexture = device.Textures[1];
            SamplerState prevSampler = device.SamplerStates[1];
            Texture prevExtraTexture = device.Textures[2];
            SamplerState prevExtraSampler = device.SamplerStates[2];

            try
            {
                device.RasterizerState = RasterizerState.CullNone;
                device.BlendState = BlendState.Additive;
                device.DepthStencilState = DepthStencilState.None;
                if (noiseTexture is { IsDisposed: false })
                {
                    device.Textures[1] = noiseTexture;
                    device.SamplerStates[1] = SamplerState.LinearWrap;
                }
                if (extraTexture is { IsDisposed: false })
                {
                    device.Textures[2] = extraTexture;
                    device.SamplerStates[2] = SamplerState.LinearWrap;
                }

                wvp.SetValue(view * projection);
                timeParam?.SetValue(time);

                EffectTechnique technique = effect.Techniques["Technique1"] ?? effect.Techniques[0];
                if (technique is not null)
                    effect.CurrentTechnique = technique;

                effect.CurrentTechnique.Passes[0].Apply();
                device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList,
                    vertices.ToArray(), 0, vertices.Count, indices.ToArray(), 0, indices.Count / 3);
            }
            finally
            {
                Main.pixelShader.CurrentTechnique.Passes[0].Apply();
                device.Textures[1] = prevTexture;
                device.SamplerStates[1] = prevSampler;
                device.Textures[2] = prevExtraTexture;
                device.SamplerStates[2] = prevExtraSampler;
                device.RasterizerState = prevRaster;
                device.BlendState = prevBlend;
                device.DepthStencilState = prevDepth;
            }
        }

        private static List<Vector2> Smooth(List<Vector2> control, int sampleCount)
        {
            if (control.Count <= 4)
                return control;

            sampleCount = Math.Max(3, sampleCount);
            var smooth = new List<Vector2>(sampleCount + 2) { control[0] };

            for (int j = 0; j < sampleCount; j++)
            {
                float splineInterpolant = j / (float)sampleCount;
                float local = splineInterpolant * (control.Count - 1f) % 1f;
                int index = (int)(splineInterpolant * (control.Count - 1f));

                Vector2 left = control[index];
                Vector2 right = control[index + 1];
                Vector2 farLeft = index <= 0 ? left * 2f - right : control[index - 1];
                Vector2 farRight = index >= control.Count - 2 ? right * 2f - left : control[index + 2];
                smooth.Add(Vector2.CatmullRom(farLeft, left, right, farRight, local));
            }

            smooth.Add(control[^1]);
            return smooth;
        }

        #endregion
    }
}

#nullable enable
using System;
using System.Collections.Generic;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace Luxcinder.Common.Graphics;

/// <summary>
/// AE 烘焙拖尾专用 ribbon 绘制器：与 <see cref="LuxTrailBridge"/> 相同的顶点契约，但固定
/// <see cref="BlendState.AlphaBlend"/>（AE 约定：屏幕式合成 + 预乘 alpha），而不是拖尾批次的 Additive。
/// 只给 <c>NightmareContractSlashTrail</c> / <c>BloodthirstySlashTrail</c> 使用；调用方负责
/// SpriteBatch.End / Begin 包裹，并在调用前把烘焙贴图绑定到 Effect 参数。
/// </summary>
internal static class AeSlashTrailRenderer
{
    private static readonly List<Vector2> Control = new();
    private static LuxPrimitiveTrail.VertexPosition2DColorTexture[] _vertices = new LuxPrimitiveTrail.VertexPosition2DColorTexture[128];
    private static short[] _indices = new short[192];

    public static void Draw(IReadOnlyList<Vector2> originalPositions, Vector2 generalOffset,
        Func<float, float> widthFunction, Func<float, Color> colorFunction,
        Effect effect, Texture2D noiseTexture, float time, float haloPass)
    {
        if (Main.dedServ || originalPositions is null || originalPositions.Count <= 2)
            return;
        if (effect is null || effect.IsDisposed || noiseTexture is null || noiseTexture.IsDisposed)
            return;

        Control.Clear();
        for (int i = 0; i < originalPositions.Count; i++)
        {
            Vector2 position = originalPositions[i];
            if (position != Vector2.Zero)
                Control.Add(position + generalOffset);
        }
        if (Control.Count <= 2)
            return;

        int segmentCount = Control.Count - 1;
        int vertexCount = segmentCount * 2;
        int quadCount = segmentCount - 1;
        int indexCount = quadCount * 6;
        if (quadCount <= 0)
            return;

        EnsureCapacity(vertexCount, indexCount);

        for (int i = 0; i < segmentCount; i++)
        {
            float ratio = i / (float)(Control.Count - 1);
            float halfWidth = widthFunction(ratio);
            Color color = colorFunction(ratio);
            byte alpha = color.A;
            color *= VfxSystem.Settings.Intensity;
            color.A = alpha;

            Vector2 current = Control[i];
            Vector2 ahead = Control[i + 1];
            Vector2 direction = (ahead - current).SafeNormalize(Vector2.Zero);
            Vector2 side = new(-direction.Y, direction.X);

            _vertices[i * 2] = new LuxPrimitiveTrail.VertexPosition2DColorTexture(
                current - side * halfWidth, color, new Vector2(ratio, 0.5f - halfWidth * 0.5f), halfWidth);
            _vertices[i * 2 + 1] = new LuxPrimitiveTrail.VertexPosition2DColorTexture(
                current + side * halfWidth, color, new Vector2(ratio, 0.5f + halfWidth * 0.5f), halfWidth);
        }

        for (int i = 0; i < quadCount; i++)
        {
            int v0 = i * 2;
            int v2 = v0 + 2;
            int v3 = v0 + 3;
            int index = i * 6;
            _indices[index] = (short)v0;
            _indices[index + 1] = (short)(v0 + 1);
            _indices[index + 2] = (short)v2;
            _indices[index + 3] = (short)v2;
            _indices[index + 4] = (short)(v0 + 1);
            _indices[index + 5] = (short)v3;
        }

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

        EffectParameter? wvp = effect.Parameters["uWorldViewProjection"];
        EffectParameter? timeParam = effect.Parameters["uTime"];
        EffectParameter? haloParam = effect.Parameters["uHaloPass"];
        if (wvp is null)
            return;

        RasterizerState prevRaster = device.RasterizerState;
        BlendState prevBlend = device.BlendState;
        DepthStencilState prevDepth = device.DepthStencilState;
        Texture? prevTexture1 = device.Textures[1];
        SamplerState prevSampler1 = device.SamplerStates[1];

        try
        {
            device.RasterizerState = RasterizerState.CullNone;
            device.BlendState = BlendState.AlphaBlend;
            device.DepthStencilState = DepthStencilState.None;
            device.Textures[1] = noiseTexture;
            device.SamplerStates[1] = SamplerState.LinearWrap;

            wvp.SetValue(view * projection);
            timeParam?.SetValue(time);
            haloParam?.SetValue(haloPass);

            EffectTechnique? technique = effect.Techniques["Technique1"] ?? effect.Techniques[0];
            if (technique is not null)
                effect.CurrentTechnique = technique;

            effect.CurrentTechnique.Passes[0].Apply();
            device.DrawUserIndexedPrimitives(PrimitiveType.TriangleList,
                _vertices, 0, vertexCount, _indices, 0, indexCount / 3);
        }
        finally
        {
            Main.pixelShader.CurrentTechnique.Passes[0].Apply();
            device.Textures[1] = prevTexture1;
            device.SamplerStates[1] = prevSampler1;
            device.RasterizerState = prevRaster;
            device.BlendState = prevBlend;
            device.DepthStencilState = prevDepth;
        }
    }

    private static void EnsureCapacity(int vertices, int indices)
    {
        if (_vertices.Length < vertices)
        {
            int size = _vertices.Length;
            while (size < vertices)
                size *= 2;
            _vertices = new LuxPrimitiveTrail.VertexPosition2DColorTexture[size];
        }
        if (_indices.Length < indices)
        {
            int size = _indices.Length;
            while (size < indices)
                size *= 2;
            _indices = new short[size];
        }
    }
}

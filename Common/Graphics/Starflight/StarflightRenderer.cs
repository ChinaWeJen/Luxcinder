using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Starflight;

internal readonly record struct StarflightFrame(Vector4 Flight, Vector4 Camera, float Exposure)
{
    internal const double ArrivalDuration = .68;

    internal static StarflightFrame At(double flightSeconds, double arrivalSeconds)
    {
        const double launchSpeed = .064, cruiseSpeed = .29, rampTime = .92, landingSpeed = .026;
        double ramp = 1 - Math.Exp(-flightSeconds / rampTime);
        double speed = launchSpeed + (cruiseSpeed - launchSpeed) * ramp;
        double distance = cruiseSpeed * flightSeconds - (cruiseSpeed - launchSpeed) * rampTime * ramp;
        double landing = Math.Clamp(arrivalSeconds / ArrivalDuration, 0, 1);
        // Integrate the velocity on both sides of the handoff. A slow load can cruise
        // indefinitely, and starting the landing never rewinds a star or its wake.
        double coast = 1 - landing;
        distance += ArrivalDuration * (landingSpeed * landing + (speed - landingSpeed) * (1 - coast * coast * coast) / 3);
        speed = landingSpeed + (speed - landingSpeed) * coast * coast;
        float s = (float)distance;
        float time = (float)(flightSeconds + arrivalSeconds);
        Vector4 camera = new(.054f + .033f * MathF.Sin(s * .93f), -.012f + .017f * MathF.Sin(s * .81f),
            .052f * MathF.Sin(s * .71f), .034f * MathF.Sin(s * .59f));
        return new(new Vector4(s, time, (float)speed, (float)landing), camera,
            MathHelper.SmoothStep(.40f, 1f, Math.Min(time / .48f, 1f)));
    }
}

internal sealed class StarflightRenderer : IDisposable
{
    private const int StarCount = 6400;
    private static readonly VertexPositionColorTexture[] Sky =
    {
        new(new Vector3(-1,  1, 0), Color.White, Vector2.Zero),
        new(new Vector3( 1,  1, 0), Color.White, Vector2.UnitX),
        new(new Vector3(-1, -1, 0), Color.White, Vector2.UnitY),
        new(new Vector3( 1, -1, 0), Color.White, Vector2.One)
    };

    private readonly VertexBuffer _stars;
    private readonly IndexBuffer _indices;
    internal bool Ready(GraphicsDevice device) => !_stars.IsDisposed && !_indices.IsDisposed && _stars.GraphicsDevice == device;

    internal StarflightRenderer(GraphicsDevice device)
    {
        var random = new Random(0x53746172);
        var vertices = new VertexPositionColorTexture[StarCount * 4];
        var indices = new ushort[StarCount * 6];
        Color[] spectra =
        {
            new(145, 133, 255), new(121, 160, 255), new(234, 211, 255), new(255, 129, 223),
            new(178, 214, 255), new(253, 112, 211), new(255, 183, 129), new(134, 240, 213)
        };
        for (int i = 0; i < StarCount; i++)
        {
            float depth = random.NextSingle();
            float x = (random.NextSingle() - .5f) * 3.8f;
            float y = (random.NextSingle() - .5f) * 1.85f;
            // An overdensity in the galactic plane runs through the more evenly scattered field stars.
            if (i % 3 == 0)
                y = -.36f * x + .080f * MathF.Sin(x * 3.4f) + y * .57f;
            Vector3 center = new(x, y, depth);
            Color star = spectra[random.Next(random.NextSingle() < .56f ? 5 : spectra.Length)];
            star.A = (byte)random.Next(256);
            int v = i * 4, j = i * 6;
            for (int corner = 0; corner < 4; corner++)
                vertices[v + corner] = new VertexPositionColorTexture(center, star, Sky[corner].TextureCoordinate);
            indices[j] = (ushort)v;
            indices[j + 1] = indices[j + 3] = (ushort)(v + 1);
            indices[j + 2] = indices[j + 5] = (ushort)(v + 2);
            indices[j + 4] = (ushort)(v + 3);
        }

        _stars = new VertexBuffer(device, VertexPositionColorTexture.VertexDeclaration, vertices.Length, BufferUsage.WriteOnly);
        try
        {
            _indices = new IndexBuffer(device, IndexElementSize.SixteenBits, indices.Length, BufferUsage.WriteOnly);
            _stars.SetData(vertices);
            _indices.SetData(indices);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal static Vector3 DestinationMark(Viewport viewport)
    {
        float pitch = Math.Max(1f, MathF.Floor(viewport.Height / 540f + .5f));
        return new Vector3(MathF.Round(viewport.Width * .065f / pitch) * pitch,
            MathF.Round(viewport.Height * .837f / pitch) * pitch, pitch);
    }

    // Both passes draw into the caller's active viewport. No scene copy or offscreen target is needed.
    internal void Draw(GraphicsDevice device, Effect shader, Texture2D noise, StarflightFrame frame, float flareGain, Color destinationColor)
    {
        var viewport = device.Viewport;
        shader.Parameters["uView"].SetValue(new Vector4(viewport.AspectRatio, viewport.Height, flareGain, frame.Exposure));
        shader.Parameters["uFlight"].SetValue(frame.Flight);
        shader.Parameters["uCamera"].SetValue(frame.Camera);
        shader.Parameters["uMark"].SetValue(DestinationMark(viewport));
        shader.Parameters["uDestination"].SetValue(destinationColor.ToVector3());
        device.BlendState = BlendState.AlphaBlend;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        device.Textures[0] = noise;
        device.SamplerStates[0] = SamplerState.LinearWrap;
        shader.CurrentTechnique = shader.Techniques["DeepSky"];
        shader.CurrentTechnique.Passes[0].Apply();
        device.DrawUserPrimitives(PrimitiveType.TriangleStrip, Sky, 0, 2);

        device.SetVertexBuffer(_stars);
        device.Indices = _indices;
        shader.CurrentTechnique = shader.Techniques["PassingStars"];
        shader.CurrentTechnique.Passes[0].Apply();
        device.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, StarCount * 4, 0, StarCount * 2);
    }

    public void Dispose()
    {
        _indices?.Dispose();
        _stars?.Dispose();
    }
}

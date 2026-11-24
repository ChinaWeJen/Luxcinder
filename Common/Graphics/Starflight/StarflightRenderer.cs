using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Luxcinder.Common.Graphics.Starflight;

internal readonly record struct StarflightFrame(Vector4 Flight, Vector4 Pilot, float Roll, float Exposure)
{
    internal const double LaunchDuration = .94;
    internal const double ArrivalDuration = .88;
    internal Vector4 Atmosphere { get; init; } = new(1, 1, 0, 0);
    internal Vector4 AirLight { get; init; }

    internal static StarflightFrame At(double flightSeconds, double arrivalSeconds)
    {
        const double launchSpeed = .27, cruiseSpeed = 1.16, rampTime = .29, landingSpeed = .18;
        double ramp = 1 - Math.Exp(-flightSeconds / rampTime);
        double speed = launchSpeed + (cruiseSpeed - launchSpeed) * ramp;
        double distance = cruiseSpeed * flightSeconds - (cruiseSpeed - launchSpeed) * rampTime * ramp;
        double landing = Math.Clamp(arrivalSeconds / ArrivalDuration, 0, 1);
        double coast = 1 - landing;
        distance += ArrivalDuration * (landingSpeed * landing + (speed - landingSpeed) * (1 - coast * coast * coast) / 3);
        speed = landingSpeed + (speed - landingSpeed) * coast * coast;

        float time = (float)(flightSeconds + arrivalSeconds);
        float launch = Math.Clamp(time / (float)LaunchDuration, 0, 1);
        float exit = (float)landing;
        float cruise = Math.Max(0, time - (float)LaunchDuration);
        float x = MathHelper.SmoothStep(-.085f, .60f, launch) + .095f * (1 - MathF.Exp(-cruise * .7f));
        x = MathHelper.Lerp(x, 1.18f, exit * exit * (3 - 2 * exit));
        float y = .495f + .105f * (1 - launch) + .033f * MathF.Sin(time * 4.6f) - .075f * exit;
        float roll = -.42f - MathHelper.TwoPi * (time * 1.08f + .23f * launch + .27f * exit * exit);
        float visibility = MathHelper.SmoothStep(0, 1, Math.Clamp((x + .015f) / .14f, 0, 1));
        visibility *= 1 - MathHelper.SmoothStep(0, 1, Math.Clamp((exit - .56f) / .24f, 0, 1));
        return new(new Vector4((float)distance, time, (float)speed, exit),
            new Vector4(x, y, visibility, .85f + .18f * launch - .20f * exit),
            roll, MathHelper.SmoothStep(.56f, 1f, Math.Min(time / .38f, 1f)));
    }
}

internal sealed class StarflightRenderer : IDisposable
{
    private const int StarCount = 3200;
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
            float x = random.NextSingle();
            float y = random.NextSingle() - .5f;
            // Leave the flight lane quieter than the light scattered along its banks.
            if (i % 3 == 0)
                y = (y < 0 ? -.24f : .24f) + y * .47f;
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

    internal void Draw(GraphicsDevice device, Effect shader, Texture2D noise, Texture2D avatar, StarflightFrame frame,
        float flareGain, Color destinationColor)
    {
        var viewport = device.Viewport;
        shader.Parameters["uView"].SetValue(new Vector4(viewport.AspectRatio, viewport.Height, flareGain, frame.Exposure));
        shader.Parameters["uFlight"].SetValue(frame.Flight);
        shader.Parameters["uPilot"].SetValue(frame.Pilot);
        shader.Parameters["uAtmosphere"].SetValue(frame.Atmosphere);
        shader.Parameters["uAirLight"].SetValue(frame.AirLight);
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

        if (avatar == null || frame.Pilot.Z <= 0) return;
        float scale = MathHelper.Clamp(viewport.Height / 390f, 1.1f, 3.75f) * frame.Pilot.W / viewport.Height;
        shader.Parameters["uAvatar"].SetValue(new Vector4(1f / avatar.Width, 1f / avatar.Height, scale, frame.Roll));
        device.Textures[0] = avatar;
        device.SamplerStates[0] = SamplerState.PointClamp;
        shader.CurrentTechnique = shader.Techniques["Traveler"];
        shader.CurrentTechnique.Passes[0].Apply();
        device.DrawUserPrimitives(PrimitiveType.TriangleStrip, Sky, 0, 2);
    }

    public void Dispose()
    {
        _indices?.Dispose();
        _stars?.Dispose();
    }
}

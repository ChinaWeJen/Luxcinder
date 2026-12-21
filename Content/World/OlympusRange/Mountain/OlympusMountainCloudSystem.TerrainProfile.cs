#nullable enable

using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusMountainCloudSystem
{
    private static bool TryGetRange(out Range range)
    {
        range = default;
        if (!OlympusRangeWorldSystem.TryGetRegion(out int start, out int end) ||
            !OlympusRangeWorldSystem.TryGetVerticalBounds(out int peak, out int rangeBase))
            return false;

        int sea = OlympusIsland.Present ? OlympusIsland.SeaLevel : rangeBase;
        int mountainStart = start;
        int mountainEnd = end;
        if (OlympusIsland.Present)
        {
            start = 80;
            end = Main.maxTilesX - 80;
        }

        range = new Range(start, end, peak, sea, mountainStart, mountainEnd);
        return range.Relief > 0 && range.Width > 0;
    }

    private static bool TryGetView(Viewport viewport, Range range, out CloudView view)
    {
        view = default;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return false;

        float relief = range.Relief * 16f;
        Matrix inverse = Matrix.Invert(Main.GameViewMatrix.TransformationMatrix);
        Vector2 worldOrigin = Main.screenPosition + Vector2.Transform(Vector2.Zero, inverse);
        Vector2 dx = Vector2.TransformNormal(new Vector2(viewport.Width, 0f), inverse);
        Vector2 dy = Vector2.TransformNormal(new Vector2(0f, viewport.Height), inverse);
        float left = range.Start * 16f;
        float width = range.Width * 16f;
        float originX = (worldOrigin.X - left) / width;
        float xSpan = dx.X / width;
        if (originX + Math.Max(0f, xSpan) <= 0f || originX + Math.Min(0f, xSpan) >= 1f)
            return false;

        float altitude = (range.Sea * 16f - worldOrigin.Y) / relief;
        float drop = -dy.Y / relief;
        if (altitude + Math.Max(0f, drop) <= AtmosphereFloor || altitude + Math.Min(0f, drop) >= AtmosphereCeiling)
            return false;

        view = new CloudView(new Vector4(originX, xSpan, dy.X / width, range.EdgeWidth),
            new Vector4(altitude, -dx.Y / relief, drop, width / relief));
        return true;
    }

    private Texture2D GetSurfaceProfile(GraphicsDevice device, Range range)
    {
        Color[] bounds = GetCloudBounds(range);
        if (_surfaceProfile is { IsDisposed: false } profile)
            return profile;

        var created = new Texture2D(device, bounds.Length, 1);
        created.SetData(bounds);
        _surfaceProfile = created;
        return created;
    }

    private Texture2D GetTileSurface(GraphicsDevice device, Range range, CloudView view, out Vector4 transform)
    {
        float right = view.X.X + view.X.Y;
        float bottom = view.Elevation.X + view.Elevation.Z;
        int firstX = (int)MathF.Floor(range.Start + Math.Min(view.X.X, right) * range.Width);
        int lastX = (int)MathF.Ceiling(range.Start + Math.Max(view.X.X, right) * range.Width);
        int firstY = Math.Max(10, range.Peak - (int)((AtmosphereCeiling - 1f) * range.Relief) - TerrainPadding);
        int lastY = (int)MathF.Ceiling(range.Sea - Math.Min(view.Elevation.X, bottom) * range.Relief) + TerrainPadding;
        int left = Math.Max(10, (firstX / TerrainPadding - 1) * TerrainPadding);
        int end = Math.Min(Main.maxTilesX - 10, (lastX / TerrainPadding + 2) * TerrainPadding);
        int floor = Math.Clamp(lastY, firstY + 1, Math.Min(range.Sea, Main.maxTilesY - 10));
        var bounds = new Rectangle(left, firstY, end - left, floor - firstY);
        bool created = _tileSurface is not { IsDisposed: false } texture || texture.Width != bounds.Width;
        if (created)
        {
            _tileSurface?.Dispose();
            _tileSurface = new Texture2D(device, bounds.Width, 1);
            _tileHeights = new Color[bounds.Width];
        }

        uint tick = Main.GameUpdateCount;
        if (created || bounds.Left != _tileSurfaceBounds.Left || bounds.Top != _tileSurfaceBounds.Top ||
            bounds.Bottom > _tileSurfaceBounds.Bottom + 4 ||
            unchecked(tick - _tileSurfaceTick) >= TerrainRefreshTicks)
        {
            Color[] heights = _tileHeights!;
            for (int i = 0; i < bounds.Width; i++)
            {
                int x = bounds.Left + i;
                // Absent columns carry the scan depth so interpolation fades towards open air.
                int height = bounds.Height * 2;
                int solid = 0;
                for (int y = bounds.Top; y < bounds.Bottom; y++)
                {
                    if (!WorldGen.SolidOrSlopedTile(x, y))
                        continue;

                    height = (y - bounds.Top) * 2 + (Main.tile[x, y].IsHalfBlock ? 1 : 0);
                    solid = 255;
                    break;
                }
                heights[i] = new Color(height >> 8, height & 255, solid);
            }

            _tileSurface!.SetData(heights);
            _tileSurfaceBounds = bounds;
            _tileSurfaceTick = tick;
        }

        transform = new Vector4((range.Start - bounds.Left) / (float)bounds.Width, range.Width / (float)bounds.Width,
            range.Sea - bounds.Top, range.Relief);
        return _tileSurface!;
    }

    private Color[] GetCloudBounds(Range range)
    {
        if (_profileRange == range && _cloudBounds is { } bounds)
            return bounds;

        int count = (range.Width + ProfileStep - 1) / ProfileStep + 1;
        var surface = new float[count];
        bool hasTemple = OlympusRangeWorldSystem.TryGetTempleBounds(
            out int templeLeft, out int templeRight, out int templeTop, out int templeBottom);
        Rectangle temple = hasTemple
            ? new Rectangle(templeLeft, templeTop, templeRight - templeLeft + 1, templeBottom - templeTop + 1)
            : Rectangle.Empty;
        for (int i = 0; i < count; i++)
        {
            int x = range.Start + (int)MathF.Round(i * range.Width / (float)(count - 1));
            surface[i] = FindSlopeHeight(x, range, temple);
        }

        // Spread clouds out from nearby ridges so their tops roll over the terrain.
        int reach = Math.Min(count - 1, 25);
        var roof = new float[count];
        for (int i = 0; i < count; i++)
        {
            for (int j = Math.Max(0, i - reach); j <= Math.Min(count - 1, i + reach); j++)
            {
                float distance = (i - j) / (float)reach;
                roof[i] = Math.Max(roof[i], surface[j] - .42f * distance * distance);
            }
        }

        bounds = new Color[count];
        for (int i = 0; i < count; i++)
        {
            float height = (surface[Math.Max(0, i - 1)] + 2f * surface[i] +
                surface[Math.Min(count - 1, i + 1)]) * .25f;
            float ridge = (roof[Math.Max(0, i - 1)] + 2f * roof[i] +
                roof[Math.Min(count - 1, i + 1)]) * .25f;
            float bottom = Math.Clamp(height - .23f, MinimumElevation, .67f);
            float top = MathHelper.Lerp(.72f, MaximumElevation, MathF.Pow(ridge, 1.20f));
            float x = range.Start + i * range.Width / (float)(count - 1);
            float mountainEdge = Math.Min(x - range.MountainStart, range.MountainEnd - x);
            float frost = MathHelper.SmoothStep(0f, 1f, mountainEdge / 62f) *
                MathHelper.SmoothStep(0f, 1f, (height - .33f) / .15f);
            bounds[i] = new Color(bottom / MaximumElevation, top / MaximumElevation, height / MaximumElevation, frost);
        }

        ReleaseSurfaceProfile();
        _profileRange = range;
        _cloudBounds = bounds;
        return bounds;
    }

    private static float FindSlopeHeight(int x, Range range, Rectangle temple)
    {
        // Sample the rock mass beneath the surface so small props and suspended islands
        // cannot drag the cloud bank away from the mountainside.
        for (int y = range.Peak; y < range.Sea; y++)
        {
            if (temple.Contains(x, y))
                continue;
            if (WorldGen.SolidTile(x, y) && WorldGen.SolidTile(x, y + 6) && WorldGen.SolidTile(x, y + 16))
                return (range.Sea - y) / (float)range.Relief;
        }

        return 0f;
    }
}

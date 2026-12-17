#nullable enable

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusMountainCloudSystem : ModSystem
{
    private const int ProfileStep = 12;
    private const float MinimumElevation = .40f;
    private const float MaximumElevation = 1.035f;
    private const float LowerFeather = .095f;
    private const float UpperFeather = .026f;
    private readonly record struct Range(int Start, int End, int Peak, int Sea)
    {
        internal int Width => End - Start;
        internal int Relief => Sea - Peak;
        internal float EdgeWidth => Math.Min(.36f, 260f / Width);
    }

    private readonly record struct CloudView(Vector4 X, Vector4 Elevation);

    private Asset<Effect>? _clouds;
    private Texture2D? _screenPixel;
    private Texture2D? _surfaceProfile;
    private Color[]? _cloudBounds;
    private Range? _profileRange;
    private float _exposure = 1f;
    private float _vision;
    private float _windTime;

    public override void Load()
    {
        if (!Main.dedServ)
            _clouds = Mod.Assets.Request<Effect>("Assets/Shaders/OlympusMountainClouds");
    }

    public override void ClearWorld()
    {
        ReleaseSurfaceProfile();
        _cloudBounds = null;
        _profileRange = null;
        _exposure = 1f;
        _vision = 0f;
        _windTime = 0f;
    }

    public override void Unload()
    {
        ReleaseSurfaceProfile();
        ReleaseScreenPixel();
    }

    private void ReleaseScreenPixel()
    {
        Texture2D? pixel = _screenPixel;
        _screenPixel = null;
        if (pixel != null)
            Main.QueueMainThreadAction(pixel.Dispose);
    }

    private void ReleaseSurfaceProfile()
    {
        Texture2D? profile = _surfaceProfile;
        _surfaceProfile = null;
        if (profile != null)
            Main.QueueMainThreadAction(profile.Dispose);
    }

    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu || Main.LocalPlayer is not { active: true } player ||
            !TryGetRange(out Range range))
            return;

        float targetVision = player.dead ? 0f : player.GetModPlayer<OlympusRangePlayer>().MountainCloudStrength;
        _vision = MathHelper.Lerp(_vision, targetVision, .24f);
        Point tile = player.Center.ToTileCoordinates();
        float elevation = (range.Sea - tile.Y) / (float)range.Relief;
        bool nearCloud = tile.X >= range.Start - 220 && tile.X <= range.End + 220 &&
            elevation > MinimumElevation - .10f && elevation < MaximumElevation + .10f;
        _exposure = MathHelper.Lerp(_exposure, nearCloud ? GetSkyExposure(tile) : 1f, .20f);

        // Integrating wind keeps a passing bank continuous when the wind changes.
        _windTime += MathHelper.Lerp(.46f, 1.54f, (Main.windSpeedCurrent + 1f) * .5f) / 60f;
    }

    internal float GetCloudStrength(Player player)
    {
        if (player.dead || !TryGetRange(out Range range))
            return 0f;

        Vector2 center = player.Center / 16f;
        float x = (center.X - range.Start) / range.Width;
        float elevation = (range.Sea - center.Y) / range.Relief;
        if (x <= 0f || x >= 1f || elevation <= MinimumElevation || elevation >= MaximumElevation)
            return 0f;

        Color[] profile = GetCloudBounds(range);
        float index = x * (profile.Length - 1);
        int left = Math.Min((int)index, profile.Length - 2);
        float fraction = index - left;
        float bottom = MathHelper.Lerp(profile[left].R, profile[left + 1].R, fraction) * MaximumElevation / 255f;
        float top = MathHelper.Lerp(profile[left].G, profile[left + 1].G, fraction) * MaximumElevation / 255f;
        float entering = MathHelper.SmoothStep(0f, 1f, (elevation - bottom) / LowerFeather);
        float leaving = MathHelper.SmoothStep(0f, 1f, (top - elevation) / UpperFeather);
        float edge = MathHelper.SmoothStep(0f, 1f, Math.Min(x, 1f - x) / range.EdgeWidth);
        float exposure = 1f;
        for (int offset = -4; offset <= 4; offset += 4)
        {
            bool blocked = false;
            for (int y = center.ToPoint().Y - 2; y >= Math.Max(10, (int)center.Y - 28); y -= 2)
            {
                if (!WorldGen.SolidTile((int)center.X + offset, y))
                    continue;
                blocked = true;
                break;
            }

            if (blocked)
                exposure -= 1f / 3f;
        }

        return entering * leaving * edge * MathHelper.SmoothStep(0f, 1f, exposure * 1.5f);
    }

    private static float GetSkyExposure(Point tile)
    {
        int blocked = 0;
        for (int offset = -6; offset <= 6; offset += 3)
        {
            for (int y = tile.Y - 2; y >= Math.Max(10, tile.Y - 42); y--)
            {
                if (!WorldGen.SolidTile(tile.X + offset, y))
                    continue;
                blocked++;
                break;
            }
        }

        // A single overhang or a steep slope leaves room for banks to pass.
        return 1f - MathHelper.SmoothStep(0f, 1f, (blocked - 2f) / 3f);
    }

    public override void PostDrawTiles()
    {
        if (Main.gameMenu || Main.mapFullscreen || _exposure < .004f ||
            _clouds is not { IsLoaded: true } asset || !TryGetRange(out Range range))
            return;

        SpriteBatch batch = Main.spriteBatch;
        GraphicsDevice device = batch.GraphicsDevice;
        if (TryGetView(device.Viewport, range, out CloudView view))
            Draw(batch, asset.Value, GetSurfaceProfile(device, range), view);
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) =>
        layers.Insert(0, new LegacyGameInterfaceLayer("Luxcinder: Olympus Cloud Vision", DrawVision, InterfaceScaleType.None));

    private bool DrawVision()
    {
        if (Main.gameMenu || Main.mapFullscreen || Main.LocalPlayer.dead ||
            _vision < .004f || _clouds is not { IsLoaded: true } asset)
            return true;

        SpriteBatch batch = Main.spriteBatch;
        batch.End();
        try
        {
            DrawScreen(batch, asset.Value, "OlympusCloudVision");
        }
        finally
        {
            batch.Begin();
        }
        return true;
    }

    private static bool TryGetRange(out Range range)
    {
        range = default;
        if (!OlympusRangeWorldSystem.TryGetRegion(out int start, out int end) ||
            !OlympusRangeWorldSystem.TryGetVerticalBounds(out int peak, out int rangeBase))
            return false;

        int sea = OlympusIsland.Active ? OlympusIsland.SeaLevel : rangeBase;
        if (OlympusIsland.Active)
        {
            start = 80;
            end = Main.maxTilesX - 80;
        }

        range = new Range(start, end, peak, sea);
        return range.Relief > 0;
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
        if (altitude + Math.Max(0f, drop) <= MinimumElevation || altitude + Math.Min(0f, drop) >= MaximumElevation)
            return false;

        view = new CloudView(new Vector4(originX, xSpan, 0f, range.EdgeWidth),
            new Vector4(altitude, 0f, drop, 0f));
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
            bounds[i] = new Color(bottom / MaximumElevation, top / MaximumElevation, 0f, 1f);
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

    private void Draw(SpriteBatch batch, Effect effect, Texture2D profile, CloudView view)
    {
        Color sky = Main.ColorOfTheSkies;
        float daylight = MathHelper.Lerp(.57f, 1f, sky.G / 255f);
        Vector3 light = new Vector3(.72f, .75f, .78f) * daylight;
        Vector3 shadow = new Vector3(.30f, .35f, .42f) * daylight;
        effect.Parameters["uViewX"].SetValue(view.X);
        effect.Parameters["uViewY"].SetValue(view.Elevation);
        effect.Parameters["uCloud"].SetValue(new Vector4(_windTime, _exposure, .5f / profile.Width, MaximumElevation));
        effect.Parameters["uBand"].SetValue(new Vector3(MinimumElevation, LowerFeather, UpperFeather));
        effect.Parameters["uSurfaceProfile"].SetValue(profile);
        effect.Parameters["uShadow"].SetValue(shadow);
        effect.Parameters["uLight"].SetValue(light);

        GraphicsDevice device = batch.GraphicsDevice;
        Texture previousTexture = device.Textures[1];
        SamplerState previousSampler = device.SamplerStates[1];
        try
        {
            DrawScreen(batch, effect, "OlympusMountainClouds");
        }
        finally
        {
            effect.Parameters["uSurfaceProfile"].SetValue((Texture2D?)null);
            device.Textures[1] = previousTexture;
            device.SamplerStates[1] = previousSampler;
        }
    }

    private void DrawScreen(SpriteBatch batch, Effect effect, string technique)
    {
        Viewport viewport = batch.GraphicsDevice.Viewport;
        Vector2 size = new(viewport.Width, viewport.Height);
        Vector2 center = Vector2.Transform(Main.LocalPlayer.Center - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
        float radius = 88f * Main.GameViewMatrix.Zoom.X;
        effect.Parameters["uSight"].SetValue(new Vector4(center, radius, _vision));
        effect.Parameters["uViewport"].SetValue(size);
        effect.CurrentTechnique = effect.Techniques[technique];
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, effect);
        try
        {
            batch.Draw(GetScreenPixel(batch.GraphicsDevice), new Rectangle(0, 0, viewport.Width, viewport.Height),
                new Rectangle(0, 0, 1, 1), Color.White);
        }
        finally
        {
            batch.End();
        }
    }

    private Texture2D GetScreenPixel(GraphicsDevice device)
    {
        if (_screenPixel is { IsDisposed: false } pixel)
            return pixel;

        pixel = new Texture2D(device, 1, 1, false, SurfaceFormat.Color);
        pixel.SetData(new[] { Color.White });
        _screenPixel = pixel;
        return pixel;
    }
}

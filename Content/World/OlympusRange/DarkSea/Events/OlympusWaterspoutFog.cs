using Luxcinder.Common.Graphics.Vfx;
using ReLogic.Content;
using Terraria.ModLoader;
using static Luxcinder.Content.World.OlympusRange.OlympusDarkSeaIncidents;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusWaterspoutFog(Asset<Effect> effect)
{
    private const int Side = 32;
    private const int Stride = Side + 2;
    private const int Columns = 8;
    private const int SurfaceSamples = 128;
    private static readonly Rectangle PixelSource = new(0, 0, 1, 1);
    private static readonly Vector4[] SpraySeeds = CreateSpraySeeds();
    private readonly Color[] _surfaceSamples = new Color[SurfaceSamples];
    private Texture2D _densityAtlas;
    private Texture2D _surfaceProfile;
    private (uint Tick, float Center, float Width, View Projection)? _surfaceFrame;

    private const int LargeHeight = 732;
    private const int SmallHeight = 550;

    internal readonly record struct View(Vector2 Foot, float Scale, float Near, float Depth, bool Layered);

    internal enum Layer { Background, SeaSpray }

    internal static View Project(WaterspoutPosition position, float observerX, bool layered = false)
    {
        float offset = position.X - observerX;
        float distance = Math.Abs(offset);
        float offshore = Fade(.10f, .78f, position.Offshore);
        float alongLane = Fade(300f, 2520f, distance);
        float depth = MathHelper.Lerp(alongLane * .68f, 1f, offshore);
        float near = (1f - Fade(.04f, .43f, position.Offshore)) * (1f - Fade(45f, 875f, distance));
        float scale = MathHelper.Lerp(.80f, .34f, depth);

        // Keep contact aligned with the boat inside the interaction range. The horizon drifts more slowly.
        const float uncompressedRange = LargeOuter;
        const float laneFalloff = 220f;
        float beyond = Math.Max(0f, distance - uncompressedRange);
        float laneOffset = MathF.CopySign(Math.Min(distance, uncompressedRange) +
            laneFalloff * beyond / (laneFalloff + beyond), offset);
        float horizonOffset = offset * .41f / (1f + distance / 2200f);
        float worldX = observerX + MathHelper.Lerp(laneOffset, horizonOffset, Fade(.25f, .82f, position.Offshore));
        // Only the layered sea has a projected horizon above the waterline.
        float reach = layered ? OlympusLayeredSea.HorizonDistance - 12f : 0f;
        return new View(new Vector2(worldX, Surface - reach * MathF.Pow(depth, 1.25f)), scale, near, depth, layered);
    }

    private static float MainScale(bool big, View projection) =>
        projection.Scale + (big ? .26f : .14f) * MathF.Pow(projection.Near, 1.42f);

    private static int Height(bool big, float scale) => (int)MathF.Ceiling((big ? LargeHeight : SmallHeight) * scale);

    private static float CloudJoinHeight(bool big, int height) => Math.Min(height * .72f, big ? 390f : 325f);

    internal static Vector4 CloudOverhead(OlympusDarkSeaIncidents state, float observerX, bool layered, float horizonY)
    {
        View projection = Project(state.SpoutPosition, observerX, layered);
        bool big = state.IsLargeSpout;
        float scale = MainScale(big, projection);
        float join = CloudJoinHeight(big, Height(big, scale));
        return new Vector4(projection.Foot.X, horizonY - projection.Foot.Y + join,
            (big ? 560f : 480f) * scale, state.Direction * state.SpoutCloudCover);
    }

    private static int HalfWidth(bool big, float scale) =>
        (int)MathF.Ceiling((big ? 315f : 185f) * scale);

    private static float ForegroundOpacity(float depth) => 1f - Fade(.10f, .51f, depth);

    private static float SprayAmount(OlympusDarkSeaIncidents state, float depth) =>
        Fade(state.IsLargeSpout ? .65f : .35f, state.IsLargeSpout ? 6f : 4.6f, state.Seconds) *
        (1f - Fade(.55f, 1f, state.SpoutBreakup)) * MathHelper.Lerp(1f, .46f, depth);

    private static float SurfaceSpray(float spray, View view) =>
        spray * (1f - Fade(.035f, .42f, view.Depth)) * ForegroundOpacity(view.Depth) * Fade(.04f, .45f, view.Near);

    internal static Vector4 SubmergedVortex(OlympusDarkSeaIncidents state, float observerX)
    {
        if (state.Kind is not (Incident.LargeSpout or Incident.SmallSpout)) return Vector4.Zero;
        bool big = state.IsLargeSpout;
        View view = Project(state.SpoutPosition, observerX);
        float strength = SurfaceSpray(SprayAmount(state, view.Depth), view) * (big ? 1f : .46f);
        if (strength <= .003f) return Vector4.Zero;
        float width = HalfWidth(big, MainScale(big, view)) * (big ? .45f : .39f);
        return new Vector4(view.Foot.X, width, strength, state.Seconds * state.Direction);
    }

    internal void Draw(SpriteBatch batch, Texture2D pixel, Matrix transform, Vector2 camera, View projection,
        Rectangle visible, float night, OlympusDarkSeaIncidents state, Layer layer)
    {
        bool big = state.IsLargeSpout;
        float depth = projection.Depth;
        float near = projection.Near;
        float time = state.Seconds;
        float grow = state.SpoutGrowth;
        float breakup = state.SpoutBreakup;
        float dissolve = 1f - Fade(.72f, 1f, breakup);
        float condensation = Fade(0f, .16f, grow) * (.46f + .54f * grow) * (1f - .64f * breakup) * dissolve;
        float spray = SprayAmount(state, depth);
        bool background = layer == Layer.Background;
        float seaSpray = layer switch
        {
            Layer.SeaSpray => SurfaceSpray(spray, projection),
            Layer.Background => spray * (1f - ForegroundOpacity(depth)) *
                MathHelper.Lerp(.91f, .63f, depth) * (projection.Layered ? 1f : .62f),
            _ => 0f
        };
        float storm = state.SpoutCloudCover;
        Vector2 foot = projection.Foot - camera;
        float scale = MainScale(big, projection);
        int halfWidth = HalfWidth(big, scale);
        int height = Height(big, scale);
        int upper = (int)MathF.Ceiling(height * 1.08f);
        int lower = (int)MathF.Ceiling(height * .14f);
        var bounds = new Rectangle((int)foot.X - halfWidth, (int)foot.Y - upper, halfWidth * 2, upper + lower);
        bool drawColumn = background && bounds.Intersects(visible) && (condensation > .003f || spray > .003f);
        if (!drawColumn && seaSpray <= .003f) return;
        float tip = MathHelper.Lerp(big ? .73f : .79f, -.055f, grow) + breakup * (big ? .37f : .50f);
        float ceiling = 1.09f - breakup * .10f;
        // Keep the cloud base in the sky over the boat as the projected funnel grows past the viewport.
        float joinHeight = CloudJoinHeight(big, height);
        float joinFeather = Math.Clamp(height * .23f, 40f, 150f) / height;
        float steps = VfxSystem.Settings.Quality switch
        {
            VfxQuality.Low => 7f,
            VfxQuality.Balanced => 11f,
            VfxQuality.Cinematic => 22f,
            _ => 16f
        };

        float horizontalLight = Main.dayTime
            ? MathHelper.Lerp(-.70f, .70f, (float)(Main.time / Main.dayLength))
            : -.50f;
        Vector3 sky = Vector3.Lerp(new(.194f, .224f, .259f), new(.064f, .079f, .105f), night);
        Vector3 light = Vector3.Lerp(new(.36f, .386f, .414f), new(.20f, .239f, .287f), night);
        sky += Vector3.Lerp(new(.085f, .10f, .12f), new(.034f, .044f, .061f), night) * depth;
        light *= MathHelper.Lerp(1f, .67f, depth);

        Effect fog = effect.Value;
        _densityAtlas ??= CreateDensityAtlas(batch.GraphicsDevice);
        fog.Parameters["uNoise"].SetValue(_densityAtlas);
        fog.Parameters["uFlow"].SetValue(new Vector4(time, state.Direction, condensation, steps));
        fog.Parameters["uShape"].SetValue(new Vector4(tip, ceiling, spray, big ? 1f : 0f));
        fog.Parameters["uAmbient"].SetValue(sky);
        fog.Parameters["uScatter"].SetValue(new Vector4(light, horizontalLight));
        fog.Parameters["uDistanceHaze"].SetValue(depth);
        OlympusSeaSurfaceLighting.Apply(fog);
        state.TryGetSpoutLightning(out var lightning);
        float flash = lightning.Flash * VfxSystem.Settings.FlashGain;

        if (drawColumn || seaSpray > .003f)
        {
            SampleSurface(batch.GraphicsDevice, (int)foot.X + camera.X, halfWidth, projection);
            fog.Parameters["uSurfaceProfile"].SetValue(_surfaceProfile);
            fog.Parameters["uWaterline"].SetValue(new Vector4(OlympusStormSea.MaxLift, depth,
                Surface - projection.Foot.Y, 1f / SurfaceSamples));
            fog.Parameters["uWeather"].SetValue(new Vector4(breakup, near, height, storm));
            fog.Parameters["uCloudJoin"].SetValue(new Vector2(joinHeight / height, joinFeather));
            fog.Parameters["uLightning"].SetValue(new Vector4(0f, flash, 0f, 0f));
            if (drawColumn)
                DrawPass(batch, pixel, fog, "Column", transform, bounds);

            if (seaSpray > .003f)
            {
                float size = MathF.Sqrt(scale) * MathHelper.Lerp(.60f, 1f, spray);
                int rise = (int)MathF.Ceiling((big ? 106f : 48f) * size * MathHelper.Lerp(1f, .70f, depth));
                int below = (int)MathF.Ceiling((big ? 62f : 32f) * size);
                int above = rise + (int)OlympusStormSea.MaxLift;
                var surface = new Rectangle(bounds.X, (int)foot.Y - above, bounds.Width, above + below);
                fog.Parameters["uBreakers"].SetValue(new Vector4(above, below, rise, seaSpray));
                DrawPass(batch, pixel, fog, "BreakingWater", transform, surface);
                float particles = seaSpray * (1f - Fade(.20f, .72f, depth));
                if (particles > .003f)
                    DrawSpray(batch, pixel, transform, foot, halfWidth, state, depth,
                        rise, size, particles, night, flash, steps);
            }
        }
    }

    private void SampleSurface(GraphicsDevice device, float center, float halfWidth, View view)
    {
        // Pack the rendered wave height, breaking intensity and open-water mask for both passes.
        var frame = (Main.GameUpdateCount, center, halfWidth, view);
        if (_surfaceFrame == frame) return;
        _surfaceProfile ??= new Texture2D(device, SurfaceSamples, 1);
        Vector3 phases = OlympusStormSea.Phases;
        for (int i = 0; i < SurfaceSamples; i++)
        {
            float x = center + MathHelper.Lerp(-halfWidth, halfWidth, i / (SurfaceSamples - 1f));
            float storm = OlympusDarkSeaWeather.StormAt(x);
            float lift = OlympusStormSea.LiftAt(x, phases, storm);
            float breaking = OlympusStormSea.BreakingAt(x, phases, storm);
            float water = OlympusDarkSeaWaterDepth.OpenWater(x, Surface, view.Layered) ? 1f : 0f;
            float contactLift = view.Layered ? OlympusLayeredSea.OffshoreLift(lift, Surface - view.Foot.Y) :
                lift * (1f - view.Depth);
            _surfaceSamples[i] = new Color(lift / OlympusStormSea.MaxLift, breaking, water,
                contactLift / OlympusStormSea.MaxLift);
        }
        _surfaceProfile.SetData(_surfaceSamples);
        _surfaceFrame = frame;
    }

    private void DrawSpray(SpriteBatch batch, Texture2D pixel, Matrix transform, Vector2 foot, float halfWidth,
        OlympusDarkSeaIncidents state, float depth, float rise, float size, float spray, float night, float flash, float steps)
    {
        bool big = state.IsLargeSpout;
        float time = state.Seconds;
        Color foam = Color.Lerp(new Color(202, 228, 236), new Color(122, 154, 181), night);
        foam = Color.Lerp(foam, new Color(215, 233, 255), .55f * flash);
        int count = (int)((big ? 74f : 32f) * MathHelper.Lerp(.56f, 1.45f, steps / 22f));
        float spread = (big ? .83f : .58f) * MathHelper.Lerp(.67f, 1f, spray);
        float gust = state.Direction * spread * .16f;

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, transform);
        try
        {
            for (int i = 0; i < count; i++)
            {
                Vector4 seed = SpraySeeds[i];
                float side = (i & 1) == 0 ? 1f : -1f;
                float age = (time * MathHelper.Lerp(.75f, 2.25f, seed.Y) + seed.X) % 1f;
                bool rising = i % 3 == 0;
                float source = spread * side * MathHelper.Lerp(.18f, rising ? .63f : .82f, seed.Z);
                float travel = rising ? -.87f * source : side * spread * .14f;
                float across = source + (travel + gust * age) * age;
                float power = rise * MathHelper.Lerp(.19f, rising ? 1.23f : .91f, seed.W);
                float height = power * (rising ? age : 4f * age * (1f - age));
                float sample = MathHelper.Clamp(.5f + across * .5f, 0f, 1f) * (SurfaceSamples - 1);
                int left = Math.Min((int)sample, SurfaceSamples - 2);
                Color a = _surfaceSamples[left];
                Color b = _surfaceSamples[left + 1];
                float water = MathHelper.Lerp(a.B, b.B, sample - left) / 255f;
                if (water < .5f) continue;

                float wave = OlympusStormSea.MaxLift * MathHelper.Lerp(a.A, b.A, sample - left) / 255f;
                Vector2 at = new(across * halfWidth, height + wave);
                float alpha = Fade(.02f, .19f, age) * (1f - Fade(.54f, .98f, age)) *
                    spray * MathHelper.Lerp(.34f, .89f, seed.W);
                Vector2 velocity = new((travel + 2f * gust * age) * halfWidth,
                    -power * (rising ? 1f : 4f - 8f * age));
                float length = MathHelper.Lerp(1.4f, 6.6f, seed.Y) * size;
                Vector2 position = foot + new Vector2(at.X, -at.Y);
                Color lit = OlympusSeaSurfaceLighting.LightSpray(foam, position + Main.screenPosition,
                    16f + depth * 290f, ref alpha);
                batch.Draw(pixel, position, PixelSource, lit * alpha,
                    velocity.ToRotation(), new Vector2(.5f), new Vector2(length, 1f), SpriteEffects.None, 0f);
            }
        }
        finally { batch.End(); }
    }

    private static Vector4[] CreateSpraySeeds()
    {
        Random random = new(0x67423);
        Vector4[] seeds = new Vector4[108];
        for (int i = 0; i < seeds.Length; i++)
            seeds[i] = new Vector4(random.NextSingle(), random.NextSingle(), random.NextSingle(), random.NextSingle());
        return seeds;
    }

    private static void DrawPass(SpriteBatch batch, Texture2D pixel, Effect fog, string technique,
        Matrix transform, Rectangle bounds)
    {
        fog.CurrentTechnique = fog.Techniques[technique];
        Vector2 world = Main.screenPosition + new Vector2(bounds.X, bounds.Y);
        fog.Parameters["uBoatFogArea"].SetValue(new Vector4(world.X,
            world.Y - OlympusDarkSeaWaterDepth.SurfaceWorldY, bounds.Width * pixel.Width, bounds.Height * pixel.Height));
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, fog, transform);
        try { batch.Draw(pixel, bounds, PixelSource, Color.White); }
        finally { batch.End(); }
    }

    internal void Dispose()
    {
        if (_densityAtlas is { } atlas) Main.QueueMainThreadAction(atlas.Dispose);
        if (_surfaceProfile is { } surface) Main.QueueMainThreadAction(surface.Dispose);
        _densityAtlas = null;
        _surfaceProfile = null;
        _surfaceFrame = null;
    }

    private static Texture2D CreateDensityAtlas(GraphicsDevice device)
    {
        byte[] volume = new byte[Side * Side * Side];
        new Random(0x5A67A).NextBytes(volume);
        int width = Stride * Columns;
        int height = Stride * Side / Columns;
        Color[] texels = new Color[width * height];
        for (int z = 0; z < Side; z++)
        {
            int left = z % Columns * Stride;
            int top = z / Columns * Stride;
            int first = z * Side * Side;
            int next = (z + 1) % Side * Side * Side;
            for (int y = 0; y < Stride; y++)
            for (int x = 0; x < Stride; x++)
            {
                int xy = ((y + Side - 1) % Side) * Side + (x + Side - 1) % Side;
                texels[(top + y) * width + left + x] = new Color(volume[first + xy], volume[next + xy], (byte)0, (byte)255);
            }
        }
        Texture2D atlas = new(device, width, height);
        atlas.SetData(texels);
        return atlas;
    }
}

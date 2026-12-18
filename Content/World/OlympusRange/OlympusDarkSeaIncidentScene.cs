using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ModLoader;
using static Luxcinder.Content.World.OlympusRange.OlympusDarkSeaIncidents;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusDarkSeaIncidentScene : ModSystem
{
    private static readonly Rectangle PixelSource = new(0, 0, 1, 1);
    private OlympusWaterspoutFog _spoutFog;
    private Texture2D _stroke;
    private uint? _lastSpoutSplash;
    private uint _thunderIncident;
    private int _lastThunder = -1;

    public override void Load()
    {
        _spoutFog = new OlympusWaterspoutFog(Mod.Assets.Request<Effect>("Assets/Shaders/OlympusWaterspoutFog"));
    }

    public override void Unload()
    {
        _spoutFog?.Dispose();
        _spoutFog = null;
        if (_stroke is { } stroke) Main.QueueMainThreadAction(stroke.Dispose);
        _stroke = null;
    }

    public override void ClearWorld()
    {
        _lastSpoutSplash = null;
        _thunderIncident = 0;
        _lastThunder = -1;
    }

    public override void PostUpdateEverything()
    {
        var state = Current;
        Player rider = Main.LocalPlayer;
        if (!OlympusDarkSea.At(rider.Center.X) || Main.gameMenu || !rider.active || rider.dead) return;

        PlaySpoutThunder(state, rider);
        if (!state.IsLargeSpout || state.Serial == _lastSpoutSplash || Math.Abs(rider.Center.Y - Surface) > 175f ||
            !state.TryGetActiveSpout(out var spout) || Math.Abs(rider.Center.X - spout.X) >= LargeOuter) return;

        _lastSpoutSplash = state.Serial;
        SoundEngine.PlaySound(SoundID.SplashWeak with { Volume = .45f, Pitch = -.47f }, new Vector2(spout.X, Surface));
    }

    private void PlaySpoutThunder(OlympusDarkSeaIncidents state, Player rider)
    {
        if (_thunderIncident != state.Serial)
        {
            _thunderIncident = state.Serial;
            _lastThunder = -1;
        }
        if (!state.TryGetSpoutLightning(out var lightning) || _lastThunder == lightning.Strike) return;

        var position = state.SpoutPosition;
        var projection = OlympusWaterspoutFog.Project(position, rider.Center.X);
        int delay = (int)MathHelper.Lerp(6f, 47f, projection.Depth);
        if (lightning.Age < delay || lightning.Age > delay + 4) return;
        float distance = Math.Abs(rider.Center.X - position.X);
        float volume = MathHelper.Lerp(.82f, .19f, projection.Depth) * (1f - Fade(2700f, 6200f, distance));
        volume *= 1f - Fade(5f, 280f, rider.Center.Y - Surface);
        if (volume <= .02f) return;
        _lastThunder = lightning.Strike;
        float pitch = MathHelper.Lerp(-.04f, -.43f, projection.Depth) + (lightning.Shape - .5f) * .16f;
        SoundEngine.PlaySound(SoundID.Thunder with { Volume = volume, Pitch = pitch },
            new Vector2(projection.Foot.X, rider.Center.Y - 90f));
    }

    internal void Draw(SpriteBatch batch, Texture2D rainAtlas, Vector2 camera, Matrix view, Vector2 tl, Vector2 br, bool layered)
    {
        var state = Current;
        if (state.Kind == Incident.None || tl.Y > Surface + 110f) return;
        if (state.Kind is Incident.SmallSpout or Incident.LargeSpout)
        {
            DrawSpout(batch, camera, view, tl, br, state, OlympusWaterspoutFog.Layer.SeaSpray, layered);
            return;
        }
        float night = OlympusDarkSea.NightAmount();
        EnsureStroke(batch.GraphicsDevice);

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        try
        {
            if (state.Drift)
            {
                DriftPose pose = state.DriftTransform;
                if (Visible(pose.Center.X, 90f, tl.X, br.X))
                    DrawDrift(batch, pose, camera, night, state);
            }
            else if (state.Kind == Incident.Typhoon)
            {
                for (int i = 0; i < 4; i++)
                    if (state.TryWave(i, out float x, out float power, out bool impact, out int wind) &&
                        Visible(x, 160f, tl.X, br.X))
                    {
                        float crest = layered ? Surface - OlympusStormSea.LiftAt(x) : Surface;
                        DrawBreaker(batch, rainAtlas, new Vector2(x, crest) - camera, state.Seconds, wind, power, impact, night);
                    }
            }
        }
        finally { batch.End(); }
    }

    internal void DrawSpoutBackground(SpriteBatch batch, OlympusWaterspoutFog.Layer layer, bool layered)
    {
        var state = Current;
        if (Main.mapFullscreen || !Main.LocalPlayer.active ||
            state.Kind is not (Incident.SmallSpout or Incident.LargeSpout)) return;
        Viewport viewport = batch.GraphicsDevice.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0) return;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 camera = Main.screenPosition;
        var (tl, br) = OlympusDarkSeaRain.WorldBounds(viewport, view, camera);
        if (tl.Y > Surface + 110f) return;

        batch.End();
        try { DrawSpout(batch, camera, view, tl, br, state, layer, layered); }
        finally
        {
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
                DepthStencilState.None, Main.Rasterizer, null, view);
        }
    }

    private void DrawSpout(SpriteBatch batch, Vector2 camera, Matrix view, Vector2 tl, Vector2 br,
        OlympusDarkSeaIncidents state, OlympusWaterspoutFog.Layer layer, bool layered)
    {
        var projection = OlympusWaterspoutFog.Project(state.SpoutPosition, Main.LocalPlayer.Center.X, layered);
        Vector2 first = (tl - camera).Floor();
        Vector2 last = br - camera;
        Rectangle visible = new((int)first.X, (int)first.Y,
            (int)MathF.Ceiling(last.X - first.X), (int)MathF.Ceiling(last.Y - first.Y));
        GraphicsDevice device = batch.GraphicsDevice;
        EnsureStroke(device);
        Texture noise = device.Textures[1];
        Texture surface = device.Textures[2];
        SamplerState noiseSampler = device.SamplerStates[1];
        SamplerState surfaceSampler = device.SamplerStates[2];
        try { _spoutFog.Draw(batch, _stroke, view, camera, projection, visible, OlympusDarkSea.NightAmount(), state, layer); }
        finally
        {
            device.Textures[1] = noise;
            device.Textures[2] = surface;
            device.SamplerStates[1] = noiseSampler;
            device.SamplerStates[2] = surfaceSampler;
        }
    }

    private void EnsureStroke(GraphicsDevice device)
    {
        if (_stroke != null) return;
        _stroke = new Texture2D(device, 1, 1);
        _stroke.SetData(new[] { Color.White });
    }

    private static bool Visible(float x, float reach, float left, float right) => x + reach > left && x - reach < right;

    private void DrawBreaker(SpriteBatch batch, Texture2D rainAtlas, Vector2 at, float time,
        int wind, float power, bool impact, float night)
    {
        Color crest = Color.Lerp(impact ? new Color(221, 242, 252) : new Color(227, 198, 150),
            impact ? new Color(145, 187, 222) : new Color(211, 178, 135), night);
        Color depth = Color.Lerp(new Color(31, 73, 107), new Color(10, 35, 58), night);
        DrawMist(batch, rainAtlas, OlympusRainAtlas.Mist, at + new Vector2(-wind * 16f, impact ? -13f : -6f),
            impact ? 214 : 160, impact ? 48 : 27, crest * (power * (impact ? .62f : .36f)));
        for (int row = 0; row < 3; row++)
        {
            for (int i = 0; i < 22; i++)
            {
                float u = (i + .27f) / 22f;
                float noise = Noise(i + row * 43 + 5);
                float x = at.X + (u - .5f) * (146f + row * 24f) - wind * row * 17f;
                float ridge = MathF.Sin(u * MathHelper.Pi) * (.68f + .32f * MathF.Sin(u * 14f + time * 9f));
                float hump = ridge * (impact ? (24f - row * 4.5f) : 8.8f);
                float y = at.Y - 4f + row * (4f + row) - hump + MathF.Sin(time * 13f + i * .41f + row) * 1.4f;
                float mark = (2f + noise * 11f) * (.46f + .54f * MathF.Sin(u * MathHelper.Pi));
                Vector2 p = new(x, y);
                Line(batch, p + new Vector2(-2f, 2f), p + new Vector2(mark, 3f), depth * (power * .56f));
                Line(batch, p, p + new Vector2(mark, impact ? (noise - .3f) * 2f : 0f),
                    crest * (power * (.56f + noise * .39f) * (1f - row * .15f)));
            }
        }
        if (!impact) return;
        for (int i = 0; i < 35; i++)
        {
            float life = Fraction(time * (1.3f + Noise(i + 71)) + Noise(i + 227));
            Vector2 mark = at + new Vector2((Noise(i + 32) - .5f) * 151f + wind * life * 17f,
                -2f - MathF.Sin(life * MathHelper.Pi) * (6f + 28f * Noise(i + 191)));
            Line(batch, mark, mark + new Vector2(wind * (1.8f + life * 3.2f), -.7f),
                crest * (power * (1f - life) * .77f));
        }
    }

    private void DrawDrift(SpriteBatch batch, DriftPose pose, Vector2 camera, float night, OlympusDarkSeaIncidents state)
    {
        Color world = Color.Lerp(new Color(250, 249, 240), new Color(151, 156, 186), night);
        Color water = Color.Lerp(new Color(126, 183, 239), new Color(76, 105, 164), night);
        Vector3 phases = OlympusStormSea.Phases;
        float x = pose.Center.X;
        float level = DriftWaterlineAt(x, phases);
        float submerged = Math.Max(0f, pose.Center.Y - level - 3f);
        float time = state.Seconds;

        if (state.Kind == Incident.Driftwood)
            DrawVanillaTree(batch, pose, camera, phases, world, water, state.Remaining);
        else
            DrawVanillaSod(batch, pose, camera, phases, world, water, state.SodMask);

        if (submerged > 22f || state.Remaining == 0) return;
        Color foam = Color.Lerp(new Color(221, 245, 249), new Color(129, 173, 205), night);
        float slope = (DriftWaterlineAt(x + 40f, phases) - DriftWaterlineAt(x - 40f, phases)) / 80f;
        Vector2 waterline = new Vector2(x, level + 4f) - camera;
        float weight = .77f * (1f - submerged / 29f);
        DrawFoam(batch, waterline, 51f, 4.5f, time * .72f, foam, water * .53f, weight, 28, slope);
        float trail = 7f * state.Direction;
        DrawFoam(batch, waterline + new Vector2(trail, 5f + trail * slope), 64f, 7f,
            time * .42f, foam, water * .38f, weight * .36f, 21, slope);
    }

    private static void DrawVanillaTree(SpriteBatch batch, DriftPose pose, Vector2 camera, Vector3 phases,
        Color air, Color water, int remaining)
    {
        Main.instance.LoadTiles(TileID.Trees);
        Texture2D trunk = TextureAssets.Tile[TileID.Trees].Value;
        // These are the ordinary forest tree frames used by GrowTree and DrawTrees.
        DrawFrame(new Rectangle(44, 132, 20, 20), -25, -8);
        DrawFrame(new Rectangle(22, 132, 20, 20), 7, -8);
        DrawFrame(new Rectangle(88, 132, 20, 20), -9, -8);

        bool crown = remaining > TreeCrownThreshold;
        Rectangle upperTrunk = crown ? new Rectangle(0, 22, 20, 20) : new Rectangle(0, 198, 20, 20);
        DrawFrame(upperTrunk, -9, -24);
        if (!crown) return;
        DrawFrame(new Rectangle(0, 44, 20, 20), -9, -40);
        DrawFrame(new Rectangle(22, 198, 20, 20), -9, -56);
        Texture2D canopy = TextureAssets.TreeTop[0].Value;
        batch.Draw(canopy, pose.ToWorld(new Vector2(0f, -40f)) - camera, new Rectangle(0, 0, 80, 80),
            air, pose.Rotation, new Vector2(40f, 80f), 1f, SpriteEffects.None, 0f);

        void DrawFrame(Rectangle source, int x, int y) =>
            DrawWetSprite(batch, trunk, source, new Vector2(x, y), pose, camera, phases, air, water);
    }

    private static void DrawVanillaSod(SpriteBatch batch, DriftPose pose, Vector2 camera, Vector3 phases,
        Color air, Color water, int mask)
    {
        Main.instance.LoadTiles(TileID.Grass);
        Main.instance.LoadTiles(TileID.Dirt);
        Texture2D grass = TextureAssets.Tile[TileID.Grass].Value;
        Texture2D dirt = TextureAssets.Tile[TileID.Dirt].Value;
        const int tile = 16;
        for (int cell = 0; cell < SodCellCount; cell++)
        {
            if ((mask & 1 << cell) != 0) continue;
            Rectangle box = SodCell(cell);
            for (int part = 0; part < 2; part++)
            {
                int column = 2 * cell + part;
                bool capLeft = part == 0 && (cell == 0 || (mask & 1 << (cell - 1)) != 0);
                bool capRight = part == 1 && (cell == SodCellCount - 1 || (mask & 1 << (cell + 1)) != 0);
                int variant = (column * 7 + 1) % 3;
                Vector2 top = new(box.Left + part * tile, box.Top + (column is 0 or 7 ? 4 : 0));
                Point grassFrame = capLeft ? new Point(0, 54) : capRight ? new Point(18, 54)
                    : new Point(18 + 18 * variant, 0);
                DrawWetSprite(batch, grass, new Rectangle(grassFrame.X, grassFrame.Y, tile, tile),
                    top, pose, camera, phases, air, water);
                int lowerHeight = column is 0 or 7 ? 8 : 16;
                Point dirtFrame = capLeft ? new Point(0, 72) : capRight ? new Point(18, 72)
                    : new Point(18 + 18 * variant, 36);
                DrawWetSprite(batch, dirt, new Rectangle(dirtFrame.X, dirtFrame.Y, tile, lowerHeight),
                    top + Vector2.UnitY * tile, pose, camera, phases, air, water);
            }
        }
    }

    private static void DrawWetSprite(SpriteBatch batch, Texture2D tex, Rectangle src, Vector2 top,
        DriftPose pose, Vector2 camera, Vector3 phases, Color air, Color water)
    {
        Vector2 mid = pose.ToWorld(top + Vector2.UnitX * (src.Width * .5f));
        float level = DriftWaterlineAt(mid.X, phases);
        int dry = Math.Clamp((int)((level - mid.Y) / pose.VerticalScale), 0, src.Height);
        if (dry > 0)
            batch.Draw(tex, pose.ToWorld(top) - camera, new Rectangle(src.X, src.Y, src.Width, dry),
                air, pose.Rotation, Vector2.Zero, 1f, SpriteEffects.None, 0f);
        int wet = src.Height - dry;
        if (wet > 0)
            batch.Draw(tex, pose.ToWorld(top + new Vector2(0f, dry)) - camera,
                new Rectangle(src.X, src.Y + dry, src.Width, wet),
                water * .69f, pose.Rotation, Vector2.Zero, 1f, SpriteEffects.None, 0f);
    }

    private void DrawFoam(SpriteBatch batch, Vector2 center, float rx, float ry, float time,
        Color crest, Color ink, float strength, int density, float slope = 0f)
    {
        if (strength < .005f) return;
        for (int i = 0; i < density; i++)
        {
            float a = (i + Noise(i + 91) * .48f) * MathHelper.TwoPi / density + time * .82f;
            float n = Noise(i + 43);
            float d = .94f + .055f * n + .033f * MathF.Sin(a * 7f + time * 2f);
            float x = MathF.Cos(a) * rx * d;
            Vector2 p = center + new Vector2(x, MathF.Sin(a) * ry * d + x * slope);
            float width = 2.4f + n * (rx > 100f ? 12f : 8f);
            float bright = strength * (.48f + .52f * n) * (.84f + .16f * MathF.Sin(a));
            Vector2 line = new(width, (Noise(i + 51) - .5f) * 1.9f + width * slope);
            Line(batch, p + Vector2.UnitY * 2f, p + line + Vector2.UnitY * 2f, ink * (bright * .61f));
            Line(batch, p, p + line, crest * bright);
        }
    }

    private static void DrawMist(SpriteBatch batch, Texture2D atlas, Rectangle source, Vector2 center,
        int width, int height, Color tint)
    {
        Rectangle bounds = new((int)center.X - width / 2, (int)center.Y - height / 2, width, height);
        batch.Draw(atlas, bounds, source, tint);
    }

    private void Line(SpriteBatch batch, Vector2 a, Vector2 b, Color tint)
    {
        Vector2 delta = b - a;
        batch.Draw(_stroke, a.Floor(), PixelSource, tint, delta.ToRotation(), Vector2.Zero,
            new Vector2(delta.Length(), 1f), SpriteEffects.None, 0f);
    }

    private static float Fraction(float x) => x - MathF.Floor(x);
    private static float Noise(int seed)
    {
        uint n = unchecked((uint)seed * 747796405u + 2891336453u);
        n = unchecked(((n >> (int)((n >> 28) + 4)) ^ n) * 277803737u);
        return (n & 0x00ffffffu) / 16777215f;
    }
}

using Luxcinder.Common.Graphics.Vfx;
using ReLogic.Content;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed class OlympusCrossingRain : ModSystem
{
    private const float SeaSurface = OlympusCrossingWaterDepth.SurfaceWorldY;
    private const float SurfaceReach = 106f;
    private const float SpawnMargin = 96f;
    private static readonly Color LightningTint = new(203, 223, 248);
    private static readonly Color SprayTint = new(171, 210, 222);

    private readonly RainLayer[] _layers =
    [
        new(1100, 1770f, 8f, 16f, 1.55f, .30f, new Color(116, 155, 182), 0f, 24f, .13f),
        new(820, 2420f, 13f, 25f, 2.15f, .53f, new Color(162, 198, 216), 8f, 65f, .29f),
        new(385, 5700f, 20f, 42f, 2.9f, .71f, new Color(195, 223, 233), 40f, SurfaceReach, .64f),
    ];
    private readonly Impact[] _impacts = new Impact[520];
    private readonly OlympusSurfaceFoam _surfaceFoam = new();
    private OlympusNightSeaFog _seaFog;
    private Texture2D _atlas;
    private Random _random = new(0x3A91);
    private ulong _lastTick;
    private int _nextImpact;
    private float _seconds;
    private float _wind;
    private float _drift;
    private float _lightningX;
    private bool _lightningActive;
    private bool _seeded;

    public override void Load()
    {
        _seaFog = new OlympusNightSeaFog(
            Mod.Assets.Request<Effect>("Assets/Shaders/OlympusNightSeaFog", AssetRequestMode.ImmediateLoad),
            Mod.Assets.Request<Texture2D>("Assets/Textures/Procedural/PortalVolumeNoise"));
        On_Main.DrawRain += DrawVanillaRain;
        On_Main.DrawSunAndMoon += DrawCelestialBodies;
        On_Main.DrawDust += DrawWeather;
    }

    public override void Unload()
    {
        On_Main.DrawRain -= DrawVanillaRain;
        On_Main.DrawSunAndMoon -= DrawCelestialBodies;
        On_Main.DrawDust -= DrawWeather;
        if (_atlas is { } atlas)
            Main.QueueMainThreadAction(atlas.Dispose);
        _atlas = null;
        _seaFog?.Dispose();
        _seaFog = null;
    }

    private static void DrawVanillaRain(On_Main.orig_DrawRain orig, Main game)
    {
        if (Main.gameMenu || !OlympusCrossing.Active)
            orig(game);
    }

    private static void DrawCelestialBodies(On_Main.orig_DrawSunAndMoon orig, Main game, Main.SceneArea sceneArea,
        Color moon, Color sun, float mushroomInfluence)
    {
        float cover = !Main.gameMenu && !Main.mapFullscreen && OlympusCrossing.Active
            ? OlympusCrossingWeather.StormAt(Main.LocalPlayer.Center.X)
            : 0f;
        orig(game, sceneArea, moon * (1f - cover * .86f), sun * (1f - cover * .96f), mushroomInfluence);
    }

    public override void OnWorldUnload()
    {
        ResetParticles();
        _surfaceFoam.Clear();
        _seconds = _wind = _drift = 0f;
        _random = new Random(0x3A91);
    }

    public override void PostUpdateEverything()
    {
        if (OlympusCrossing.Active)
            _surfaceFoam.Update();
    }

    internal void DrawSeaBeforePlayers(SpriteBatch batch)
    {
        Viewport viewport = batch.GraphicsDevice.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0) return;

        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        Vector2 camera = Main.screenPosition;
        var (topLeft, bottomRight) = WorldBounds(viewport, view, camera);
        float flash = Main.LocalPlayer.GetModPlayer<OlympusCrossingWeather>().GetRainEvent().Flash * VfxSystem.Settings.FlashGain;
        _atlas ??= OlympusRainAtlas.Create(batch.GraphicsDevice);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        try { _surfaceFoam.Draw(batch, _atlas, camera, topLeft, bottomRight, OlympusCrossing.NightAmount(), flash); }
        finally { batch.End(); }
    }

    internal static (Vector2 TopLeft, Vector2 BottomRight) WorldBounds(Viewport viewport, Matrix view, Vector2 camera)
    {
        Matrix inverse = Matrix.Invert(view);
        Vector2 a = camera + Vector2.Transform(Vector2.Zero, inverse);
        Vector2 b = camera + Vector2.Transform(new Vector2(viewport.Width, viewport.Height), inverse);
        return (Vector2.Min(a, b), Vector2.Max(a, b));
    }

    private void DrawWeather(On_Main.orig_DrawDust orig, Main game)
    {
        orig(game);
        if (Main.gameMenu || Main.mapFullscreen || !OlympusCrossing.Active || !Main.LocalPlayer.active)
            return;

        // DrawDust has ended its batch. The world still owns the target, ahead of scene composition and UI.
        SpriteBatch batch = Main.spriteBatch;
        Viewport viewport = batch.GraphicsDevice.Viewport;
        if (viewport.Width <= 0 || viewport.Height <= 0) return;

        Vector2 camera = Main.screenPosition;
        Matrix view = Main.GameViewMatrix.TransformationMatrix;
        var (topLeft, bottomRight) = WorldBounds(viewport, view, camera);
        if (topLeft.Y >= SeaSurface + SurfaceReach)
        {
            if (_seeded) ResetParticles();
            return;
        }

        float observerX = Main.LocalPlayer.Center.X / 16f;
        float night = OlympusCrossing.NightAmount();
        float fog = Math.Max(OlympusNightSeaFog.Density(Main.moonPhase, Main.dayTime, Main.time),
            OlympusCrossingWeather.CoastalFog(observerX));
        Rectangle screen = new(0, 0, viewport.Width, viewport.Height);
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        float time = Main.GameUpdateCount / 60f;

        var crossingIncident = OlympusCrossingIncidents.Current;
        bool incident = crossingIncident.Kind != OlympusCrossingIncidents.Incident.None;
        float peak = OlympusCrossingWeather.StormAt(Math.Clamp(OlympusCrossing.CurrentSeaWidth * 8f, topLeft.X, bottomRight.X));
        if (crossingIncident.IsSpout)
            peak = Math.Max(peak, OlympusCrossingWeather.StormAt(Math.Clamp(crossingIncident.SpoutPosition.X, topLeft.X, bottomRight.X)));
        if (peak <= .001f)
        {
            if (_seeded) ResetParticles();
            _seaFog.Draw(batch, pixel, screen, camera, view, time, fog, night, 0f);
            if (incident) DrawIncident(batch, camera, view, topLeft, bottomRight);
            OlympusVoyageBoat.DrawWaveImpacts(batch);
            return;
        }

        var weather = Main.LocalPlayer.GetModPlayer<OlympusCrossingWeather>().GetRainEvent();
        float downpour = Math.Max(OlympusCrossingWeather.BaseDownpour(night, weather.Gust),
            crossingIncident.SpoutRainAt(observerX * 16f));
        float targetWind = .28f + OlympusCrossing.WindAt(observerX) * 1.15f;
        targetWind += MathF.CopySign(.17f * downpour + weather.Gust * .38f, targetWind);
        if (crossingIncident.TryStormWind(observerX * 16f, out float gale, out float gust))
        {
            float age = crossingIncident.Seconds;
            float stormWind = OlympusCrossingIncidents.Fade(0f, 3f, age) *
                (1f - OlympusCrossingIncidents.Fade(21f, 25f, age));
            targetWind = MathHelper.Lerp(targetWind, gale * 2.1f, stormWind);
            downpour = MathHelper.Lerp(downpour, 1f, gust);
        }
        UpdateRain(topLeft, bottomRight, targetWind, downpour);
        float flash = weather.Flash * VfxSystem.Settings.FlashGain;
        if (flash > .065f && !_lightningActive)
            _lightningX = observerX * 16f + MathF.CopySign(260f, targetWind);
        _lightningActive = flash > .065f;
        _atlas ??= OlympusRainAtlas.Create(batch.GraphicsDevice);

        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        try
        {
            if (topLeft.Y < SeaSurface)
                DrawRainSheet(batch, camera, topLeft.X, bottomRight.X, night, downpour);
            if (_lightningActive)
                DrawLightning(batch, camera, flash);
        }
        finally { batch.End(); }

        _seaFog.Draw(batch, pixel, screen, camera, view, time, fog, night, flash);
        if (incident) DrawIncident(batch, camera, view, topLeft, bottomRight);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, RasterizerState.CullNone, null, view);
        try { DrawRainForeground(batch, camera, night, flash, downpour, weather); }
        finally { batch.End(); }
        // Spray rises on the near side of the sea fog.
        OlympusVoyageBoat.DrawWaveImpacts(batch);
    }

    private void DrawRainForeground(SpriteBatch batch, Vector2 camera, float night, float flash,
        float downpour, OlympusCrossingWeather.RainEvent weather)
    {
        DrawImpacts(batch, camera, night, flash);
        DrawDrops(batch, camera, night, flash, downpour);
        if (weather.Breaker >= 0f)
            DrawBreaker(batch, camera, weather);
    }

    private void DrawIncident(SpriteBatch batch, Vector2 camera, Matrix view, Vector2 topLeft, Vector2 bottomRight)
    {
        _atlas ??= OlympusRainAtlas.Create(batch.GraphicsDevice);
        ModContent.GetInstance<OlympusCrossingIncidentScene>().Draw(batch, _atlas, camera, view, topLeft, bottomRight);
    }

    private void ResetParticles()
    {
        _seeded = false;
        _lightningActive = false;
        _nextImpact = 0;
        Array.Clear(_impacts);
        foreach (RainLayer layer in _layers)
            layer.Count = 0;
    }

    private void UpdateRain(Vector2 topLeft, Vector2 bottomRight, float targetWind, float downpour)
    {
        ulong tick = Main.GameUpdateCount;
        if (_seeded && tick == _lastTick) return;
        if (_seeded && tick - _lastTick > 30) ResetParticles();
        float elapsed = _seeded ? Math.Min(tick - _lastTick, 3ul) : 0f;
        _lastTick = tick;
        _wind = _seeded ? MathHelper.Lerp(_wind, targetWind, 1f - MathF.Pow(.95f, elapsed)) : targetWind;
        _seconds += elapsed / 60f;
        _drift = MathHelper.WrapAngle(_drift + _wind * elapsed * .0024f);

        for (int i = 0; i < _impacts.Length; i++)
            _impacts[i].Remaining = Math.Max(0f, _impacts[i].Remaining - elapsed);

        float left = topLeft.X - SpawnMargin;
        float right = bottomRight.X + SpawnMargin;
        float top = Math.Min(SeaSurface, topLeft.Y) - SpawnMargin;
        float visibleBottom = bottomRight.Y + SpawnMargin;
        float airArea = (right - left) * (Math.Min(SeaSurface, visibleBottom) - top);
        Vector3 wavePhases = OlympusStormSea.Phases;
        foreach (RainLayer layer in _layers)
        {
            float bottom = Math.Min(SeaSurface + layer.DeepestContact, visibleBottom);
            int count = Math.Min(layer.Drops.Length,
                (int)MathF.Ceiling(airArea / layer.AreaPerDrop * (1f + downpour * .49f)));
            for (int i = 0; i < count; i++)
            {
                ref Drop drop = ref layer.Drops[i];
                if (i >= layer.Count || drop.Tip.X < left || drop.Tip.X > right || drop.Tip.Y < top || drop.Tip.Y > bottom)
                    drop = NewDrop(layer, left, right, top, Math.Min(bottom, SeaSurface));
                if (elapsed == 0f) continue;

                Vector2 velocity = Velocity(layer, drop);
                Vector2 next = drop.Tip + velocity * elapsed;
                // Project near rain onto the visible face of the sea, with a continuous water column below.
                float contactY = drop.ContactY;
                bool openWater = false;
                if (next.Y >= SeaSurface - OlympusStormSea.MaxLift)
                {
                    float contactX = drop.Tip.X + (contactY - drop.Tip.Y) * velocity.X / velocity.Y;
                    openWater = OlympusCrossingWaterDepth.OpenWater(contactX, contactY);
                    contactY = openWater
                        ? contactY - OlympusStormSea.ProjectedLift(contactX, contactY - SeaSurface, wavePhases)
                        : SeaSurface;
                }
                float limit = Math.Min(contactY, bottom);
                if (next.Y >= limit)
                {
                    if (openWater && limit == contactY && drop.ImpactRoll < layer.ImpactChance * (1f + downpour * .24f))
                    {
                        float x = drop.Tip.X + (limit - drop.Tip.Y) * velocity.X / velocity.Y;
                        float rain = DropDensity(x, drop.Threshold, downpour);
                        if (rain > .09f)
                            AddImpact(new Vector2(x, drop.ContactY), rain, drop.Variation, downpour);
                    }
                    // Shift the spawn upwind so the rain can enter across the full top edge.
                    float approach = velocity.X / velocity.Y * Math.Min(160f, bottom - top);
                    drop = NewDrop(layer, left - approach, right - approach, top, top + velocity.Y * elapsed);
                }
                else
                    drop.Tip = next;
            }
            layer.Count = count;
        }
        _seeded = true;
    }

    private Drop NewDrop(RainLayer layer, float left, float right, float top, float bottom) => new()
    {
        Tip = new(MathHelper.Lerp(left, right, _random.NextSingle()), MathHelper.Lerp(top, bottom, _random.NextSingle())),
        Variation = _random.NextSingle(),
        Threshold = _random.NextSingle(),
        ContactY = SeaSurface + MathHelper.Lerp(layer.ShallowestContact, layer.DeepestContact, _random.NextSingle()),
        ImpactRoll = _random.NextSingle(),
    };

    private Vector2 Velocity(RainLayer layer, Drop drop)
    {
        float fall = layer.Speed * (.83f + drop.Variation * .34f);
        float eddy = MathF.Sin(drop.Tip.X * .0052f + drop.Tip.Y * .0028f - _drift - _seconds * 1.25f) * .25f;
        return new Vector2(fall * (_wind * .68f + eddy + (drop.Variation - .5f) * .19f), fall);
    }

    private float DropDensity(float worldX, float threshold, float downpour)
    {
        float storm = OlympusCrossingWeather.StormAt(worldX);
        float sheet = .79f + .21f * MathF.Sin(worldX * .0097f - _seconds * 1.8f * _wind);
        float density = storm * (1.19f + downpour * .34f) * sheet;
        return storm * (.79f + sheet * .25f) *
            MathHelper.SmoothStep(0f, 1f, (density - threshold * .92f) * 3.4f);
    }

    private void AddImpact(Vector2 contact, float density, float variation, float downpour)
    {
        float duration = 27f + variation * 16f + downpour * 5f;
        _impacts[_nextImpact] = new Impact
        {
            Position = contact,
            Duration = duration,
            Remaining = duration,
            Strength = density,
            Variation = variation,
        };
        _nextImpact = (_nextImpact + 1) % _impacts.Length;
    }

    private void DrawRainSheet(SpriteBatch batch, Vector2 camera, float left, float right, float night, float downpour)
    {
        const float spacing = 478f;
        const float radius = 420f;
        const float height = 310f;
        Color tint = Color.Lerp(new Color(108, 148, 164), new Color(67, 103, 135), night) * (.18f + downpour * .14f);
        float drift = _drift / MathHelper.TwoPi * spacing;
        int start = (int)MathF.Floor((left - radius - drift) / spacing);
        int end = (int)MathF.Ceiling((right + radius - drift) / spacing);
        for (int i = start; i <= end; i++)
        {
            float x = i * spacing + drift;
            float strength = OlympusCrossingWeather.StormAt(x);
            if (strength <= .001f) continue;
            float offset = MathF.Sin(x * .006f) * height * .25f;
            float y = SeaSurface - 146f - height * .5f + offset;
            DrawTexture(batch, OlympusRainAtlas.RainSheet, new Vector2(x - radius, y) - camera,
                new Vector2(radius * 2f, height), tint * strength);
        }
    }

    private void DrawDrops(SpriteBatch batch, Vector2 camera, float night, float flash, float downpour)
    {
        foreach (RainLayer layer in _layers)
        {
            Color color = Color.Lerp(Color.Lerp(layer.Color, new Color(156, 192, 218), night * .33f),
                LightningTint, flash * .53f);
            for (int i = 0; i < layer.Count; i++)
            {
                Drop drop = layer.Drops[i];
                float density = DropDensity(drop.Tip.X, drop.Threshold, downpour);
                if (density <= .008f) continue;
                Vector2 velocity = Velocity(layer, drop);
                float surface = MathHelper.SmoothStep(0f, 1f, (drop.Tip.Y - SeaSurface) / 44f);
                float length = layer.Length * (.58f + drop.Variation * .66f + downpour * .28f) * (1f - surface * .55f);
                float opacity = layer.Opacity * density * (1f - surface * .58f) *
                    (.8f + drop.Variation * .4f + downpour * .30f + flash * .27f);
                DrawStreak(batch, drop.Tip - camera, velocity, layer.Width * (.75f + drop.Variation * .45f),
                    length, color * Math.Clamp(opacity, 0f, 1f));
            }
        }
    }

    private void DrawImpacts(SpriteBatch batch, Vector2 camera, float night, float flash)
    {
        Color tint = Color.Lerp(Color.Lerp(new Color(140, 177, 183), new Color(112, 145, 162), night),
            LightningTint, flash * .68f);
        Vector3 wavePhases = OlympusStormSea.Phases;
        foreach (Impact hit in _impacts)
        {
            if (hit.Remaining <= 0f) continue;
            float age = hit.Duration - hit.Remaining;
            float progress = age / hit.Duration;
            float depth = Math.Clamp((hit.Position.Y - SeaSurface) / SurfaceReach, 0f, 1f);
            float surfaceFade = MathHelper.SmoothStep(1f, .22f, (depth - .77f) / .23f);
            float decay = MathHelper.SmoothStep(1f, 0f, (progress - .07f) / .93f);
            float localSlope = MathF.Sin(hit.Position.X * .051f - hit.Position.Y * .082f + _seconds * 2.3f);
            float glint = .42f + .58f * MathHelper.SmoothStep(0f, 1f, localSlope + .41f);
            float fade = decay * hit.Strength * surfaceFade * glint;
            float perspective = MathHelper.Lerp(.43f, 1.04f, depth);
            Vector2 center = hit.Position - camera + new Vector2(_wind * age * .08f, progress * localSlope * .75f);
            center.Y -= OlympusStormSea.ProjectedLift(center.X + camera.X, hit.Position.Y - SeaSurface, wavePhases);
            DrawRipple(batch, center, progress, perspective, hit.Variation, depth, localSlope, tint, fade);
            if (hit.Variation > .77f && progress > .16f)
                DrawRipple(batch, center, (progress - .16f) / .84f, perspective * .76f, hit.Variation,
                    depth, localSlope, tint, fade * .33f);

            if (age < 6f && depth > .34f && hit.Variation > .39f)
            {
                float life = 1f - age / 6f;
                Vector2 spray = center + new Vector2(age * _wind * .41f, age * (age * .19f - 1.5f));
                DrawStreak(batch, spray, new Vector2(_wind * .45f, age * .39f - 1.5f), 2.8f,
                    2.2f + life * 4f, tint * (fade * life));
            }
        }
    }

    private void DrawRipple(SpriteBatch batch, Vector2 center, float age, float scale, float variation, float depth,
        float slope, Color light, float opacity)
    {
        float expansion = MathF.Sqrt(age);
        float width = MathHelper.Lerp(3f, 17f + variation * 17f, expansion) * scale;
        Vector2 size = new(width, 1.4f + width * MathHelper.Lerp(.16f, .28f, depth));
        float fade = opacity * MathHelper.SmoothStep(0f, 1f, age * 16f) * (.51f + depth * .37f);
        Rectangle source = OlympusRainAtlas.RippleCrest(variation);
        batch.Draw(_atlas, center, source, light * fade, slope * .13f, new Vector2(source.Width, source.Height) * .5f,
            size / new Vector2(source.Width, source.Height), variation > .50f ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    private void DrawLightning(SpriteBatch batch, Vector2 camera, float flash)
    {
        Vector2 center = new Vector2(_lightningX, SeaSurface - 251f) - camera;
        DrawTexture(batch, OlympusRainAtlas.Glow, center - new Vector2(385f, 135f), new Vector2(770f, 245f),
            new Color(137, 168, 229) * (flash * .55f));
        DrawTexture(batch, OlympusRainAtlas.Mist, center + new Vector2(-270f, 252f), new Vector2(540f, 34f),
            new Color(151, 185, 233) * (flash * .35f));

        float core = Math.Clamp((flash - .21f) * 1.35f, 0f, .83f);
        if (core <= 0f) return;
        ReadOnlySpan<Vector2> bolt = [new(-145f, -55f), new(-112f, -37f), new(-85f, -42f), new(-69f, -21f),
            new(-26f, -25f), new(-5f, 0f), new(25f, -7f), new(62f, 17f), new(106f, 22f), new(131f, 45f)];
        ReadOnlySpan<Vector2> fork = [new(-5f, 0f), new(7f, 14f), new(34f, 21f), new(49f, 38f), new(77f, 46f)];
        DrawLightningPath(batch, center, bolt, core, 1.2f);
        DrawLightningPath(batch, center, fork, core * .61f, .85f);
    }

    private static void DrawLightningPath(SpriteBatch batch, Vector2 center, ReadOnlySpan<Vector2> path, float opacity, float width)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        Rectangle source = new(0, 0, 1, 1);
        for (int i = 1; i < path.Length; i++)
        {
            Vector2 step = path[i] - path[i - 1];
            float fade = opacity * (1f - .48f * i / path.Length);
            batch.Draw(pixel, center + path[i - 1], source, new Color(111, 145, 235) * (fade * .38f), step.ToRotation(),
                new Vector2(0f, .5f), new Vector2(step.Length() + 1.2f, width + 3f), SpriteEffects.None, 0f);
            batch.Draw(pixel, center + path[i - 1], source, LightningTint * fade, step.ToRotation(),
                new Vector2(0f, .5f), new Vector2(step.Length() + .6f, width), SpriteEffects.None, 0f);
        }
    }

    private void DrawBreaker(SpriteBatch batch, Vector2 camera, OlympusCrossingWeather.RainEvent weather)
    {
        float progress = weather.Breaker;
        float fade = MathF.Sin(MathHelper.Pi * MathHelper.Clamp(progress * .84f + .12f, 0f, 1f));
        float x = weather.BreakerWorldX;
        Vector2 center = new Vector2(x, SeaSurface - OlympusStormSea.LiftAt(x)) - camera;
        DrawTexture(batch, OlympusRainAtlas.Mist, center - new Vector2(106f, 46f), new Vector2(212f, 48f),
            SprayTint * (fade * .65f));
        for (int i = 0; i < 31; i++)
        {
            float offset = MathF.Sin(i * 2.39f);
            float height = (9f + (i % 7) * 5f) * fade;
            Vector2 spray = center + new Vector2(offset * (44f + progress * 88f), -height);
            DrawStreak(batch, spray, new Vector2(weather.Direction * -.8f + offset, progress - .43f),
                2.3f, 4f + i % 6, SprayTint * (fade * .68f));
        }
    }

    private void DrawTexture(SpriteBatch batch, Rectangle source, Vector2 position, Vector2 size, Color tint) =>
        batch.Draw(_atlas, position, source, tint, 0f, Vector2.Zero,
            size / new Vector2(source.Width, source.Height), SpriteEffects.None, 0f);

    private void DrawStreak(SpriteBatch batch, Vector2 tip, Vector2 velocity, float width, float length, Color tint)
    {
        Rectangle source = OlympusRainAtlas.Streak;
        batch.Draw(_atlas, tip, source, tint, -MathF.Atan2(velocity.X, velocity.Y),
            new Vector2(source.Width * .5f, source.Height),
            new Vector2(width / source.Width, length / source.Height), SpriteEffects.None, 0f);
    }

    private sealed class RainLayer(int capacity, float areaPerDrop, float speed, float length, float width,
        float opacity, Color color, float shallowestContact, float deepestContact, float impactChance)
    {
        internal readonly Drop[] Drops = new Drop[capacity];
        internal readonly float AreaPerDrop = areaPerDrop;
        internal readonly float Speed = speed;
        internal readonly float Length = length;
        internal readonly float Width = width;
        internal readonly float Opacity = opacity;
        internal readonly Color Color = color;
        internal readonly float ShallowestContact = shallowestContact;
        internal readonly float DeepestContact = deepestContact;
        internal readonly float ImpactChance = impactChance;
        internal int Count;
    }

    private struct Drop
    {
        internal Vector2 Tip;
        internal float Variation;
        internal float Threshold;
        internal float ContactY;
        internal float ImpactRoll;
    }

    private struct Impact
    {
        internal Vector2 Position;
        internal float Duration;
        internal float Remaining;
        internal float Strength;
        internal float Variation;
    }
}

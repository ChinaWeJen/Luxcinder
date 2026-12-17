namespace Luxcinder.Content.Vehicles.Boats;

internal sealed class BoatWaterWake
{
    private const float StampSpacing = 16f;
    private const float SternOffset = 76f * BoatMount.ArtPixelSize;
    private const float BowOffset = 79f * BoatMount.ArtPixelSize;
    private const float MaxTickTravel = 30f;
    private const int MaxLifetime = 76;
    internal const float ImpactWaterProbe = 156f;
    private const float FlowRepeatDistance = 1800f; // Whole horizontal periods of the shader's flow and foam maps.

    private readonly record struct Stamp(Vector2 Surface, int Heading, float Speed, float Surge, uint Tick)
    {
        public float Lifetime => 31f + Speed * 35f + Surge * 10f;
    }

    private readonly Queue<Stamp> _trail = new(64);
    private Vector2? _surface;
    private float _previousSpeed;
    private float _speed;
    private float _surge;
    private Vector2 _contact;
    internal Vector2 HullContact => _contact;
    private float _travel;
    private float _distanceToStamp = StampSpacing;
    private int _heading;

    internal void Detach()
    {
        _surface = null;
        _previousSpeed = _speed = _surge = 0f;
        _contact = Vector2.Zero;
        _distanceToStamp = StampSpacing;
    }

    internal void Update(Vector2 surface, uint tick, Vector2 contact, float thrust)
    {
        Prune(tick);
        Vector2? previous = _surface;
        _surface = surface;
        if (previous is not Vector2 start) return;

        float dx = surface.X - start.X;
        float travel = MathF.Abs(dx);
        if (travel > MaxTickTravel || MathF.Abs(surface.Y - start.Y) > 24f)
        {
            _trail.Clear();
            Detach();
            _surface = surface;
            return;
        }

        float acceleration = Math.Max(0f, travel - _previousSpeed);
        _previousSpeed = travel;
        _speed = MathHelper.Lerp(_speed, MathHelper.Clamp((travel - .25f) / (BoatDriver.BoostSpeed - .25f), 0f, 1f), .28f);
        float surge = MathHelper.Clamp(acceleration / .24f * .65f + thrust * .48f, 0f, 1f);
        _surge = MathHelper.Lerp(_surge, surge, .22f);
        _contact = Vector2.Lerp(_contact, contact, .38f);
        if (travel <= .25f) return;

        int heading = Math.Sign(dx);
        if (heading != _heading)
        {
            _distanceToStamp = StampSpacing;
            _heading = heading;
        }

        _travel = (_travel + travel) % FlowRepeatDistance;
        // Sample along the traveled waterline, independently of the current position at draw time.
        for (; _distanceToStamp <= travel; _distanceToStamp += StampSpacing)
        {
            if (contact.X < .08f) continue;
            Vector2 stern = Vector2.Lerp(start, surface, _distanceToStamp / travel) - new Vector2(SternOffset * heading, 0f);
            _trail.Enqueue(new Stamp(stern, heading, _speed * contact.X, _surge * contact.X, tick));
        }
        _distanceToStamp -= travel;
    }

    private void Prune(uint tick)
    {
        while (_trail.TryPeek(out Stamp first) && unchecked(tick - first.Tick) >= MaxLifetime)
            _trail.Dequeue();
    }

    internal void Draw(SpriteBatch batch, Effect effect, Texture2D flow, Texture2D lace, Matrix view,
        Vector2 screenPosition, uint tick, float time, float night, float chop, Func<float, float> surfaceLift)
    {
        Prune(tick);
        bool breaking = _surface.HasValue && _speed > .015f && Math.Max(_contact.X, _contact.Y) > .015f;
        if (!breaking && _trail.Count == 0) return;

        SetWater(effect, lace, time, _travel, night, chop, 1f);
        if (_trail.Count > 0)
        {
            Begin(batch, effect, view, "Trail");
            foreach (Stamp stamp in _trail)
                DrawStamp(batch, flow, stamp, screenPosition, unchecked(tick - stamp.Tick), surfaceLift);
            batch.End();
        }

        if (breaking && _surface is Vector2 surface)
        {
            float centerLift = surfaceLift?.Invoke(surface.X) ?? 0f;
            Vector2 waterOffsets = surfaceLift == null ? Vector2.Zero : new Vector2(
                centerLift - surfaceLift(surface.X - _heading * SternOffset),
                centerLift - surfaceLift(surface.X + _heading * BowOffset));
            surface.Y -= centerLift;
            DrawHullWash(batch, effect, flow, view, surface - screenPosition, _heading, _speed, _surge, waterOffsets, _contact);
        }
    }

    internal static void DrawTransit(SpriteBatch batch, Effect effect, Texture2D flow, Texture2D lace,
        Vector2 surface, int heading, float time, float opacity)
    {
        // The cutscene has a fixed camera-relative hull and its own travel clock.
        float surge = MathF.Exp(-time * 2f);
        float speed = MathHelper.Lerp(.65f, .31f, surge);
        float clock = time * 60f;
        float travel = clock * (.65f * BoatDriver.BoostSpeed) - (1f - surge) * (.34f * BoatDriver.BoostSpeed * 30f);
        SetWater(effect, lace, time, travel % FlowRepeatDistance, 0f, 0f, opacity);

        Begin(batch, effect, Matrix.Identity, "Trail");
        float pixelsPerTick = speed * BoatDriver.BoostSpeed;
        float lastStampDistance = travel % StampSpacing;
        float trailReach = Math.Min(travel - StampSpacing, pixelsPerTick * MaxLifetime);
        int oldest = (int)MathF.Floor((trailReach - lastStampDistance) / StampSpacing);
        Vector2 worldSurface = new(travel * heading, surface.Y);
        Vector2 camera = worldSurface - surface;
        for (int i = oldest; i >= 0; i--)
        {
            float offset = lastStampDistance + i * StampSpacing;
            Vector2 stern = worldSurface - new Vector2((SternOffset + offset) * heading, 0f);
            DrawStamp(batch, flow, new Stamp(stern, heading, speed, surge, 0), camera, offset / pixelsPerTick);
        }
        batch.End();
        DrawHullWash(batch, effect, flow, Matrix.Identity, surface, heading, speed, surge, Vector2.Zero, Vector2.One);
    }

    private static void SetWater(Effect effect, Texture2D lace, float time, float distance, float night, float chop, float opacity)
    {
        effect.Parameters["uWater"].SetValue(new Vector4(time, distance, night, chop));
        effect.Parameters["uOpacity"].SetValue(opacity);
        effect.Parameters["uFoamLace"].SetValue(lace);
    }

    private static void Begin(SpriteBatch batch, Effect effect, Matrix view, string technique)
    {
        effect.CurrentTechnique = effect.Techniques[technique];
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearWrap,
            DepthStencilState.None, RasterizerState.CullNone, effect, view);
    }

    private static void DrawHullWash(SpriteBatch batch, Effect effect, Texture2D flow, Matrix view,
        Vector2 surface, int heading, float speed, float surge, Vector2 waterOffsets, Vector2 contact)
    {
        effect.Parameters["uHullLevel"].SetValue(waterOffsets);
        effect.Parameters["uHullContact"].SetValue(contact);
        Begin(batch, effect, view, "Hull");
        // The shader uses the original 320-pixel horizontal span for its bow and stern envelopes.
        DrawQuad(batch, flow, surface, new Vector2(320f * BoatMount.ArtPixelSize, 168f), 108f,
            heading, new Color(speed, surge, 0f, 1f));
        batch.End();
    }

    internal static void DrawImpact(SpriteBatch batch, Effect effect, Texture2D flow, Texture2D lace, Matrix view,
        Vector2 surface, int heading, float age, float strength, bool breaksCrest, float night,
        Vector3 waterLevels, Vector2 ejection, float current)
    {
        SetWater(effect, lace, 0f, 0f, night, 0f, 1f);
        effect.Parameters["uImpact"].SetValue(new Vector3(age, strength, breaksCrest ? 1f : 0f));
        effect.Parameters["uImpactLevel"].SetValue(waterLevels);
        float drift = current * heading;
        effect.Parameters["uImpactVelocity"].SetValue(new Vector3(ejection, drift));
        Begin(batch, effect, view, "Impact");
        DrawQuad(batch, flow, surface, new Vector2(480f, 176f), 134f, heading, Color.White);
        batch.End();

        Begin(batch, effect, view, "ImpactDrops");
        Rectangle source = flow.Bounds;
        Vector2 sourceSize = new(source.Width, source.Height);
        int dropCount = breaksCrest ? 34 : 13;
        for (int i = 0; i < dropCount; i++)
        {
            float spread = DropNoise(i * 3);
            float lift = DropNoise(i * 3 + 1);
            float size = DropNoise(i * 3 + 2);
            float t = age - size * 6f;
            float life = 21f + lift * 17f;
            if (t <= 0f || t >= life) continue;

            // Different impact angles transfer momentum into a fan of trajectories.
            float vx = ejection.X * MathHelper.Lerp(.19f, 1.56f, spread);
            float vy = ejection.Y * (.38f + lift * .67f + (1f - spread) * .22f);
            const float gravity = .28f;
            float drag = 1f + t * .019f;
            float x = (spread - .27f) * 17f + vx * t / drag + drift * t * .42f;
            float y = 2f - vy * t + .5f * gravity * t * t;
            float water = MathHelper.Lerp(waterLevels.Y, x > 0f ? waterLevels.Z : waterLevels.X,
                Math.Clamp(Math.Abs(x) / ImpactWaterProbe, 0f, 1f));
            float visibility = Math.Clamp((water - y + 2f) * .25f, 0f, 1f);
            if (visibility <= 0f) continue;

            Vector2 velocity = new(heading * (vx / (drag * drag) + drift * .42f), -vy + gravity * t);
            Vector2 at = surface + new Vector2(heading * x, y);
            float opacity = visibility * strength * MathHelper.SmoothStep(1f, 0f, t / life) * (.65f + size * .35f);
            Vector2 extent = new(2.8f + size * 3.4f + velocity.Length() * .72f, 1.8f + size * 2.1f);
            batch.Draw(flow, at, source, new Color(size, 0f, 0f, opacity), velocity.ToRotation(),
                sourceSize * .5f, extent / sourceSize, SpriteEffects.None, 0f);
        }
        batch.End();
    }

    private static float DropNoise(int index)
    {
        uint value = unchecked((uint)index * 747796405u + 2891336453u);
        value = unchecked(((value >> (int)((value >> 28) + 4u)) ^ value) * 277803737u);
        return (value & 65535u) / 65535f;
    }

    private static void DrawStamp(SpriteBatch batch, Texture2D flow, Stamp stamp, Vector2 screenPosition,
        float elapsed, Func<float, float> surfaceLift = null)
    {
        float age = elapsed / stamp.Lifetime;
        if (age >= 1f) return;

        float energy = MathHelper.Clamp(stamp.Speed + stamp.Surge * .45f, 0f, 1f);
        float width = 25f + energy * 21f + age * 29f;
        float height = 9f + energy * 15f + age * (9f + energy * 15f);
        Vector2 surface = stamp.Surface + new Vector2(-stamp.Heading * age * 10f, 4f + age * 7f);
        surface.Y -= surfaceLift?.Invoke(surface.X) ?? 0f;
        float variation = stamp.Surface.X * .034291f;
        variation -= MathF.Floor(variation);
        DrawQuad(batch, flow, surface - screenPosition, new Vector2(width, height), height * .5f, stamp.Heading,
            new Color(stamp.Speed, stamp.Surge, age, variation));
    }

    private static void DrawQuad(SpriteBatch batch, Texture2D flow, Vector2 surface, Vector2 size, float above, int heading, Color motion)
    {
        Rectangle bounds = new((int)MathF.Round(surface.X - size.X * .5f), (int)MathF.Round(surface.Y - above),
            (int)MathF.Round(size.X), (int)MathF.Round(size.Y));
        SpriteEffects flip = heading < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        batch.Draw(flow, bounds, flow.Bounds, motion, 0f, Vector2.Zero, flip, 0f);
    }
}

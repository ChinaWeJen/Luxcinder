namespace Luxcinder.Content.Vehicles.Boats;

internal sealed class BoatWaterWake
{
    private const float StampSpacing = 16f;
    private const float SternOffset = 76f * BoatMount.ArtPixelSize;
    private const float Bow = 79f;
    private const float HullHalfSpan = 160f;
    private const float HullSampleStep = HullHalfSpan * BoatMount.ArtPixelSize / 4f;
    private const float MaxTickTravel = 30f;
    private const int MaxLifetime = 101;
    internal const float ImpactWaterProbe = 156f;
    private const float FlowRepeatDistance = 1800f; // Whole horizontal periods of the shader's flow and foam maps.

    private readonly record struct Stamp(Vector2 Surface, int Heading, float Speed, float Surge, float Current, uint Tick)
    {
        public float Lifetime => 31f + Speed * 35f + Surge * 10f + FastWash(Speed) * 25f;
    }

    private readonly Queue<Stamp> _trail = new(128);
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

    internal void Translate(Vector2 offset)
    {
        _surface += offset;
        int count = _trail.Count;
        for (int i = 0; i < count; i++)
        {
            Stamp stamp = _trail.Dequeue();
            _trail.Enqueue(stamp with { Surface = stamp.Surface + offset });
        }
    }

    internal void Update(Vector2 surface, uint tick, Vector2 contact, float thrust, float current,
        Func<float, float, float?> nativeSurface = null)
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

        float waterSpeed = travel > .25f ? MathF.Abs(dx - current) : 0f;
        float acceleration = Math.Max(0f, waterSpeed - _previousSpeed);
        _previousSpeed = waterSpeed;
        _speed = MathHelper.Lerp(_speed, WashSpeed(waterSpeed), .26f);
        float surge = Math.Clamp(acceleration / .27f * .68f + Math.Max(0f, thrust - .40f) * .50f, 0f, 1f);
        _surge = MathHelper.Lerp(_surge, surge, .22f);
        _contact = Vector2.Lerp(_contact, contact, .38f);
        if (travel <= .25f) return;

        int heading = Math.Sign(dx);
        if (heading != _heading)
        {
            _distanceToStamp = StampSpacing;
            _heading = heading;
            _contact = contact;
        }

        _travel = (_travel + waterSpeed) % FlowRepeatDistance;
        // Sample along the traveled waterline, independently of the current position at draw time.
        for (; _distanceToStamp <= travel; _distanceToStamp += StampSpacing)
        {
            if (contact.X < .08f) continue;
            Vector2 stern = Vector2.Lerp(start, surface, _distanceToStamp / travel) - new Vector2(SternOffset * heading, 0f);
            if (nativeSurface != null)
            {
                if (nativeSurface(stern.X, stern.Y) is not float waterline) continue;
                stern.Y = waterline;
            }
            _trail.Enqueue(new Stamp(stern, heading, _speed * contact.X, _surge * contact.X, current, tick));
        }
        _distanceToStamp -= travel;
    }

    private void Prune(uint tick)
    {
        while (_trail.TryPeek(out Stamp first) && unchecked(tick - first.Tick) >= MaxLifetime)
            _trail.Dequeue();
    }

    private static float WashSpeed(float speed)
    {
        float cruise = Math.Clamp((speed - .25f) / (BoatDriver.CruiseSpeed - .25f), 0f, 1f);
        return MathHelper.Lerp(.54f * cruise, 1f, BoatDriver.BoostSpeedFraction(speed));
    }

    private static float FastWash(float speed) => MathHelper.SmoothStep(0f, 1f, (speed - .60f) / .40f);

    // The breaking water shifts aft as the tip of the bow comes out of the water.
    private static Vector2 BowFootprint(float speed, float surge) => new(Bow - 12f * FastWash(speed),
        24f + 39f * Math.Clamp(speed * .83f + surge * .34f, 0f, 1f));

    internal void Draw(SpriteBatch batch, Effect effect, Texture2D flow, Texture2D lace, Matrix view,
        Vector2 screenPosition, uint tick, float time, float night, float chop, float layered,
        Func<float, float> surfaceLift, Func<float, float, float?> nativeSurface,
        Func<Vector2, int, int, bool> solidCollision)
    {
        Prune(tick);
        bool breaking = _surface.HasValue && _speed > .015f && Math.Max(_contact.X, _contact.Y) > .015f;
        if (!breaking && _trail.Count == 0) return;

        SetWater(effect, lace, time, _travel, night, chop, 1f, layered);
        if (_trail.Count > 0)
        {
            float left = screenPosition.X - view.M41 / view.M11;
            float right = left + batch.GraphicsDevice.Viewport.Width / view.M11;
            Begin(batch, effect, view, "Trail");
            foreach (Stamp stamp in _trail)
                DrawStamp(batch, flow, stamp, screenPosition, unchecked(tick - stamp.Tick), surfaceLift, left, right);
            batch.End();
        }

        if (breaking && _surface is Vector2 surface)
        {
            float center = LiftAt(surface.X);
            Vector4 stern = SampleHull(-_heading);
            Vector4 bow = SampleHull(_heading);
            Vector2 contact = _contact;
            Vector2 footprint = BowFootprint(_speed, _surge);
            if (contact.Y > .015f && BowBlocked(surface, _heading, footprint, surfaceLift, solidCollision))
                contact.Y = 0f;
            if (nativeSurface != null && !nativeSurface(surface.X - _heading * SternOffset, surface.Y).HasValue)
                contact.X = 0f;
            DrawHullWash(batch, effect, flow, view, surface - screenPosition, _heading, _speed, _surge,
                center, stern, bow, contact, footprint);

            Vector4 SampleHull(int direction)
            {
                float step = direction * HullSampleStep;
                return new Vector4(LiftAt(surface.X + step), LiftAt(surface.X + step * 2f),
                    LiftAt(surface.X + step * 3f), LiftAt(surface.X + step * 4f));
            }

            float LiftAt(float x) => surfaceLift?.Invoke(x) ?? surface.Y - (nativeSurface?.Invoke(x, surface.Y) ?? surface.Y);
        }
    }

    private static bool BowBlocked(Vector2 surface, int heading, Vector2 footprint, Func<float, float> surfaceLift,
        Func<Vector2, int, int, bool> solidCollision)
    {
        float inner = surface.X + heading * ((footprint.X - 35f) * BoatMount.ArtPixelSize);
        float outer = surface.X + heading * ((footprint.X + footprint.Y) * BoatMount.ArtPixelSize);
        int left = (int)MathF.Floor(Math.Min(inner, outer) / 16f);
        int right = (int)MathF.Floor(Math.Max(inner, outer) / 16f);
        for (int column = left; column <= right; column++)
        {
            float x = Math.Max(column * 16f, Math.Min(inner, outer));
            int width = Math.Max(1, (int)MathF.Ceiling(Math.Min((column + 1) * 16f, Math.Max(inner, outer)) - x));
            float waterY = surface.Y - (surfaceLift?.Invoke(x + width * .5f) ?? 0f);
            if (solidCollision(new Vector2(x, waterY - 30f), width, (int)(surface.Y - waterY) + 40))
                return true;
        }
        return false;
    }

    internal static void DrawTransit(SpriteBatch batch, Effect effect, Texture2D flow, Texture2D lace,
        Vector2 surface, int heading, float time, float opacity, float? transitSpeed = null)
    {
        // The cutscene has a fixed camera-relative hull and its own travel clock.
        float surge = MathF.Exp(-time * 2f);
        float clock = time * 60f;
        const float departureSpeed = 4.03f;
        const float sailingSpeed = 8.45f;
        float pixelsPerTick = transitSpeed ?? MathHelper.Lerp(sailingSpeed, departureSpeed, surge);
        float speed = WashSpeed(pixelsPerTick);
        float travel = transitSpeed.HasValue ? clock * pixelsPerTick :
            clock * sailingSpeed - (1f - surge) * ((sailingSpeed - departureSpeed) * 30f);
        SetWater(effect, lace, time, travel % FlowRepeatDistance, 0f, 0f, opacity, 0f);

        Begin(batch, effect, Matrix.Identity, "Trail");
        float lastStampDistance = travel % StampSpacing;
        float trailReach = Math.Min(travel - StampSpacing, pixelsPerTick * MaxLifetime);
        int oldest = (int)MathF.Floor((trailReach - lastStampDistance) / StampSpacing);
        Vector2 worldSurface = new(travel * heading, surface.Y);
        Vector2 camera = worldSurface - surface;
        for (int i = oldest; i >= 0; i--)
        {
            float offset = lastStampDistance + i * StampSpacing;
            Vector2 stern = worldSurface - new Vector2((SternOffset + offset) * heading, 0f);
            DrawStamp(batch, flow, new Stamp(stern, heading, speed, surge, 0f, 0), camera, offset / pixelsPerTick);
        }
        batch.End();
        DrawHullWash(batch, effect, flow, Matrix.Identity, surface, heading, speed, surge, 0f, Vector4.Zero, Vector4.Zero,
            Vector2.One, BowFootprint(speed, surge));
    }

    private static void SetWater(Effect effect, Texture2D lace, float time, float distance, float night, float chop,
        float opacity, float layered)
    {
        effect.Parameters["uWater"].SetValue(new Vector4(time, distance, night, chop));
        effect.Parameters["uOpacity"].SetValue(opacity);
        effect.Parameters["uFoamLace"].SetValue(lace);
        effect.Parameters["uLayered"].SetValue(layered);
    }

    private static void Begin(SpriteBatch batch, Effect effect, Matrix view, string technique)
    {
        effect.CurrentTechnique = effect.Techniques[technique];
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearWrap,
            DepthStencilState.None, RasterizerState.CullNone, effect, view);
    }

    private static void DrawHullWash(SpriteBatch batch, Effect effect, Texture2D flow, Matrix view,
        Vector2 surface, int heading, float speed, float surge, float center, Vector4 stern, Vector4 bow, Vector2 contact,
        Vector2 footprint)
    {
        if (contact == Vector2.Zero) return;
        effect.Parameters["uHullCenterLift"].SetValue(center);
        effect.Parameters["uSternLift"].SetValue(stern);
        effect.Parameters["uBowLift"].SetValue(bow);
        effect.Parameters["uHullContact"].SetValue(contact);
        effect.Parameters["uBowFootprint"].SetValue(footprint);
        Begin(batch, effect, view, "Hull");
        // The shader uses the original 320-pixel horizontal span for its bow and stern envelopes.
        DrawQuad(batch, flow, surface, new Vector2(2f * HullHalfSpan * BoatMount.ArtPixelSize, 188f), 128f,
            heading, new Color(speed, surge, 0f, 1f));
        batch.End();
    }

    internal static void DrawImpact(SpriteBatch batch, Effect effect, Texture2D flow, Texture2D lace, Matrix view,
        Vector2 surface, int heading, float age, float strength, bool breaksCrest, float night,
        Vector3 waterLevels, Vector2 ejection, float current)
    {
        SetWater(effect, lace, 0f, 0f, night, 0f, 1f, 0f);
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
        float elapsed, Func<float, float> surfaceLift = null, float leftEdge = float.NegativeInfinity,
        float rightEdge = float.PositiveInfinity)
    {
        float age = elapsed / stamp.Lifetime;
        if (age >= 1f) return;

        float energy = MathHelper.Clamp(stamp.Speed + stamp.Surge * .45f, 0f, 1f);
        float fast = FastWash(stamp.Speed);
        float width = 31f + energy * 23f + age * 19f + fast * 21f;
        float height = 11f + energy * 12f + MathF.Sqrt(age) * (10f + energy * 15f + fast * 25f);
        float drift = stamp.Current * elapsed - stamp.Heading * (3f + energy * 8f) * age;
        Vector2 surface = stamp.Surface + new Vector2(drift, 3f + age * 4f);
        float halfSpan = (width + height) * .5f;
        if (surface.X + halfSpan < leftEdge || surface.X - halfSpan > rightEdge) return;
        float rotation = 0f;
        if (surfaceLift != null)
        {
            float sample = width * .5f;
            float left = surfaceLift(surface.X - sample);
            float right = surfaceLift(surface.X + sample);
            surface.Y -= (left + right) * .5f;
            rotation = MathF.Atan2(left - right, width);
        }
        float variation = stamp.Surface.X * .034291f;
        variation -= MathF.Floor(variation);
        Vector2 at = surface - screenPosition;
        Rectangle bounds = new((int)MathF.Round(at.X), (int)MathF.Round(at.Y),
            (int)MathF.Round(width), (int)MathF.Round(height));
        Rectangle source = flow.Bounds;
        var flip = stamp.Heading < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        batch.Draw(flow, bounds, source, new Color(stamp.Speed, stamp.Surge, age, variation),
            rotation, new Vector2(source.Width, source.Height) * .5f, flip, 0f);
    }

    private static void DrawQuad(SpriteBatch batch, Texture2D flow, Vector2 surface, Vector2 size, float above, int heading, Color motion)
    {
        Rectangle bounds = new((int)MathF.Round(surface.X - size.X * .5f), (int)MathF.Round(surface.Y - above),
            (int)MathF.Round(size.X), (int)MathF.Round(size.Y));
        SpriteEffects flip = heading < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        batch.Draw(flow, bounds, flow.Bounds, motion, 0f, Vector2.Zero, flip, 0f);
    }
}

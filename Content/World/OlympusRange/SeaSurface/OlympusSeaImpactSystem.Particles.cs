namespace Luxcinder.Content.World.OlympusRange;

internal sealed partial class OlympusSeaImpactSystem
{
    private const int MaxSpray = 340;
    private const int MaxBubbles = 240;
    private readonly List<Spray> _spray = new(MaxSpray);
    private readonly List<Bubble> _bubbles = new(MaxBubbles);
    private readonly uint[] _nextBreath = new uint[Main.maxPlayers];
    private Player _breathingPlayer;

    private record struct Spray(Vector2 Position, Vector2 Velocity, float Waterline, float Size, float Drag,
        float Strength, bool Sheet, int Age = 0);

    private record struct Bubble(Vector2 Position, float Waterline, float Radius, float Phase, float RiseSpeed,
        float OriginY, int Lifetime, int Age = 0, int Burst = 0);

    private float Range(float lower, float upper) => MathHelper.Lerp(lower, upper, _random.NextSingle());

    private void EmitSpray(Vector2 origin, float waterline, float drift, float speed, float strength, float span, bool air)
    {
        int sheets = 6 + (int)(strength * 17f);
        int droplets = 4 + (int)(strength * 31f);
        float jet = Math.Clamp(1.45f + speed * .34f + strength * 2.25f, 1.5f, 12.5f);
        float forward = Math.Clamp(drift * .25f, -4f, 4f);
        for (int i = 0; i < sheets + droplets && _spray.Count < MaxSpray; i++)
        {
            bool sheet = i < sheets;
            float side = i % 2 == 0 ? -1f : 1f;
            bool plume = strength > .45f && i % 7 == 0;
            float spread = plume ? Range(.01f, .29f) : Range(.12f, 1f);
            float x = origin.X + side * span * Range(.03f, .53f);
            Vector2 at = new(x, SurfaceY(x, waterline) - Range(.6f, 2.4f));
            Vector2 velocity = new(side * (jet * (.06f + spread * .71f)) + forward,
                -jet * (plume ? Range(1.13f, 1.42f) : Range(.35f, 1.19f)) * (1f - .42f * spread));
            float size = sheet ? (1.25f + strength * 2.4f) * Range(.65f, 1.45f) : Range(.65f, 2.9f) * (.75f + strength * .42f);
            _spray.Add(new Spray(at, velocity, waterline, size, Range(.92f, .986f), strength, sheet));
        }

        if (!air || strength < .28f) return;
        int count = 2 + (int)(strength * 10f);
        for (int i = 0; i < count; i++)
        {
            float x = origin.X + Range(-span * .65f, span * .65f) + forward;
            float y = Math.Max(waterline, SurfaceY(x, waterline)) + Range(4f, 9f + jet * 3.4f);
            AddBubble(new Vector2(x, y), waterline, Range(.8f, 2.7f), _random.Next(90, 160));
        }
    }

    private void AddBubble(Vector2 position, float line, float radius, int life)
    {
        if (_bubbles.Count >= MaxBubbles || !InWater(position)) return;

        float rise = .53f + MathF.Sqrt(radius) * Range(.32f, .60f);
        _bubbles.Add(new Bubble(position, line, radius, Range(0f, MathHelper.TwoPi), rise, position.Y, life));
    }

    private void TrackBreathing(On_Player.orig_CheckDrowning orig, Player player)
    {
        _breathingPlayer = player;
        try { orig(player); }
        finally { _breathingPlayer = null; }

        Vector2 mouth = Mouth(player);
        if (!InView(mouth) || player.dead || !TryBreathingWaterline(mouth, out float line)) return;

        uint tick = Main.GameUpdateCount;
        if (tick < _nextBreath[player.whoAmI]) return;

        float effort = Math.Clamp(player.velocity.Length() / 5f, 0f, 1f);
        _nextBreath[player.whoAmI] = tick + (uint)(_random.Next(29, 53) - 10f * effort);
        int count = _random.Next(2, 5);
        for (int i = 0; i < count; i++)
        {
            Vector2 at = mouth + new Vector2(Range(-3f, 3f), Range(-2f, 3f));
            float radius = i == 0 ? Range(2.15f, 3.45f) : Range(.85f, 2.1f);
            AddBubble(at, line, radius, _random.Next(220, 351));
        }
    }

    private int ReplaceBreathDust(On_Dust.orig_NewDust orig, Vector2 position, int width, int height, int type,
        float speedX, float speedY, int alpha, Color color, float scale)
    {
        int index = orig(position, width, height, type, speedX, speedY, alpha, color, scale);
        if (type == DustID.BreatheBubble && _breathingPlayer is Player player && index < Main.maxDust &&
            TryBreathingWaterline(Mouth(player), out _))
            Main.dust[index].active = false;
        return index;
    }

    private static Vector2 Mouth(Player player) => new(player.Center.X + player.direction * 7f,
        player.gravDir > 0f ? player.Top.Y + 10f : player.Bottom.Y - 10f);

    private static bool TryBreathingWaterline(Vector2 mouth, out float line)
    {
        if (TrySeaLevel(mouth.X, out int row))
            line = row * 16f + 2f;
        else if (SubworldLibrary.SubworldSystem.Current == null && WorldGen.oceanDepths((int)(mouth.X / 16f), (int)(mouth.Y / 16f)))
            line = float.NaN;
        else
        {
            line = 0f;
            return false;
        }
        return InWater(mouth);
    }

    private static bool InWater(Vector2 position)
    {
        Point point = position.ToTileCoordinates();
        if (!WorldGen.InWorld(point.X, point.Y, 1)) return false;
        Tile tile = Main.tile[point.X, point.Y];
        return tile.LiquidType == LiquidID.Water && tile.LiquidAmount > 0 && !WorldGen.SolidTile(point.X, point.Y) &&
            position.Y >= point.Y * 16f + (255 - tile.LiquidAmount) * (16f / 255f);
    }

    private void AdvanceParticles()
    {
        for (int i = _spray.Count - 1; i >= 0; i--)
        {
            Spray p = _spray[i];
            Vector2 velocity = new(p.Velocity.X * p.Drag, p.Velocity.Y * p.Drag + (p.Sheet ? .29f : .23f));
            Vector2 at = p.Position + velocity;
            if ((p.Age > 2 && velocity.Y > 0f && at.Y >= SurfaceY(at.X, p.Waterline)) || p.Age >= 54 ||
                Collision.SolidCollision(at, 1, 1))
            {
                RemoveAtSwap(_spray, i);
                continue;
            }
            _spray[i] = p with { Position = at, Velocity = velocity, Age = p.Age + 1 };
        }

        Vector3 phases = OlympusStormSea.Phases;
        for (int i = _bubbles.Count - 1; i >= 0; i--)
        {
            Bubble bubble = _bubbles[i];
            if (bubble.Age >= bubble.Lifetime || bubble.Burst >= 9 || !InView(bubble.Position))
            {
                RemoveAtSwap(_bubbles, i);
                continue;
            }
            if (bubble.Burst > 0)
            {
                _bubbles[i] = bubble with { Burst = bubble.Burst + 1 };
                continue;
            }

            float rise = bubble.RiseSpeed * (.36f + .64f * Math.Clamp(bubble.Age / 16f, 0f, 1f));
            float depth = float.IsNaN(bubble.Waterline) ? 0f : Math.Max(0f, bubble.Position.Y - bubble.Waterline);
            float current = OlympusDarkSea.At(bubble.Position.X) && depth < 530f
                ? OlympusStormSea.SurfaceFlowAt(bubble.Position.X, phases) * MathF.Exp(-depth / 142f) / 90f : 0f;
            float drift = MathF.Sin(bubble.Phase + bubble.Age * .104f) * (.21f + bubble.Radius * .058f);
            Vector2 at = bubble.Position + new Vector2(current + drift, -rise);
            bool inWater = InWater(at);
            if (!inWater && Collision.SolidCollision(at - new Vector2(1f, 0f), 2, 1))
            {
                RemoveAtSwap(_bubbles, i);
                continue;
            }
            if (!inWater && TrySurface(at.X, at.Y, out _, out float swell) && at.Y > swell + 1f)
                inWater = true;

            _bubbles[i] = bubble with { Position = at, Age = bubble.Age + 1, Burst = inWater ? 0 : 1 };
        }
    }

    private static void RemoveAtSwap<T>(List<T> list, int index)
    {
        list[index] = list[^1];
        list.RemoveAt(list.Count - 1);
    }
}

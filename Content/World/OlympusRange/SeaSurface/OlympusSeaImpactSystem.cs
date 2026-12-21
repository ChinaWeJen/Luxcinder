using SubworldLibrary;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

[Autoload(Side = ModSide.Client)]
internal sealed partial class OlympusSeaImpactSystem : ModSystem
{
    private const int WaveLifetime = 85;
    private const int MaxImpacts = 28;
    private readonly List<Impact> _impacts = new(MaxImpacts);
    private readonly Random _random = new();
    private readonly uint[] _playerContacts = new uint[Main.maxPlayers];
    private readonly uint[] _npcContacts = new uint[Main.maxNPCs];
    private readonly uint[] _itemContacts = new uint[Main.maxItems];
    private readonly uint[] _projectileContacts = new uint[Main.maxProjectiles];
    private readonly uint[] _goreContacts = new uint[Main.maxGore];
    private readonly ContactSample[] _itemSamples = new ContactSample[Main.maxItems];
    private readonly ContactSample[] _goreSamples = new ContactSample[Main.maxGore];
    private Vector2 _viewMin;
    private Vector2 _viewMax;

    private readonly record struct ContactSample(Vector2 Position, int Type, uint Tick);

    private readonly record struct Impact(float X, float Waterline, float Strength, float Span, float Drift, uint Tick)
    {
        internal uint Age => unchecked(Main.GameUpdateCount - Tick);
        internal float Travel(float age) => (1.05f + Strength * 1.05f) * age;
        internal float Center(float age) => X + Drift * age;
        internal float Envelope(float age) => (1f - age / WaveLifetime) * (1f - age / WaveLifetime);
    }

    public override void Load()
    {
        On_Main.DrawDust += DrawSeaParticles;
        On_Projectile.Update += TrackProjectile;
        On_Player.CheckDrowning += TrackBreathing;
        On_Dust.NewDust += ReplaceBreathDust;
    }

    public override void Unload()
    {
        On_Main.DrawDust -= DrawSeaParticles;
        On_Projectile.Update -= TrackProjectile;
        On_Player.CheckDrowning -= TrackBreathing;
        On_Dust.NewDust -= ReplaceBreathDust;
        Main.QueueMainThreadAction(() => _atlas?.Dispose());
    }

    public override void OnWorldUnload()
    {
        _impacts.Clear();
        _spray.Clear();
        _bubbles.Clear();
        Array.Clear(_playerContacts);
        Array.Clear(_npcContacts);
        Array.Clear(_projectileContacts);
        Array.Clear(_itemContacts);
        Array.Clear(_itemSamples);
        Array.Clear(_goreContacts);
        Array.Clear(_goreSamples);
        Array.Clear(_nextBreath);
    }

    public override void PreUpdateEntities()
    {
        (_viewMin, _viewMax) = OlympusDarkSeaRain.WorldBounds(Main.instance.GraphicsDevice.Viewport,
            Main.GameViewMatrix.TransformationMatrix, Main.screenPosition);
        _viewMin -= new Vector2(340f, 220f);
        _viewMax += new Vector2(340f, 220f);
        _impacts.RemoveAll(impact => impact.Age >= WaveLifetime);
    }

    public override void PostUpdateDusts()
    {
        if (Main.gameMenu) return;

        foreach (Player player in Main.ActivePlayers)
        {
            if (player.dead || player.GetModPlayer<OlympusVoyagePlayer>().AtHelm) continue;
            Observe(player.oldPosition, player.position, player.Size, 1.25f, ref _playerContacts[player.whoAmI]);
        }
        foreach (NPC npc in Main.ActiveNPCs)
            Observe(npc.oldPosition, npc.position, npc.Size, 1f, ref _npcContacts[npc.whoAmI]);
        for (int i = 0; i < Main.maxGore; i++)
        {
            Gore gore = Main.gore[i];
            if (!gore.active || !InView(gore.position)) continue;

            ContactSample previous = _goreSamples[i];
            uint tick = Main.GameUpdateCount;
            _goreSamples[i] = new ContactSample(gore.position, gore.type, tick);
            if (previous.Tick == tick - 1 && previous.Type == gore.type && previous.Position != gore.position)
            {
                Vector2 size = new(8f * Math.Clamp(gore.scale, .4f, 4f));
                Observe(previous.Position, gore.position, size, .30f, ref _goreContacts[i]);
            }
            else if (previous.Tick != tick - 1 || previous.Type != gore.type)
                _goreContacts[i] = 0;
        }

        AdvanceParticles();
    }

    public override void PreUpdateItems()
    {
        uint tick = Main.GameUpdateCount;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item item = Main.item[i];
            if (!item.active) continue;
            if (_itemSamples[i].Tick != tick - 1 || _itemSamples[i].Type != item.type)
                _itemContacts[i] = 0;
            _itemSamples[i] = new ContactSample(item.position, item.type, tick);
        }
    }

    public override void PostUpdateItems()
    {
        uint tick = Main.GameUpdateCount;
        for (int i = 0; i < Main.maxItems; i++)
        {
            Item item = Main.item[i];
            if (!item.active) continue;
            ContactSample previous = _itemSamples[i];
            if (previous.Tick == tick && previous.Type == item.type)
                Observe(previous.Position, item.position, item.Size, .55f, ref _itemContacts[i]);
        }
    }

    private void TrackProjectile(On_Projectile.orig_Update orig, Projectile projectile, int index)
    {
        Vector2 before = projectile.position;
        Vector2 size = projectile.Size;
        bool active = projectile.active && !Main.gameMenu;
        orig(projectile, index);
        if (active)
            Observe(before, projectile.position, size, .52f, ref _projectileContacts[index]);
        if (!projectile.active)
            _projectileContacts[index] = 0;
    }

    private bool InView(Vector2 point) => point.X >= _viewMin.X && point.X <= _viewMax.X &&
        point.Y >= _viewMin.Y && point.Y <= _viewMax.Y;

    private void Observe(Vector2 before, Vector2 after, Vector2 size, float density, ref uint lastContact)
    {
        Vector2 move = after - before;
        if (move.LengthSquared() > 320f * 320f || (!InView(before) && !InView(after)) ||
            lastContact != 0 && unchecked(Main.GameUpdateCount - lastContact) < 12)
            return;

        float width = Math.Clamp(size.X, 2f, 300f);
        float half = width * .42f;
        bool emerging = move.Y < -2f;
        Vector2 start = before + new Vector2(size.X * .5f, emerging ? 0f : size.Y);
        Vector2 end = start + move;
        float threshold = emerging ? 3.25f : .24f;
        float bestSpeed = threshold;
        Vector2 contact = default;
        for (int probe = -1; probe <= 1; probe++)
        {
            if (probe != 0 && width < 10f) continue;
            Vector2 offset = new(probe * half, 0f);
            Vector2 destination = end + offset;
            if (!TrySurface(destination.X, destination.Y, out float line, out float surface, start.Y)) continue;
            float startX = start.X + offset.X;
            float startSurface = SurfaceY(startX, line, previousTick: true);
            float gap = start.Y - startSurface;
            float overlap = end.Y - surface;
            if (emerging)
            {
                gap = -gap;
                overlap = -overlap;
            }
            float speed = overlap - gap;
            if (speed <= bestSpeed || gap > .05f || overlap < -1f) continue;

            float x = MathHelper.Lerp(startX, destination.X, Math.Clamp(-gap / speed, 0f, 1f));
            if (!TrySurface(x, line, out line, out surface) ||
                Collision.SolidCollision(new Vector2(x - 1f, surface - 3f), 2, 2)) continue;

            bestSpeed = speed;
            contact = new Vector2(x, line);
        }

        if (bestSpeed <= threshold) return;
        lastContact = Main.GameUpdateCount;
        float mass = MathF.Sqrt(width * Math.Clamp(size.Y, 2f, 300f)) * density / 34f;
        float strength = StrengthAt(bestSpeed, mass) * (emerging ? .78f : 1f);
        AddImpact(contact.X, contact.Y, move.X, bestSpeed, strength, width * .48f, entrainsAir: !emerging);
    }

    internal static float StrengthAt(float speed, float mass) =>
        Math.Clamp(.065f + MathF.Sqrt(Math.Max(0f, speed * mass)) * .20f, .07f, 1.25f);

    internal static bool CanDisturb(float x, float line) => TrySurface(x, line, out _, out _);

    internal static void Hit(float x, float waterline, float horizontalSpeed, float closingSpeed,
        float strength, float width, bool entrainsAir = true)
    {
        if (!Main.dedServ)
            GetInstance<OlympusSeaImpactSystem>().AddImpact(x, waterline, horizontalSpeed, closingSpeed, strength, width, entrainsAir);
    }

    private void AddImpact(float x, float line, float horizontalSpeed, float closingSpeed, float strength, float span,
        bool entrainsAir)
    {
        if (!TrySurface(x, line, out line, out float y) || !InView(new Vector2(x, y))) return;

        float flow = OlympusDarkSea.At(x) ? OlympusStormSea.SurfaceFlowAt(x, OlympusStormSea.Phases) / 60f : 0f;
        var impact = new Impact(x, line, strength, Math.Clamp(span, 3f, 82f),
            flow * .42f + Math.Clamp(horizontalSpeed * .10f, -1.1f, 1.1f), Main.GameUpdateCount);
        if (_impacts.Count == MaxImpacts)
        {
            int weakest = 0;
            for (int i = 1; i < _impacts.Count; i++)
                if (Power(_impacts[i]) < Power(_impacts[weakest])) weakest = i;
            if (strength >= Power(_impacts[weakest])) _impacts[weakest] = impact;
        }
        else
            _impacts.Add(impact);

        EmitSpray(new Vector2(x, y), line, horizontalSpeed, closingSpeed, strength, impact.Span, entrainsAir);

        static float Power(Impact wave) => wave.Strength * wave.Envelope(wave.Age);
    }

    internal static float RiseAt(float x, float waterline, bool previousTick = false)
    {
        if (Main.dedServ) return 0f;

        float rise = 0f;
        foreach (Impact wave in GetInstance<OlympusSeaImpactSystem>()._impacts)
        {
            if (Math.Abs(wave.Waterline - waterline) > 20f) continue;

            float age = wave.Age - (previousTick ? 1f : 0f);
            if (age < 0f || age >= WaveLifetime) continue;
            float band = 3f + wave.Span * .36f + age * .12f;
            float distance = Math.Abs(x - wave.Center(age)) - (wave.Span * .40f + wave.Travel(age));
            if (Math.Abs(distance) > band) continue;

            float crest = 1f - distance * distance / (band * band);
            rise += wave.Strength * (3.4f + wave.Span * .075f) * crest * crest * wave.Envelope(age) *
                Math.Min(age / 4f, 1f);
        }
        return Math.Min(rise, 12f);
    }

    internal static void DepositFoam(float[] cells, int width, uint interval)
    {
        foreach (Impact wave in GetInstance<OlympusSeaImpactSystem>()._impacts)
        {
            if (wave.Age >= interval || Math.Abs(wave.Waterline - OlympusDarkSeaWaterDepth.SurfaceWorldY) > 2f)
                continue;

            float span = 13f + wave.Span * .93f;
            float center = wave.Center(wave.Age) - OlympusMainWorld.SeaStart * 16f;
            int left = Math.Max(0, (int)((center - span) / width));
            int right = Math.Min(cells.Length - 1, (int)((center + span) / width));
            for (int i = left; i <= right; i++)
            {
                float edge = Math.Abs((i + .5f) * width - center) / span;
                cells[i] += .72f * wave.Strength * MathHelper.SmoothStep(1f, 0f, edge);
            }
        }
    }

    internal static float SurfaceY(float x, float line, bool previousTick = false)
    {
        if (!OlympusDarkSea.At(x)) return line - RiseAt(x, line, previousTick);

        uint tick = Main.GameUpdateCount;
        if (previousTick && tick > 0) tick--;
        return line - OlympusStormSea.RenderedLiftAt(x, OlympusStormSea.PhasesAt(tick), previousTick);
    }

    private static bool TrySurface(float x, float nearY, out float line, out float surface, float? startY = null)
    {
        int tileX = (int)(x / 16f);
        if (TrySeaLevel(x, out int row))
        {
            line = row * 16f + 2f;
            if (nearY > line + 350f || nearY < line - OlympusStormSea.MaxLift - 10f ||
                !OlympusDarkSeaWaterDepth.OpenWater(x, line, waterTileY: row))
            {
                surface = 0f;
                return false;
            }
        }
        else if (SubworldSystem.Current == null && (OlympusMainlandSea.IsEastOcean(tileX) ||
            WorldGen.oceanDepths(tileX, (int)(Math.Min(nearY, startY ?? nearY) / 16f))) &&
            OlympusMainlandSea.SweptSurfaceAt(x, startY ?? nearY, nearY) is float native)
        {
            line = native;
        }
        else
        {
            line = surface = 0f;
            return false;
        }

        surface = SurfaceY(x, line);
        return true;
    }

    private static bool TrySeaLevel(float x, out int row)
    {
        row = OlympusDarkSea.At(x) ? OlympusDarkSea.WaterY : OlympusNemoPoint.Active ? OlympusNemoPoint.WaterTileY :
            OlympusIsland.At(x) || OlympusLayeredSea.MountainCoast ? OlympusIsland.SeaLevel : -1;
        return row >= 0;
    }
}

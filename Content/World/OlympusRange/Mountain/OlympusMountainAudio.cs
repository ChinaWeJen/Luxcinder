using ReLogic.Utilities;
using Terraria.Audio;
using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusMountainAudio
{
    private const string SoundPath = "Luxcinder/Assets/Sounds/OlympusMountain/";
    private const int ScanInterval = 12;
    private const int RiverRadius = 58;
    private const int RiverDetailRadius = 22;
    private const int IceRadius = 38;
    private static readonly SoundStyle IceCrack = new(SoundPath + "IceCrack", 3, SoundType.Ambient)
        { MaxInstances = 1, PitchVariance = .065f };

    private readonly Loop _valley = new("ValleyWind", .023f);
    private readonly Loop _wind = new("RidgeWind");
    private readonly Loop _gust = new("SnowGust");
    private readonly Loop _spindrift = new("SnowSpindrift");
    private readonly Loop _blizzardWind = new("BlizzardWind", .028f);
    private readonly Loop _blizzardGust = new("BlizzardGust");
    private readonly Loop _blizzardSnow = new("BlizzardSnow");
    private readonly Loop _fog = new("CloudBank");
    private readonly Loop _ice = new("GlacierCreak");
    private readonly Loop _river = new("GlacialRiver");
    private readonly Loop _riffles = new("RiverRiffles");
    private readonly Loop _undercurrent = new("RiverUndercurrent");
    private readonly Random _random = new();
    private Source _iceSource;
    private Source _riverSource;
    private SlotId _crack = SlotId.Invalid;
    private int _scanDelay;
    private int _crackDelay = 480;

    internal void Update(Player player, Point tile, int left, int right, float sky, float lightWind,
        float gust, float windSpeed, float storm, float stormSpeed)
    {
        if (player.dead || Main.ambientVolume <= 0f)
        {
            Reset();
            return;
        }

        float immersion = GetImmersion(player);
        float air = 1f - immersion;
        float fog = player.GetModPlayer<OlympusRangePlayer>().MountainCloudStrength * sky * air;
        UpdateWind(lightWind * (1f - storm) * air, gust, windSpeed, storm * air, stormSpeed, fog);

        if (sky <= .05f)
        {
            _iceSource = _riverSource = default;
            _scanDelay = 0;
        }
        else if (--_scanDelay <= 0)
        {
            ScanTerrain(player.Center, tile, left, right);
            _scanDelay = ScanInterval;
        }

        float ice = GetProximity(_iceSource, player.Center, IceRadius) * sky;
        float river = GetProximity(_riverSource, player.Center, RiverRadius) * sky;
        float riffles = GetProximity(_riverSource, player.Center, RiverDetailRadius) * sky * _riverSource.Transmission;
        float riverOffset = GetOffset(_riverSource, player);
        _ice.Update(ice * (.045f + .24f * air * (1f - storm * .50f)), -.06f, GetOffset(_iceSource, player));
        _river.Update(river * .46f * air * (1f - .54f * storm) * (1f - .10f * gust * lightWind),
            0f, riverOffset * .64f);
        _riffles.Update(riffles * .40f * air * (1f - .79f * storm), 0f, riverOffset);
        _undercurrent.Update(river * .32f * immersion, 0f, riverOffset * .25f);

        if (immersion < .15f && ice > .48f && --_crackDelay <= 0)
        {
            _crackDelay = _random.Next(1020, 2041);
            _crack = SoundEngine.PlaySound(IceCrack with { Volume = ice * .24f * (1f - .78f * storm) },
                _iceSource.Position);
        }
    }

    private void UpdateWind(float light, float gust, float windSpeed, float storm, float stormSpeed, float fog)
    {
        float direction = Math.Clamp(-windSpeed * 340f, -355f, 355f);
        float swell = Fade((gust - .32f) / .68f);
        _valley.Update(light * (.18f + .13f * gust) * (1f - .22f * fog), -.04f * fog, -direction * .18f);
        _wind.Update(light * (.10f + .08f * gust) * (1f - .42f * fog), -.12f * fog, direction * .38f);
        _gust.Update(light * swell * .16f * (1f - .58f * fog), .05f * gust, direction * .73f);
        _spindrift.Update(light * swell * .095f * (1f - .55f * fog), .08f * gust, direction);
        _fog.Update(fog * (.14f + .10f * gust) * (1f - .55f * storm), 0f, -direction * .14f);

        float stormDirection = Math.Clamp(-stormSpeed * 275f, -600f, 600f);
        float speed = Math.Min(1f, Math.Abs(stormSpeed) / 2.25f);
        _blizzardWind.Update(storm * (.38f + .14f * gust), -.05f + speed * .07f, stormDirection * .16f);
        _blizzardGust.Update(storm * (.18f + .28f * swell), -.04f + speed * .10f, stormDirection * .65f);
        _blizzardSnow.Update(storm * (.16f + .15f * swell) * (.70f + .30f * speed),
            speed * .09f, stormDirection);
    }

    private void ScanTerrain(Vector2 listener, Point tile, int left, int right)
    {
        _iceSource = _riverSource = default;
        float iceDistance = IceRadius * IceRadius * 256f;
        float riverDistance = RiverRadius * RiverRadius * 256f;
        int top = Math.Max(2, tile.Y - RiverRadius);
        int bottom = Math.Min(Main.maxTilesY - 12, tile.Y + RiverRadius);
        int end = Math.Min(right, tile.X + RiverRadius);

        // Use the live snowpack and ice-lined pools so this also works in existing worlds.
        for (int x = Math.Max(left, tile.X - RiverRadius); x <= end; x += 3)
        {
            for (int y = top; y <= bottom; y++)
            {
                Tile cell = Main.tile[x, y];
                bool ice = IsIce(cell);
                bool water = IsWater(cell);
                if (!ice && !water)
                    continue;

                Vector2 surface = new(x * 16f + 8f, y * 16f - 6f);
                float distance = Vector2.DistanceSquared(listener, surface);
                if (ice && distance < iceDistance && IsIce(Main.tile[x, y + 2]) &&
                    Main.tile[x, y - 1].LiquidAmount == 0 && !WorldGen.SolidTile(x, y - 1))
                {
                    _iceSource = new(surface, 1f);
                    iceDistance = distance;
                }
                else if (water && distance < riverDistance && !IsWater(Main.tile[x, y - 1]) &&
                    !WorldGen.SolidTile(x, y - 1) && HasIceBed(x, y))
                {
                    _riverSource = new(surface, 1f);
                    riverDistance = distance;
                }
            }
        }

        _iceSource = ApplyOcclusion(_iceSource, listener);
        _riverSource = ApplyOcclusion(_riverSource, listener);
    }

    private static bool HasIceBed(int x, int y)
    {
        // The generated pools hold at most nine tiles of water over a thick ice bed.
        for (int depth = 1; depth <= 9; depth++)
        {
            Tile tile = Main.tile[x, y + depth];
            if (IsIce(tile))
                return IsIce(Main.tile[x, y + depth + 2]);
            if (!IsWater(tile))
                return false;
        }

        return false;
    }

    private static bool IsWater(Tile tile) => tile.LiquidAmount >= 96 && tile.LiquidType == LiquidID.Water;
    private static bool IsIce(Tile tile) => tile.HasUnactuatedTile && tile.TileType == TileID.IceBlock;

    private static float GetImmersion(Player player)
    {
        if (!player.wet)
            return 0f;

        Vector2 head = player.Top;
        Point location = head.ToTileCoordinates();
        Tile cell = Framing.GetTileSafely(location);
        if (cell.LiquidAmount == 0 || cell.LiquidType != LiquidID.Water)
            return 0f;

        float fullTileDepth = IsWater(Framing.GetTileSafely(location.X, location.Y - 1)) ? 16f : 0f;
        float surface = (location.Y + 1 - cell.LiquidAmount / 255f) * 16f;
        return Fade((head.Y - surface + fullTileDepth) / 12f);
    }

    private static Source ApplyOcclusion(Source source, Vector2 listener) =>
        source.Transmission > 0f && !Collision.CanHitLine(listener, 1, 1, source.Position, 1, 1)
            ? source with { Transmission = .38f } : source;

    private static float GetProximity(Source source, Vector2 listener, int radius) => source.Transmission > 0f
        ? Fade(1f - Vector2.Distance(listener, source.Position) / (radius * 16f)) * source.Transmission : 0f;

    private static float GetOffset(Source source, Player player) => source.Transmission > 0f
        ? Math.Clamp(source.Position.X - player.Center.X, -480f, 480f) : 0f;

    private static float Fade(float value) => MathHelper.SmoothStep(0f, 1f, value);

    internal void Reset()
    {
        _valley.Stop();
        _wind.Stop();
        _gust.Stop();
        _spindrift.Stop();
        _blizzardWind.Stop();
        _blizzardGust.Stop();
        _blizzardSnow.Stop();
        _fog.Stop();
        _ice.Stop();
        _river.Stop();
        _riffles.Stop();
        _undercurrent.Stop();
        if (SoundEngine.TryGetActiveSound(_crack, out var sound))
            sound.Stop();
        _crack = SlotId.Invalid;
        _iceSource = _riverSource = default;
        _scanDelay = 0;
        _crackDelay = 480;
    }

    private readonly record struct Source(Vector2 Position, float Transmission);

    private sealed class Loop(string asset, float gainResponse = .042f)
    {
        private const float Silence = .002f;
        private readonly SoundStyle _style = new(SoundPath + asset, SoundType.Ambient) { IsLooped = true, MaxInstances = 1 };
        private SlotId _slot = SlotId.Invalid;
        private float _gain;
        private float _pitch;
        private float _offset;

        internal void Update(float gain, float pitch, float offset)
        {
            _gain = MathHelper.Lerp(_gain, gain, gainResponse);
            _pitch = MathHelper.Lerp(_pitch, pitch, .07f);
            _offset = MathHelper.Lerp(_offset, offset, .08f);
            if (_gain < Silence && gain < Silence)
            {
                Stop();
                return;
            }

            if (_gain >= Silence && !SoundEngine.TryGetActiveSound(_slot, out _))
                _slot = SoundEngine.PlaySound(_style, null, ApplyMix);
        }

        private bool ApplyMix(ActiveSound sound)
        {
            sound.Volume = _gain;
            sound.Pitch = _pitch;
            sound.Position = Main.Camera.Center + new Vector2(_offset, 0f);
            return !Main.gameMenu;
        }

        internal void Stop()
        {
            if (SoundEngine.TryGetActiveSound(_slot, out var sound))
                sound.Stop();
            _slot = SlotId.Invalid;
            _gain = _pitch = _offset = 0f;
        }
    }
}

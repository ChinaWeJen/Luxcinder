using System.IO;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Core.Physics;
using Luxcinder.Functions.Networking;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusCrossingIncidents : ModSystem
{
    internal enum Incident : byte { None, Typhoon, SmallSpout, LargeSpout, Driftwood, Sod }
    private enum Packet : byte { State, Harvest }
    private enum Passage : byte { Unarmed, East, West, EastUsed, WestUsed }

    internal const float Surface = OlympusCrossingWaterDepth.SurfaceWorldY;
    private const float LargeSpawnClearance = 174f;
    internal const float LargeOuter = 275f;
    internal const float SmallOuter = 158f;
    internal const float LargeCore = 55f;
    internal const float SmallCore = 32f;
    internal const float LaneDepth = .40f;
    internal const int SmallSpoutSeconds = 19;
    internal const int LargeSpoutSeconds = 30;
    private const int SpoutClearSeconds = 8;
    private const int SpoutRecoverySeconds = 20;
    internal const float LargeSpoutLead = 3430f;
    internal const float SmallSpoutLead = 2240f;
    internal static readonly Vector2 TyphoonRange = new(1710f, 3020f);
    internal const int TreeCrownThreshold = 72;
    private const int ClearSailingTicks = 90 * 60;
    private const int DriftSinking = 22 * 60;
    private const int DriftLife = 26 * 60;
    private static ReadOnlySpan<int> Strikes => [360, 516, 996, 1152];
    private readonly Passage[] _passages = new Passage[Main.maxPlayers];
    private readonly ulong[] _nextToolHit = new ulong[Main.maxPlayers];
    // The spring tracks vertical displacement (X) and pitch (Y).
    private readonly DampedSpring2D _driftMotion = new(1.65f, .72f, Vector2.Zero);

    private uint _serial;
    private uint _spoutSeed;
    private int _age;
    private float _origin;
    private int _direction;
    private int _cooldown;
    private int _remaining;
    private int _sunkCells;
    private int _emptiedAt;
    private int _lastHitCell = -1;
#if !LUXCINDER_PRODUCTION
    private readonly DampedSpring2D _developmentSpoutMotion = new(1.35f, 1f, Vector2.Zero);
    private Vector2 _naturalSpoutVelocity;
    private float? _developmentSpoutTargetX;
    private float? _developmentSpoutTargetOffshore;
#endif

    internal static OlympusCrossingIncidents Current => ModContent.GetInstance<OlympusCrossingIncidents>();
    internal Incident Kind { get; private set; }
    internal int Age => _age;
    internal uint Serial => _serial;
    internal float Origin => _origin;
    internal int Direction => _direction;
    internal bool IsLargeSpout => Kind == Incident.LargeSpout;
    internal bool IsSpout => Kind is Incident.SmallSpout or Incident.LargeSpout;
    internal float Seconds => _age / 60f;
    internal bool Weather => Kind == Incident.Typhoon || IsSpout;
    internal bool Drift => Kind is Incident.Driftwood or Incident.Sod;
    internal int Remaining => _remaining;
    internal int SodMask => _sunkCells;
    internal static int SodCellCount => 4;

    private static int Lifetime(Incident incident) => incident switch
    {
        Incident.Typhoon => 25 * 60,
        Incident.SmallSpout => (SmallSpoutSeconds + SpoutRecoverySeconds) * 60,
        Incident.LargeSpout => (LargeSpoutSeconds + SpoutRecoverySeconds) * 60,
        Incident.Driftwood or Incident.Sod => DriftLife,
        _ => 0
    };

    public override void ClearWorld()
    {
        OlympusStormSea.ClearBoatImpact();
        Array.Clear(_passages);
        Array.Clear(_nextToolHit);
        _serial = 0;
        _cooldown = 0;
        ResetIncident();
    }

    private void ResetIncident()
    {
        Kind = Incident.None;
        SpoutPosition = default;
        _age = _remaining = _sunkCells = _emptiedAt = 0;
        _lastHitCell = -1;
#if !LUXCINDER_PRODUCTION
        _developmentSpoutTargetX = _developmentSpoutTargetOffshore = null;
#endif
    }

    public override void PostUpdatePlayers()
    {
        if (!OlympusCrossing.Active) return;
        if (Kind != Incident.None)
        {
            if (_age < Lifetime(Kind)) _age++;
            if (Drift) UpdateDriftMotion();
            if (IsSpout) UpdateSpoutPosition();
            if (Main.netMode != NetmodeID.MultiplayerClient)
            {
                if (_age == Lifetime(Kind) || Drift && _emptiedAt > 0 && _age >= _emptiedAt + 65)
                {
                    ResetIncident();
                    Publish();
                }
                else if (_age % 90 == 0)
                    Publish();
            }
        }

        if (Main.netMode == NetmodeID.MultiplayerClient) return;
        if (_cooldown > 0) _cooldown--;
#if !LUXCINDER_PRODUCTION
        if (DevelopmentBridge.CrossingWorkbench.Previewing) return;
#endif
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player rider = Main.player[i];
            if (!rider.active)
            {
                _passages[i] = Passage.Unarmed;
                _nextToolHit[i] = 0;
                continue;
            }
            if (rider.dead || !rider.GetModPlayer<OlympusVoyagePlayer>().AtHelm) continue;
            float x = OlympusCrossing.ToLayoutX(rider.Center.X / 16f);
            switch (_passages[i])
            {
                case Passage.Unarmed when x <= 99f:
                case Passage.WestUsed when x <= 99f:
                    _passages[i] = Passage.East;
                    break;
                case Passage.Unarmed when x >= 501f:
                case Passage.EastUsed when x >= 501f:
                    _passages[i] = Passage.West;
                    break;
                case Passage.East when x >= 178f:
                    _passages[i] = Passage.EastUsed;
                    Roll(rider, 1);
                    break;
                case Passage.West when x <= 422f:
                    _passages[i] = Passage.WestUsed;
                    Roll(rider, -1);
                    break;
            }
        }
    }

    private void Roll(Player rider, int side)
    {
        if (_cooldown > 0 || Kind != Incident.None) return;
        int roll = Main.rand.Next(100);
        Incident incident = roll switch
        {
            < 14 => Incident.Typhoon,
            < 30 => Incident.SmallSpout,
            < 38 => Incident.LargeSpout,
            < 53 => Incident.Driftwood,
            < 68 => Incident.Sod,
            _ => Incident.None
        };
        if (incident == Incident.None) return;

        float minLead = incident switch
        {
            Incident.Typhoon => 2210f,
            Incident.LargeSpout => LargeSpoutLead,
            Incident.SmallSpout => SmallSpoutLead,
            _ => 385f
        };
        float radius = incident switch
        {
            Incident.Typhoon => 120f,
            Incident.LargeSpout => LargeSpawnClearance,
            Incident.SmallSpout => 70f,
            _ => 130f
        };

        for (int i = 0; i < 4; i++)
        {
            float candidate = rider.Center.X + side * (minLead + i * 80f);
            if (!ClearWater(candidate, radius)) continue;
            bool occupied = false;
            foreach (Player other in Main.ActivePlayers)
            {
                if (!other.dead && Math.Abs(other.Center.X - candidate) < radius + 100f &&
                    Math.Abs(other.Center.Y - Surface) < 180f)
                {
                    occupied = true;
                    break;
                }
            }
            if (occupied) continue;
            Start(incident, candidate, side);
            return;
        }
    }

    private static bool ClearWater(float worldX, float radius)
    {
        float left = OlympusCrossing.FromLayoutX(131f) * 16f;
        float right = OlympusCrossing.FromLayoutX(469f) * 16f;
        if (worldX - radius < left || worldX + radius > right) return false;
        for (int x = (int)((worldX - radius) / 16f); x <= (int)((worldX + radius) / 16f); x++)
        {
            for (int y = OlympusCrossing.WaterY - 9; y <= OlympusCrossing.WaterY + 2; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile || (y >= OlympusCrossing.WaterY + 1 &&
                    (tile.LiquidType != LiquidID.Water || tile.LiquidAmount < 192)))
                    return false;
            }
        }
        return true;
    }

    private void Start(Incident incident, float x, int side)
    {
        ResetIncident();
        _serial++;
        _spoutSeed = incident is Incident.SmallSpout or Incident.LargeSpout ? (uint)Main.rand.Next() : 0;
        Kind = incident;
        _origin = x;
        _direction = side;
        _remaining = incident == Incident.Driftwood ? 160 : incident == Incident.Sod ? SodCellCount : 0;
        if (Drift) UpdateDriftMotion(reset: true);
        if (IsSpout) UpdateSpoutPosition();
        _cooldown = Lifetime(incident) + ClearSailingTicks;
        Array.Clear(_nextToolHit);
        Publish();
    }

#if !LUXCINDER_PRODUCTION
    internal void SetDevelopmentIncident(Incident incident, float x = 0f)
    {
        if (incident == Incident.None)
        {
            ResetIncident();
            return;
        }

        int cooldown = _cooldown;
        Start(incident, x, 1);
        _cooldown = cooldown;
    }

    internal bool CanAdjustDevelopmentSpout => IsSpout && Seconds < SpoutDuration;
    internal WaterspoutPosition DevelopmentSpoutTarget =>
        new(_developmentSpoutTargetX ?? SpoutPosition.X, _developmentSpoutTargetOffshore ?? SpoutPosition.Offshore);

    internal void AdjustDevelopmentSpout(float boatX, int step, bool offshore)
    {
        const float horizontalStep = 4 * 16f;
        const float offshoreStep = .10f;

        Vector2 velocity = _developmentSpoutMotion.Velocity;
        if (!_developmentSpoutTargetX.HasValue) velocity.X = _naturalSpoutVelocity.X;
        if (!_developmentSpoutTargetOffshore.HasValue) velocity.Y = _naturalSpoutVelocity.Y;
        _developmentSpoutMotion.Reset(new(SpoutPosition.X, SpoutPosition.Offshore), velocity);

        var target = DevelopmentSpoutTarget;
        if (offshore)
        {
            _developmentSpoutTargetOffshore = Math.Clamp(target.Offshore + step * offshoreStep, 0f, 1f);
            return;
        }

        float offset = target.X - boatX;
        float distance = Math.Max(1f, Math.Abs(offset) + step * horizontalStep);
        var (left, right) = SpoutBounds;
        _developmentSpoutTargetX = Math.Clamp(boatX + MathF.CopySign(distance, offset), left, right);
    }
#endif

    internal float StrengthAt(float worldX, float ordinary)
    {
        if (IsSpout)
        {
            float local = 1f - Fade(2600f, 4700f, Math.Abs(worldX - _origin));
            float influence = Fade(0f, 3.2f, Seconds) *
                (1f - Fade(SpoutDuration + SpoutClearSeconds, SpoutDuration + SpoutRecoverySeconds, Seconds));
            return MathHelper.Lerp(ordinary, SpoutRainAt(worldX), local * influence);
        }
        if (Kind != Incident.Typhoon) return ordinary;
        Vector3 typhoon = TyphoonCoverage();
        float range = 1f - Fade(TyphoonRange.X, TyphoonRange.Y, Math.Abs(worldX - typhoon.X));
        return MathHelper.Lerp(ordinary, typhoon.Z, typhoon.Y * range);
    }

    internal float SpoutRainAt(float worldX)
    {
        if (!IsSpout) return 0f;
        float distance = Math.Abs(worldX - SpoutPosition.X);
        float rain = SpoutCloudCover * (1f - Fade(.70f, .91f, SpoutPhase));
        return rain * (1f - Fade(.19f, .86f, SpoutPosition.Offshore)) * (1f - Fade(300f, 1700f, distance));
    }

    internal Vector3 TyphoonCoverage()
    {
        if (Kind != Incident.Typhoon) return Vector3.Zero;
        float storm = Fade(0f, 3.6f, Seconds) * (1f - Fade(21f, 25f, Seconds));
        float eye = Fade(9.5f, 10.5f, Seconds) * (1f - Fade(14.5f, 15.5f, Seconds));
        return new Vector3(_origin, storm, MathHelper.Lerp(1f, .10f, eye));
    }

    internal bool TryStormWind(float worldX, out float wind, out float gust)
    {
        wind = gust = 0f;
        if (Kind != Incident.Typhoon) return false;
        float range = 1f - Fade(TyphoonRange.X, TyphoonRange.Y, Math.Abs(worldX - _origin));
        if (range <= .01f) return false;
        float intensity = Fade(0f, 4f, Seconds) * (1f - Fade(21f, 25f, Seconds)) * range;
        float before = 1f - Fade(9f, 10.5f, Seconds);
        float after = Fade(14.5f, 16.3f, Seconds);
        wind = _direction * (after - before) * intensity;
        gust = Math.Abs(wind);
        return true;
    }

    internal bool TryWave(int slot, out float x, out float intensity, out bool breaking, out int wind)
    {
        x = intensity = 0f;
        breaking = false;
        wind = 0;
        if (Kind != Incident.Typhoon || (uint)slot >= Strikes.Length) return false;
        float time = (_age - Strikes[slot]) / 60f;
        if (time < -1.3f || time > 1.3f) return false;
        wind = slot < 2 ? -_direction : _direction;
        float offset = slot switch { 0 => -200f, 1 => 660f, 2 => 1640f, _ => 2290f };
        float anchor = _origin + _direction * offset;
        x = anchor + wind * 212f * time;
        int tileX = (int)(x / 16f);
        float layout = OlympusCrossing.ToLayoutX(tileX);
        if (layout is < 143f or > 457f || WorldGen.SolidTile(tileX, OlympusCrossing.WaterY - 1))
            return false;
        breaking = time >= 0f;
        intensity = breaking ? 1f - Fade(.8f, 1.3f, time) : Fade(-1.3f, -.91f, time);
        return true;
    }

    internal float SpoutX => SpoutPosition.X;

    internal WaterspoutPosition SpoutPosition { get; private set; }
    private float SpoutDuration => IsLargeSpout ? LargeSpoutSeconds : SmallSpoutSeconds;
    private float SpoutPhase => Math.Clamp(Seconds / SpoutDuration, 0f, 1f);
    private static (float Left, float Right) SpoutBounds =>
        (OlympusCrossing.FromLayoutX(144f) * 16f, OlympusCrossing.FromLayoutX(456f) * 16f);

    private void UpdateSpoutPosition()
    {
        float phase = SpoutPhase;
        float heading = SpoutRandom(1) < .5f ? -1f : 1f;
        float firstTurn = SpoutRandom(2);
        float secondTurn = SpoutRandom(3);
        float sweep = (IsLargeSpout ? 1180f : 820f) * MathHelper.Lerp(.73f, 1.16f, secondTurn);
        float drift = (SpoutRandom(4) - .5f) * (IsLargeSpout ? 920f : 650f);
        float onshore = SpoutRandom(5);
        float strongerPass = .95f * onshore * onshore;
        float weakerPass = MathHelper.Lerp(.16f, .46f, SpoutRandom(9));
        bool peaksEarly = SpoutRandom(6) < .55f;
        float earlyPeak = MathHelper.Lerp(.25f, .38f, SpoutRandom(7));
        float latePeak = MathHelper.Lerp(.55f, .72f, SpoutRandom(8));
        float betweenPasses = (earlyPeak + latePeak) * .5f;
        float earlyReach = peaksEarly ? strongerPass : weakerPass;
        float lateReach = peaksEarly ? weakerPass : strongerPass;
        float offset = DriftAt(phase);

        // A rare second onshore current can bring the funnel back to the same waters.
        if (IsLargeSpout && onshore > .92f && SpoutRandom(0) < .30f)
        {
            earlyReach = strongerPass;
            lateReach = strongerPass * MathHelper.Lerp(.66f, 1f, SpoutRandom(64));
            float returnBlend = Fade(betweenPasses - .055f, latePeak - .045f, phase) *
                (1f - Fade(latePeak + .055f, .90f, phase));
            float returnCenter = DriftAt(earlyPeak) + MathHelper.Lerp(-960f, 960f, SpoutRandom(65));
            float returnDrift = returnCenter - heading * sweep * (phase - latePeak) * 7f;
            offset = MathHelper.Lerp(offset, returnDrift, returnBlend);
        }

        var (left, right) = SpoutBounds;
        float anchor = Math.Clamp(_origin, left, right);
        float room = offset < 0f ? anchor - left : right - anchor;
        float x = room > 0f ? anchor + offset * room / (room + Math.Abs(offset)) : anchor;

        float earlyPass = Fade(.025f, earlyPeak, phase) * (1f - Fade(earlyPeak + .03f, betweenPasses, phase));
        float latePass = Fade(betweenPasses, latePeak, phase) * (1f - Fade(latePeak + .035f, .88f, phase));
        float offshore = .96f - earlyReach * earlyPass - lateReach * latePass;
#if !LUXCINDER_PRODUCTION
        const float tick = 1f / 60f;
        _naturalSpoutVelocity = _age == 0 ? Vector2.Zero :
            new Vector2(x - SpoutPosition.X, offshore - SpoutPosition.Offshore) / tick;
        if (_developmentSpoutTargetX.HasValue || _developmentSpoutTargetOffshore.HasValue)
        {
            Vector2 target = new(_developmentSpoutTargetX ?? x, _developmentSpoutTargetOffshore ?? offshore);
            Vector2 approach = _developmentSpoutMotion.Update(target, tick);
            if (_developmentSpoutTargetX.HasValue) x = Math.Clamp(approach.X, left, right);
            if (_developmentSpoutTargetOffshore.HasValue) offshore = Math.Clamp(approach.Y, 0f, 1f);
        }
#endif
        SpoutPosition = new WaterspoutPosition(x, offshore);

        float DriftAt(float time)
        {
            float firstDrift = Fade(0f, .24f + .15f * firstTurn, time);
            float reverseDrift = Fade(.18f + .14f * firstTurn, .65f + .15f * secondTurn, time);
            float finalDrift = Fade(.56f + .12f * secondTurn, 1f, time);
            return heading * sweep * (firstDrift - (1.2f + .45f * secondTurn) * reverseDrift +
                (.52f + .49f * firstTurn) * finalDrift) + drift * time;
        }
    }

    private float SpoutRandom(uint channel)
    {
        uint bits = unchecked(_spoutSeed + 0x9e3779b9u * channel);
        bits = unchecked((bits ^ (bits >> 16)) * 0x7feb352du);
        bits = unchecked((bits ^ (bits >> 15)) * 0x846ca68bu);
        return ((bits ^ (bits >> 16)) & 0x00ffffffu) / 16777215f;
    }

    internal readonly record struct WaterspoutPosition(float X, float Offshore)
    {
        internal bool InLane => Offshore <= LaneDepth;
    }

    internal float SpoutGrowth => IsLargeSpout ? Fade(.48f, 6.2f, Seconds) : Fade(.38f, 4.25f, Seconds);
    internal float SpoutBreakup => Fade(.82f, .99f, SpoutPhase);
    internal float SpoutCloudCover => Fade(.10f, IsLargeSpout ? 2.35f : 1.95f, Seconds) * (1f - Fade(.74f, .99f, SpoutPhase));
    internal bool SpoutActive => IsLargeSpout ? Seconds is >= 6f and < 24.8f : Seconds is >= 4f and < 15.5f;

    internal readonly record struct SpoutLightning(int Strike, int Age, float Flash, float Position, float Shape);

    internal bool TryGetSpoutLightning(out SpoutLightning lightning)
    {
        lightning = default;
        if (Kind is not (Incident.SmallSpout or Incident.LargeSpout) || SpoutBreakup > .76f) return false;

        int elapsed = _age - (IsLargeSpout ? 101 : 94);
        if (elapsed < 0) return false;
        int period = IsLargeSpout ? 151 : 204;
        int strike = elapsed / period;
        uint channel = (uint)strike * 3u + 10u;
        int age = elapsed % period - (int)(SpoutRandom(channel) * 22f);
        if (age is < 0 or >= 53) return false;

        float rebound = Fade(8f, 9f, age) * (1f - Fade(10f, 18f, age));
        float flash = (1f - Fade(0f, 7f, age)) * .87f + rebound * .58f + (1f - Fade(0f, 26f, age)) * .13f;
        lightning = new SpoutLightning(strike, age, flash, SpoutRandom(channel + 1u), SpoutRandom(channel + 2u));
        return true;
    }

    private float DriftX => _origin - _direction * (Seconds * 8.5f + MathF.Sin(Seconds * 1.3f) * 3f);

    internal DriftPose DriftTransform
    {
        get
        {
            float sink = _emptiedAt > 0 ? 34f * Fade(_emptiedAt, _emptiedAt + 65, _age)
                : 32f * Fade(DriftSinking, DriftLife, _age);
            return new DriftPose(new Vector2(DriftX, Surface + _driftMotion.Position.X + sink),
                _driftMotion.Position.Y);
        }
    }

    internal readonly struct DriftPose(Vector2 center, float rotation)
    {
        private readonly Vector2 _axis = new(MathF.Cos(rotation), MathF.Sin(rotation));
        internal Vector2 Center { get; } = center;
        internal float Rotation { get; } = rotation;
        internal float VerticalScale => _axis.X;
        internal Vector2 ToWorld(Vector2 local) => Center + new Vector2(
            local.X * _axis.X - local.Y * _axis.Y, local.X * _axis.Y + local.Y * _axis.X);
        internal Vector2 ToLocal(Vector2 world)
        {
            Vector2 offset = world - Center;
            return new Vector2(offset.X * _axis.X + offset.Y * _axis.Y, offset.Y * _axis.X - offset.X * _axis.Y);
        }
    }

    internal static float DriftWaterlineAt(float x, Vector3 phases) =>
        Surface - OlympusStormSea.LiftAt(x, phases) -
        2.6f * MathF.Sin(x * .0039f + phases.Y + 1.1f) - 2f * MathF.Sin(x * .025f + phases.X);

    private void UpdateDriftMotion(bool reset = false)
    {
        Vector3 phases = OlympusStormSea.Phases;
        float x = DriftX;
        bool tree = Kind == Incident.Driftwood;
        float halfSpan = tree ? 23f : 52f;
        float left = DriftWaterlineAt(x - halfSpan, phases);
        float right = DriftWaterlineAt(x + halfSpan, phases);
        float middle = DriftWaterlineAt(x, phases);
        float pitch = MathF.Atan2(right - left, 2f * halfSpan);
        Vector2 target = new((left + 2f * middle + right) * .25f - Surface,
            Math.Clamp(pitch * (tree ? 1.35f : 1f), -.28f, .28f));
        if (reset) _driftMotion.Reset(target);
        else _driftMotion.Update(target, 1f / 60f);
    }

    internal static Rectangle SodCell(int cell) =>
        new(-64 + 32 * cell, -(cell is 0 or 3 ? 23 : 28), 32, 33);

    private int HitCell(Point hit)
    {
        if (Kind == Incident.Driftwood)
        {
            bool hasCrown = _remaining > TreeCrownThreshold;
            bool trunk = new Rectangle(-10, hasCrown ? -56 : -24, 20, hasCrown ? 67 : 35).Contains(hit);
            bool roots = new Rectangle(-25, -9, 50, 20).Contains(hit);
            bool crown = hasCrown && new Rectangle(-37, -108, 74, 66).Contains(hit);
            return trunk || roots || crown ? 0 : -1;
        }
        for (int cell = 0; cell < SodCellCount; cell++)
            if ((_sunkCells & 1 << cell) == 0 && SodCell(cell).Contains(hit))
                return cell;
        return -1;
    }

    internal bool UseTool(Player player, Item tool, Point hit)
    {
        if (!Drift) return false;
        Point localHit = DriftTransform.ToLocal(hit.ToVector2()).Floor().ToPoint();
        if (!CanHit(player, tool, localHit, out _, out _)) return false;
        if (Main.netMode == NetmodeID.SinglePlayer)
            return Harvest(player, localHit);
        ModPacket packet = OpenPacket(Packet.Harvest);
        packet.Write(_serial);
        // The server checks reach using its current pose even if the wave moved during transit.
        packet.Write((short)localHit.X);
        packet.Write((short)localHit.Y);
        packet.Send();
        return true;
    }

    private bool CanHit(Player player, Item tool, Point localHit, out int cell, out Point worldHit)
    {
        cell = -1;
        worldHit = default;
        if (!OlympusCrossing.Active || !Drift || _remaining <= 0 || _age >= DriftLife ||
            !player.active || player.dead || (Kind == Incident.Driftwood ? tool.axe <= 0 : tool.pick <= 0))
            return false;
        if (Math.Abs(player.velocity.X) > 4.6f || (cell = HitCell(localHit)) < 0)
            return false;
        worldHit = DriftTransform.ToWorld(localHit.ToVector2() + new Vector2(.5f)).ToPoint();
        return player.IsInTileInteractionRange(worldHit.X / 16, worldHit.Y / 16, TileReachCheckSettings.Simple);
    }

    private bool Harvest(Player player, Point localHit)
    {
        int index = player.whoAmI;
        Item tool = player.HeldItem;
        if (Main.GameUpdateCount < _nextToolHit[index] ||
            !CanHit(player, tool, localHit, out int cell, out Point hit)) return false;

        _nextToolHit[index] = Main.GameUpdateCount + (ulong)Math.Clamp(tool.useTime / 2, 4, 12);
        _lastHitCell = cell;
        IEntitySource source = player.GetSource_ItemUse(tool);
        Rectangle drop = new(hit.X - 7, hit.Y - 22, 14, 10);
        if (Kind == Incident.Driftwood)
        {
            _remaining = Math.Max(0, _remaining - Math.Clamp(tool.axe * 8, 24, 57));
            if (_remaining == 0)
            {
                Item.NewItem(source, drop, ItemID.Wood, Main.rand.Next(9, 16));
                if (Main.rand.NextBool(4)) Item.NewItem(source, drop, ItemID.Acorn);
            }
        }
        else
        {
            _sunkCells |= 1 << cell;
            _remaining--;
            Item.NewItem(source, drop, ItemID.DirtBlock, cell % 2 == 0 ? 2 : 1);
            if (cell == 2 && Main.rand.NextBool()) Item.NewItem(source, drop, ItemID.ClayBlock, Main.rand.Next(1, 3));
        }
        if (_remaining == 0) _emptiedAt = Math.Max(_age, 1);
        if (Main.netMode == NetmodeID.SinglePlayer) ShowHarvest(_remaining == 0);
        Publish();
        return true;
    }

    private void ShowHarvest(bool final)
    {
        Vector2 local = Kind == Incident.Sod && _lastHitCell >= 0
            ? SodCell(_lastHitCell).Center.ToVector2()
            : new Vector2(0, -19f);
        Vector2 position = DriftTransform.ToWorld(local);
        float pitch = Kind == Incident.Driftwood ? -.11f : .02f;
        SoundEngine.PlaySound(SoundID.Dig with { Volume = final ? .66f : .46f, Pitch = pitch }, position);
        int dust = Kind == Incident.Driftwood ? DustID.WoodFurniture : DustID.Dirt;
        for (int i = 0; i < (final ? 15 : 7); i++)
            Dust.NewDust(position - new Vector2(12f, 7f), 24, 14, dust, Main.rand.NextFloat(-1.7f, 1.7f), -2f);
    }

    private void WriteState(BinaryWriter writer)
    {
        writer.Write(_serial);
        writer.Write((byte)Kind);
        if (Kind == Incident.None) return;
        writer.Write((ushort)_age);
        writer.Write(_origin);
        writer.Write((sbyte)_direction);
        writer.Write(_spoutSeed);
        writer.Write((byte)_remaining);
        writer.Write((byte)_sunkCells);
        writer.Write((sbyte)_lastHitCell);
        writer.Write((ushort)_emptiedAt);
    }

    private void ReadState(BinaryReader reader, bool showFeedback)
    {
        uint serial = reader.ReadUInt32();
        Incident incident = (Incident)reader.ReadByte();
        bool same = _serial == serial && Kind == incident;
        int previousRemaining = _remaining;
        _serial = serial;
        Kind = incident;
        if (Kind == Incident.None)
        {
            ResetIncident();
            return;
        }
        _age = reader.ReadUInt16();
        _origin = reader.ReadSingle();
        _direction = reader.ReadSByte();
        _spoutSeed = reader.ReadUInt32();
        _remaining = reader.ReadByte();
        _sunkCells = reader.ReadByte();
        _lastHitCell = reader.ReadSByte();
        _emptiedAt = reader.ReadUInt16();
        if (Drift && !same) UpdateDriftMotion(reset: true);
        if (IsSpout) UpdateSpoutPosition();
        if (same && showFeedback && Drift && _remaining < previousRemaining)
            ShowHarvest(_remaining == 0);
    }

    public override void NetSend(BinaryWriter writer) => WriteState(writer);
    public override void NetReceive(BinaryReader reader) => ReadState(reader, false);

    private ModPacket OpenPacket(Packet kind)
    {
        ModPacket packet = Mod.GetPacket();
        packet.Write((byte)LuxPacketId.Olympus_CrossingIncident);
        packet.Write((byte)kind);
        return packet;
    }

    private void Publish()
    {
        if (Main.netMode != NetmodeID.Server) return;
        ModPacket packet = OpenPacket(Packet.State);
        WriteState(packet);
        packet.Send();
    }

    internal void Receive(BinaryReader reader, int sender)
    {
        Packet packet = (Packet)reader.ReadByte();
        if (packet == Packet.State && Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (OlympusCrossing.Active) ReadState(reader, true);
        }
        else if (packet == Packet.Harvest && Main.netMode == NetmodeID.Server && (uint)sender < Main.maxPlayers)
        {
            uint serial = reader.ReadUInt32();
            Point localHit = new(reader.ReadInt16(), reader.ReadInt16());
            if (serial == _serial) Harvest(Main.player[sender], localHit);
        }
    }

    internal void ApplyTyphoonWaves(BoatDriver boat, Player rider, bool airborne, ref uint lastIncident, ref int waveMask)
    {
        if (_serial != lastIncident)
        {
            lastIncident = _serial;
            waveMask = 0;
        }

        if (Kind != Incident.Typhoon || airborne) return;
        for (int slot = 0; slot < Strikes.Length; slot++)
        {
            if ((waveMask & 1 << slot) != 0 ||
                !TryWave(slot, out float x, out _, out bool crest, out int wind) || !crest ||
                Math.Abs(rider.Center.X - x) >= 66f)
                continue;
            waveMask |= 1 << slot;
            bool eased = Math.Abs(rider.velocity.X) <= 2.7f;
            if (!eased) boat.ApplyDrag(.59f);
            boat.ApplyForce(wind * (eased ? .55f : 2.6f));
            int heading = Math.Abs(rider.velocity.X) > .2f ? Math.Sign(rider.velocity.X) : wind;
            OlympusBoatAudio.PlayImpact(new Vector2(x, Surface), heading,
                eased ? .32f : .79f, true, eased ? 2.5f : 5f);
        }
    }

    internal bool TryGetActiveSpout(out WaterspoutPosition spout)
    {
        if (Kind is Incident.SmallSpout or Incident.LargeSpout && SpoutActive)
        {
            spout = SpoutPosition;
            return spout.InLane;
        }
        spout = default;
        return false;
    }

    internal static float Fade(float from, float to, float value) =>
        MathHelper.SmoothStep(0f, 1f, Math.Clamp((value - from) / (to - from), 0f, 1f));
}

internal sealed class OlympusDriftTools : GlobalItem
{
    public override bool? UseItem(Item item, Player player)
    {
        if (player.whoAmI != Main.myPlayer || Main.dedServ || (item.axe <= 0 && item.pick <= 0))
            return null;
        return OlympusCrossingIncidents.Current.UseTool(player, item, Main.MouseWorld.ToPoint()) ? true : null;
    }
}

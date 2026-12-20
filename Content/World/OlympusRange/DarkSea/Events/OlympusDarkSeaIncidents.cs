using System.IO;
using Luxcinder.Content.Vehicles.Boats;
using Luxcinder.Core.Physics;
using Luxcinder.Functions.Networking;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;
internal sealed partial class OlympusDarkSeaIncidents : ModSystem
{
    internal enum Incident : byte { None, Typhoon, SmallSpout, LargeSpout, Driftwood, Sod }
    private enum Packet : byte { State, Harvest }
    private enum Passage : byte { Unarmed, East, West, EastUsed, WestUsed }

    internal static float Surface => OlympusDarkSeaWaterDepth.SurfaceWorldY;
    private const float LargeSpawnClearance = 174f;
    internal const float LargeOuter = 464f;
    internal const float SmallOuter = 224f;
    internal const float LargeCore = 76f;
    internal const float SmallCore = 32f;
    internal const float LaneDepth = .40f;
    private const int SmallSpoutSeconds = 64;
    private const int LargeSpoutSeconds = 92;
    private const int SpoutRecoverySeconds = 20;
    private const int TyphoonSeconds = 25;
    internal const float LargeSpoutLead = 3430f;
    internal const float SmallSpoutLead = 2240f;
    internal static readonly Vector2 TyphoonEyeRange = new(200f, 750f);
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
    private bool _spoutApproachesLane;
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

    internal static OlympusDarkSeaIncidents Current => ModContent.GetInstance<OlympusDarkSeaIncidents>();
    internal Incident Kind { get; private set; }
    internal int Age => _age;
    internal uint Serial => _serial;
    internal float Origin => _origin;
    internal int Direction => _direction;
    internal bool IsLargeSpout => Kind == Incident.LargeSpout;
    internal bool IsSpout => IsSpoutKind(Kind);
    internal bool MainlandRaining { private get; set; }
    internal float Seconds => _age / 60f;
    internal bool Weather => Kind == Incident.Typhoon || IsSpout;
    internal bool Drift => Kind is Incident.Driftwood or Incident.Sod;
    internal int Remaining => _remaining;
    internal int SodMask => _sunkCells;
    internal static int SodCellCount => 4;

    private static int Lifetime(Incident incident) => incident switch
    {
        Incident.Typhoon => TyphoonSeconds * 60,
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
        MainlandRaining = false;
        ResetIncident();
    }

    private void ResetIncident()
    {
        Kind = Incident.None;
        SpoutPosition = default;
        _spoutSeed = 0;
        _spoutApproachesLane = false;
        _age = _remaining = _sunkCells = _emptiedAt = 0;
        _lastHitCell = -1;
#if !LUXCINDER_PRODUCTION
        _developmentSpoutTargetX = _developmentSpoutTargetOffshore = null;
#endif
    }

    public override void PostUpdatePlayers()
    {
        if (!OlympusDarkSea.Active) return;
        if (OlympusMainWorld.Active) MainlandRaining = Main.raining;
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
        if (DevelopmentBridge.DarkSeaWorkbench.Previewing) return;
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
            if (rider.dead || !OlympusDarkSea.At(rider.Center.X) || !rider.GetModPlayer<OlympusVoyagePlayer>().AtHelm) continue;
            float x = OlympusDarkSea.ToLayoutX(rider.Center.X / 16f);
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
        float left = OlympusDarkSea.FromLayoutX(131f) * 16f;
        float right = OlympusDarkSea.FromLayoutX(469f) * 16f;
        if (worldX - radius < left || worldX + radius > right) return false;
        for (int x = (int)((worldX - radius) / 16f); x <= (int)((worldX + radius) / 16f); x++)
        {
            for (int y = OlympusDarkSea.WaterY - 9; y <= OlympusDarkSea.WaterY + 2; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.HasTile || (y >= OlympusDarkSea.WaterY + 1 &&
                    (tile.LiquidType != LiquidID.Water || tile.LiquidAmount < 192)))
                    return false;
            }
        }
        return true;
    }

    private void Start(Incident incident, float x, int side, uint? previewSpoutSeed = null)
    {
        ResetIncident();
        _serial++;
        Kind = incident;
        _origin = x;
        _direction = side;
        _remaining = incident == Incident.Driftwood ? 160 : incident == Incident.Sod ? SodCellCount : 0;
        if (Drift) UpdateDriftMotion(reset: true);
        if (IsSpout)
        {
            _spoutSeed = previewSpoutSeed ?? (uint)Main.rand.Next();
            _spoutApproachesLane = previewSpoutSeed.HasValue || Main.rand.Next(100) < (MainlandRaining ? 65 : 30);
            UpdateSpoutPosition();
        }
        _cooldown = Lifetime(incident) + ClearSailingTicks;
        Array.Clear(_nextToolHit);
        Publish();
    }

    private static bool IsSpoutKind(Incident incident) => incident is Incident.SmallSpout or Incident.LargeSpout;

#if !LUXCINDER_PRODUCTION
    internal void SetDevelopmentIncident(Incident incident, float x = 0f)
    {
        if (incident == Incident.None)
        {
            ResetIncident();
            return;
        }

        int cooldown = _cooldown;
        // Keep the development tracks repeatable and always bring them into the lane.
        const uint smallPreviewTrack = 12;
        const uint largePreviewTrack = 393;
        Start(incident, x, 1, incident == Incident.LargeSpout ? largePreviewTrack : smallPreviewTrack);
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

    internal static float Fade(float from, float to, float value) =>
        MathHelper.SmoothStep(0f, 1f, Math.Clamp((value - from) / (to - from), 0f, 1f));
}

internal sealed class OlympusDriftTools : GlobalItem
{
    public override bool? UseItem(Item item, Player player)
    {
        if (player.whoAmI != Main.myPlayer || Main.dedServ || (item.axe <= 0 && item.pick <= 0))
            return null;
        return OlympusDarkSeaIncidents.Current.UseTool(player, item, Main.MouseWorld.ToPoint()) ? true : null;
    }
}

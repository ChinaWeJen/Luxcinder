using Luxcinder.Content.World.WholeBuildings;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusDarkSeaRuinMotion : ModSystem
{
    private static readonly BuildingPose WorldPose = new(Vector2.Zero, Vector2.Zero, 0f);

    internal sealed class Motion(WholeBuilding body)
    {
        internal WholeBuilding Body = body;
        internal BuildingPose Pose = RestPose(body);
        internal BuildingPose Previous = RestPose(body);
        internal bool InWater { get; private set; }
        private readonly FloatingBodyWaveMotion _waveMotion = body.IsHeavySeaBuilding
            ? new(.48f, 1f, .38f, 1f) : new(1.48f, .70f, 1.30f, .72f);
        private OlympusDebrisBuoyancy _debris = new(body.IsDebrisCrate, body.DebrisHalfSize);
        private Vector3? _remoteDebris;
        private bool _remoteDebrisWet;
        private uint _remoteDebrisTick;
        private float _fallDistance;
        private float _lastKeelGap;
        private bool _sampledKeel;

        private static BuildingPose RestPose(WholeBuilding body) => new(body.MotionPivot, Vector2.Zero, 0f);

        internal void ReceiveDebris(Vector3 worldPose, bool wet)
        {
            _remoteDebris = worldPose;
            _remoteDebrisWet = wet;
            _remoteDebrisTick = Main.GameUpdateCount;
        }

        internal void RecordVerticalStep(int step, bool moved)
        {
            if (step > 0 && moved)
                _fallDistance += 16f;
            else if (step < 0 || step > 0 && !InWater)
                _fallDistance = 0f;
        }

        private float MassPerWidth => Body.SeaMass / Math.Max(1f, Body.Bounds.Width);

        internal void EnterWater(float speed, bool falling)
        {
            if (falling)
            {
                if (Body.IsDebris)
                    _debris.EnterWater(speed, MassPerWidth);
                else
                    _waveMotion.EnterWater(speed, MassPerWidth);
            }

            float span = Math.Clamp(Body.Bounds.Width * 6f, 7f, 82f);
            float x = Body.IsDebris ? Pose.Pivot.X + Pose.Offset.X : Body.WavePivot.X;
            float mass = MathF.Sqrt(Body.SeaMass) * .43f;
            if (span < 42f)
                SprayAt(x, span, mass);
            else
            {
                // Displacement leaves both open sides of the hull.
                float half = Body.Bounds.Width * 8f;
                SprayAt(x - half - 5f, span, mass * .72f);
                SprayAt(x + half + 5f, span, mass * .72f);
            }

            void SprayAt(float contactX, float width, float weight) =>
                OlympusSeaImpactSystem.Hit(contactX, OlympusDarkSeaWaterDepth.SurfaceWorldY, 0f, speed,
                    OlympusSeaImpactSystem.StrengthAt(speed, weight), width);
        }

        internal void Advance(WholeBuilding next)
        {
            Body = next;
            Previous = Pose;
            if (next.IsDebris)
            {
                AdvanceDebris();
                return;
            }

            Vector2 pivot = next.WavePivot;
            InWater = HasWater(next.Bounds, (int)(pivot.Y / 16f), includeSides: true);
            ResolveWaterContact(InWater && pivot.Y >= OlympusDarkSeaWaterDepth.SurfaceWorldY - 17f,
                pivot.Y + Pose.Offset.Y - OlympusDarkSeaWaterDepth.SurfaceWorldY + OlympusStormSea.LiftAt(pivot.X));
            Vector3 target = InWater
                ? FloatingBodyWaveMotion.WaveTarget(pivot.X, next.Bounds.Width * 16f, OlympusStormSea.Phases, OlympusStormSea.LiftAt)
                : Vector3.Zero;
            if (InWater && next.IsHeavySeaBuilding)
                target = HeavyWaveTarget(target, OlympusDarkSeaWeather.StormAt(pivot.X));
            if (InWater)
                target.Y += Math.Clamp(MassPerWidth * .69f - 1.6f, 0f, next.IsHeavySeaBuilding ? 9f : 5f);
            BuildingPose start = Previous.Rebase(pivot);
            BuildingPose proposed = _waveMotion.Advance(pivot, target);
            if (OlympusDarkSeaRuinPlayerCollision.CanAdvance(next, start, proposed, Main.maxPlayers))
                Pose = proposed;
            else
            {
                // Hold the hull when there is no room to move an obstructing player safely.
                Pose = start;
                _waveMotion.Reset(start);
            }
        }

        private void AdvanceDebris()
        {
            Vector2 pivot = Body.MotionPivot;
            BuildingPose start = Previous.Rebase(pivot);
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                if (_remoteDebris is Vector3 remote && unchecked(Main.GameUpdateCount - _remoteDebrisTick) <= 24)
                {
                    InWater = _remoteDebrisWet;
                    var target = new BuildingPose(pivot, new Vector2(remote.X, remote.Y) - pivot, remote.Z);
                    Pose = start.Interpolate(target, .32f);
                }
                else
                {
                    InWater = false;
                    Pose = start.Interpolate(RestPose(Body), .25f);
                }
                return;
            }

            Rectangle waterProbe = Body.Bounds;
            waterProbe.Inflate(1, 0);
            InWater = HasWater(waterProbe, (int)(Body.WavePivot.Y / 16f));
            if (!InWater)
            {
                _debris.Stop();
                _sampledKeel = false;
                Pose = _fallDistance > 0f ? RestPose(Body) : new BuildingPose(pivot, new Vector2(start.Offset.X, 0f), start.Angle);
                return;
            }

            float centerX = pivot.X + start.Offset.X;
            float reach = Body.DebrisHalfSize.X;
            Vector3 phases = OlympusStormSea.Phases;
            float storm = OlympusDarkSeaWeather.StormAt(centerX);
            var incident = OlympusDarkSeaIncidents.Current;
            Vector2 wave = incident.DebrisWaveAt(centerX);
            float centerLift = Lift(centerX) + wave.X;
            float leftLift = Lift(centerX - reach) + incident.DebrisWaveAt(centerX - reach).X;
            float rightLift = Lift(centerX + reach) + incident.DebrisWaveAt(centerX + reach).X;
            float surface = (leftLift + 2f * centerLift + rightLift) * -.25f + 2f;
            float slope = MathF.Atan2(leftLift - rightLift, 2f * reach);
            float current = OlympusStormSea.SurfaceFlowAt(centerX, phases);
            float breaker = Math.Clamp(OlympusStormSea.BreakerPushAt(centerX, phases, storm) + wave.Y, -1f, 1f);
            Vector3 position = new(start.Offset.X, start.Offset.Y + pivot.Y - Body.WavePivot.Y, start.Angle);
            float keel = _fallDistance > 0f ? Body.WavePivot.Y - OlympusDarkSeaWaterDepth.SurfaceWorldY - surface :
                position.Y + Body.DebrisHalfSize.Y - OlympusDebrisBuoyancy.MassOffset(Body.IsDebrisCrate, Body.DebrisShape).Y - surface;
            ResolveWaterContact(Body.WavePivot.Y >= OlympusDarkSeaWaterDepth.SurfaceWorldY - 17f, keel);
            Vector3 floated = _debris.Advance(position, surface, slope, current, breaker,
                MassPerWidth, Body.DebrisShape, incident.DebrisSpoutForce(centerX));
            Vector2 offset = new(floated.X, Math.Clamp(floated.Y + Body.WavePivot.Y - pivot.Y, -72f, 72f));
            BuildingPose proposed = new(pivot, offset, floated.Z);
            if (DebrisContact(proposed, out Vector2 correction))
            {
                if (correction.LengthSquared() > .01f)
                    _debris.Hit(Vector2.Normalize(correction));
                // Persistent overlap can occur when a wave turns a piece against a hull. Back out one tick.
                proposed = correction.LengthSquared() <= 16f
                    ? new BuildingPose(pivot, offset + correction, floated.Z)
                    : start;
                offset = proposed.Offset;
            }
            if (!OlympusDarkSeaRuinPlayerCollision.CanAdvance(Body, start, proposed, Main.maxPlayers))
            {
                _debris.Stop();
                Pose = start;
                return;
            }

            // Move the tile backing as the center crosses a tile boundary. Rebase the pose to keep it continuous.
            if (Math.Abs(offset.X) >= 8f)
            {
                int direction = Math.Sign(offset.X);
                if (ModContent.GetInstance<WholeBuildingSystem>().TryDrift(Body, direction))
                    proposed = proposed.Rebase(Body.MotionPivot);
                else
                {
                    _debris.Hit(new Vector2(-direction, 0f));
                    proposed = new BuildingPose(pivot, new Vector2(direction * 7.99f, offset.Y), proposed.Angle);
                }
            }
            Pose = proposed;

            float Lift(float x) => OlympusStormSea.UnbrokenLiftAt(x, phases, storm) +
                2.6f * (1f - storm) * MathF.Sin(x * .0039f + phases.Y + 1.1f);
        }

        private void ResolveWaterContact(bool nearSurface, float keelGap)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient) return;

            float closing = keelGap - _lastKeelGap;
            float speed = _fallDistance > 0f && nearSurface ? Math.Min(17f, MathF.Sqrt(2f * .48f * _fallDistance)) : 0f;
            bool falling = speed > 0f;
            if (!falling && nearSurface && _sampledKeel && _lastKeelGap < -.3f && keelGap >= 0f && closing >= 2.5f)
                speed = Math.Min(closing, 15f);
            _sampledKeel = nearSurface;
            _lastKeelGap = keelGap;
            if (speed <= 0f) return;

            _fallDistance = 0f;
            EnterWater(speed, falling);
            if (Main.netMode == NetmodeID.Server)
                GetInstance<WholeBuildingSystem>().SendSeaContact(Body.Key, speed, falling);
        }

        private bool DebrisContact(BuildingPose proposed, out Vector2 correction)
        {
            Vector2 half = Body.DebrisHalfSize - Vector2.One;
            Vector2 geometryOffset = -OlympusDebrisBuoyancy.MassOffset(Body.IsDebrisCrate, Body.DebrisShape);
            if (Body.DebrisShape == BlockType.HalfBlock)
            {
                half.Y = 3f;
                geometryOffset.Y += 4f;
            }
            Vector2 center = proposed.Pivot + proposed.Offset + proposed.Rotate(geometryOffset);
            if (BuildingCollision.Overlaps(null, WorldPose, center, half, out correction,
                OlympusDarkSeaRuinPlayerCollision.IsMovingTile, proposed.Angle, includeCrate: true))
                return true;

            foreach (Motion other in Active)
            {
                if (other == this)
                    continue;
                Rectangle bounds = other.Body.Bounds;
                Vector2 relative = other.Pose.ToRest(center);
                float padding = half.Length();
                if (relative.X < bounds.Left * 16f - padding || relative.X > bounds.Right * 16f + padding ||
                    relative.Y < bounds.Top * 16f - padding || relative.Y > bounds.Bottom * 16f + padding)
                    continue;
                if (BuildingCollision.Overlaps(other.Body, other.Pose, center, half, out correction,
                    boxAngle: proposed.Angle, includeCrate: true))
                    return true;
            }
            return false;
        }
    }

    private static readonly Dictionary<string, Motion> Motions = new();
    internal static Dictionary<string, Motion>.ValueCollection Active => Motions.Values;

    public override void OnWorldUnload() => Motions.Clear();

    internal static BuildingPose? PoseOf(WholeBuilding body) =>
        body.Key != null && Motions.TryGetValue(body.Key, out Motion motion) ? motion.Pose : null;

    internal static Motion Near(Point point, int horizontal, int vertical)
    {
        foreach (Motion motion in Active)
        {
            Rectangle bounds = motion.Body.Bounds;
            bounds.Inflate(horizontal, vertical);
            if (bounds.Contains(point)) return motion;
        }
        return null;
    }

    internal static void Advance(WholeBuilding body) => Track(body).Advance(body);

    internal static Motion Track(WholeBuilding body)
    {
        if (!Motions.TryGetValue(body.Key, out Motion motion))
            Motions.Add(body.Key, motion = new(body));
        return motion;
    }

    internal static void Forget(string key) => Motions.Remove(key);

    private static Vector3 HeavyWaveTarget(Vector3 wave, float storm)
    {
        // Let small waves pass under the heavy base. Storm swells can move it by a fraction of a tile.
        float response = OlympusDarkSeaIncidents.Fade(.25f, .9f, storm);
        return response * new Vector3(0f, Math.Clamp(wave.Y * .20f, -6f, 6f), Math.Clamp(wave.Z * .15f, -.006f, .006f));
    }

    private static bool HasWater(Rectangle bounds, int row, bool includeSides = false)
    {
        if (!WorldGen.InWorld(bounds.Left, row, 2) || !WorldGen.InWorld(bounds.Right - 1, row, 2))
            return false;

        // A solid island can occupy every sample inside its bounds at the waterline.
        int wet = includeSides ? Sample(bounds.Left - 1) + Sample(bounds.Right) : 0;
        for (int i = 0; i < 5; i++)
            wet += Sample(bounds.Left + (2 * i + 1) * bounds.Width / 10);
        return wet >= 2;

        int Sample(int x)
        {
            for (int y = row - 1; y <= row + 1; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.LiquidType == LiquidID.Water && tile.LiquidAmount >= 48)
                    return 1;
            }
            return 0;
        }
    }
}

using Luxcinder.Content.World.WholeBuildings;
using Luxcinder.Core.Physics;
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
        private readonly DampedSpring2D _translation = new(1.48f, .70f, Vector2.Zero);
        private readonly DampedSpring2D _roll = new(1.30f, .72f, Vector2.Zero);
        private OlympusDebrisBuoyancy _debris = new(body.IsDebrisCrate, body.DebrisHalfSize);
        private Vector3? _remoteDebris;
        private bool _remoteDebrisWet;
        private uint _remoteDebrisTick;

        private static BuildingPose RestPose(WholeBuilding body) => new(body.MotionPivot, Vector2.Zero, 0f);

        internal void ReceiveDebris(Vector3 worldPose, bool wet)
        {
            _remoteDebris = worldPose;
            _remoteDebrisWet = wet;
            _remoteDebrisTick = Main.GameUpdateCount;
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
            InWater = HasWater(next.Bounds, (int)(pivot.Y / 16f));
            Vector3 target = InWater
                ? WaveTarget(pivot.X, next.Bounds.Width * 16f, OlympusStormSea.Phases, OlympusStormSea.LiftAt)
                : Vector3.Zero;
            BuildingPose start = Previous.Rebase(pivot);
            BuildingPose proposed = Integrate(pivot, target, _translation, _roll);
            if (OlympusDarkSeaRuinPlayerCollision.CanAdvance(next, start, proposed, Main.maxPlayers))
                Pose = proposed;
            else
            {
                // Hold the hull when there is no room to move an obstructing player safely.
                Pose = start;
                _translation.Reset(start.Offset);
                _roll.Reset(new Vector2(start.Angle, 0f));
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
                Pose = new BuildingPose(pivot, new Vector2(start.Offset.X, 0f), start.Angle);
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
            Vector3 floated = _debris.Advance(position, surface, slope, current, breaker, Body.DebrisShape);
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

    internal static Vector3 WaveTarget(float center, float span, Vector3 phases, Func<float, Vector3, float> lift)
    {
        // Average three stations per side. A long building bridges several short crests at once.
        float left = Sample(center - span * .38f) * .55f + Sample(center - span * .23f) * .30f + Sample(center - span * .08f) * .15f;
        float right = Sample(center + span * .38f) * .55f + Sample(center + span * .23f) * .30f + Sample(center + span * .08f) * .15f;
        float roll = Math.Clamp(MathF.Atan2(left - right, span * .58f), -.082f, .082f);
        return new Vector3(Math.Clamp(-50f * roll, -5f, 5f), -(left + right) * .5f, roll);

        float Sample(float x) => lift(x, phases) + 2.6f * MathF.Sin(x * .0039f + phases.Y + 1.1f);
    }

    private static BuildingPose Integrate(Vector2 pivot, Vector3 target, DampedSpring2D translation, DampedSpring2D roll)
    {
        const float Step = 1f / 60f;
        Vector2 offset = translation.Update(new Vector2(target.X, target.Y), Step);
        float angle = roll.Update(new Vector2(target.Z, 0f), Step).X;
        return new BuildingPose(pivot, offset, angle);
    }

    private static bool HasWater(Rectangle bounds, int row)
    {
        if (!WorldGen.InWorld(bounds.Left, row, 2) || !WorldGen.InWorld(bounds.Right - 1, row, 2))
            return false;

        int wet = 0;
        for (int i = 0; i < 5; i++)
        {
            int x = bounds.Left + (2 * i + 1) * bounds.Width / 10;
            for (int y = row - 1; y <= row + 1; y++)
            {
                Tile tile = Main.tile[x, y];
                if (tile.LiquidType != LiquidID.Water || tile.LiquidAmount < 48)
                    continue;
                wet++;
                break;
            }
        }
        return wet >= 2;
    }
}

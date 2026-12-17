using Luxcinder.Content.World.WholeBuildings;
using Luxcinder.Core.Physics;
using Terraria.ModLoader;

namespace Luxcinder.Content.World.OlympusRange;

internal sealed class OlympusCrossingRuinMotion : ModSystem
{
    internal static WholeBuilding Body { get; private set; }
    internal static BuildingPose Pose { get; private set; }
    internal static BuildingPose PreviousPose { get; private set; }

    private static readonly DampedSpring2D Translation = new(1.48f, .70f, Vector2.Zero);
    private static readonly DampedSpring2D Roll = new(1.30f, .72f, Vector2.Zero);

    public override void OnWorldUnload() => Advance(null);

    internal static BuildingPose? PoseOf(WholeBuilding body) => Body == body ? Pose : null;

    internal static void Advance(WholeBuilding body)
    {
        if (body == null)
        {
            Body = null;
            Translation.Reset(Vector2.Zero);
            Roll.Reset(Vector2.Zero);
            return;
        }

        Vector2 pivot = body.WavePivot;
        BuildingPose last = Body == null ? new(pivot, Vector2.Zero, 0f) : Pose;
        Body = body;
        PreviousPose = last;

        Vector3 target = HasWater(body.Bounds, (int)(pivot.Y / 16f))
            ? WaveTarget(pivot.X, body.Bounds.Width * 16f, OlympusStormSea.Phases, OlympusStormSea.LiftAt)
            : Vector3.Zero;

        Pose = Integrate(pivot, target);
    }

    internal static Vector3 WaveTarget(float center, float span, Vector3 phases, Func<float, Vector3, float> lift)
    {
        // Average three stations per side. A long building bridges several short crests at once.
        float left = Sample(center - span * .38f) * .55f + Sample(center - span * .23f) * .30f + Sample(center - span * .08f) * .15f;
        float right = Sample(center + span * .38f) * .55f + Sample(center + span * .23f) * .30f + Sample(center + span * .08f) * .15f;
        float roll = Math.Clamp(MathF.Atan2(left - right, span * .58f), -.082f, .082f);
        return new Vector3(Math.Clamp(-50f * roll, -5f, 5f), -(left + right) * .5f, roll);

        float Sample(float x) => lift(x, phases) + 2.6f * MathF.Sin(x * .0039f + phases.Y + 1.1f);
    }

    internal static BuildingPose Integrate(Vector2 pivot, Vector3 target)
    {
        const float Step = 1f / 60f;
        Vector2 offset = Translation.Update(new Vector2(target.X, target.Y), Step);
        float angle = Roll.Update(new Vector2(target.Z, 0f), Step).X;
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

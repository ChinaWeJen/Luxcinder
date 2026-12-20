using Terraria.ID;

namespace Luxcinder.Content.World.OlympusRange;

public static partial class OlympusRangeWorldGen
{
    private const float Snowline = .38f;
    private const float AlpineTreeline = .76f;

    private readonly record struct Snowpack(int SnowDepth, int IceDepth, int ExposedDepth)
    {
        internal ushort? TileAt(int depth)
        {
            if (depth < ExposedDepth) return TileID.Granite;
            if (depth < SnowDepth) return TileID.SnowBlock;
            return depth < IceDepth ? TileID.IceBlock : null;
        }
    }

    private static int SurfaceGrade(OlympusRangeContext ctx, int index) =>
        Math.Abs(ctx.MountainSurfaceTargets[Math.Min(ctx.Region.Width - 1, index + 2)] -
            ctx.MountainSurfaceTargets[Math.Max(0, index - 2)]);

    internal static float GetSnowlineAt(float x) =>
        Snowline + .048f * MathF.Sin(x * .015f) + .022f * MathF.Sin(x * .057f);

    private static Snowpack GetSnowpack(OlympusRangeContext ctx, int index, int grade, float elevation)
    {
        int x = ctx.Region.StartX + index;
        float snowline = GetSnowlineAt(x);
        if (elevation < snowline) return default;

        int y = ctx.MountainSurfaceTargets[index];
        float drift = MathF.Sin(x * .071f + y * .043f) + .48f * MathF.Sin(x * .139f);
        float belt = SmoothStep((elevation - snowline) / .32f);
        int depth = Math.Clamp((int)(8f + 39f * belt + drift * 8f - grade), 3, 54);
        int ice = drift > -.25f ? 5 + (int)(belt * 9f + Math.Max(0, drift) * 3f) : 0;
        int cliff = grade >= 8 && drift < -.28f ? Math.Min(depth - 1, grade - 5) : 0;
        // Ice surfaces in wind-cut gullies and remains buried beneath the neighboring drifts.
        return grade >= 4 && belt > .30f && drift > .88f
            ? new(0, depth + ice, 0)
            : new(depth, depth + ice, cliff);
    }

    private static void DecorateSnowfield(int x, int floor, float elevation, int grade)
    {
        if (grade > 4 || elevation > .83f || MathF.Sin(x * .088f + floor * .06f) < -.12f ||
            !WorldGen.genRand.NextBool(8)) return;

        const int ShiverthornStyle = 6;
        WorldGen.PlaceAlch(x, floor - 1, ShiverthornStyle);
    }

    private static bool TryGrowSnowfieldTree(int x, int floor, float elevation, int grade, int lastTree)
    {
        if (elevation >= AlpineTreeline || grade > 4 || x - lastTree < 9) return false;
        float shelter = SmoothStep((MathF.Sin(x * .044f) + .44f * MathF.Sin(x * .107f) + .45f) / 1.50f);
        float cold = SmoothStep((elevation - Snowline) / (AlpineTreeline - Snowline));
        float density = MathHelper.Lerp(.44f, .035f, cold) * shelter;
        return WorldGen.genRand.NextFloat() < density && ForceGrowTree(x, floor, 25, snowTree: true);
    }
}

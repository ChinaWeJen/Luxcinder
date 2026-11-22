using System.Diagnostics;
using System.Text.Json;
using Luxcinder.Common.Graphics.NightmareNebula;
using Microsoft.Xna.Framework;

internal static class Program
{
    internal static int Checks;
    internal static void Check(bool value, string name)
    { if (!value) throw new Exception(name); Checks++; Console.WriteLine("PASS " + name); }
    [STAThread]
    private static void Main(string[] args)
    {
        BackdropChecks();
        LogicChecks();
        if (args.Length >= 3) GpuChecks.Run(args);
        Console.WriteLine($"PASS: {Checks} nebula checks.");
    }

    private static void BackdropChecks()
    {
        const string sample = """
        { "version":1, "layers":[
          {"id":"Vein", "asset":"Assets/Textures/NightmareArena/Backdrop/Veins.png", "x":12,"y":20,"width":16,"height":8},
          {"id":"Disabled", "asset":"Assets/Textures/NightmareArena/Backdrop/Unused", "enabled":false}
        ] }
        """;
        NightmareBackdropDefinition parsed = NightmareBackdropDefinition.Parse(System.Text.Encoding.UTF8.GetBytes(sample));
        NightmareBackdropLayer layer = parsed.Layers[0];
        Check(parsed.Layers.Count == 2 && layer.Asset.EndsWith("/Veins") && !parsed.Layers[1].Enabled,
            "artist composition supports disabled layers and optional PNG suffixes");
        byte[] withBom = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(System.Text.Encoding.UTF8.GetBytes(sample)).ToArray();
        Check(NightmareBackdropDefinition.Parse(withBom).Layers.Count == 2,
            "artist JSON saved with a UTF-8 BOM still loads");
        Check(layer.WorldOffset(false) == new Vector2(192, 320) && layer.WorldOffset(true) == new Vector2(2752, 320) &&
            layer.DisplaySize == new Vector2(256, 128), "artist placement and reflection use tile units, independently of texture dimensions");
        bool Reject(string source)
        {
            try { NightmareBackdropDefinition.Parse(System.Text.Encoding.UTF8.GetBytes(source)); return false; }
            catch (Exception ex) when (ex is System.IO.InvalidDataException or JsonException) { return true; }
        }
        Check(Reject(sample.Replace("\"version\":1", "\"version\":2")), "unknown artist composition versions report an error");
        Check(Reject(sample.Replace("\"x\":12", "\"x\":199")), "artist placements outside the arena report an error");
        Check(Reject(sample.Replace("\"id\":\"Disabled\"", "\"id\":\"Vein\"")), "duplicate layer IDs report an error");
        Check(Reject(sample.Replace("Backdrop/Veins.png", "../Veins.png")), "invalid artist asset paths report an error");
    }

    private static NebulaFlowField Field(int w = 128, int h = 72, int seed = 9127)
        => new(w, h, seed, (_, _) => true);
    private static float Mean(NebulaFlowField f, Vector2 p, float inner, float outer)
    {
        float sum = 0; int count = 0;
        for (int y = 0; y < f.Height; y++) for (int x = 0; x < f.Width; x++)
        {
            float r = Vector2.Distance(f.CellPosition(x, y), p);
            if (r >= inner && r < outer && f.IsOpen(x, y)) { sum += f.DensityAt(x, y); count++; }
        }
        return sum / Math.Max(1, count);
    }
    private static double Mass(NebulaFlowField f)
    { double s = 0; for (int y = 0; y < f.Height; y++) for (int x = 0; x < f.Width; x++) s += f.DensityAt(x, y); return s; }

    private static void LogicChecks()
    {
        var f = Field(); Vector2 point = new(54, 55);
        var actor = new[] { new NebulaInteractor(point, point) };
        float initial = Mean(f, point, 0, 3.5f), rim = Mean(f, point, 6, 12);
        for (int i = 0; i < 120; i++) f.Step(1f / 30, actor, ReadOnlySpan<NebulaRay>.Empty, replenish: false, ambientWind: false);
        float cleared = Mean(f, point, 0, 3.5f), piled = Mean(f, point, 6, 12);
        Check(cleared < initial * .4f, $"stationary player clears body space ({cleared:F3}/{initial:F3})");
        Check(piled > rim * 1.1f, $"displaced density piles up beyond the clearing ({piled:F3}/{rim:F3})");
        var pristine = Field(); double mass = Mass(pristine);
        Check(Math.Abs(Mass(f) - mass) / mass < .00001, "player push transports density rather than deleting a circular patch");
        for (int i = 0; i < 270; i++) f.Step(1f / 30, ReadOnlySpan<NebulaInteractor>.Empty, ReadOnlySpan<NebulaRay>.Empty);
        float recovered = Mean(f, point, 0, 3.5f);
        Check(recovered > initial * .55f, $"departed player wake refills gradually within nine seconds ({recovered:F3})");

        var left = new NebulaFlowField(128, 72, 9127, (x, _) => x < 98 || x > 102);
        double originalMass = Mass(left);
        for (int i = 0; i < 200; i++) left.Step(1f / 30, actor, ReadOnlySpan<NebulaRay>.Empty, replenish: false);
        Check(Math.Abs(Mass(left) - originalMass) / originalMass < .00001, "closed obstacle faces preserve total transported density");
        Check(Enumerable.Range(0, 72).All(y => left.DensityAt(63, y) == 0 && left.DensityAt(64, y) == 0), "solid wall cells never contain fog");

        var multi = Field(); var players = new[] { actor[0], new NebulaInteractor(new(145, 62), new(145, 62)) };
        float otherInitial = Mean(multi, new(145, 62), 0, 3.5f);
        for (int i = 0; i < 100; i++) multi.Step(1f / 30, players, ReadOnlySpan<NebulaRay>.Empty);
        Check(Mean(multi, point, 0, 3.5f) < initial * .45f && Mean(multi, new(145, 62), 0, 3.5f) < otherInitial * .45f,
            "both nearby players independently displace the local field");

        var teleported = Field(); var landed = Field();
        teleported.Step(1f / 30, new[] { new NebulaInteractor(new(10, 10), new(180, 90)) }, ReadOnlySpan<NebulaRay>.Empty);
        landed.Step(1f / 30, new[] { new NebulaInteractor(new(180, 90), new(180, 90)) }, ReadOnlySpan<NebulaRay>.Empty);
        Check(teleported.Sample(new(100, 50)) == landed.Sample(new(100, 50)), "teleport does not cut an arena-wide trail");

        var rayField = Field();
        var rays = new[] { new NebulaRay(new(-20, 48), Vector2.UnitX, 250, 5, 1, .86f) };
        for (int i = 0; i < 30; i++) rayField.Step(1f / 30, ReadOnlySpan<NebulaInteractor>.Empty, rays);
        Check(rayField.VisibilityAt(60, 33) < .35f && rayField.VisibilityAt(60, 15) > .99f, "laser corridor fades locally while distant fog stays visible");
        Vector2 shoulder = new(95, 54);
        float peak = rayField.SampleBeamLight(shoulder);
        Check(peak > .4f && rayField.SampleBeamLight(new(95, 67)) == 0f && rayField.VisibilityAt(60, 37) > .99f,
            "beam light reaches the fog beside the cleared channel and stops before distant fog");
        var changedQuality = Field(80, 44);
        changedQuality.Inherit(rayField);
        Check(changedQuality.HasBeamLight && Math.Abs(changedQuality.SampleBeamLight(shoulder) - peak) < .06f,
            "beam light carries across quality changes");
        rayField.Step(1f / 30, ReadOnlySpan<NebulaInteractor>.Empty, ReadOnlySpan<NebulaRay>.Empty);
        Check(rayField.SampleBeamLight(shoulder) is > .2f && rayField.SampleBeamLight(shoulder) < peak,
            "beam extinction starts with a brief fade");
        for (int i = 0; i < 60; i++) rayField.Step(1f / 30, ReadOnlySpan<NebulaInteractor>.Empty, ReadOnlySpan<NebulaRay>.Empty);
        Check(rayField.VisibilityAt(60, 33) > .99f && !rayField.HasBeamLight, "laser corridor and light restore after the attack");
        var shortRay = new NebulaRay(new(45, 48), Vector2.UnitX, 30, 3.5f, .65f, .32f);
        for (int i = 0; i < 12; i++) rayField.Step(1f / 30, ReadOnlySpan<NebulaInteractor>.Empty, new[] { shortRay, shortRay });
        Check(rayField.SampleBeamLight(new(60, 48)) is > .24f and <= .32f && rayField.SampleBeamLight(new(90, 48)) == 0f,
            "overlapping warnings stay dim and stop lighting fog beyond their visible tip");
        var inherited = Field(160, 84); inherited.Inherit(f);
        Check(Math.Abs(inherited.Sample(point) - f.Sample(point)) < .04f && inherited.Time == f.Time,
            "changing quality preserves the evolving field and its time");

        foreach (var size in new[] { (80, 44), (112, 60), (128, 72), (160, 84), (256, 144) })
        {
            var stable = Field(size.Item1, size.Item2); double total = Mass(stable);
            for (int tick = 0; tick < 180; tick++)
            {
                Vector2 pos = new(50 + tick * .38f, 54 + MathF.Sin(tick * .06f) * 6);
                Vector2 prev = new(50 + (tick - 1) * .38f, 54 + MathF.Sin((tick - 1) * .06f) * 6);
                stable.Step(1f / 30, new[] { new NebulaInteractor(prev, pos), new NebulaInteractor(pos, pos) }, rays, replenish: false);
            }
            bool valid = true;
            for (int y = 0; y < stable.Height; y++) for (int x = 0; x < stable.Width; x++)
                valid &= float.IsFinite(stable.DensityAt(x, y)) && stable.DensityAt(x, y) >= 0;
            Check(valid && Math.Abs(Mass(stable) - total) / total < .00002, $"transport remains finite, nonnegative and conservative at {size}");
        }
        var benchmark = Field(); var times = new double[300];
        for (int tick = 0; tick < times.Length; tick++)
        { long t = Stopwatch.GetTimestamp(); benchmark.Step(1f / 30, players, rays); times[tick] = Stopwatch.GetElapsedTime(t).TotalMilliseconds; }
        Array.Sort(times);
        Console.WriteLine(JsonSerializer.Serialize(new { simulation = "128x72, two players, one laser", cpuMedianMs = times[150], cpuP95Ms = times[285] }));
        Check(Field(seed: 42).Sample(point) != pristine.Sample(point), "different arena seeds change the connected density structure");
    }
}

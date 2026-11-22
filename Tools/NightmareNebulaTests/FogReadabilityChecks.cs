using System.Text.Json;
using Luxcinder.Common.Graphics.NightmareNebula;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

internal static class FogReadabilityChecks
{
    internal static void Run(GraphicsDevice device, SpriteBatch batch, Effect shader,
        NebulaRenderer renderer, Vector2 eye, string output)
    {
        var field = new NebulaFlowField(128, 72, 9127, (_, _) => true);
        Color[] Pixels(float floor = 0)
        {
            renderer.Prepare(device, batch, shader, field, VfxQuality.High, eye, 1, floor);
            device.SetRenderTarget(null);
            var pixels = new Color[renderer.Surface.Width * renderer.Surface.Height];
            renderer.Surface.GetData(pixels);
            return pixels;
        }
        float Alpha(Color[] pixels, Vector2 point, float radius = 2.5f)
        {
            double sum = 0; int count = 0, width = renderer.Surface.Width, height = renderer.Surface.Height;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                Vector2 p = new((x + .5f) * 200 / width, (y + .5f) * 104 / height);
                if (Vector2.DistanceSquared(p, point) < radius * radius)
                { sum += pixels[y * width + x].A / 255f; count++; }
            }
            return (float)(sum / Math.Max(1, count));
        }
        Color[] initial = Pixels();
        double mean = initial.Average(c => c.A / 255.0);
        Program.Check(mean > .29 && mean < .56, $"connected mist has substantial translucent coverage ({mean:F3})");
        Program.Check(initial.Max(c => c.A) <= 175, "upper fog keeps a translucent opacity ceiling");
        Color[] floorBefore = Pixels(1);
        Vector2 player = new(150, 91);
        float before = Alpha(floorBefore, player);
        for (int i = 0; i < 120; i++)
            field.Step(1f / 30, new[] { new NebulaInteractor(player, player) }, ReadOnlySpan<NebulaRay>.Empty);
        float cleared = Alpha(Pixels(1), player);
        Program.Check(cleared < before * .4f, $"player displaces the dense floor layer as well as upper fog ({cleared:F3}/{before:F3})");
        field = new NebulaFlowField(128, 72, 9127, (_, _) => true);
        var rays = new[] { new NebulaRay(new(130, 20), Vector2.UnitY, 90, 5, 1) };
        for (int i = 0; i < 30; i++) field.Step(1f / 30, ReadOnlySpan<NebulaInteractor>.Empty, rays);
        Color[] during = Pixels(1);
        float laserFloor = Alpha(during, new(130, 90), 1), originalFloor = Alpha(floorBefore, new(130, 90), 1);
        Program.Check(laserFloor < originalFloor * .35f, "laser corridor also clears the dense floor layer");
        Program.Check(Alpha(during, new(145, 90), 1) > Alpha(floorBefore, new(145, 90), 1) * .9f,
            "a laser preserves dense mist away from its own corridor");
        File.WriteAllText(Path.Combine(output, "fog-readability.json"), JsonSerializer.Serialize(new {
            meanOpacity = mean, floorBefore = before, floorAfterPlayer = cleared, floorLaserBefore = originalFloor,
            floorLaserDuring = laserFloor, gamePlaytest = false
        }));
    }
}

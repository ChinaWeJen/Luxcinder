using Luxcinder.Common.Graphics.NightmareNebula;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

internal static class LightingChecks
{
    internal static void Run(GraphicsDevice device, SpriteBatch batch, ContentManager content,
        NightmareBackdropSprite[] sprites, Texture2D fog, NebulaFlowField field, Texture2D pixel, string output)
    {
        const int width = 1200, height = 624;
        var map = new NightmareEnvironmentMap();
        using var renderer = new NightmareEnvironmentRenderer();
        using var target = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        using var tileCache = new RenderTarget2D(device, width, height, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
        Effect shader = content.Load<Effect>("NightmareEnvironment");
        bool Cavity(int x, int y) => x > 8 && x < 191 && y > 7 && y < 98 && !(x > 170 && y < 28);
        Color[] Capture(string name = null, bool cached = false, bool platform = false)
        {
            device.SetRenderTarget(target); device.Clear(Color.Transparent);
            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.CreateScale(.375f));
            renderer.Draw(batch, Vector2.Zero, Vector2.Zero);
            // This is the actual Main order now used by the hook: atmosphere, then non-solid tiles.
            if (platform && !cached) batch.Draw(pixel, new Rectangle(1200, 800, 240, 8), new Color(135, 115, 147));
            if (platform && cached) batch.Draw(tileCache, Vector2.Zero, null, Color.White, 0, Vector2.Zero, 1f / .375f, SpriteEffects.None, 0);
            batch.End(); device.SetRenderTarget(null);
            var data = new Color[width * height]; target.GetData(data);
            if (name != null) { using var file = File.Create(Path.Combine(output, name + ".png")); target.SaveAsPng(file, width, height); }
            return data;
        }
        void Prepare(float fogFade = 1f, bool reduced = false)
        {
            device.SetRenderTarget(target);
            device.Textures[2] = pixel; device.SamplerStates[2] = SamplerState.PointWrap;
            device.Textures[3] = pixel; device.SamplerStates[3] = SamplerState.PointClamp;
            renderer.Prepare(device, batch, shader, sprites, fog, map, 1, fogFade, 5, false, 1, reduced);
            Program.Check(device.GetRenderTargets().Single().RenderTarget == target &&
                device.Textures[2] == pixel && device.SamplerStates[2] == SamplerState.PointWrap &&
                device.Textures[3] == pixel && device.SamplerStates[3] == SamplerState.PointClamp,
                "lit composition restores caller target and the additional sampler/texture slots");
            device.SetRenderTarget(null);
        }
        map.Update((_, _) => Color.Black, Cavity); Prepare();
        Color[] dark = Capture("07-unlit-background");
        Program.Check(dark.All(c => c.R == 0 && c.G == 0 && c.B == 0), "background, veins and fog contribute no light in complete darkness");
        Program.Check(map.Mask[14 * 200 + 10].A < map.Mask[14 * 200 + 12].A && map.Mask[14 * 200 + 12].A < map.Mask[14 * 200 + 15].A,
            "coverage gradually feathers inside the actual cavity boundary");
        map.Update((x, y) => {
            float strength = Math.Clamp(1f - Vector2.Distance(new Vector2(x, y), new Vector2(66, 57)) / 20f, 0, 1);
            return new Color(strength, strength * .7f, strength * .4f);
        }, Cavity);
        Prepare(); Color[] torch = Capture("08-local-torch-background");
        int lit = torch.Count(c => c.R > 1 || c.G > 1 || c.B > 1);
        Program.Check(lit > 1000 && lit < torch.Length / 8, "a local warm light reveals only nearby artwork and mist");
        Program.Check(torch[342 * width + 396].R > 3 && torch[342 * width + 900].R == 0,
            "the warm light reaches its own location without making the far wall visible");
        map.Update((_, _) => Color.White, Cavity); Prepare();
        Color[] litRoom = Capture("09-lit-contour-background");
        Program.Check(litRoom[10 * width + 10].A == 0 && litRoom[50 * width + 1100].A == 0,
            "the authored rectangular image cannot cover rock or outside corners");

        map.Update((_, _) => Color.Black, Cavity, field);
        Prepare(); Color[] beam = Capture("10-violet-scattering-in-dark");
        Color shoulder = beam[63 * 6 * width + 136 * 6];
        Color axis = beam[58 * 6 * width + 136 * 6];
        Program.Check(shoulder.B > 20 && shoulder.B > shoulder.R && shoulder.R > shoulder.G && shoulder.B > axis.B &&
            beam[20 * 6 * width + 130 * 6].B == 0 && beam[440 * width + 1159].A == 0,
            "laser lights purple fog shoulders around its clear axis and respects the cavity");
        Prepare(reduced: true);
        Color[] softened = Capture();
        Color softShoulder = softened[63 * 6 * width + 136 * 6];
        Program.Check(softShoulder.B < shoulder.B && softShoulder.A == shoulder.A &&
            beam.All(c => c.R <= c.A + 1 && c.G <= c.A + 1 && c.B <= c.A + 1),
            "reduced flashes lower scattered light without thinning fog; output remains premultiplied");
        Prepare(fogFade: 0);
        Program.Check(Capture().All(c => c.R == 0 && c.G == 0 && c.B == 0),
            "laser scattering never leaks onto unlit walls when fog is disabled");

        map.Update((x, y) => {
            float strength = Math.Clamp(1f - Vector2.Distance(new Vector2(x, y), new Vector2(127, 47)) / 25f, 0, 1);
            return new Color(strength * .82f, strength * .55f, strength * .35f);
        }, Cavity, field);
        Prepare(); Capture("11-torch-and-laser-scattering");
        map.Update((_, _) => Color.White, Cavity); Prepare();

        device.SetRenderTarget(tileCache); device.Clear(Color.Transparent);
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.CreateScale(.375f));
        batch.Draw(pixel, new Rectangle(1200, 800, 240, 8), new Color(135, 115, 147)); batch.End(); device.SetRenderTarget(null);
        for (int frame = 0; frame < 4; frame++)
        {
            Color[] direct = Capture(platform: true), cached = Capture(cached: true, platform: true);
            Color expected = new(135, 115, 147);
            Program.Check(direct[301 * width + 475] == expected && cached[301 * width + 475] == expected,
                "platform pixels survive background composition in both direct and cached tile paths, frame " + frame);
        }
        renderer.Dispose(); renderer.Dispose();
        Program.Check(!renderer.Ready, "lit background surfaces can be repeatedly released");
    }
}

using System.Diagnostics;
using System.Globalization;
using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

internal static class VfxBenchmark
{
    internal static void RunExpanded(GraphicsDevice device,SpriteBatch batch,Texture2D pixel,Effect shader,Effect post,Texture2D sprite,string output,bool animated=false,bool advanced=false)
    {
        var keys=Enumerable.Range(0,16).Select(i=>new VfxKeyframe(i/15f,i%2==0?0.75f:1f)).ToArray();
        var curve=new VfxCurve(VfxEase.Smooth,keys);
        var animation=new VfxAnimation { Scale=curve,Intensity=curve,Rotation=curve,Glow=curve,Distortion=curve,ScreenDistortion=curve,LoopTicks=120 };
        var rows=new List<string> { "width,height,quality,kind,instances,bloom,median_ms,p95_ms,surface_bytes,auxiliary_allocations" };
        foreach (Point size in new[]{new Point(1920,1080),new Point(3840,2160)})
        foreach (VfxQuality quality in new[]{VfxQuality.High,VfxQuality.Cinematic})
        foreach (VfxKind kind in advanced?new[]{VfxKind.Barrier,VfxKind.Sigil}:new[]{VfxKind.Rift,VfxKind.CurveBeam,VfxKind.ForkBeam,VfxKind.Dissolve})
        {
            var settings=VfxSettings.Default with { Quality=quality,InstanceLimit=128 };
            using var renderer=new VfxRenderer();
            using var target=new RenderTarget2D(device,size.X,size.Y,false,SurfaceFormat.Color,DepthFormat.None,0,RenderTargetUsage.PreserveContents);
            var pool=new VfxPool();
            var frame=new VfxFrame(Vector2.Zero,Matrix.Identity,new Vector2(size.X,size.Y),1,2.5f);
            var preset=VfxPresets.SpatialRift with { Kind=kind,Radius=500,DurationTicks=90 };
            for (int i=0;i<settings.Budget;i++)
            {
                var options=new VfxOptions { Seed=i+1,Beam=new VfxBeamPath(new(-300,0),new(0,-200),new(300,0),12,80),
                    Sprite=sprite,SpriteSource=sprite.Bounds,SpriteSize=new Vector2(sprite.Width,sprite.Height)*4,Animation=animated?animation:default,
                    Surface=advanced?VfxSurfaces.PrismaticGlass:default };
                pool.Emit(preset,new Vector2(size.X*(0.2f+i%8/12f),size.Y*(0.2f+i%5/8f)),options,settings.Budget);
            }
            for (int i=0;i<30;i++) pool.Update(settings.Budget);
            var fence=new Color[1];
            void Render()
            {
                device.SetRenderTarget(null);
                renderer.Prepare(device,batch,pixel,shader,frame,pool,settings,postEffect:post);
                device.SetRenderTarget(target); device.Clear(Color.Black);
                renderer.Draw(device,batch,frame,Vector2.Zero); device.SetRenderTarget(null);
                target.GetData(0,new Rectangle(0,0,1,1),fence,0,1);
            }
            for (int i=0;i<6;i++) Render();
            var samples=new double[40];
            for (int i=0;i<samples.Length;i++) { long start=Stopwatch.GetTimestamp(); Render(); samples[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds; }
            Array.Sort(samples); Point surface=renderer.SurfaceSize;
            string row=FormattableString.Invariant($"{size.X},{size.Y},{quality},{kind},{pool.Count},{settings.Bloom},{samples[20]:F3},{samples[37]:F3},{(long)surface.X*surface.Y*4},{renderer.AuxiliaryAllocations}");
            rows.Add(row); Console.WriteLine(row); File.WriteAllLines(Path.Combine(output,advanced?"benchmark-surfaces.csv":animated?"benchmark-animated.csv":"benchmark-expanded.csv"),rows);
        }
        Console.WriteLine("Expanded benchmark complete: CPU + GPU completion + readback, emission and bloom; engine scene filters excluded.");
    }
    internal static void Run(GraphicsDevice device, SpriteBatch batch, Texture2D pixel, Effect shader, string output)
    {
        var rows = new List<string> { "width,height,quality,requested,visible,scenario,median_ms,p95_ms,surface_bytes,allocations,managed_bytes_per_frame" };
        foreach (Point size in new[] { new Point(1920, 1080), new Point(2560, 1440), new Point(3840, 2160) })
        foreach (VfxQuality quality in Enum.GetValues<VfxQuality>())
        foreach (bool oversized in new[] { false, true })
        {
            var settings = VfxSettings.Default with { Quality = quality, InstanceLimit = 128 };
            using var renderer = new VfxRenderer();
            using var target = new RenderTarget2D(device, size.X, size.Y, false, SurfaceFormat.Color,
                DepthFormat.None, 0, RenderTargetUsage.PreserveContents);
            var frame = new VfxFrame(Vector2.Zero, Matrix.Identity, new Vector2(size.X, size.Y), 1f, 2.5f);
            var pool = new VfxPool();
            for (int i = 0; i < settings.Budget; i++)
            {
                var preset = i % 2 == 0 ? VfxPresets.SpatialRift : VfxPresets.AetherCharge;
                if (oversized) preset = preset with { Radius = 2048f };
                pool.Emit(preset, new Vector2(size.X * (0.2f + i % 8 / 12f), size.Y * (0.2f + i % 5 / 8f)),
                    new VfxOptions { Seed = i, Scale = oversized ? 2f : 1f }, settings.Budget, true);
            }
            for (int i = 0; i < 30; i++) pool.Update(settings.Budget);
            var fence = new Color[1];
            void Render()
            {
                device.SetRenderTarget(null);
                renderer.Prepare(device, batch, pixel, shader, frame, pool, settings);
                device.SetRenderTarget(target); device.Clear(Color.Black);
                renderer.Draw(device, batch, frame, Vector2.Zero);
                device.SetRenderTarget(null);
                // Synchronous readback includes GPU completion; this is not GPU-exclusive timing.
                target.GetData(0, new Rectangle(0, 0, 1, 1), fence, 0, 1);
            }
            for (int i = 0; i < 6; i++) Render();
            var samples = new double[40];
            long allocated = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < samples.Length; i++)
            {
                long start = Stopwatch.GetTimestamp(); Render();
                samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            allocated = (GC.GetAllocatedBytesForCurrentThread() - allocated) / samples.Length;
            Array.Sort(samples);
            Point surface = renderer.SurfaceSize;
            string row = FormattableString.Invariant($"{size.X},{size.Y},{quality},{pool.Count},{renderer.VisibleCount},{(oversized ? "oversized" : "normal")},{samples[20]:F3},{samples[37]:F3},{(long)surface.X * surface.Y * 4},{renderer.SurfaceAllocations},{allocated}");
            rows.Add(row); Console.WriteLine(row);
            File.WriteAllLines(Path.Combine(output, "benchmark.csv"), rows);
        }
        Console.WriteLine("Benchmark complete: CPU submission + GPU completion + synchronous one-pixel readback; 6 warmup / 40 samples per case.");
    }
}

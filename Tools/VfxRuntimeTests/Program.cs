using Luxcinder.Common.Graphics.Vfx;
using Microsoft.Xna.Framework;

int checks = 0;
void Check(bool condition, string name)
{ if (!condition) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
var firstClient = new VfxSystem();
VfxSystem.Instance = firstClient;
var handle = LuxVfx.Start(VfxPresets.SpatialRift, new Vector2(80,120));
Check(handle.IsActive && LuxVfx.ActiveCount == 1, "client game-thread API creates a local instance");
Terraria.Main.dedServ = true;
Check(!LuxVfx.Emit(VfxPresets.AbyssImpact, Vector2.Zero).IsActive
    && !LuxVfx.Start(VfxPresets.AetherCharge, Vector2.Zero).IsActive
    && !handle.MoveTo(Vector2.One) && !handle.Stop() && firstClient.Pool.Count == 1,
    "dedicated-server guard neither creates nor mutates client state");
Terraria.Main.dedServ = false; Terraria.Main.gameMenu = true;
Check(!LuxVfx.Emit(VfxPresets.AbyssImpact, Vector2.Zero).IsActive && !handle.Stop(), "menu rejects effect playback and handle mutations");
Terraria.Main.gameMenu = false; Terraria.Program.IsMainThread = false;
Check(!LuxVfx.Start(VfxPresets.AetherCharge, Vector2.Zero).IsActive && !handle.MoveTo(Vector2.One), "worker-thread calls cannot mutate the local pool");
Terraria.Program.IsMainThread = true;
VfxSystem.Settings = VfxSettings.Default with { Intensity = 0 };
Check(!LuxVfx.Emit(VfxPresets.AbyssImpact, Vector2.Zero).IsActive, "disabled visual settings reject new playback");
VfxSystem.Settings = VfxSettings.Default;
var arc=LuxVfx.EmitBeam(VfxPresets.ArcBeam,new Vector2(-120,0),new Vector2(0,-80),new Vector2(120,0));
Check(arc.IsActive && firstClient.Pool.Items[^1].Options.Beam.Width==12,"beam convenience API computes a valid local path and bound");
arc.Stop(0);
Check(!LuxVfx.EmitBeam(VfxPresets.ArcBeam,Vector2.Zero,Vector2.Zero,Vector2.Zero).IsActive
    && !LuxVfx.EmitBeam(VfxPresets.ArcBeam,Vector2.Zero,new Vector2(float.NaN,0),Vector2.One).IsActive,
    "beam convenience API rejects degenerate and nonfinite paths");
Check(!LuxVfx.Dissolve(null,Vector2.Zero,Vector2.One).IsActive,"dissolve convenience API rejects missing borrowed textures");
Check(!LuxVfx.Start(VfxPresets.AbyssImpact, Vector2.Zero).IsActive, "finite impact cannot be started as a sustained handle");
Check(handle.MoveTo(new Vector2(100,140)) && handle.Stop(0), "client handle resumes normal operation after rejected calls");
// Independent receiving clients own different pools, budgets, and local lifetimes.
var clientA = new VfxSystem(); var clientB = new VfxSystem();
foreach (var client in new[] { clientA, clientB })
{
    VfxSystem.Instance = client;
    LuxVfx.Emit(VfxPresets.AbyssImpact, new Vector2(300,200), new VfxOptions { Seed = 42 });
}
Check(clientA.Pool.Count == 1 && clientB.Pool.Count == 1, "each receiving client creates exactly one local instance when invoked once");
for (int i = 0; i < 60; i++) clientA.Pool.Update(24);
Check(clientA.Pool.Count == 0 && clientB.Pool.Count == 1, "one client's lifecycle cannot mutate another client's pool");
VfxSystem.Instance = null;
Check(!LuxVfx.Emit(VfxPresets.AbyssImpact, Vector2.Zero).IsActive && !default(VfxHandle).Stop(), "unloaded runtime is safe to call");
Console.WriteLine($"{checks} VFX engine-boundary checks passed (not a network transport test).");
Batch3BoundaryChecks.Run();

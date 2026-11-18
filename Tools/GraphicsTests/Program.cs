using Luxcinder.Common.Graphics;
using Luxcinder.Core.Primitives.Trail;
using Microsoft.Xna.Framework;

int checks = 0;
void Check(bool pass, string name) { if (!pass) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
TrailDrawDate[] Build(Vector2[] history, float width = 8f, Vector2? offset = null)
    => FlowTrailGeometry.Build(new Vector2(100, 100), history, offset ?? Vector2.Zero, Color.White, width, 1f, 96f);
bool Finite(TrailDrawDate vertex) => float.IsFinite(vertex.PosDate.X) && float.IsFinite(vertex.PosDate.Y)
    && float.IsFinite(vertex.PrimitivesOffset.Y) && float.IsFinite(vertex.PrimitivesHeightRot);

Check(Build(null).Length == 0 && Build([]).Length == 0, "missing history skips drawing");
Check(Build([new(100, 100), new(100, 100), new(100, 100)]).Length == 0, "stationary history cannot create degenerate triangles");
var normal = Build([new(100, 100), new(90, 100), new(80, 100), new(50, 100)]);
Check(normal.Length == 4 && normal.All(Finite), "duplicate head is removed and geometry remains finite");
Check(normal[0].PrimitivesOffset.Y == 8f && normal[^1].PrimitivesOffset == Vector2.Zero, "trail keeps full head width and closes at its tip");
for (int i = 1; i < normal.Length; i++)
    Check(normal[i].PrimitivesOffset.Y <= normal[i - 1].PrimitivesOffset.Y, "width decreases along travel distance " + i);
Check(normal[1].PrimitivesOffset.Y > 7f, "uneven history spacing does not prematurely thin the ribbon");
var teleport = Build([new(90, 100), new(80, 100), new(900, 100), new(70, 100)]);
Check(teleport.Length == 3 && teleport.All(x => x.PosDate.X <= 100), "teleport truncates history without reconnecting it");
Check(Build([new(90, 100), Vector2.Zero, new(80, 100), new(70, 100)]).Length == 0, "uninitialized history cannot reconnect separate spans");
Check(Build([new(90, 100), new(float.NaN, 100), new(80, 100)]).Length == 0, "invalid position cannot reach the GPU");
Check(Build([new(90, 100), new(80, 100)], float.NaN).Length == 0, "invalid width skips drawing");
Check(Build([new(90, 100), new(80, 100)], offset: new Vector2(float.PositiveInfinity, 0)).Length == 0, "invalid center offset skips drawing");
var hairpin = Build([new(90, 100), new(100, 100), new(110, 100)]);
Check(hairpin.Length > 0 && hairpin.All(Finite), "reversing direction cannot produce an undefined normal");
var curve = Build([new(90, 100), new(90, 90), new(80, 90)]);
Check(curve.All(Finite) && Math.Abs(curve[1].PrimitivesHeightRot + MathF.PI * .75f) < .001f, "curved trail averages adjacent segment tangents");
Check(normal[^1].PosDate == new Vector2(50, 100), "lateral offset converges to zero at the tail");
var longHistory = Enumerable.Range(1, 20).Select(i => new Vector2(100 - i * 4, 100)).ToArray();
var fullQuality = Build(longHistory);
var lowQuality = FlowTrailGeometry.Build(new Vector2(100), longHistory, Vector2.Zero, Color.White, 8f, 1f, 96f, 3);
Check(lowQuality.Length < fullQuality.Length && lowQuality[0].PosDate == fullQuality[0].PosDate
    && lowQuality[^1].PosDate == fullQuality[^1].PosDate && lowQuality[^1].PrimitivesOffset == Vector2.Zero,
    "lower quality reduces samples while retaining both ends and a closed tip");
Check(FlowTrailGeometry.Build(new Vector2(100), [new(90,100), new(80,100)], Vector2.Zero,
    Color.White, 8, 1, 96, 3).Length == 3, "short trails retain enough vertices at low quality");
Check(FlowTrailGeometry.Build(new Vector2(100), [new(90,100), Vector2.Zero, new(70,100)], Vector2.Zero,
    Color.White, 8, 1, 96, 3).Length == 0, "decimation still detects uninitialized samples between retained vertices");
Check(FlowTrailGeometry.Build(new Vector2(100), [new(90,100), new(900,100), new(80,100)], Vector2.Zero,
    Color.White, 8, 1, 96, 3).Length == 0, "decimation cannot hide a teleport between retained vertices");
Console.WriteLine($"{checks} graphics checks passed.");

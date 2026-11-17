using Luxcinder.Content.NPCs.Bosses.AquariusMirus;
using Microsoft.Xna.Framework;
using T = Luxcinder.Content.NPCs.Bosses.AquariusMirus.GloomSeaTridentTimeline;

int checks = 0;
void Check(bool pass, string name) { if (!pass) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
bool Near(Vector2 a, Vector2 b) => Vector2.DistanceSquared(a, b) < .001f;
Vector2 ground = new(1000f, 2000f), formation = new(1210f, 1480f);
Vector2 Position(float tick) => T.Emergence(tick, ground, formation);
Check(Near(Position(0), ground + new Vector2(0f, T.Length / 2f)), "starts fully buried");
float exposed = (ground.Y - (Position(T.RiseEnd).Y - T.Length / 2f)) / T.Length;
Check(Math.Abs(exposed - .8f) < .0001f, "jams at exactly 80 percent exposed");
Check(Math.Abs(Position(T.RiseEnd + 20).Y - Position(T.RiseEnd).Y) < .001f, "jam holds vertical position");
Check(Position(T.RetreatEnd).Y > Position(T.JamEnd).Y + 40f, "backs downward before impact");
Check(Position(T.ImpactTick).Y < Position(T.RetreatEnd).Y - 59f, "upward thrust reaches obstruction");
Check(Position(T.BreakEnd).Y + T.Length / 2f < ground.Y, "entire trident clears the ground");
Check(Near(Position(T.DeployEnd), formation), "deploys at upper-right formation");
Check(Near(Position(T.DeployEnd + 100), formation), "deployment clamps at formation");
foreach (int boundary in new[] { T.RiseEnd, T.JamEnd, T.RetreatEnd, T.ImpactTick, T.BreakEnd, T.DeployEnd })
    Check(Vector2.Distance(Position(boundary - .001f), Position(boundary + .001f)) < .1f, "continuous entrance boundary " + boundary);
for (int tick = 1; tick <= T.RiseEnd; tick++)
    if (Position(tick).Y > Position(tick - 1).Y) throw new Exception("rise must never sink");
Check(true, "initial emergence is monotonic");
Check(T.ShouldSummon(1400, 2800, false), "summons at half health");
Check(!T.ShouldSummon(1401, 2800, false), "does not summon above half");
Check(T.ShouldSummon(100, 201, false) && !T.ShouldSummon(101, 201, false), "odd maximum uses exact half threshold");
Check(!T.ShouldSummon(1, 2800, true), "destroyed companion does not respawn");
Check(!T.ShouldSummon(0, 2800, false), "dead owner cannot summon");
Check(T.ShouldSummon(int.MaxValue / 2, int.MaxValue, false), "threshold arithmetic does not overflow");
foreach (int health in new[] { 1, 2800, 3640, 4641, 10000 })
    Check(T.CompanionLife(health) == Math.Max(1, health / 2), "inherits scaled owner health " + health);
Check(Near(T.Direction(0f), -Vector2.UnitY) && Near(T.Direction(MathF.PI / 2f), Vector2.UnitX), "sprite tip rotation matches attack direction");
Vector2 start = new(1000f, 1700f), target = new(1300f, 2100f);
foreach (float side in new[] { -1f, 1f })
{
    const float startRotation = 2.4f;
    Vector2 Slam(float tick) => T.SlamPosition(tick, start, target, startRotation, side);
    Check(Near(Slam(0f), start), "slam preserves starting pose: " + side);
    Check(Math.Abs(T.SlamRotation(T.SlamSpinEnd, startRotation, side)
        - T.SlamRotation(T.SlamLiftEnd, startRotation, side) - side * MathF.PI * 4f) < .0001f,
        "windup rotates exactly 720 degrees: " + side);
    float rotation = T.SlamRotation(T.SlamTiltEnd, startRotation, side);
    Check(Math.Abs(rotation - side * (MathF.PI * 4f + T.SlamTilt)) < .0001f, "two turns precede 120-degree side tilt: " + side);
    Check(T.Direction(rotation).Y > .49f && Math.Sign(T.Direction(rotation).X) == Math.Sign(side), "tilted head faces down toward landing: " + side);
    Vector2 Pivot(float tick) => Slam(tick) + T.Direction(T.SlamRotation(tick, startRotation, side)) * T.HeavyPivotOffset;
    Check(Near(Pivot(35), Pivot(61)), "spins around fixed head-heavy mass pivot: " + side);
    Vector2 head = Slam(T.SlamImpactTick) + T.Direction(rotation) * T.TipOffset;
    Check(Near(head, target), "head lands exactly at locked ground point: " + side);
    Check(T.TipOffset - T.HeavyPivotOffset < T.Length * .5f + T.HeavyPivotOffset, "heavy head has shorter lever than shaft: " + side);
    float earlyFall = Slam(T.SlamTiltEnd + 4).Y - Slam(T.SlamTiltEnd).Y;
    float lateFall = Slam(T.SlamImpactTick).Y - Slam(T.SlamImpactTick - 4).Y;
    Check(lateFall > earlyFall * 4f, "head accelerates strongly before impact: " + side);
    foreach (int boundary in new[] { T.SlamLiftEnd, T.SlamSpinEnd, T.SlamTiltEnd, T.SlamImpactTick })
        Check(Vector2.Distance(Slam(boundary - .001f), Slam(boundary + .001f)) < .15f, "continuous slam boundary " + boundary + ": " + side);
}
Check(!T.SweepCanDamage(T.SlamSpinEnd) && !T.SweepCanDamage(T.SlamTiltEnd - 1)
    && T.SweepCanDamage(T.SlamTiltEnd) && T.SweepCanDamage(T.SlamImpactTick)
    && !T.SweepCanDamage(T.SweepTicks), "only the fall and immediate impact can damage players");
Console.WriteLine($"{checks} trident checks passed.");

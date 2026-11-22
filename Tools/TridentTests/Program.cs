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
Check(T.ShouldSummon(1680, 2800, false), "summons at sixty percent health");
Check(!T.ShouldSummon(1681, 2800, false), "does not summon above sixty percent");
Check(T.ShouldSummon(120, 201, false) && !T.ShouldSummon(121, 201, false), "odd maximum uses exact sixty-percent threshold");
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
foreach (TridentState state in Enum.GetValues<TridentState>())
    Check(T.BlocksRitual(state, 200f, true) == (state != TridentState.Following && !T.IsRemnant(state)), "ritual arbitration at state " + state);
Check(T.BlocksRitual(TridentState.Following, T.RecoveryTicks - 1, true)
    && !T.BlocksRitual(TridentState.Following, T.RecoveryTicks, true), "next puzzle preserves post-combo recovery");
Check(T.CanBeginCombo(TridentState.Following, T.FollowTicks, false)
    && !T.CanBeginCombo(TridentState.Following, 1000f, true), "one committed combo per puzzle interval");
Check(!T.CanBeginCombo(TridentState.Following, T.FollowTicks - 1, false), "attack leaves one second of breathing room");
Check(Math.Abs(T.EmbeddedDepth(T.InsertionTicks) - T.Length * .3f) < .001f, "dash buries exactly thirty percent of weapon length");
Check(T.EmbeddedHoldEnd - T.InsertionTicks == 120, "buried hold lasts two complete seconds");
Check(T.EmbeddedDepth(T.EmbeddedHoldEnd) == T.BurialDepth && T.EmbeddedDepth(T.PulloutStart) == T.BurialDepth,
    "shaking starts only after the full buried hold");
Check(T.EmbeddedDepth(T.EmbeddedTicks) == 0f, "pullout fully clears the buried section before followup");
Check(AquariusPhaseTimeline.Arrival < AquariusPhaseTimeline.SmokeEnd
    && AquariusPhaseTimeline.SmokeEnd < AquariusPhaseTimeline.TridentLaunch, "ruin return precedes smoke drainage and trident launch");
Check(AquariusPhaseTimeline.ReturnStart > AquariusPhaseTimeline.TridentLaunch + T.DeployEnd,
    "boss waits for the complete trident emergence before returning");
Check(AquariusPhaseTimeline.CameraWeight(0) == 0f && AquariusPhaseTimeline.CameraWeight(60) == 1f
    && AquariusPhaseTimeline.CameraWeight(AquariusPhaseTimeline.End) == 0f, "camera blends in then fully releases at cinematic end");
Check(AquariusPhaseTimeline.SmokeFront(AquariusPhaseTimeline.SmokeStart)==0 && AquariusPhaseTimeline.SmokeFront(AquariusPhaseTimeline.SmokeStart+30)==1,
    "smoke front takes thirty frames to reach the ruin");
Check(AquariusPhaseTimeline.SmokeTail(AquariusPhaseTimeline.EmissionEnd)==0 && AquariusPhaseTimeline.SmokeTail(AquariusPhaseTimeline.SmokeEnd)==1,
    "stopped emission drains down the path instead of fading as a whole");
Check(AquariusPhaseTimeline.RuinSmokeOpacity(AquariusPhaseTimeline.SmokeStart+20)==0 && AquariusPhaseTimeline.RuinSmokeOpacity(AquariusPhaseTimeline.SmokeStart+60)==1,
    "ground smoke cannot appear before the stream arrives");
Check(AquariusPhaseTimeline.RuinSmokeOpacity(AquariusPhaseTimeline.TridentLaunch+T.ImpactTick+60)==0,
    "smoke clears completely after trident rupture");
Check(TridentAttackRules.Choose(-1, true, 99) == 0, "first companion attack always teaches the original combo");
foreach (bool unlocked in new[] { false, true })
{
    var choices = new HashSet<int>();
    for (int previous = 0; previous < (unlocked ? 4 : 3); previous++)
        for (int roll = 0; roll < 100; roll++)
        {
            int choice = TridentAttackRules.Choose(previous, unlocked, roll);
            if (choice == previous || choice < 0 || choice >= (unlocked ? 4 : 3)) throw new Exception("attack selection invariant");
            choices.Add(choice);
        }
    Check(choices.Count == (unlocked ? 4 : 3), "nonrepeating selection covers correct unlocked pool: " + unlocked);
}
Vector2 tideStart = new(0, -300), tideTarget = new(300, 0), tideHome = new(-50, -250);
Check(Near(TridentAttackRules.TidePosition(0, tideStart, tideTarget, tideHome, 1), tideStart), "tide cast starts with a stationary warning");
Check(Near(TridentAttackRules.TidePosition(150, tideStart, tideTarget, tideHome, 1), tideHome), "returning trident lands exactly at locked home");
Check(!TridentAttackRules.TideDanger(47) && TridentAttackRules.TideDanger(48)
    && !TridentAttackRules.TideDanger(90) && TridentAttackRules.TideDanger(102)
    && !TridentAttackRules.TideDanger(150), "tide return has separate warning windows for each pass");
foreach (int boundary in new[] {48,78,102,150})
    Check(Vector2.Distance(TridentAttackRules.TidePosition(boundary-.001f, tideStart, tideTarget, tideHome, 1),
        TridentAttackRules.TidePosition(boundary+.001f, tideStart, tideTarget, tideHome, 1)) < .1f, "continuous tide path at " + boundary);
Check(!TridentAttackRules.HazardDanger(53,54,false) && TridentAttackRules.HazardDanger(54,54,false)
    && !TridentAttackRules.HazardDanger(82,54,false), "projection damage exactly follows its telegraphed launch");
Check(TridentAttackRules.HazardDanger(50,50,true) && !TridentAttackRules.HazardDanger(74,50,true), "rift wave exposes a finite jumping window");
Console.WriteLine($"{checks} trident checks passed.");

using Luxcinder.Content.World.FangCrimson.Fear;
using Microsoft.Xna.Framework;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

int checks = 0;
void Check(bool value, string name) { if (!value) throw new Exception(name); checks++; }
FangFearTerrainChecks.Run(Check);
var random = new Random(917235);
for (int n = 0; n < 10000; n++)
{
    int sequence = random.Next(100000), segment = random.Next(4);
    long shift = (long)random.Next(100000) * FangPursuitRules.RecenterTiles * 16;
    // Only physically meaningful frames fit into the engine's integer rectangle.
    long top = FangPursuitRules.GateStartY * 16L + sequence * 1024L - shift;
    if (top < int.MinValue || top > int.MaxValue) continue;
    Rectangle gate = FangPursuitRules.GateBounds(sequence, segment, shift);
    Rectangle after = FangPursuitRules.GateBounds(sequence, segment, shift + 15360);
    Check(gate.Y + shift == after.Y + shift + 15360, "logical gate height survives recenter");
    Check(gate.Width is 160 or 176 && gate.Height == 48, "gate partitions the narrowed shaft into ten/eleven-tile sections");
    var crossing = new Rectangle(gate.X + 20, gate.Y - 20, 20, 42);
    Check(FangPursuitRules.Blocks(gate, gate.Y - 8, crossing), "swept downward crossing blocks");
    Check(!FangPursuitRules.Blocks(gate, gate.Bottom + 20, crossing), "upward crossing is not trapped");
    crossing.X = gate.Right;
    Check(!FangPursuitRules.Blocks(gate, gate.Y - 8, crossing), "open adjacent segment is passable");
}
var motor = new FangPursuitMotor();
Rectangle previous = FangPursuitRules.GateBounds(0, 0, 0);
int combinedWidth = previous.Width;
for (int segment = 1; segment < 4; segment++)
{
    Rectangle next = FangPursuitRules.GateBounds(0, segment, 0);
    Check(previous.Right == next.Left, "narrowed gate has no seam or overlap");
    combinedWidth += next.Width; previous = next;
}
Check(combinedWidth == 43 * 16, "narrowed shaft is 43 tiles wide");
Check(FangPursuitRules.GateBounds(0, 1, 0).Contains((int)FangPursuitRules.SpawnX, FangPursuitRules.GateStartY * 16), "spawn avoids a segment boundary");
motor.Reset();
var crawl = new FangBodyPose(new Vector2(FangPursuitRules.Axis, 10000), 0, 1);
var crawlGait = new FangGait(); crawlGait.Reset(crawl);
for (int tick = 1; tick <= 60 * 60; tick++)
{
    float last = motor.Speed;
    float speed = motor.Tick(tick % 2 == 0 ? 275 : 750, 1f);
    float expectedStep = tick <= 1200 ? .8f / 1200 : tick <= 2700 ? 3.4f / 1500 : 0f;
    Check(Math.Abs(speed - last - expectedStep) < .00001f, "cruise accelerates steadily across the old distance thresholds");
    Vector2 velocity = new(0, speed);
    crawlGait.FollowFearDescent(crawl, velocity);
    if (tick > 4)
        Check(crawlGait.LimitMotion(crawl, velocity, 0) == 1f, $"fear crawl supports full descent speed at tick {tick}");
    crawl = new FangBodyPose(crawl.Center + velocity, crawl.Rotation, crawl.Scale);
    if (tick is 1 or 600 or 1200 or 1800 or 2400 or 2700 or 3600)
        Console.WriteLine($"CRUISE time={(tick == 1 ? 0 : tick / 60)}s, speed={speed:0.00}px/tick");
}
Check(motor.Speed == 9f, "pursuit holds full speed after 45 seconds");
motor.Recoil();
for (int i = 0; i < FangPursuitRules.GateRecoilTicks; i++)
    Check(motor.Tick(450, 1f) == 0f, "breaking a nearby gate arrests pursuit");
Check(motor.RecoilTicks == 0, "recoil has a bounded duration");
Check(motor.Tick(450, 1f) is > 0f and <= .35f, "pursuit resumes smoothly after recoil");
for (int i = 0; i < 30; i++) motor.Tick(450, 1f);
Check(motor.Speed == 9f, "recoil does not reset the acceleration schedule");
Check(motor.Tick(80, 1f) < 2f && motor.Tick(72, 1f) == 0f, "close pursuit brakes proportionally and preserves the mouth gap");
motor.Reset();
for (int i = 0; i < 1100; i++) motor.Tick(450, 1f);
Check(motor.Tick(450, 0f) == 0f, "committed attack phases can stop descent");
using var stream = new MemoryStream();
motor.Write(new BinaryWriter(stream)); stream.Position = 0;
var restored = new FangPursuitMotor(); restored.Read(new BinaryReader(stream));
for (int i = 0; i < 1000; i++)
{
    float motion = i % 107 < 33 ? 0f : i % 2 == 0 ? .8f : 1f;
    float gap = i % 900;
    Check(motor.Tick(gap, motion) == restored.Tick(gap, motion), "serialized motor remains deterministic");
}
using var invalid = new MemoryStream();
var writer = new BinaryWriter(invalid); writer.Write(float.NaN); writer.Write(0); writer.Write(0); invalid.Position = 0;
try { new FangPursuitMotor().Read(new BinaryReader(invalid)); throw new Exception("NaN accepted"); }
catch (InvalidDataException) { checks++; }
// Include the boss's catch-up speed: a competent player may recover wall-breaking time.
float playerY = 0, bossY = -480, nextGate = 1024, minimumGap = float.MaxValue;
int stall = 0, broken = 0; motor = new();
motor.Reset();
for (int tick = 0; tick < 60 * 180; tick++)
{
    float gap = playerY - bossY - FangFearEncounter.MouthReach;
    bossY += motor.Tick(gap, 1f);
    if (stall > 0)
    {
        if (--stall == 0) {
            if (FangPursuitRules.ControlsMembrane(bossY + FangFearEncounter.MouthReach, nextGate)) motor.Recoil();
            broken++; nextGate += 1024;
        }
    }
    else playerY += 6;
    if (stall == 0 && playerY >= nextGate) { playerY = nextGate; stall = 48; }
    minimumGap = Math.Min(minimumGap, playerY - bossY);
}
Check(broken > 40 && minimumGap > 200, "48-tick weapon clear is sustainable rather than an inevitable catch");
foreach (float fall in new[] { 6f, 8.5f })
    foreach (int clearTicks in new[] { 24, 48, 84 })
    {
        float py = 0, by = -480, gate = 1024, widest = 0, lateGap = 0; int stopped = 0;
        var chaseMotor = new FangPursuitMotor();
        chaseMotor.Reset();
        for (int tick = 0; tick < 60 * 180; tick++)
        {
            by += chaseMotor.Tick(py - by - FangFearEncounter.MouthReach, 1f);
            if (stopped > 0) {
                if (--stopped == 0) {
                    if (FangPursuitRules.ControlsMembrane(by + FangFearEncounter.MouthReach, gate)) chaseMotor.Recoil();
                    gate += 1024;
                }
            }
            else py += fall;
            if (stopped == 0 && py >= gate) { py = gate; stopped = clearTicks; }
            float gap = py - by - FangFearEncounter.MouthReach;
            widest = Math.Max(widest, gap);
            if (tick >= 90 * 60) lateGap = Math.Max(lateGap, gap);
            Check(gap >= 72f, "normal and fast-fall clears preserve the physical mouth gap");
        }
        Check(lateGap < 1100, "full-speed pursuit recovers the lead gained during the slow opening");
        Console.WriteLine($"PACE fall={fall}, clear={clearTicks}t: peak gap {widest:0}px, after 90s at most {lateGap:0}px");
    }
var body = new FangBodyPose(new Vector2(5128, 10000), 0, 1);
var gait = new FangGait(); gait.Reset(body);
var fear = new FangFearEncounter(); fear.Reset();
Vector2 target = body.Center + new Vector2(0, 255);
var victimBox = new Rectangle((int)target.X - 10, (int)target.Y - 21, 20, 42);
while (fear.Phase == FangFearPhase.Pursuit) fear.Update(body, target, true, gait);
Check(fear.Phase == FangFearPhase.Warning && fear.WarningTicks == FangPursuitRules.TellTicks, "fear warning owns a full independent duration");
bool captured = false, hurt = false, released = false;
for (int tick = 0; tick < 300; tick++)
{
    fear.Update(body, target, true, gait);
    if (!captured && fear.CanCapture(body, victimBox)) { fear.Capture(body, 0, target); captured = true; }
    if (fear.Hurt) { Check(!hurt, "fear capture damages once"); hurt = true; }
    released |= fear.Released;
    using var snapshot = new MemoryStream(); fear.Write(new BinaryWriter(snapshot)); snapshot.Position = 0;
    var clone = new FangFearEncounter(); clone.Read(new BinaryReader(snapshot));
    Check(clone.Phase == fear.Phase && clone.Timer == fear.Timer && clone.CapturedPlayer == fear.CapturedPlayer,
        "fear-only snapshot restores the skill without a normal-world attack object");
    for (int leg = 0; fear.Busy && leg < 8; leg++)
        Check(Vector2.Distance(clone.Leg(body, leg, clone.Timer).Foot, fear.Leg(body, leg, fear.Timer).Foot) < .01f,
            "fear snapshot restores limb choreography");
    if (released && fear.Phase == FangFearPhase.Pursuit) break;
}
Check(captured && hurt && released && fear.CapturedPlayer == -1, "fear capture closes, hurts and releases independently");
Check(fear.Cooldown > 0, "fear cooldown belongs to its own controller");
fear.Reset();
for (int tick = 0; tick < 200; tick++) fear.Update(body, target, false, gait);
Check(fear.Phase == FangFearPhase.Pursuit, "capture protection suppresses fear re-grabs");
fear.Reset(); Vector2 edge = body.Center + new Vector2(270, 450);
bool silk = false;
for (int tick = 0; tick < 260; tick++) { fear.Update(body, edge, true, gait, row: 0, verticalSpeed: 6); silk |= fear.ShootSilk; }
Check(silk && fear.CapturedPlayer < 0, "edge target gets a committed fear silk shot without automatic capture");
fear.Reset();
for (int tick = 0; tick < 120 && fear.Phase != FangFearPhase.Warning; tick++)
    fear.Update(body, target, true, gait, atGate: true, row: 0);
Check(fear.Skill == FangFearSkill.Thrust && fear.Phase == FangFearPhase.Warning, "ordinary wall gets a single-foot windup before any capture");
Check(fear.AnimatedLeg(fear.ActiveLeg) && !fear.AnimatedLeg(1 - fear.ActiveLeg), "thrust animates only its selected front leg");
for (int tick = 0; tick < 24; tick++) fear.Update(body, target, true, gait, atGate: true, row: 0);
Check(fear.MotionScale > 0, "early thrust windup permits slow wall crawling");
Check(fear.Breach(body, gait), "rupturing a membrane interrupts the unlaunched wall attack");
Check(fear.Phase == FangFearPhase.Recoil && fear.Interruptions == 1 && !fear.ThrustHits(body, victimBox), "interrupted thrust has no lingering damage");
for (int tick = 0; tick < 34; tick++) fear.Update(body, target, true, gait, atGate: true, row: 0);
Check(fear.Phase == FangFearPhase.Pursuit, "rupture recoil returns to pursuit with no duplicate recovery pause");
fear.Reset();
while (fear.Phase != FangFearPhase.Striking) fear.Update(body, target, true, gait, atGate: true, row: 0);
Check(!fear.Breach(body, gait) && fear.Phase == FangFearPhase.Striking, "late rupture preserves an already launched visible strike");
bool thrustHit = false;
for (int tick = 0; tick < 11; tick++)
{
    fear.Update(body, target, true, gait, atGate: true, row: 0);
    if (fear.ThrustHits(body, victimBox)) { thrustHit = true; fear.NoteThrustHit(); Check(!fear.ThrustHits(body, victimBox), "one thrust cannot hit the same player repeatedly"); }
}
Check(thrustHit && fear.Phase == FangFearPhase.Recoil, "a physical thrust connects then consumes its queued rupture recoil");
fear.Reset();
while (fear.Phase != FangFearPhase.Warning) fear.Update(body, edge, true, gait, row: 1, verticalSpeed: 6);
while (!fear.AimLocked) fear.Update(body, edge, true, gait, row: 1, verticalSpeed: 6);
Vector2 locked = fear.AimPoint;
Check(fear.MotionScale == .8f, "silk windup continues downward crawling");
Check(!fear.Breach(body, gait, connected: false) && fear.Skill == FangFearSkill.Needle && fear.Phase == FangFearPhase.Warning,
    "breaking a distant unconnected membrane preserves the pursuing needle windup");
for (int tick = 0; tick < 15; tick++) fear.Update(body, edge + new Vector2(200, 100), true, gait, row: 1, verticalSpeed: 6);
Check(fear.AimPoint == locked, "late silk aim stays at the committed old position");
for (int row = 0; row < 60; row++)
{
    Check(FangPursuitRules.WeakSegment(row) is 1 or 2, "preferred openings stay adjacent rather than forcing a full-width crossing");
    for (int segment = 0; segment < 4; segment++) Check(FangPursuitRules.GateLife(row, segment) is >= 90 and <= 180, "all membrane segments remain weapon-breakable with preset HP");
    if (FangPursuitRules.ReliefRow(row)) Check(FangPursuitRules.GateLife(row, 0) == 90, "every third wall is a relief membrane");
}
Console.WriteLine($"PASS: {checks} pursuit checks; {broken} walls in 180 seconds; minimum body gap {minimumGap:0}px.");

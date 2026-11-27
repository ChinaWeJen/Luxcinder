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
float finish = FangPursuitRules.TerminalBossY(0);
var crawl = new FangBodyPose(new Vector2(FangPursuitRules.Axis, FangPursuitRules.StartY * 16
    - FangPursuitRules.StartingGap - FangFearEncounter.MouthReach), 0, 1);
var gait = new FangGait();
gait.Reset(crawl);
for (int tick = 0; crawl.Center.Y < finish; tick++)
{
    Check(tick < 3700, "fixed crawl reaches the finite course end");
    float speed = FangPursuitRules.DescentSpeed(crawl.Center.Y, 0, false);
    Check(speed == FangPursuitRules.CrawlSpeed || crawl.Center.Y + speed == finish,
        "cruise holds the same speed until the exact stopping point");
    Vector2 velocity = new(0, speed);
    gait.FollowFearDescent(crawl, velocity);
    if (tick > 4)
        Check(gait.LimitMotion(crawl, velocity, 0) == 1f, "fear gait supports fixed descent");
    crawl = new FangBodyPose(crawl.Center + velocity, 0, 1);
}
Check(FangPursuitRules.DescentSpeed(finish, 0, false) == 0, "the spider stops only at the course end");
Check(FangPursuitRules.DescentSpeed(finish - 5, 0, true) == 5, "a charge cannot cross the course end");

Rectangle PlayerAt(Vector2 center) => new((int)center.X - 10, (int)center.Y - 21, 20, 42);
var body = new FangBodyPose(new Vector2(FangPursuitRules.Axis, 10000), 0, 1);
var fear = new FangFearEncounter();
gait.Reset(body);
var blocker = PlayerAt(body.Center + new Vector2(0, 374));
var movingRoot = body;
for (int tick = 0; tick < 100; tick++)
{
    fear.Update(movingRoot, blocker, true, true, gait, false);
    if (tick < FangFearEncounter.BlockingTicks - 1)
        Check(fear.Phase == FangFearPhase.Pursuit, "crush requires sustained occupancy");
    if (fear.Phase == FangFearPhase.Warning)
        Check(fear.Skill == FangFearSkill.Crush, "a stationary center blocker receives the crush tell");
    Check(!fear.Charging, "crushing never changes the cruise speed");
    if (fear.CrushHits(movingRoot, blocker))
    {
        fear.NoteCrushHit();
        Check(!fear.CrushHits(movingRoot, blocker), "a single crush cannot double hit");
        Check(!fear.CrushHits(movingRoot, PlayerAt(movingRoot.Center + new Vector2(235, 200))),
            "the side ledges are outside the crush lane");
        break;
    }
    movingRoot = new FangBodyPose(movingRoot.Center + new Vector2(0, FangPursuitRules.CrawlSpeed), 0, 1);
}
Check(fear.Phase == FangFearPhase.Crushing, "the moving crush wave reaches the stationary blocker");

fear.Reset();
for (int tick = 0; tick < 60; tick++)
    fear.Update(body, PlayerAt(body.Center + new Vector2(235, 205)), true, true, gait, true);
Check(fear.Phase == FangFearPhase.Pursuit, "waiting on a side ledge is safe from the crush tell");

fear.Reset();
movingRoot = body;
Vector2 escapee = body.Center + new Vector2(85, 326);
int chargeTicks = 0, captures = 0;
bool released = false;
for (int tick = 0; tick < 100; tick++)
{
    Rectangle victim = PlayerAt(escapee);
    fear.Update(movingRoot, victim, false, true, gait, false);
    if (fear.CanCapture(movingRoot, victim))
    {
        fear.Capture(movingRoot, 0, escapee);
        captures++;
    }
    if (fear.Charging) chargeTicks++;
    if (chargeTicks > 0 && !fear.Charging)
    {
        released = fear.CapturedPlayer < 0;
        break;
    }
    using var snapshot = new MemoryStream();
    fear.Write(new BinaryWriter(snapshot));
    snapshot.Position = 0;
    var clone = new FangFearEncounter();
    clone.Read(new BinaryReader(snapshot));
    Check(clone.Phase == fear.Phase && clone.Timer == fear.Timer && clone.CapturedPlayer == fear.CapturedPlayer,
        "fear snapshot preserves the current chase action");
    if (fear.AnimatedLeg(0))
        Check(Vector2.Distance(clone.Leg(movingRoot, 0, clone.Timer).Foot,
            fear.Leg(movingRoot, 0, fear.Timer).Foot) < .01f, "snapshot preserves the foreleg pose");
    float speed = FangPursuitRules.DescentSpeed(movingRoot.Center.Y, 0, fear.Charging);
    Check(speed == (fear.Charging ? FangPursuitRules.ChargeSpeed : FangPursuitRules.CrawlSpeed),
        "only a confirmed capture selects charge speed");
    movingRoot = new FangBodyPose(movingRoot.Center + new Vector2(0, speed), 0, 1);
}
Check(captures == 1 && chargeTicks == FangFearEncounter.HoldTicks && released,
    "physical capture charges once and releases after the bounded move");

fear.Reset();
for (int tick = 0; tick < 100; tick++)
    fear.Update(body, PlayerAt(body.Center + new Vector2(85, 326)), false, false, gait, false);
Check(fear.Phase == FangFearPhase.Pursuit, "recently released players cannot be grabbed again");
for (int row = 0; row < 60; row++)
{
    Check(FangPursuitRules.WeakSegment(row) is 1 or 2, "preferred openings stay adjacent rather than forcing a full-width crossing");
    for (int segment = 0; segment < 4; segment++) Check(FangPursuitRules.GateLife(row, segment) is >= 90 and <= 180, "all membrane segments remain weapon-breakable with preset HP");
    if (FangPursuitRules.ReliefRow(row)) Check(FangPursuitRules.GateLife(row, 0) == 90, "every third wall is a relief membrane");
}
Console.WriteLine($"PASS: {checks} pursuit checks.");

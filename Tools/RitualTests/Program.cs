using Luxcinder.Functions.AuthoritySkill;

int checks = 0;
void Check(bool pass, string name) { if (!pass) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }
RitualSession Session(int players = 1)
{
    var s = new RitualSession(1, 0, new byte[] { 2, 3, 0, 1 });
    for (int i = 0; i < players; i++) s.Participants[i] = true;
    return s;
}
void Advance(RitualSession s, int ticks, int life = 1200) { for (int i = 0; i < ticks; i++) s.Advance(life); }
void Input(RitualSession s) => Advance(s, s.DemonstrationTicks);

var rng = new Random(1711);
byte[] previous = null;
var routes = new HashSet<string>();
for (int i = 0; i < 10000; i++)
{
    byte[] route = RitualSession.CreateSequence(4 + i % 3, rng.Next, previous);
    if (!RitualSession.ValidSequence(route) || route.Take(4).Distinct().Count() != 4
        || previous != null && route.SequenceEqual(previous)) throw new Exception("random route invariant");
    if (route.Length == 4) routes.Add(string.Join(",", route));
    previous = route;
}
Check(routes.Count == 24, "random routes cover all 24 first-round permutations");
var fixedRoute = RitualSession.CreateSequence(4, _ => 0, null);
Check(!fixedRoute.SequenceEqual(RitualSession.CreateSequence(4, _ => 0, fixedRoute)), "identical random draws cannot repeat the previous round");
Check(RitualSession.HoldTicks == 60 && RitualSession.StepTicks == 84, "each demonstration holds for exactly one second");

var s = Session();
Check(s.Submit(0, 0, 2, 1200) == RitualSubmission.Ignored, "submissions during demonstration are ignored");
Advance(s, s.DemonstrationTicks - 1);
Check(s.Phase == RitualPhase.Demonstrating, "demonstration cannot end a tick early");
Advance(s, 1);
Check(s.Phase == RitualPhase.AwaitingInput && s.PhaseTick == 0, "input timer begins after return to gem");
Check(s.Submit(1, 0, 2, 1200) == RitualSubmission.Ignored, "spectators cannot advance progress");
Check(s.Submit(0, 1, 3, 1200) == RitualSubmission.Ignored, "out-of-order step ids are rejected");
Check(s.Submit(0, 0, 2, 1200) == RitualSubmission.Correct, "valid first step advances once");
Check(s.Submit(0, 0, 2, 1200) == RitualSubmission.Ignored && s.Progress[0] == 1, "replayed submission cannot advance twice");
Check(s.Submit(0, 1, 3, 1200) == RitualSubmission.Ignored, "subsequent steps wait for flight feedback");

s = Session(2); Input(s);
for (int i = 0; i < 4; i++) { s.Submit(0, i, s.Sequence[i], 1200); Advance(s, 24); }
Check(s.Phase == RitualPhase.AwaitingInput && s.Progress[1] == 0, "multiplayer progress belongs to each participant");
for (int i = 0; i < 4; i++) { s.Submit(1, i, s.Sequence[i], 1200); Advance(s, 24); }
Check(s.Phase == RitualPhase.Success, "success waits for every participant and final feedback");
Check(s.Submit(1, 4, 0, 1200) == RitualSubmission.Ignored, "completed sequence cannot index past the end");

s = Session(); Input(s); s.Submit(0, 0, 1, 1201);
Check(s.Phase == RitualPhase.Failure && s.FailureDamage == 241, "wrong pillar snapshots ceiling of 20 percent current boss life");
Advance(s, 62, 5);
Check(!s.ConsumePenalty() && s.FailureDamage == 241, "damage remains fixed and waits for wave coverage");
Advance(s, 1, 5);
Check(s.ConsumePenalty() && !s.ConsumePenalty(), "one failure event consumes its penalty exactly once");
Check(s.Submit(0, 0, 2, 1200) == RitualSubmission.Ignored, "failure locks out further input");
Advance(s, 39); Check(s.Finished, "failure releases after the recovery duration");

s = Session(); Input(s); Advance(s, 599);
Check(s.Phase == RitualPhase.AwaitingInput, "full ten-second input budget is retained");
Advance(s, 1, 999); Check(s.Phase == RitualPhase.Failure && s.FailureDamage == 200, "timeout uses same failure damage path");
s = Session(); s.Participants[0] = false; Advance(s, 1);
Check(s.Phase == RitualPhase.Cancelled && !s.ConsumePenalty(), "empty encounter cancels without damage");

s = Session(2); Input(s); s.Submit(0, 0, 2, 1200);
using var memory = new MemoryStream();
using (var writer = new BinaryWriter(memory, System.Text.Encoding.UTF8, true)) s.Write(writer);
memory.Position = 0;
var copy = RitualSession.Read(new BinaryReader(memory));
Check(copy.Id == s.Id && copy.Phase == s.Phase && copy.Tick == s.Tick && copy.Progress.SequenceEqual(s.Progress)
    && copy.ReadyAt.SequenceEqual(s.ReadyAt) && copy.Sequence.SequenceEqual(s.Sequence), "network snapshot round-trip preserves authoritative state");
bool rejected = false;
try { RitualSession.Read(new BinaryReader(new MemoryStream(new byte[4]))); } catch (EndOfStreamException) { rejected = true; }
Check(rejected, "truncated snapshots are rejected");
Check(!RitualSession.ValidSequence(new byte[] { 0, 0, 1, 2 }) && !RitualSession.ValidSequence(new byte[] { 4, 1, 2, 3 }), "invalid route slots and adjacent duplicates are rejected");
var arena = new LightConnectionArena(100f, 200f, 1120f, 800f);
float x = 300f, y = 400f, vx = 8f, vy = -6f;
Check(!arena.Constrain(ref x, ref y, 20f, 42f, ref vx, ref vy)
    && x == 300f && y == 400f && vx == 8f && vy == -6f, "interior movement and velocity remain completely free");
x = 80f; y = 400f; vx = -25f; vy = 9f;
Check(arena.Constrain(ref x, ref y, 20f, 42f, ref vx, ref vy)
    && x == 100f && vx == 0f && vy == 9f, "left wall blocks outward motion while retaining wall-tangent movement");
x = 1250f; vx = 40f;
Check(arena.Constrain(ref x, ref y, 20f, 42f, ref vx, ref vy)
    && x == arena.Right - 20f && vx == 0f, "right wall accounts for the full player hitbox");
x = 400f; y = 180f; vx = 7f; vy = -40f;
Check(arena.Constrain(ref x, ref y, 20f, 42f, ref vx, ref vy)
    && y == arena.Top && vy == 0f && vx == 7f, "ceiling blocks flight without freezing horizontal movement");
y = 1100f; vy = 500f;
Check(arena.Constrain(ref x, ref y, 20f, 42f, ref vx, ref vy)
    && y == arena.Bottom - 42f && vy == 0f, "bottom wall stops falls and large movement steps");
x = -5000f; y = -5000f; vx = 12f; vy = 13f;
Check(arena.Constrain(ref x, ref y, 20f, 42f, ref vx, ref vy)
    && x == arena.Left && y == arena.Top && vx == 12f && vy == 13f,
    "teleport escape is corrected while inward velocity remains usable");
Check(arena.BossY > arena.Top + arena.Height * .5f && arena.BossY < arena.Top + arena.Height * .6f
    && arena.BossX == arena.Left + arena.Width * .5f, "boss target is slightly below the arena center");

s = Session();
Check(s.WallsBlockMovement, "four walls are solid during demonstration");
Input(s); Check(s.WallsBlockMovement, "four walls remain solid while waiting for the player's drag");
s.Submit(0, 0, 1, 1200); Advance(s, RitualSession.PenaltyTick - 1);
Check(s.WallsBlockMovement && !s.ConsumePenalty(), "failed connection keeps its walls until the wave impact");
Advance(s, 1);
Check(!s.WallsBlockMovement && s.ConsumePenalty() && !s.ConsumePenalty(), "wave impact releases all four walls and deals damage exactly once");
s = Session(); Input(s);
for (int i = 0; i < s.Sequence.Length; i++) { s.Submit(0, i, s.Sequence[i], 1200); Advance(s, RitualSession.FeedbackTicks); }
Check(s.Phase == RitualPhase.Success && !s.WallsBlockMovement, "success immediately removes wall collision before the blur and absorption animation");
s.Cancel(); Check(!s.WallsBlockMovement, "cancelled encounters never retain invisible collision");

s = new RitualSession(3, 7, new byte[] { 0, 1, 2, 3 }, arena); s.Participants[1] = true;
using var arenaMemory = new MemoryStream();
using (var writer = new BinaryWriter(arenaMemory, System.Text.Encoding.UTF8, true)) s.Write(writer);
arenaMemory.Position = 0;
copy = RitualSession.Read(new BinaryReader(arenaMemory));
Check(copy.Arena == arena && copy.WallsBlockMovement && copy.Contains(1), "joining clients receive the exact world-space arena and collision phase");
byte[] corruptArena = arenaMemory.ToArray();
BitConverter.GetBytes(float.NaN).CopyTo(corruptArena, 20);
rejected = false;
try { RitualSession.Read(new BinaryReader(new MemoryStream(corruptArena))); } catch (InvalidDataException) { rejected = true; }
Check(rejected, "non-finite arena coordinates are rejected in network snapshots");
float padding = LightConnectionInteraction.PillarPadding;
Check(LightConnectionInteraction.HitsPillar(0f, 40f, 20f, 52f, padding), "lower pillar body accepts the drag far below the top orb");
Check(LightConnectionInteraction.HitsPillar(50f, 0f, 20f, 52f, padding), "pillar halo accepts a nearby drag outside the sprite");
Check(!LightConnectionInteraction.HitsPillar(90f, 0f, 20f, 52f, padding), "distant cursor positions do not connect");
Check(!LightConnectionInteraction.HitsPillar(60f, 92f, 20f, 52f, padding), "rounded halo corners do not claim unrelated space");
Check(LightConnectionInteraction.DistanceSquared(30f, 0f, 20f, 52f)
    < LightConnectionInteraction.DistanceSquared(74f, 0f, 20f, 52f), "overlapping halos choose the nearest actual pillar body");
var pose = LightConnectionInteraction.SampleStroke(RitualSession.TravelTicks);
Check(pose.Head == 1f && pose.Tail == 0f, "orb reaches the pillar before the laser tail retracts");
pose = LightConnectionInteraction.SampleStroke(RitualSession.TravelTicks + RitualSession.CollapseTicks);
Check(pose.Head == 1f && pose.Tail == 1f && pose.Beam == 0f, "laser retracts immediately after arrival instead of remaining extended during the hold");
for (int i = RitualSession.TravelTicks + RitualSession.CollapseTicks; i < RitualSession.StepTicks; i++)
{
    pose = LightConnectionInteraction.SampleStroke(i);
    if (pose.Head != 1f || pose.Tail != 1f || pose.Beam != 0f) throw new Exception("resting orb must stay on the pillar");
}
Check(true, "demonstration keeps only the resting orb throughout the one-second hold");
pose = LightConnectionInteraction.SampleStroke(RitualSession.FeedbackTicks);
Check(pose.Head == 1f && pose.Tail == 1f && pose.Beam == 0f, "player feedback finishes as a resting orb before the next drag becomes available");
float lastTail = 0f, lastHead = 0f;
for (int i = 0; i <= RitualSession.StepTicks; i++)
{
    pose = LightConnectionInteraction.SampleStroke(i);
    if (pose.Tail < lastTail || pose.Head < lastHead || pose.Tail > pose.Head || pose.Head > 1f)
        throw new Exception("stroke motion must be continuous and ordered");
    lastTail = pose.Tail; lastHead = pose.Head;
}
Check(true, "laser head and tail advance in order without overshooting the pillar");
for (byte line = 0; line < 2; line++)
{
    var dialogueSession = new RitualSession(10, 0, new byte[] { 0, 1, 2, 3 }, dialogueLine: line);
    using var dialogueMemory = new MemoryStream();
    using (var writer = new BinaryWriter(dialogueMemory, System.Text.Encoding.UTF8, true)) dialogueSession.Write(writer);
    dialogueMemory.Position = 0;
    var dialogueCopy = RitualSession.Read(new BinaryReader(dialogueMemory));
    Check(dialogueCopy.DialogueLine == line, "boss dialogue choice survives synchronization: " + line);
    byte[] invalidDialogue = dialogueMemory.ToArray(); invalidDialogue[^1] = 2;
    rejected = false;
    try { RitualSession.Read(new BinaryReader(new MemoryStream(invalidDialogue))); } catch (InvalidDataException) { rejected = true; }
    Check(rejected, "invalid dialogue choice is rejected: " + line);
}
var gestureSession = Session(); Input(gestureSession);
bool dragging = false, wasDown = false;
RitualSubmission MouseEvent(bool down, bool overSource, int target)
{
    bool released = LightConnectionInteraction.UpdateDrag(ref dragging, wasDown, down, overSource);
    wasDown = down;
    return released && target >= 0
        ? gestureSession.Submit(0, gestureSession.Progress[0], target, 1200)
        : RitualSubmission.Ignored;
}
Check(MouseEvent(true, true, -1) == RitualSubmission.Ignored && dragging,
    "pressing the current orb starts a preview without submitting a connection");
MouseEvent(true, false, 0); MouseEvent(true, false, 1); MouseEvent(true, false, 3);
Check(dragging && gestureSession.Progress[0] == 0 && gestureSession.Phase == RitualPhase.AwaitingInput,
    "holding a drag across incorrect pillars does not connect or trigger failure");
Check(MouseEvent(false, false, 2) == RitualSubmission.Correct && !dragging && gestureSession.Progress[0] == 1,
    "releasing over the intended pillar commits exactly one connection");
Advance(gestureSession, RitualSession.FeedbackTicks);
Check(MouseEvent(false, false, 3) == RitualSubmission.Ignored && gestureSession.Progress[0] == 1,
    "an idle released button cannot advance the next step");

gestureSession = Session(); Input(gestureSession);
MouseEvent(true, true, -1); MouseEvent(false, false, -1);
Check(!dragging && gestureSession.Progress[0] == 0 && gestureSession.Phase == RitualPhase.AwaitingInput,
    "releasing outside every pillar cancels the drag without a penalty");
MouseEvent(true, false, -1); MouseEvent(true, true, 2); MouseEvent(false, false, 2);
Check(!dragging && gestureSession.Progress[0] == 0,
    "a button already held before reaching the source cannot start a connection");
MouseEvent(true, true, -1); dragging = false;
Check(MouseEvent(false, false, 2) == RitualSubmission.Ignored && gestureSession.Progress[0] == 0,
    "a cancelled drag cannot submit when the mouse is later released");
MouseEvent(true, true, -1);
Check(MouseEvent(false, false, 0) == RitualSubmission.Wrong && gestureSession.Phase == RitualPhase.Failure,
    "the existing wrong-pillar penalty applies only after an intentional release");

float schedule = 0f;
Check(LightConnectionSchedule.Advance(ref schedule, false, false, 2800, 2800), "full-health combat starts with a light connection");
for (int tick = 0; tick < 900; tick++)
    if (LightConnectionSchedule.Advance(ref schedule, true, true, 2800, 2800)) throw new Exception("active ritual restarted");
Check(schedule == -1f, "demonstration, input and settlement do not consume cooldown");
foreach ((int life, int maximum, int delay) in new[] { (2800, 2800, 300), (1400, 2800, 480), (1399, 2800, 480), (100, 201, 480), (101, 201, 300) })
{
    schedule = -1f;
    for (int tick = 1; tick < delay; tick++)
        if (LightConnectionSchedule.Advance(ref schedule, false, false, life, maximum)) throw new Exception("cooldown ended early");
    Check(LightConnectionSchedule.Advance(ref schedule, false, false, life, maximum), $"recasts exactly {delay} ticks after skill ends at {life}/{maximum}");
}
schedule = 299f;
Check(!LightConnectionSchedule.Advance(ref schedule, false, false, 1399, 2800), "dropping below half extends the current interval to eight seconds");
schedule = 400f;
Check(LightConnectionSchedule.Advance(ref schedule, false, false, 1500, 2800), "healing above half restores the five-second interval");
schedule = 0f;
Check(!LightConnectionSchedule.Advance(ref schedule, false, true, 2800, 2800) && schedule == 0f, "another encounter cannot consume the initial cast");
Check(!LightConnectionSchedule.Advance(ref schedule, false, false, 0, 2800), "dead boss cannot start a new skill");
for (int cycle = 0; cycle < 5; cycle++)
{
    LightConnectionSchedule.Advance(ref schedule, true, true, 2000, 2800);
    bool ready = false;
    for (int tick = 0; tick < 300; tick++) ready = LightConnectionSchedule.Advance(ref schedule, false, false, 2000, 2800);
    Check(ready, "cooldown repeats after every completed skill: " + cycle);
}
schedule = 479f;
Check(!LightConnectionSchedule.Advance(ref schedule, false, false, 1000, 2800, companionBusy: true), "due ritual waits for the committed trident combo");
for (int tick = 0; tick < 600; tick++) LightConnectionSchedule.Advance(ref schedule, false, false, 1000, 2800, companionBusy: true);
Check(schedule == 480f && LightConnectionSchedule.Advance(ref schedule, false, false, 1000, 2800), "overdue ritual starts once the companion safely recovers");
schedule = 299f;
Check(!LightConnectionSchedule.Advance(ref schedule, false, false, 2000, 2800, secondPhase: true), "healing cannot undo the companion phase or shorten its interval");
Check(!LightConnectionSchedule.ContactAllowed(-1f) && !LightConnectionSchedule.ContactAllowed(0f)
    && !LightConnectionSchedule.ContactAllowed(59f) && LightConnectionSchedule.ContactAllowed(60f), "body contact has a one-second grace period after each ritual");
var releasePose = RitualVisualTimeline.SampleFailure(RitualSession.FailureChargeTicks);
Check(releasePose.Progress == 0f && releasePose.Wave == 0f && releasePose.Charge == 1f,
    "charge survives the release frame while the wave starts at zero radius");
var impactPose = RitualVisualTimeline.SampleFailure(RitualSession.PenaltyTick);
Check(impactPose.Progress == 1f && impactPose.Wave == 1f && impactPose.Charge == 0f,
    "wave reaches full arena radius and strength on the authoritative damage frame");
var endPose = RitualVisualTimeline.SampleFailure(RitualSession.FailureTicks);
Check(endPose.Wave == 0f && endPose.Charge == 0f,
    "wave and charge have fully disappeared before the failure phase exits");
float lastRadius = 0f;
for (int sample = -4; sample <= (RitualSession.FailureTicks + 4) * 4; sample++)
{
    float tick = sample / 4f;
    var visual = RitualVisualTimeline.SampleFailure(tick);
    var nextVisual = RitualVisualTimeline.SampleFailure(tick + 0.001f);
    if (!float.IsFinite(visual.Progress + visual.Wave + visual.Charge)
        || visual.Progress < lastRadius || visual.Progress > 1f
        || visual.Wave < 0f || visual.Wave > 1f || visual.Charge < 0f || visual.Charge > 1f
        || Math.Abs(nextVisual.Wave - visual.Wave) > 0.002f
        || Math.Abs(nextVisual.Charge - visual.Charge) > 0.002f)
        throw new Exception("failure presentation must remain bounded and continuous at phase boundaries");
    lastRadius = visual.Progress;
}
Check(true, "failure animation stays continuous and bounded across charge, release, impact and exit");
for (int sample = 0; sample <= RitualSession.StepTicks * 4; sample++)
{
    float tick = sample / 4f;
    var stroke = LightConnectionInteraction.SampleStroke(tick);
    var nextStroke = LightConnectionInteraction.SampleStroke(tick + 0.001f);
    if (stroke.Beam < 0f || stroke.Beam > 1f || Math.Abs(nextStroke.Beam - stroke.Beam) > 0.002f)
        throw new Exception("beam intensity must not jump at travel or collapse boundaries");
}
Check(LightConnectionInteraction.SampleStroke(0f).Beam == 0f,
    "beam emerges without a full-strength first frame");
foreach (int duration in new[] { RitualSession.ReturnTicks, 30 })
{
    Check(RitualVisualTimeline.ReturnBeam(0f, duration) == 0f
        && RitualVisualTimeline.ReturnBeam(duration, duration) == 0f
        && RitualVisualTimeline.ReturnBeam(duration / 2f, duration) > 0.9f,
        "return beam rises and fades within its existing travel window: " + duration);
}
Console.WriteLine($"{checks} ritual regression checks passed.");

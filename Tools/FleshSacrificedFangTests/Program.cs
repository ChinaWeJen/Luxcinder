using System.Text.Json;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;

int checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    checks++;
}
bool Near(Vector2 a, Vector2 b, float tolerance = 0.03f) => Vector2.Distance(a, b) < tolerance;
bool AngleNear(float a, float b, float tolerance = 0.001f) => MathF.Abs(PhysicsMotion2D.WrapAngle(a - b)) < tolerance;
void Lengths(FangBodyPose body, int index, FangLegPose pose)
{
    for (int segment = 0; segment < FangSkin.SegmentCount; segment++)
    {
        float expected = FangSkin.Segment(segment).Length * body.Scale;
        float actual = Vector2.Distance(pose.Joint(segment), pose.Joint(segment + 1));
        Check(MathF.Abs(actual - expected) < 0.04f, "segment length " + segment);
        Check(PhysicsMotion2D.IsFinite(pose.Joint(segment + 1)), "finite IK joint " + segment);
        bool right = FangRig.Leg(index).Right;
        float rotation = pose.SegmentRotation(segment, right);
        Vector2 renderedEnd = pose.Joint(segment) + FangRig.Rotate(FangSkin.Segment(segment).MirroredAxis(right) * body.Scale, rotation);
        Check(Near(renderedEnd, pose.Joint(segment + 1)), "skin axis ends at solved joint " + segment);
    }
    FangLegDefinition definition = FangRig.Leg(index);
    float upperAngle = FangRig.Angle(pose.Knee - pose.Hip), lowerAngle = FangRig.Angle(pose.Ankle - pose.Knee);
    float kneeFlex = MathF.Abs(PhysicsMotion2D.WrapAngle(lowerAngle - upperAngle));
    float ankleFlex = PhysicsMotion2D.WrapAngle(FangRig.Angle(pose.Foot - pose.Ankle) - lowerAngle);
    Check(kneeFlex >= FangRig.MinimumKneeFlex - 0.0001f && kneeFlex <= FangRig.MaximumKneeFlex + 0.0001f, "knee retains flexion margin");
    Check(MathF.Abs(PhysicsMotion2D.WrapAngle(upperAngle - body.Rotation - definition.UpperAngle)) <= FangRig.HipSwingLimit + 0.0001f, "hip stays inside its fan");
    Check(MathF.Abs(PhysicsMotion2D.WrapAngle(ankleFlex - definition.AnkleFlex)) <= FangRig.AnkleSwingLimit + 0.0001f, "ankle stays inside its flexion range");
}

foreach (float rotation in new[] { -MathF.PI, -1.7f, 0f, 0.6f, MathF.PI / 2f, 2.8f })
foreach (float scale in new[] { 0.5f, 1f, FangRig.WorldScale, 6f })
{
    FangBodyPose body = new(new(1720, 2840), rotation, scale);
    for (int i = 0; i < FangRig.LegCount; i++)
    {
        FangLegDefinition leg = FangRig.Leg(i);
        float angle = body.Rotation + leg.TipAngle;
        FangLegPose bind = FangRig.Solve(body, i, body.Transform(leg.Foot), angle);
        Check(Near(bind.Knee, body.Transform(leg.Knee)), "bind knee survives rotation and scale");
        Check(Near(bind.Ankle, body.Transform(leg.Ankle)), "bind ankle survives rotation and scale");
        Check(Near(bind.Foot, body.Transform(leg.Foot)), "bind tip survives rotation and scale");
        Check(AngleNear(FangRig.Angle(bind.Foot - bind.Ankle), angle), "tip heading matches requested heading");
        Check(FangRig.CanReach(body, i, bind.Foot, angle), "bind stance is reachable");
        Vector2 tip = FangRig.Direction(angle) * leg.TipLength * body.Scale;
        foreach (Vector2 target in new[] { bind.Hip + tip, bind.Hip + new Vector2(2000, -2000), new Vector2(float.NaN, 0), bind.Foot })
            Lengths(body, i, FangRig.Solve(body, i, target, angle));
        Lengths(body, i, FangRig.Solve(body, i, bind.Foot, float.NaN));
    }
}
Console.WriteLine("PASS three-bone IK, all rotations/scales, unreachable targets and matching mirrored skin axes");
FangBodyPose unit = new(Vector2.Zero, 0f, 1f);
Vector2 misleadingTarget = unit.Transform(FangRig.Leg(0).Hip) + new Vector2(240f, 0f);
Check(!FangRig.CanReach(unit, 0, misleadingTarget, MathF.PI), "total chain length cannot substitute for oriented ankle reach");
Lengths(unit, 0, FangRig.Solve(unit, 0, misleadingTarget, MathF.PI));
for (int i = 0; i < FangRig.LegCount; i += 2)
{
    FangLegDefinition left = FangRig.Leg(i), right = FangRig.Leg(i + 1);
    Check(Near(new(-left.Foot.X, left.Foot.Y), right.Foot), "mirrored bind tips");
    Check(Near(new(-left.Ankle.X, left.Ankle.Y), right.Ankle), "mirrored ankles");
    Check(left.BendSign == -right.BendSign, "mirrored pole direction");
}
Check(FangRig.LegCount == 8 && FangRig.PairCount == 4, "four paired legs");
Check(FangSkin.BodyDrawOrder.SequenceEqual(new[] { 2, 0, 1 }), "head draws below both abdomen and thorax");
for (int pair = 1; pair < FangRig.PairCount; pair++)
{
    Check(FangRig.Leg(pair * 2 - 2).Hip.Y > FangRig.Leg(pair * 2).Hip.Y, "separate ordered thorax roots");
    Check(FangRig.Leg(pair * 2 - 2).Foot.Y > FangRig.Leg(pair * 2).Foot.Y, "front-to-rear reference fan");
}
Check(MathF.Abs(FangRig.Leg(0).Foot.X) < MathF.Abs(FangRig.Leg(2).Foot.X)
    && MathF.Abs(FangRig.Leg(6).Foot.X) < MathF.Abs(FangRig.Leg(4).Foot.X), "outer pairs sweep longitudinally and middle pairs spread sideways");
Check(FangRig.DrawOrder.Length == FangRig.LegCount * FangSkin.SegmentCount + 1, "all 24 segments and body are scheduled");
int bodyLayer = Array.FindIndex(FangRig.DrawOrder, p => p.IsBody);
Check(FangRig.DrawOrder.Count(p => p.IsBody) == 1, "one body layer");
for (int i = 0; i < FangRig.LegCount; i++)
for (int segment = 0; segment < FangSkin.SegmentCount; segment++)
{
    int index = Array.FindIndex(FangRig.DrawOrder, p => p.Leg == i && p.Segment == segment);
    Check(FangRig.DrawOrder.Count(p => p.Leg == i && p.Segment == segment) == 1, "each segment appears once");
    Check((index < bodyLayer) == (segment == 0 || FangRig.Leg(i).Pair >= FangRig.PairCount / 2), "body covers roots and rear legs");
}

FangBodyPose still = new(new(2000, 2000), 0f, FangRig.WorldScale);
FangGait idle = new();
idle.Reset(still);
for (int tick = 0; tick < 180; tick++)
{
    idle.Update(still, Vector2.Zero, 0f);
    for (int i = 0; i < FangRig.LegCount; i++)
        Check(!idle.IsStepping(i) && Near(idle.Foot(i), still.Transform(FangRig.Leg(i).Foot))
            && AngleNear(idle.TipAngle(i), FangRig.Leg(i).TipAngle), "idle holds three-segment bind pose");
}
Console.WriteLine("PASS eight-leg reference fan, body occlusion and stationary contacts");
float limited = idle.LimitMotion(still, new Vector2(10000f, 3000f), 0.1f);
Check(limited > 0f && limited < 1f, "oversized motion is constrained by planted ankle reach");
FangBodyPose limitedPose = new(still.Center + new Vector2(10000f, 3000f) * limited, 0.1f * limited, still.Scale);
for (int i = 0; i < FangRig.LegCount; i++)
    Check(FangRig.CanReach(limitedPose, i, idle.Foot(i), idle.TipAngle(i)), "limited motion retains every planted contact");

FangGait gait = new();
gait.Reset(still);
FangBodyPose current = still;
Vector2[] previousFeet = new Vector2[FangRig.LegCount];
float[] previousAngles = new float[FangRig.LegCount];
bool[] wasStepping = new bool[FangRig.LegCount];
float traveled = 0f;
int[] starts = new int[2];
float[] liftoffFlex = new float[FangRig.LegCount];
float frontExcursion = 0f, rearExcursion = 0f;
var swingCounts = new HashSet<int>();
var samples = new List<object>();
FangBodyArticulation animatedBody = new();
void Sample(string name, FangBodyPose body, FangGait state, FangBodyArticulation articulation = null,
    FangEncounter encounter = null, Vector2? target = null)
{
    articulation ??= new FangBodyArticulation();
    var legs = new List<object>();
    for (int i = 0; i < FangRig.LegCount; i++)
    {
        FangLegDefinition definition = FangRig.Leg(i);
        FangLegPose pose = encounter?.Committed == true ? encounter.Attack.Leg(body, i, encounter.Phase, encounter.Timer)
            : FangRig.Solve(body, i, state.Foot(i), state.TipAngle(i));
        var segments = new List<object>();
        for (int segment = 0; segment < FangSkin.SegmentCount; segment++)
        {
            FangSegmentBinding skin = FangSkin.Segment(segment);
            Vector2 position = pose.Joint(segment), origin = skin.MirroredOrigin(definition.Right);
            segments.Add(new { texture = skin.Texture, origin = new[] { origin.X, origin.Y },
                position = new[] { position.X, position.Y }, rotation = pose.SegmentRotation(segment, definition.Right), flip = definition.Right });
        }
        legs.Add(new { index = i, pair = definition.Pair, right = definition.Right,
            joints = new[] { new[] { pose.Hip.X, pose.Hip.Y }, new[] { pose.Knee.X, pose.Knee.Y },
            new[] { pose.Ankle.X, pose.Ankle.Y }, new[] { pose.Foot.X, pose.Foot.Y } }, segments,
            stepping = state.IsStepping(i), queued = state.IsQueued(i), lift = state.Lift(i) });
    }
    var bodyParts = FangSkin.BodyDrawOrder.Select(i =>
    {
        FangBodyPartPose p = articulation.Part(body, i);
        return new { texture = p.Binding.Texture, origin = new[] { p.Binding.Origin.X, p.Binding.Origin.Y },
            position = new[] { p.Position.X, p.Position.Y }, rotation = p.Rotation, size = new[] { p.Binding.Size.X, p.Binding.Size.Y } };
    }).ToArray();
    var combat = encounter == null ? null : new { phase = encounter.Phase.ToString(), timer = encounter.Timer,
        huntStage = encounter.Hunt.Stage.ToString(), huntTimer = encounter.Hunt.Timer,
        heading = encounter.AttackHeading, warning = encounter.Warning, damage = encounter.CanDamage };
    samples.Add(new { name, center = new[] { body.Center.X, body.Center.Y }, rotation = body.Rotation, scale = body.Scale, bodyParts,
        combat, target = target.HasValue ? new[] { target.Value.X, target.Value.Y } : null,
        bodyTexture = "FleshSacrificedFang_Body2x", bodyOrigin = new[] { FangSkin.BodyOrigin.X, FangSkin.BodyOrigin.Y },
        drawOrder = FangRig.DrawOrder.Select(p => new { leg = p.Leg, segment = p.Segment }).ToArray(), legs });
}
Sample("bind", current, gait);
for (int tick = 0; tick < 3000; tick++)
{
    for (int i = 0; i < FangRig.LegCount; i++)
    {
        previousFeet[i] = gait.Foot(i);
        previousAngles[i] = gait.TipAngle(i);
        wasStepping[i] = gait.IsStepping(i);
    }
    float heading = tick < 600 ? 0f : tick < 1800 ? (tick - 600) * 0.004f : tick < 2400 ? -1.2f : 1.5f;
    Vector2 velocity = tick >= 2400 ? Vector2.Zero : FangRig.Rotate(new Vector2(0f, 3.2f), heading);
    float turn = Math.Clamp(PhysicsMotion2D.WrapAngle(heading - current.Rotation), -0.006f, 0.006f);
    gait.Update(current, velocity, turn);
    float fraction = gait.LimitMotion(current, velocity, turn);
    Check(fraction >= 0f && fraction <= 1f, "bounded motion fraction");
    current = new(current.Center + velocity * fraction, current.Rotation + turn * fraction, current.Scale);
    Vector2 gaze = current.Center + FangRig.Direction(current.Rotation + MathHelper.PiOver2 + MathF.Sin(tick * 0.013f) * 0.65f) * 1400f;
    animatedBody.Update(current, velocity * fraction, gaze, gait.LateralLoad);
    traveled += velocity.Length() * fraction;
    int supporting = 0;
    int startedThisTick = 0;
    int[] supportBySide = new int[2];
    int? activeGroup = null;
    for (int i = 0; i < FangRig.LegCount; i++)
    {
        if (!gait.IsStepping(i))
        {
            supporting++;
            supportBySide[i % 2]++;
            if (!wasStepping[i])
            {
                Check(Near(previousFeet[i], gait.Foot(i), 0.001f), "planted tip stays in world space");
                Check(previousAngles[i] == gait.TipAngle(i), "planted tip heading stays in world space");
            }
            Check(Near(FangRig.Solve(current, i, gait.Foot(i), gait.TipAngle(i)).Foot, gait.Foot(i), 0.05f),
                $"planted ankle remains reachable after movement at tick {tick}, leg {i}");
        }
        else
        {
            int group = FangRig.Leg(i).Group;
            Check(activeGroup == null || activeGroup == group, "only one alternating group lifts");
            activeGroup = group;
            FangLegPose movingPose = FangRig.Solve(current, i, gait.Foot(i), gait.TipAngle(i));
            float flex = MathF.Abs(PhysicsMotion2D.WrapAngle(FangRig.Angle(movingPose.Ankle - movingPose.Knee) - FangRig.Angle(movingPose.Knee - movingPose.Hip)));
            if (!wasStepping[i]) { starts[group]++; startedThisTick++; liftoffFlex[i] = flex; }
            float excursion = MathF.Abs(flex - liftoffFlex[i]);
            if (FangRig.Leg(i).Pair == 0) frontExcursion = Math.Max(frontExcursion, excursion);
            if (FangRig.Leg(i).Pair == FangRig.PairCount - 1) rearExcursion = Math.Max(rearExcursion, excursion);
        }
        Lengths(current, i, FangRig.Solve(current, i, gait.Foot(i), gait.TipAngle(i)));
    }
    swingCounts.Add(FangRig.LegCount - supporting);
    Check(startedThisTick <= 1, "liftoffs are staggered instead of simultaneous");
    Check(supporting >= FangRig.MinimumSupport, "at least four attached feet during movement and rotation");
    Check(supportBySide.All(n => n >= 2), "both sides retain at least two contacts");
    if (tick is 120 or 950 or 1500 or 2600) Sample("crawl-" + tick, current, gait, animatedBody);
}
Check(traveled > 5000f, "crawler advances instead of deadlocking on ankle constraints");
Check(starts[0] > 60 && starts[1] > 60, "both four-foot groups continue stepping");
Check(new[] { 1, 2, 3, 4 }.All(swingCounts.Contains), "wave passes through one to four lifted feet");
Check(frontExcursion > 0.35f && rearExcursion > 0.60f, "large swing survives IK and produces visible knee retraction");
Console.WriteLine($"PASS visible swing flexion: front {MathHelper.ToDegrees(frontExcursion):F0} degrees, rear {MathHelper.ToDegrees(rearExcursion):F0} degrees");
Console.WriteLine($"PASS 3000 ticks: translation, curves, reversal and stationary turns; {traveled:F0}px; starts {starts[0]}/{starts[1]}");

// Resume walking after the stationary turn so the snapshot explicitly captures interpolation state.
gait.Update(current, new Vector2(3.2f, 0f), 0f);
Check(Enumerable.Range(0, FangRig.LegCount).Any(gait.IsStepping), "snapshot captures an active swing");
Check(Enumerable.Range(0, FangRig.LegCount).Any(gait.IsQueued), "snapshot captures pending liftoff delays");
using MemoryStream stream = new();
using (BinaryWriter writer = new(stream, System.Text.Encoding.UTF8, true)) gait.Write(writer);
stream.Position = 0;
FangGait restored = new();
using (BinaryReader reader = new(stream, System.Text.Encoding.UTF8, true)) restored.Read(reader);
for (int tick = 0; tick < 60; tick++)
{
    Vector2 velocity = new(1f, 2f);
    gait.Update(current, velocity, 0.003f);
    restored.Update(current, velocity, 0.003f);
    Check(gait.LimitMotion(current, velocity, 0.003f) == restored.LimitMotion(current, velocity, 0.003f), "restored support limits match");
    for (int i = 0; i < FangRig.LegCount; i++)
        Check(gait.Foot(i) == restored.Foot(i) && gait.TipAngle(i) == restored.TipAngle(i)
            && gait.IsStepping(i) == restored.IsStepping(i) && gait.IsQueued(i) == restored.IsQueued(i), "snapshot reproduces contacts, queued delays and interpolation");
    float fraction = gait.LimitMotion(current, velocity, 0.003f);
    current = new(current.Center + velocity * fraction, current.Rotation + 0.003f * fraction, current.Scale);
}
Console.WriteLine($"PASS late-join contact and angle snapshot continuation ({stream.Length} bytes)");
for (int tick = 0; tick < 120; tick++) gait.Update(current, Vector2.Zero, 0f);
for (int i = 0; i < FangRig.LegCount; i++)
    Check(!gait.IsStepping(i) && Near(gait.Foot(i), current.Transform(FangRig.Leg(i).Foot))
        && AngleNear(gait.TipAngle(i), current.Rotation + FangRig.Leg(i).TipAngle), "stopping restores bind pose and tip angles");
Console.WriteLine("PASS stopping settles the complete three-segment pose");

FangGait feedback = new();
FangBodyPose feedbackPose = still;
Vector2 feedbackVelocity = Vector2.Zero;
for (int tick = 0; tick < 1200; tick++)
{
    Vector2 requested = PhysicsMotion2D.MoveTowards(feedbackVelocity, new(0f, 3.2f), 0.1f);
    feedback.Update(feedbackPose, requested, 0f, new Vector2(0f, 3.2f));
    float motionFraction = feedback.LimitMotion(feedbackPose, requested, 0f);
    feedbackVelocity = requested * motionFraction;
    feedbackPose = new(feedbackPose.Center + feedbackVelocity, 0f, still.Scale);

}
Check(feedbackPose.Center.Y - still.Center.Y > 2500f, "acceleration feedback does not stall the gait");

FangGait pursuit = new();
FangBodyPose pursuitPose = still;
Vector2 pursuitVelocity = Vector2.Zero;
float pursuitTravel = 0f;
float pursuitTurn = 0f;
FangBodyArticulation pursuitBody = new();
for (int tick = 0; tick < 3900; tick++)
{
    Vector2 intent = tick < 900 ? new(0f, 3.2f) : tick < 1800 ? new(0f, -3.2f)
        : tick < 2700 ? new(3.2f, 0f) : tick < 3000 ? Vector2.Zero : new(-2.26f, 2.26f);
    FangMotionPlan plan = FangLocomotion.Plan(pursuitPose, pursuitVelocity, pursuitTurn, intent);
    Check(MathF.Abs(plan.Turn - pursuitTurn) <= FangLocomotion.TurnAcceleration + 0.00001f, "yaw acceleration stays bounded");
    pursuit.Update(pursuitPose, plan.Velocity(pursuitPose.Rotation), plan.Turn, plan.Intent);
    float fraction = pursuit.LimitHeadingMotion(pursuitPose, plan.Speed, plan.Turn);
    pursuitVelocity = plan.Velocity(pursuitPose.Rotation, fraction);
    pursuitTurn = plan.Turn * fraction;
    pursuitPose = new(pursuitPose.Center + pursuitVelocity, pursuitPose.Rotation + pursuitTurn, pursuitPose.Scale);
    pursuitBody.Update(pursuitPose, pursuitVelocity, pursuitPose.Center + intent * 1000f, pursuit.LateralLoad);
    if (pursuitVelocity.LengthSquared() > 0.001f)
        Check(AngleNear(FangRig.Angle(pursuitVelocity) - MathHelper.PiOver2, pursuitPose.Rotation, 0.0001f), "thorax and translation retain exactly the same heading");
    pursuitTravel += pursuitVelocity.Length();
    int supports = 0;
    for (int i = 0; i < FangRig.LegCount; i++)
    {
        if (!pursuit.IsStepping(i))
        {
            supports++;
            Check(FangRig.CanReach(pursuitPose, i, pursuit.Foot(i), pursuit.TipAngle(i)), "authoritative acceleration/reversal retains valid contacts");
        }
        Lengths(pursuitPose, i, FangRig.Solve(pursuitPose, i, pursuit.Foot(i), pursuit.TipAngle(i)));
    }
    Check(supports >= FangRig.MinimumSupport, "accelerating pursuit keeps four contacts");
    if (args.Length > 0 && tick % 4 == 0 && tick >= 1740 && tick < 2460)
        Sample("animation-" + tick, pursuitPose, pursuit, pursuitBody);
}
Check(pursuitTravel > 6500f, "pursuit continues through reversals and stops");
Console.WriteLine($"PASS authoritative acceleration, deceleration, reversal and restart: {pursuitTravel:F0}px");

FangBodyPose forecastStart = new(new(100f, 200f), 0f, 1f);
FangBodyPose arc = FangLocomotion.Predict(forecastStart, new Vector2(0f, 3f), 0.01f, 40f);
Check(arc.Center.X < forecastStart.Center.X - 10f && arc.Rotation > 0.39f, "landing forecast follows turning arc rather than old straight velocity");

FangBodyArticulation articulated = new();
FangBodyPose torso = new(Vector2.Zero, 0f, FangRig.WorldScale);
Vector2 neck = torso.Transform(FangSkin.BodyPart(2).Attachment);
Vector2 fixedLook = neck + FangRig.Direction(MathHelper.PiOver2 + 0.4f) * 1000f;
for (int tick = 0; tick < 90; tick++) articulated.Update(torso, Vector2.Zero, fixedLook, 0f);
Check(MathF.Abs(articulated.HeadAngle - 0.4f) < 0.01f, "head independently tracks the target while thorax is stationary");
Vector2 movingVelocity = FangRig.Direction(MathHelper.PiOver2 + 0.2f) * 3f;
for (int tick = 0; tick < 90; tick++) articulated.Update(torso, movingVelocity, new Vector2(1000f, -1000f), 0f);
Check(MathF.Abs(articulated.HeadAngle - 0.2f) < 0.01f, "moving head follows translation even when the player is on the opposite side");
for (int tick = 0; tick < 180; tick++)
{
    torso = new(torso.Center, torso.Rotation + 0.006f, torso.Scale);
    articulated.Update(torso, new Vector2(2f, 0f), fixedLook, MathF.Sin(tick * 0.1f) * 0.3f);
    Check(MathF.Abs(articulated.HeadAngle) <= FangBodyArticulation.HeadLimit, "head turn is anatomically bounded");
    Check(MathF.Abs(articulated.AbdomenAngle) <= FangBodyArticulation.AbdomenLimit, "abdomen hinge is bounded");
    Check(Near(articulated.Part(torso, 2).Position, torso.Transform(FangSkin.BodyPart(2).Attachment)), "neck hinge remains attached during turning");
    Check(articulated.Part(torso, 1).Position == torso.Center && articulated.Part(torso, 1).Rotation == torso.Rotation,
        "thorax remains the exact planted-leg frame while head and abdomen articulate");
    Vector2 bounds = articulated.BoundsSize(torso) * 0.5f;
    for (int part = 0; part < FangSkin.BodyPartCount; part++)
    {
        FangBodyPartPose p = articulated.Part(torso, part);
        Check(articulated.Intersects(torso, new Rectangle((int)p.CenterPose.Center.X - 2, (int)p.CenterPose.Center.Y - 2, 4, 4)), "each articulated part has contact geometry");
        foreach (Vector2 corner in new[] { Vector2.Zero, new Vector2(p.Binding.Size.X, 0f), p.Binding.Size, new Vector2(0f, p.Binding.Size.Y) })
        {
            Vector2 point = p.Position + FangRig.Rotate((corner - p.Binding.Origin) * p.Scale, p.Rotation) - torso.Center;
            Check(MathF.Abs(point.X) <= bounds.X + 0.01f && MathF.Abs(point.Y) <= bounds.Y + 0.01f, "dynamic bounds contain the articulated artwork");
        }
    }
}
Check(articulated.AbdomenAngle < -0.02f, "abdomen lags sustained thorax rotation");
using MemoryStream bodyStream = new();
using (BinaryWriter writer = new(bodyStream, System.Text.Encoding.UTF8, true)) articulated.Write(writer);
bodyStream.Position = 0;
FangBodyArticulation bodyRestored = new();
using (BinaryReader reader = new(bodyStream, System.Text.Encoding.UTF8, true)) bodyRestored.Read(reader);
bool rebounded = false;
for (int tick = 0; tick < 300; tick++)
{
    articulated.Update(torso, Vector2.Zero, null, 0f);
    bodyRestored.Update(torso, Vector2.Zero, null, 0f);
    Check(articulated.HeadAngle == bodyRestored.HeadAngle && articulated.AbdomenAngle == bodyRestored.AbdomenAngle,
        "body snapshot retains spring velocities and identical continuation");
    rebounded |= articulated.AbdomenAngle > 0.001f;
}
Check(rebounded && MathF.Abs(articulated.AbdomenAngle) < 0.001f, "abdomen rebounds and settles after turning stops");
Check(MathF.Abs(articulated.HeadAngle) < 0.001f, "head returns to neutral without a target");
foreach (float direction in new[] { -1f, 1f })
{
    FangBodyArticulation weightedTail = new();
    FangBodyPose turningRoot = new(Vector2.Zero, 0f, 1f);
    for (int tick = 0; tick < 120; tick++)
    {
        turningRoot = new(turningRoot.Center, turningRoot.Rotation + direction * 0.006f, 1f);
        Vector2 forwardVelocity = FangRig.Direction(turningRoot.Rotation + MathHelper.PiOver2) * 3.2f;
        weightedTail.Update(turningRoot, forwardVelocity, null, 0f);
    }
    Check(weightedTail.AbdomenAngle * direction < -0.03f && MathF.Abs(weightedTail.AbdomenAngle) <= FangBodyArticulation.AbdomenLimit,
        "weighted abdomen counter-steers in both turn directions");
    for (int tick = 0; tick < 240; tick++) weightedTail.Update(turningRoot, Vector2.Zero, null, 0f);
    Check(MathF.Abs(weightedTail.AbdomenAngle) < 0.001f, "weighted tail damps to rest after either turn direction");
}
FangBodyArticulation seam = new();
seam.Reset(MathF.PI - 0.01f, Vector2.Zero);
seam.Update(new(Vector2.Zero, -MathF.PI + 0.01f, 1f), Vector2.Zero, null, 0f);
Check(MathF.Abs(seam.HeadAngle) < 0.04f && MathF.Abs(seam.AbdomenAngle) < 0.04f, "body springs cross the angle seam without a full-turn impulse");
Console.WriteLine("PASS gaze tracking, fixed hinges, abdomen inertia, dynamic collision bounds and spring snapshots");
FangBodyPose diagonal = new(Vector2.Zero, MathF.PI / 4f, 1f);
Check(diagonal.IntersectsBody(new(-4, -4, 8, 8)), "rotated 2x body covers center");
Check(diagonal.IntersectsBody(new(-120, 100, 8, 8)), "rotated 2x body covers its long axis");
Check(!diagonal.IntersectsBody(new(140, 140, 8, 8)), "empty AABB corner causes no contact damage");
Check(MathF.Abs(new FangBodyPose(Vector2.Zero, MathF.PI / 2f, 1f).BoundsSize.X - 414f) < 0.001f, "2x body bounds rotate with sprite");
Console.WriteLine($"PASS acceleration feedback and 2x collision bounds; {checks} invariant checks passed");
RuntimeChecks.Run((name, body, state, articulation, encounter, target) => Sample(name, body, state, articulation, encounter, target));
if (args.Length > 0)
{
    File.WriteAllText(args[0], JsonSerializer.Serialize(samples));
    File.WriteAllText(Path.ChangeExtension(args[0], ".draw.json"), JsonSerializer.Serialize(RuntimeChecks.DrawSamples));
    Console.WriteLine("Wrote pose samples to " + args[0]);
}

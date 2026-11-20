using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

internal static partial class RuntimeChecks
{
    private static void RunHunt(Action<string, FangBodyPose, FangGait, FangBodyArticulation, FangEncounter, Vector2?> sample)
    {
        FangBodyPose origin = new(Vector2.Zero, 0f, FangRig.WorldScale);
        var director = new FangEncounter();
        director.Reset(97u);
        Vector2 far = new(0f, FangEncounter.HeadReach(origin.Scale) + FangHunt.EnterGap + 100f);
        for (int tick = 0; tick < FangEncounter.ArrivalTicks; tick++) director.Update(origin, Vector2.Zero, far, true);
        Check(director.Phase == FangEncounterPhase.Hunt, "a distant arrival starts hunting");
        Vector2 middle = new(0f, FangEncounter.HeadReach(origin.Scale) + (FangHunt.EnterGap + FangHunt.ExitGap) * 0.5f);
        for (int tick = 0; tick < 140; tick++)
        {
            director.Update(origin, Vector2.Zero, middle, true);
            Check(director.Phase == FangEncounterPhase.Hunt, "hunting hysteresis prevents range-boundary flicker");
        }
        Vector2 close = new(0f, FangEncounter.HeadReach(origin.Scale) + FangHunt.ExitGap - 20f);
        for (int tick = 0; tick < 24 && director.Phase == FangEncounterPhase.Hunt; tick++) director.Update(origin, Vector2.Zero, close, true);
        Check(director.Phase is FangEncounterPhase.Approach or FangEncounterPhase.Windup, "hunting hands settled feet to pursuit or a legal attack");
        bool updated = false;
        for (int t = 0; t < 260 && director.Phase != FangEncounterPhase.Hunt; t++)
            updated = director.Update(origin, Vector2.Zero, far, true);
        Check(updated && director.Phase == FangEncounterPhase.Hunt, "a fleeing player restarts hunting after the committed recovery");
        using var state = new MemoryStream();
        using (var writer = new BinaryWriter(state, System.Text.Encoding.UTF8, true)) director.Write(writer);
        state.Position = 0;
        var restored = new FangEncounter();
        using (var reader = new BinaryReader(state, System.Text.Encoding.UTF8, true)) restored.Read(reader);
        for (int tick = 0; tick < 300; tick++)
        {
            director.Update(origin, Vector2.Zero, far, true);
            restored.Update(origin, Vector2.Zero, far, true);
            Check(director.Hunt.Stage == restored.Hunt.Stage && director.Hunt.Duration == restored.Hunt.Duration
                && director.DesiredVelocity(origin, far) == restored.DesiredVelocity(origin, far),
                "restored hunting continues identical future random bursts");
        }

        float globalPeak = 0f;
        foreach ((uint seed, float bearing) in new[] { (17u, 0f), (92u, 0.9f), (501u, -1.6f), (12345u, MathF.PI) })
        {
            Array.Clear(Main.player);
            Main.player[0] = new Player { Center = new(5000f, 6000f) };
            Vector2 start = Main.player[0].Center - FangRig.Direction(bearing + MathHelper.PiOver2) * 2800f;
            var boss = Spawn(start);
            var encounter = Field<FangEncounter>(boss, "encounter");
            encounter.Reset(seed);
            var gait = Field<FangGait>(boss, "gait");
            var articulation = Field<FangBodyArticulation>(boss, "articulation");
            int sprintFrames = 0, pauses = 0, pauseFrames = 0, brakes = 0, exitTick = -1;
            float distanceSum = 0f, peak = 0f, maximumLateral = 0f, landingJump = 0f;
            bool entered = false;
            var stageFrames = new int[3];
            var previousStage = FangHuntStage.Pause;
            Vector2[] contacts = new Vector2[FangRig.LegCount];
            Vector2[] previousTips = new Vector2[FangRig.LegCount];
            bool[] planted = new bool[FangRig.LegCount];
            float[] headings = new float[FangRig.LegCount];
            for (int tick = 0; tick < 1500; tick++)
            {
                for (int leg = 0; leg < FangRig.LegCount; leg++)
                {
                    planted[leg] = gait.Initialized && !gait.IsStepping(leg);
                    contacts[leg] = gait.Foot(leg);
                    headings[leg] = gait.TipAngle(leg);
                    if (gait.Initialized) previousTips[leg] = FangRig.Solve(Body(boss), leg, contacts[leg], headings[leg]).Foot;
                }
                float oldSpeed = boss.NPC.velocity.Length();
                Tick(boss, NetmodeID.Server);
                if (encounter.Phase != FangEncounterPhase.Hunt)
                {
                    if (entered)
                    {
                        Check(encounter.Phase is FangEncounterPhase.Approach or FangEncounterPhase.Windup, "hunting hands back to pursuit or its ready attack");
                        Check(oldSpeed < 0.15f && boss.NPC.velocity.Length() <= 0.31f,
                            "hunt hands back from rest before the approach motor accelerates again");
                        exitTick = tick;
                        break;
                    }
                    continue;
                }
                entered = true;
                stageFrames[(int)encounter.Hunt.Stage]++;
                float speed = boss.NPC.velocity.Length();
                Check(speed <= FangHunt.Speed + 0.001f && speed <= oldSpeed + FangHunt.Acceleration + 0.01f,
                    "hunting accelerates within its speed and acceleration limits");
                Check(MathF.Abs(Field<float>(boss, "angularVelocity")) <= FangHunt.TurnRate + 0.0001f, "hunting yaw remains bounded");
                if (speed > 0.01f)
                    Check(MathF.Abs(PhysicsMotion2D.WrapAngle(FangRig.Angle(boss.NPC.velocity) - MathHelper.PiOver2 - boss.NPC.rotation)) < 0.0001f,
                        "hunting legs, thorax and translation share one forward frame");
                int supports = 0;
                for (int leg = 0; leg < FangRig.LegCount; leg++)
                {
                    if (gait.IsStepping(leg)) continue;
                    supports++;
                    Check(FangRig.CanReach(Body(boss), leg, gait.Foot(leg), gait.TipAngle(leg)), "hunting retains reachable planted contacts");
                    if (planted[leg])
                        Check(contacts[leg] == gait.Foot(leg) && headings[leg] == gait.TipAngle(leg), "hunting never slides a planted toe");
                    else landingJump = Math.Max(landingJump, Vector2.Distance(previousTips[leg], gait.Foot(leg)));
                }
                Check(supports >= 4, "fast hunting retains four supports");
                Check(MathF.Abs(articulation.AbdomenAngle) <= FangBodyArticulation.AbdomenLimit, "hunt braking keeps the inertial abdomen attached");
                if (encounter.Hunt.Stage == FangHuntStage.Sprint)
                {
                    sprintFrames++;
                    distanceSum += speed;
                    peak = Math.Max(peak, speed);
                    Vector2 desired = encounter.DesiredVelocity(Body(boss), Main.player[0].Center);
                    Check(Vector2.Dot(Vector2.Normalize(desired), Vector2.Normalize(Main.player[0].Center - boss.NPC.Center)) > 0.65f,
                        "random hunting headings retain an inward bias");
                }
                else if (encounter.Hunt.Stage == FangHuntStage.Pause)
                {
                    if (previousStage != FangHuntStage.Pause) pauses++;
                    pauseFrames++;
                    Check(speed < 0.15f && gait.Settled && !encounter.CanDamage, "hunt pause is genuinely stopped with settled feet");
                }
                else if (previousStage != FangHuntStage.Brake) brakes++;
                previousStage = encounter.Hunt.Stage;
                Vector2 drift = boss.NPC.Center - start;
                maximumLateral = Math.Max(maximumLateral, MathF.Abs(FangRig.Cross(drift, FangRig.Direction(bearing + MathHelper.PiOver2))));
                if (seed == 17 && tick % 4 == 0)
                    sample("hunt-" + tick, Body(boss), gait, articulation, encounter, Main.player[0].Center);
            }
            Console.WriteLine($"HUNT seed {seed}: exit {exitTick}, peak {peak:F1}px/tick, sprint mean {distanceSum / Math.Max(1, sprintFrames):F1}, pauses {pauses}/{pauseFrames} ticks, deviation {maximumLateral:F0}px, stages {string.Join('/', stageFrames)}, remaining {Vector2.Distance(boss.NPC.Center, Main.player[0].Center):F0}px");
            Check(entered && exitTick >= 0, "hunting reaches observation range from every tested initial bearing");
            Check(peak > FangEncounter.ChaseSpeed * 2f && (seed != 17 || distanceSum / sprintFrames > FangEncounter.ChaseSpeed * 1.6f),
                "hunting is visibly faster than ordinary pursuit");
            if (seed == 17)
                Check((2800f - Vector2.Distance(boss.NPC.Center, Main.player[0].Center)) / (exitTick - FangEncounter.ArrivalTicks) > FangEncounter.ChaseSpeed,
                    "forward hunting closes faster than chase speed even including all brakes and pauses");
            Check(pauses >= 2 && brakes >= 2 && pauseFrames >= pauses * 8, "hunting repeats accelerating bursts and deliberate short stops");
            Check(maximumLateral > 20f, "hunting retains restrained lateral variation within the gaze cone");
            Check(landingJump < 28f, $"fast hunting descends before touchdown without a visible snap ({landingJump:F1}px)");
            Check(Vector2.Distance(boss.NPC.Center, Main.player[0].Center) <= FangEncounter.HeadReach(FangRig.WorldScale) + FangEncounter.PounceGap,
                "hunting hands off inside the legal attack range without teleporting");
            globalPeak = Math.Max(globalPeak, peak);
        }

        // Snapshots cross every burst/brake/pause boundary; clients never select a random route locally.
        Array.Clear(Main.player);
        Main.player[0] = new Player { Center = new(10000f, 11000f) };
        var server = Spawn(new(10000f, 7000f));
        var client = Spawn(new(100f, 100f));
        Field<FangEncounter>(server, "encounter").Reset(713u);
        Snapshot(server, client);
        var stages = new HashSet<FangHuntStage>();
        float prediction = 0f;
        for (int tick = 0; tick < 1000; tick++)
        {
            if (tick == 450) Main.player[0].Center += new Vector2(1500f, 1000f);
            Tick(server, NetmodeID.Server);
            Tick(client, NetmodeID.MultiplayerClient);
            prediction = Math.Max(prediction, Vector2.Distance(server.NPC.Center, client.NPC.Center));
            var encounter = Field<FangEncounter>(server, "encounter");
            if (encounter.Phase == FangEncounterPhase.Hunt) stages.Add(encounter.Hunt.Stage);
            if (server.NPC.netUpdate || tick % 12 == 0)
            {
                Snapshot(server, client);
                using var a = new MemoryStream(); using var b = new MemoryStream();
                using (var writer = new BinaryWriter(a)) Field<FangEncounter>(server, "encounter").Write(writer);
                using (var writer = new BinaryWriter(b)) Field<FangEncounter>(client, "encounter").Write(writer);
                Check(a.ToArray().SequenceEqual(b.ToArray()), "hunt stage, route, timer and random generator survive late-join snapshots");
            }
        }
        Check(stages.Count == 3 && prediction < 30f, $"all hunt stages predict between snapshots ({prediction:F1}px)");
        Main.player[0].dead = true;
        Tick(server, NetmodeID.Server);
        Check(!Field<FangEncounter>(server, "encounter").CanDamage
            && server.NPC.timeLeft <= 120, "target loss disables contact and allows despawn");
        Console.WriteLine($"PASS long-range hunting: inward random routes, acceleration/braking/holds, native-size fixed contacts, peak {globalPeak:F1}px/tick, prediction {prediction:F1}px");
    }
}


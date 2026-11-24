using System.Reflection;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

internal static partial class RuntimeChecks
{
    private static FleshSacrificedFang LegWindup(FangAttackKind kind)
    {
        Array.Clear(Main.player); Array.Clear(Main.npc); Collision.Blocked = false;
        Main.player[0] = new Player { Center = new(6000f, 6500f), whoAmI = 0 };
        var boss = Spawn(new(6000f));
        for (int t = 0; t < FangEncounter.ArrivalTicks; t++) Tick(boss, NetmodeID.Server);
        Main.player[0].Center = boss.NPC.Center + new Vector2(kind == FangAttackKind.SideKick ? 250f : 0f, kind == FangAttackKind.Grab ? 255f : kind == FangAttackKind.SideKick ? 20f : -270f);
        Main.player[0].itemAnimation = kind != FangAttackKind.Grab ? 30 : 0;
        var encounter = Field<FangEncounter>(boss, "encounter");
        for (int t = 0; t < 240 && encounter.Phase != FangEncounterPhase.Windup; t++) Tick(boss, NetmodeID.Server);
        Check(encounter.Phase == FangEncounterPhase.Windup && encounter.Attack.Kind == kind, $"natural {kind} trigger reaches a planted tell");
        return boss;
    }

    private static void RunTacticalSkills()
    {
        foreach (FangAttackKind kind in new[] { FangAttackKind.Grab, FangAttackKind.Kick, FangAttackKind.SideKick })
        {
            var boss = LegWindup(kind); var encounter = Field<FangEncounter>(boss, "encounter");
            var player = Main.player[0]; var capture = player.GetModPlayer<FangCapturePlayer>();
            bool held = false, connected = false, released = false; int holds = 0, hits = 0;
            Vector2[] previousFeet = new Vector2[8], previousKnees = new Vector2[8]; bool havePose = false;
            float footStep = 0f, kneeStep = 0f, heldTilt = 0f;
            for (int t = 0; t < 160 && (encounter.Committed || t == 0); t++)
            {
                capture.SetControls(); capture.PreUpdateMovement();
                Tick(boss, NetmodeID.Server); capture.PostUpdate();
                if (capture.Held) { held = true; holds++; heldTilt = Math.Max(heldTilt, MathF.Abs(player.fullRotation)); Check(Vector2.Distance(player.Center, encounter.Attack.GripPoint(Body(boss), encounter.Timer)) < 0.1f, "held victim follows actual front-leg grip"); }
                else if (held) released = true;
                if (encounter.Committed)
                    for (int i = 0; i < 8; i++)
                    {
                        FangLegPose pose = encounter.Attack.Leg(Body(boss), i, encounter.Phase, encounter.Timer);
                        for (int b = 0; b < 3; b++) Check(MathF.Abs(Vector2.Distance(pose.Joint(b), pose.Joint(b + 1)) - FangSkin.Segment(b).Length) < 0.05f, "leg skills retain bone lengths");
                        if (havePose) { footStep = Math.Max(footStep, Vector2.Distance(pose.Foot, previousFeet[i])); kneeStep = Math.Max(kneeStep, Vector2.Distance(pose.Knee, previousKnees[i])); }
                        previousFeet[i] = pose.Foot; previousKnees[i] = pose.Knee;
                        bool supporting = !encounter.Attack.IsStrikingLeg(i);
                        if (supporting && encounter.Phase is FangEncounterPhase.Windup or FangEncounterPhase.GrabClose or FangEncounterPhase.GrabHold or FangEncounterPhase.KickStrike or FangEncounterPhase.Replant)
                            Check(FangRig.CanReach(Body(boss), i, pose.Foot, FangRig.Angle(pose.Foot - pose.Ankle)), "six nonattacking legs retain reachable supports");
                    }
                havePose = true;
                int slot = 0;
                if (boss.CanHitPlayer(player, ref slot))
                {
                    hits++; connected = true; ApplyHit(boss, player, new Player.HurtInfo { Damage = 60, Knockback = 4.5f });
                    Check(!boss.CanHitPlayer(player, ref slot), "leg skill and its follow-up share a single hit receipt");
                }
            }
            Console.WriteLine($"LEG {kind}: held {holds}t, hit {hits}, max foot delta {footStep:F1}px, knee {kneeStep:F1}px");
            Check(connected && hits == 1, "leg attack connects exactly once through actual NPC contact hooks");
            if (kind == FangAttackKind.Grab)
            {
                Check(held && released && !capture.Held && holds >= 45 && holds <= FangAttack.GrabHoldTicks + 2, "capture transitions into a bounded released dash");
                Check(heldTilt > 0.1f && player.fullRotation == 0f, "held-player sway is visible and fully restored after release");
            }
            else Check(!held && player.velocity.Y < -5f, "rear kick launches without capturing the victim");
            Check(footStep < 90f && kneeStep < 70f, "leg skill keyframes stay continuous");
        }
        RunCaptureFeel(); RunGroundedGrab(); RunGrabEscapes(); RunCapturePackets(); RunLegSnapshots(); RunTacticalChoice(); RunThreatRoutes(); RunPreciseStrikes(); RunUncommittedTargetLoss(); RunLegDrawing();
        foreach (float x in new[] { -100f, -90f, 0f, 90f, 100f })
        foreach (float y in new[] { -200f, -270f, -295f, -325f })
        foreach (float angle in new[] { 0f, 0.8f, -1.6f })
        {
            FangBodyPose root = new(Vector2.Zero, angle, 1f); var gait = new FangGait(); gait.Reset(root);
            Vector2 target = root.Transform(new(x, y));
            var strike = new FangAttack(); strike.Begin(root, gait, FangAttackKind.Kick, target);
            bool hit = false;
            for (int t = 0; t <= FangAttack.KickTicks; t++) hit |= strike.KickIntersects(root, t, new((int)target.X - 10, (int)target.Y - 20, 20, 40));
            Check(hit, $"rear-leg sweep reaches its admitted left/center/right target ({x},{y}, yaw {angle})");
        }
        foreach (float x in new[] { -45f, -25f, 0f, 25f, 45f })
        foreach (float y in new[] { 230f, 255f, 280f })
        {
            FangBodyPose root = new(Vector2.Zero, 0f, 1f); var gait = new FangGait(); gait.Reset(root);
            var strike = new FangAttack(); strike.Begin(root, gait, FangAttackKind.Grab, new(x, y));
            Check(strike.CanCapture(root, new((int)x - 10, (int)y - 20, 20, 40)), "front pincer can reach both sides of its close grip sector");
        }
        Console.WriteLine("PASS front pincer sector and rear kick left/center/right sweeps at three body bearings");
    }

    private static void RunGroundedGrab()
    {
        var boss = LegWindup(FangAttackKind.Grab); var encounter = Field<FangEncounter>(boss, "encounter");
        var player = Main.player[0]; var capture = player.GetModPlayer<FangCapturePlayer>();
        float floor = player.Center.Y + player.height * 0.5f;
        Collision.Solid = (point, width, height) => point.Y + height > floor + 0.1f;
        bool held = false, hit = false;
        for (int t = 0; t < 150 && encounter.Phase != FangEncounterPhase.Recovery; t++)
        {
            capture.PreUpdateMovement(); Tick(boss, NetmodeID.Server); capture.PostUpdate();
            held |= capture.Held;
            Check(player.Center.Y + player.height * 0.5f <= floor + 0.1f, "grab never drags a grounded victim through the floor");
            Check(encounter.Phase != FangEncounterPhase.Replant, "a valid grounded grab follows through instead of aborting on its own push");
            if (encounter.Phase == FangEncounterPhase.Launch) Check(!capture.Held, "grip releases before the spider's forward push");
            int slot = 0; if (boss.CanHitPlayer(player, ref slot)) hit = true;
        }
        Collision.Solid = null;
        Check(held && hit && !capture.Held, "grounded grab captures, releases, and connects its real dash");
        Console.WriteLine("PASS grounded grab releases before pushing and completes its damaging follow-up");
    }

    private static void RunGrabEscapes()
    {
        foreach (string reason in new[] { "miss", "tile", "teleport", "death", "source", "immune" })
        {
            var boss = LegWindup(FangAttackKind.Grab); var encounter = Field<FangEncounter>(boss, "encounter"); var player = Main.player[0];
            var capture = player.GetModPlayer<FangCapturePlayer>(); bool escaped = false;
            if (reason == "miss") player.Center += new Vector2(400f, 0f);
            if (reason == "tile") Collision.Blocked = true;
            if (reason == "immune") player.immune = true;
            for (int t = 0; t < 90; t++)
            {
                Tick(boss, NetmodeID.Server); capture.PreUpdateMovement(); capture.PostUpdate();
                if (capture.Held && !escaped)
                {
                    if (reason == "teleport") player.Center += new Vector2(800f, 0f);
                    if (reason == "death") player.dead = true;
                    if (reason == "source") boss.NPC.active = false;
                    escaped = true;
                }
                if (!boss.NPC.active) { capture.PreUpdateMovement(); break; }
            }
            Check(!capture.Held, $"capture clears on {reason}");
            if (reason is "miss" or "tile" or "immune") Check(encounter.CapturedPlayer < 0, "invalid capture never latches a victim");
            Collision.Blocked = false;
        }
        var duplicate = new Player().GetModPlayer<FangCapturePlayer>();
        duplicate.Start(7, 10, 20, Vector2.Zero, 10); duplicate.Release(7, 10, 20); duplicate.Start(7, 10, 20, Vector2.Zero, 10);
        Check(!duplicate.Held, "late duplicate capture packets cannot relatch a released attack");
        duplicate.Start(7, 10, 21, Vector2.Zero, 10); duplicate.Release(7, 10, 20);
        Check(duplicate.Held, "stale release cannot clear a newer capture");
        Console.WriteLine("PASS capture miss, solid tiles, teleport, death, source loss, immunity and duplicate/stale messages");
    }

    private static void RunCapturePackets()
    {
        var boss = LegWindup(FangAttackKind.Grab); var encounter = Field<FangEncounter>(boss, "encounter");
        var events = new List<string>(); byte[] wire = null;
        NetMessage.Sent = (id, npc) => { if (id == MessageID.SyncNPC && npc == boss.NPC.whoAmI) events.Add("source"); };
        Terraria.ModLoader.ModPacket.Sent = data => { events.Add("lease"); wire = data; };
        for (int t = 0; t < 50 && wire == null; t++) Tick(boss, NetmodeID.Server);
        NetMessage.Sent = null; Terraria.ModLoader.ModPacket.Sent = null;
        Check(wire != null && events.SequenceEqual(new[] { "source", "lease" }), "source capture snapshot precedes its lease packet");
        void Receive(byte[] data, int mode)
        {
            Main.netMode = mode;
            using var stream = new MemoryStream(data); using var reader = new BinaryReader(stream);
            reader.ReadByte(); FangCapturePlayer.Receive(reader);
            Check(stream.Position == stream.Length, "capture receiver consumes its full packet");
        }
        Main.player[0] = new Player { whoAmI = 0, Center = encounter.Attack.GripPoint(Body(boss)) };
        var state = Main.player[0].GetModPlayer<FangCapturePlayer>();
        Receive(wire, NetmodeID.Server); Check(!state.Held, "server ignores client-authored capture packets");
        Receive(wire, NetmodeID.MultiplayerClient); Check(state.Held, "matching source packet captures the actual victim client");
        state.PreUpdateMovement(); state.PostUpdate(); Check(state.Held, "valid source snapshot sustains its bounded lease");
        for (int t = 0; t < FangAttack.GrabHoldTicks + 8; t++) { Receive(wire, NetmodeID.MultiplayerClient); state.PreUpdateMovement(); state.PostUpdate(); }
        Check(!state.Held, "duplicate network starts cannot renew an expired lease");
        byte[] stale = (byte[])wire.Clone(); stale[4] ^= 0x40;
        Main.player[0] = new Player { whoAmI = 0 };
        Receive(stale, NetmodeID.MultiplayerClient);
        Check(!Main.player[0].GetModPlayer<FangCapturePlayer>().Held, "stale encounter packets cannot bind a recycled NPC slot");
        Collision.Solid = (point, width, height) => point.X < 51f && point.X + width > 49f;
        Check(!FangCapturePlayer.ClearPath(new(0f), new(100f, 0f), 20, 40), "a thin obstacle between clear endpoints prevents capture dragging");
        Collision.Solid = null;
        Console.WriteLine("PASS capture packet authority, ordering, expiry, duplicates, stale sessions and swept tile clearance");
    }

    private static void RunLegSnapshots()
    {
        foreach (FangAttackKind kind in new[] { FangAttackKind.Grab, FangAttackKind.Kick, FangAttackKind.SideKick })
        {
            var client = Spawn(new(9000f)); var server = LegWindup(kind); Snapshot(server, client);
            var se = Field<FangEncounter>(server, "encounter"); var ce = Field<FangEncounter>(client, "encounter");
            var phases = new HashSet<FangEncounterPhase>(); float error = 0f;
            for (int t = 0; t < 160 && se.Phase != FangEncounterPhase.Recovery; t++)
            {
                Tick(server, NetmodeID.Server);
                if (server.NPC.netUpdate || t % 6 == 0) Snapshot(server, client); else Tick(client, NetmodeID.MultiplayerClient);
                phases.Add(ce.Phase); Check(se.Phase == ce.Phase && se.Timer == ce.Timer, "leg phase prediction agrees across real NPC snapshots");
                error = Math.Max(error, Vector2.Distance(server.NPC.Center, client.NPC.Center));
                if (se.Committed) for (int i = 0; i < 8; i++)
                    Check(Vector2.Distance(se.Attack.Leg(Body(server), i, se.Phase, se.Timer).Foot,
                        ce.Attack.Leg(Body(client), i, ce.Phase, ce.Timer).Foot) < 1f, "leg snapshots preserve connected strike contacts");
            }
            Check(error < 1f && phases.Contains(kind == FangAttackKind.Grab ? FangEncounterPhase.GrabHold : FangEncounterPhase.KickStrike), "new skills continue through their active network phases");
            Console.WriteLine($"PASS {kind} NPC snapshot continuation: maximum difference {error:F1}px");
        }
    }

    private static void RunUncommittedTargetLoss()
    {
        foreach (FangEncounterPhase phase in new[] { FangEncounterPhase.Prepare, FangEncounterPhase.Hunt })
        {
            var boss = Observed(FangAttackKind.Pounce); var encounter = Field<FangEncounter>(boss, "encounter");
            if (phase == FangEncounterPhase.Hunt) Main.player[0].Center += new Vector2(0f, 2000f);
            for (int t = 0; t < 300 && encounter.Phase != phase; t++) Tick(boss, NetmodeID.Server);
            Check(encounter.Phase == phase && encounter.AttackId == 0, "target-loss test reaches an uncommitted first attack");
            Vector2 before = boss.NPC.Center; Main.player[0].dead = true; Tick(boss, NetmodeID.Server);
            Check(!encounter.Committed && Vector2.Distance(before, boss.NPC.Center) < 20f, "target loss before an attack cannot activate an uninitialized root trajectory");
            Snapshot(boss, boss);
        }
        Console.WriteLine("PASS pre-attack target loss brakes safely and remains serializable");
    }

    private static void RunLegDrawing()
    {
        foreach (FangAttackKind kind in new[] { FangAttackKind.Grab, FangAttackKind.Kick, FangAttackKind.SideKick })
        {
            var boss = LegWindup(kind); var encounter = Field<FangEncounter>(boss, "encounter");
            Main.netMode = NetmodeID.SinglePlayer; boss.Load();
            var capture = Main.player[0].GetModPlayer<FangCapturePlayer>();
            for (int t = 0; t < 145; t++)
            {
                capture.PreUpdateMovement(); Tick(boss, NetmodeID.SinglePlayer); capture.PostUpdate();
                if (t % 2 == 0) CaptureDrawing(boss, kind.ToString(), t);
            }
            boss.Unload();
        }
    }

    private static void RunTacticalChoice()
    {
        var tactics = new FangTactics(); tactics.Reset(); FangBodyPose root = new(Vector2.Zero, 0f, 1f);
        Vector2 target = new(0f, 600f);
        for (int i = 0; i < 20; i++) tactics.Update(root, target, Vector2.Zero, false, true);
        Check(tactics.Choose(root, target) == FangAttackKind.Pounce, "stable medium target creates a pounce opportunity");
        tactics.Used(FangAttackKind.Pounce);
        for (int t = 0; t < FangTactics.PounceCooldown - 1; t++)
        {
            tactics.Update(root, target, Vector2.Zero, false, true);
            Check(tactics.Choose(root, target) != FangAttackKind.Pounce, "pounce cooldown prevents mechanical repetition");
        }
        tactics.Update(root, target, Vector2.Zero, false, true);
        Check(tactics.Choose(root, target) == FangAttackKind.Pounce, "an opportunity returns after its real cooldown");
        tactics.Reset();
        for (int t = 0; t < 40; t++) tactics.Update(root, target, new(t % 2 == 0 ? 8f : -8f, 0f), false, true);
        Check(!tactics.Choose(root, target).HasValue, "unstable reversing target delays a low-confidence heavy strike");
        tactics.Reset(); Vector2 rear = new(0f, -270f);
        for (int t = 0; t < 40; t++) tactics.Update(root, rear, Vector2.Zero, false, true);
        Check(tactics.Choose(root, rear) != FangAttackKind.Kick, "passing behind without attacking does not instantly trigger a kick");
        for (int t = 0; t < 5; t++) tactics.Update(root, rear, Vector2.Zero, true, true);
        Check(tactics.Choose(root, rear) == FangAttackKind.Kick, "close rear aggression enables the defensive kick");
    }

    private static void RunThreatRoutes()
    {
        foreach (int attackSide in new[] { -1, 1 })
        {
            var tactics = new FangTactics(); tactics.Reset(); FangBodyPose body = new(Vector2.Zero, 0f, 1f);
            tactics.AddThreat(new(new(attackSide * 95f, 450f), new(0f, -16f), new(50f), 3f));
            tactics.Update(body, new Vector2(0f, 600f), Vector2.Zero, false, true);
            Check(tactics.Side == -attackSide, "route choice favors the side outside the incoming fire corridor");

            Array.Clear(Main.player); var boss = Spawn(new(5000f));
            Main.player[0] = new Player { Center = boss.NPC.Center + new Vector2(0f, 600f) };
            var projectile = Main.projectile[0]; projectile.active = projectile.friendly = true; projectile.damage = 120;
            projectile.Center = boss.NPC.Center + new Vector2(attackSide * 95f, 450f); projectile.velocity = new(0f, -16f);
            typeof(FleshSacrificedFang).GetMethod("ReadThreats", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(boss, null);
            var actual = Field<FangEncounter>(boss, "encounter").Tactics;
            actual.Update(Body(boss), Main.player[0].Center, Vector2.Zero, false, true);
            Check(actual.Side == -attackSide, "actual friendly projectile scanning feeds the route decision");
            projectile.active = false;
        }
        FangBodyPose root = new(new(5000f), 0f, 1f); var gait = new FangGait(); gait.Reset(root);
        Vector2 velocity = Vector2.Zero; float turn = 0f, distance = 0f;
        for (int t = 0; t < 360; t++)
        {
            Vector2 desired = new(t < 180 ? 3.5f : -3.5f, 0f);
            var plan = FangLocomotion.Plan(root, velocity, turn, desired, 0f, 0.3f, 0.018f, 0.0012f, false, true);
            gait.Update(root, plan.Velocity(root.Rotation), plan.Turn, plan.Intent, 1f, 8f);
            float fraction = gait.LimitPlanMotion(root, plan); velocity = plan.Velocity(root.Rotation, fraction); turn = plan.Turn * fraction;
            root = new(root.Center + velocity, root.Rotation + turn, 1f); distance += velocity.Length();
            int supports = 0;
            for (int i = 0; i < 8; i++) if (!gait.IsStepping(i)) { supports++; Check(FangRig.CanReach(root, i, gait.Foot(i), gait.TipAngle(i)), "crab gait preserves planted contact reach"); }
            Check(supports >= 4 && MathF.Abs(root.Rotation) < 0.001f, "crab gait translates while maintaining its body facing");
        }
        Check(distance > 500f, "sideways movement has useful actual travel instead of support stalls");
        RunPivotSupports();
        Console.WriteLine($"PASS incoming-fire route choice and connected crab gait: {distance:F0}px traveled in 6s");
    }

    private static void RunPivotSupports()
    {
        foreach (int side in new[] { -1, 1 })
        {
            FangBodyPose root = new(Vector2.Zero, 0f, 1f);
            var gait = new FangGait();
            gait.Reset(root);
            Vector2 velocity = Vector2.Zero;
            float heading = side * MathHelper.PiOver2, turn = 0f;
            Vector2 desired = FangRig.Direction(heading + MathHelper.PiOver2) * 3.5f;
            bool firstStep = true;
            for (int t = 0; t < 270 && MathF.Abs(heading - root.Rotation) >= .04f; t++)
            {
                var plan = FangLocomotion.Plan(root, velocity, turn, desired, heading, .22f,
                    FangEncounter.ApproachTurnRate, .00085f, allowStrafe: true, weightPivot: true);
                gait.Update(root, plan.Velocity(root.Rotation), plan.Turn, plan.Intent, 1f, 5.5f, leadTurn: true);
                float fraction = gait.LimitPlanMotion(root, plan);
                velocity = plan.Velocity(root.Rotation, fraction);
                turn = plan.Turn * fraction;
                root = new(root.Center + velocity, root.Rotation + turn, root.Scale);
                int supports = 0;
                for (int i = 0; i < FangRig.LegCount; i++)
                {
                    if (!gait.IsStepping(i))
                    {
                        supports++;
                        Check(FangRig.CanReach(root, i, gait.Foot(i), gait.TipAngle(i)), "pivot supports stay reachable");
                    }
                    else if (firstStep)
                    {
                        Check(FangRig.Leg(i).Right == (side < 0), "pivot leads on the turning side");
                        firstStep = false;
                    }
                }
                Check(supports >= FangRig.MinimumSupport, "pivot preserves four supports");
                if (t == 14) Check(root.Center.Length() < 15f, "initial quarter-turn restrains lateral travel");
            }
            Check(!firstStep && MathF.Abs(heading - root.Rotation) < .04f, $"quarter-turn reaches {heading:F2} radians ({root.Rotation:F2} actual, {root.Center.Length():F0}px travel)");
        }
    }

    private static void RunPreciseStrikes()
    {
        foreach (Vector2 motion in new[] { Vector2.Zero, new Vector2(3f, 0f), new Vector2(-3f, 0f), new Vector2(0f, 4f) })
        {
            Array.Clear(Main.player); var boss = Spawn(new(7000f));
            var player = Main.player[0] = new Player { Center = boss.NPC.Center + new Vector2(0f, 600f), velocity = motion };
            var encounter = Field<FangEncounter>(boss, "encounter"); bool hit = false, started = false;
            for (int t = 0; t < 900; t++)
            {
                player.Center += motion; Tick(boss, NetmodeID.Server);
                if (encounter.AttackId > 0 && !started)
                {
                    started = true;
                }
                int slot = 0;
                if (encounter.Committed && boss.CanHitPlayer(player, ref slot)) hit = true;
                if (started && encounter.Phase == FangEncounterPhase.Recovery) break;
            }
            Console.WriteLine($"PASS {encounter.Attack.Kind} intercept against target velocity {motion}: contact {hit}");
            Check(started && hit, "a committed heavy strike intersects a predictable moving target");
        }
        foreach (float horizontal in new[] { 0f, -2f, 2f })
        {
            var boss = Observed(FangAttackKind.Dash); var encounter = Field<FangEncounter>(boss, "encounter");
            var player = Main.player[0]; player.velocity = new(horizontal, 0f); bool hit = false, started = false;
            for (int t = 0; t < 900; t++)
            {
                player.Center += player.velocity; Tick(boss, NetmodeID.Server);
                if (encounter.AttackId > 0) started = true;
                int slot = 0; if (encounter.Committed && boss.CanHitPlayer(player, ref slot)) hit = true;
                if (started && encounter.Phase == FangEncounterPhase.Recovery) break;
            }
            Check(started && encounter.Attack.Kind == FangAttackKind.Dash && hit, "close dash predicts a stable transverse target");
            Console.WriteLine($"PASS Dash intercept against horizontal target velocity {horizontal:F0}: contact {hit}");
        }
        {
            var boss = Windup(FangAttackKind.Pounce); var encounter = Field<FangEncounter>(boss, "encounter");
            while (!encounter.LandingLocked) Tick(boss, NetmodeID.Server);
            Main.player[0].Center += new Vector2(400f, 0f); bool hit = false;
            for (int t = 0; t < 140 && encounter.Committed; t++)
            {
                Tick(boss, NetmodeID.Server); int slot = 0; hit |= boss.CanHitPlayer(Main.player[0], ref slot);
            }
            Check(!hit, "a decisive lateral dodge after the final telegraph escapes the committed pounce");
            Console.WriteLine("PASS a late lateral dodge escapes the fixed pounce strike");
        }
    }
}

using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

internal static partial class RuntimeChecks
{
    private static void RunNestAwakening()
    {
        RunNestPullLease();
        try
        {
            foreach (bool mirrored in new[] { false, true }) RunAwakeningPose(mirrored, false);
            RunAwakeningPose(false, true);
            RunAwakeningNewObstruction();
            RunAwakeningCancellation();
            RunAwakeningSnapshot();
            RunNestPacketAuthority();
            RunNestInput();
            RunKnotRendering();
        }
        finally { FangArenaSystem.HasArena = false; FangArenaSystem.Witness = true; Collision.Solid = null; Collision.Blocked = false; }
    }

    private static void RunNestPullLease()
    {
        FangNestPull pull = new();
        pull.Input(0, true, 100);
        for (ulong t = 100; t < 172; t++)
        {
            int before = pull.Ticks;
            for (int spam = 0; spam < 20; spam++) pull.Input(0, true, t);
            pull.Input(1, true, t); pull.Input(1, false, t);
            Check(pull.Ticks == before && pull.Owner == 0, "packet spam and another player cannot advance or cancel the owner");
            bool complete = pull.Advance(t, true);
            Check(complete == (t == 171), "hold requires 72 server updates");
            pull.Advance(t, true); Check(pull.Ticks == before + 1, "same server tick cannot be counted twice");
        }
        pull.Reset(); pull.Input(0, true, 200); pull.Advance(200, true); pull.Input(0, false, 200);
        Check(pull.Owner == -1 && pull.Ticks == 0, "release immediately cancels the hold");
        pull.Input(0, true, 201); pull.Advance(220, true);
        Check(pull.Owner == -1 && pull.Ticks == 0, "missing heartbeats expire the source lease");
        pull.Input(1, true, 221); pull.Advance(221, false);
        Check(pull.Owner == -1, "death, distance and blocked interaction cancel eligibility");
        Console.WriteLine("PASS nest pull lease: 72 authoritative ticks, cancellation, duplicate packets, competing players and heartbeat expiry");
    }

    private static FleshSacrificedFang StartNest(bool mirrored = false)
    {
        Array.Clear(Main.player);
        Main.netMode = NetmodeID.Server;
        FangArenaSystem.HasArena = true; FangArenaSystem.Witness = true; FangArenaSystem.Mirrored = mirrored;
        Collision.Blocked = false; Collision.Solid = null;
        var boss = Spawn(new(6000f)); boss.SetMode(FangMode.Nest);
        FangArenaSystem.KnotWorld = boss.NPC.Center + new Vector2(mirrored ? 576f : -576f, -480f);
        Main.player[0] = new Player { whoAmI = 0, Center = FangArenaSystem.KnotWorld + new Vector2(mirrored ? 25f : -25f, -8f) };
        return boss;
    }
    private static void PullToWake(FleshSacrificedFang boss)
    {
        uint session = boss.NestSession;
        for (int t = 0; t < FangNestPull.RequiredTicks; t++)
        {
            if (t % FangNestPull.HeartbeatTicks == 0) Check(boss.ReceiveNestInput(0, session, true), "valid knot heartbeat is accepted");
            Tick(boss, NetmodeID.Server);
            if (t < FangNestPull.RequiredTicks - 1) Check(boss.IsNestDormant, "partial pull must not begin awakening");
        }
        Check(boss.IsNestAwakening && !boss.NPC.boss && boss.Music == -1, "completed pull starts a silent harmless awakening");
    }

    private static void RunAwakeningPose(bool mirrored, bool blocked)
    {
        var boss = StartNest(mirrored); Vector2 origin = boss.NPC.Center;
        if (blocked) Collision.Solid = (p, w, h) => p.X + 320f > origin.X + 12f;
        PullToWake(boss);
        var gait = Field<FangGait>(boss, "gait"); var wake = Field<FangNestAwakening>(boss, "nestWake");
        var encounter = Field<FangEncounter>(boss, "encounter");
        Main.netMode = NetmodeID.SinglePlayer; boss.Load();
        float maxStep = 0f, maxReachError = 0f; int frames = 0, minSupport = 8, reachFrame = 0, reachLeg = -1;
        while (boss.IsNestAwakening && frames++ < FangNestAwakening.MaximumTicks + 2)
        {
            var before = Enumerable.Range(0, 8).Select(gait.Foot).ToArray();
            var progress = Enumerable.Range(0, 8).Select(wake.PairProgress).ToArray();
            Tick(boss, NetmodeID.Server);
            if (!boss.IsNestAwakening) break;
            Check(boss.NPC.dontTakeDamage && boss.NPC.damage == 0 && !boss.NPC.boss && boss.Music == -1, "all awakening frames remain harmless and suppress fight presentation");
            Check(encounter.Timer == 0 && encounter.AttackId == 0, "awakening never advances combat or fear controllers");
            int lifting = 0;
            for (int i = 0; i < 8; i++)
            {
                float step = Vector2.Distance(before[i], gait.Foot(i)); maxStep = Math.Max(maxStep, step);
                bool airborne = wake.Unfolding ? wake.PairProgress(i) is > 0f and < 1f : gait.IsStepping(i);
                if (airborne) lifting++;
                if (wake.Unfolding && progress[i] == wake.PairProgress(i))
                    Check(step < .05f, "unfolding support feet remain at their world contacts");
                FangLegPose solved = FangRig.Solve(Body(boss), i, gait.Foot(i), gait.TipAngle(i));
                Check(PhysicsMotion2D.IsFinite(solved.Foot) && PhysicsMotion2D.IsFinite(solved.Knee), "awakening IK stays finite");
                if (!airborne && Vector2.Distance(gait.Foot(i), solved.Foot) > maxReachError)
                { maxReachError = Vector2.Distance(gait.Foot(i), solved.Foot); reachFrame = frames; reachLeg = i; }
            }
            minSupport = Math.Min(minSupport, 8 - lifting);
            Check(lifting <= 4, "at least four legs support unfolding and relocation");
            Check(boss.NPC.velocity.Length() <= 2.1f, "awakening relocation remains a measured crawl");
            if (!blocked && frames % 3 == 0)
            {
                Main.netMode = NetmodeID.SinglePlayer;
                var batch = new Microsoft.Xna.Framework.Graphics.SpriteBatch(); boss.PreDraw(batch, Vector2.Zero, Color.White);
                Check(batch.Commands.Count == 27, "awakening draws the complete rig without attack warnings");
                CaptureDrawing(boss, mirrored ? "AwakeningMirror" : "Awakening", frames, batch);
            }
        }
        boss.Unload();
        Check(!boss.IsNestPassive && frames < FangNestAwakening.MaximumTicks, "awakening settles naturally before its watchdog");
        Check(gait.Settled, "combat handoff retains settled contacts");
        Console.WriteLine($"AWAKEN pose mirrored={mirrored}, blocked={blocked}: {frames}t, support {minSupport}, step {maxStep:F2}, reach {maxReachError:F2} at frame {reachFrame} leg {reachLeg}");
        Check(maxStep < 70f && maxReachError < 2f && minSupport >= 4, "awakening has bounded motion and reachable supports");
        Check(Vector2.Distance(boss.NPC.Center, origin) < 100f, "opening never teleports the spider to the bottom of the chamber");
        if (blocked) Check(MathF.Abs(boss.NPC.Center.X - origin.X) < .1f, "blocked side motion falls back to an in-place turn");
        Check(encounter.Phase == FangEncounterPhase.Arrival && encounter.Timer == 0 && boss.NestFightOpening, "handoff starts the existing arrival buffer and first-observation guard");
        var contacts = Enumerable.Range(0, 8).Select(gait.Foot).ToArray();
        for (int t = 0; t < FangEncounter.ArrivalTicks + FangEncounter.ObserveTicks; t++)
        {
            // Even a player entering the pincer during the title gets the first observation window.
            Main.player[0].Center = boss.NPC.Center + FangRig.Direction(boss.NPC.rotation + MathHelper.PiOver2) * 250f;
            Tick(boss, NetmodeID.Server);
            Check(encounter.AttackId == 0, "nest opening cannot immediately grab, kick, pounce or dash");
            int slot = 0; Check(!boss.CanHitPlayer(Main.player[0], ref slot), "nest opening guard also suppresses incidental hunt contact");
            if (t == 0) for (int i = 0; i < 8; i++) Check(Vector2.Distance(contacts[i], gait.Foot(i)) < .5f, "combat handoff preserves the exact final contacts");
        }
        Console.WriteLine($"PASS awakening mirrored={mirrored}, blocked={blocked}: {frames}t, minimum support {minSupport}, max foot step {maxStep:F1}px, support reach error {maxReachError:F2}px");
    }

    private static void RunAwakeningCancellation()
    {
        var boss = StartNest(); uint session = boss.NestSession;
        Check(!boss.ReceiveNestInput(0, session + 1, true), "stale NPC session cannot pull a replacement actor");
        Tick(boss, NetmodeID.MultiplayerClient);
        Check(!boss.ReceiveNestInput(0, session, true), "client cannot commit a hold locally");
        Main.netMode = NetmodeID.Server;
        for (int t = 0; t < 30; t++) { boss.ReceiveNestInput(0, session, true); Tick(boss, NetmodeID.Server); }
        boss.ReceiveNestInput(0, session, false); Tick(boss, NetmodeID.Server);
        Check(boss.NestPullProgress == 0f && boss.IsNestDormant, "partial pull cancellation restores rest");
        PullToWake(boss); Vector2 origin = boss.NPC.Center;
        for (int t = 0; t < 120; t++) Tick(boss, NetmodeID.Server);
        Main.player[0].dead = true; FangArenaSystem.Witness = false; Tick(boss, NetmodeID.Server);
        Check(boss.IsNestDormant && boss.NPC.Center == origin && !boss.NPC.boss && boss.NPC.dontTakeDamage, "abandoned awakening returns to its original harmless nest");
        Check(!boss.ReceiveNestInput(0, session, true), "aborted session cannot be resumed by an old packet");
        Console.WriteLine("PASS awakening cancellation: stale source, client rejection, released pull and abandoned-scene recovery");
    }

    private static void RunAwakeningNewObstruction()
    {
        var boss = StartNest(); PullToWake(boss);
        for (int t = 0; t < 120; t++) Tick(boss, NetmodeID.Server);
        float barrier = boss.NPC.Center.X + .1f;
        Collision.Solid = (point, width, height) => point.X + 320f > barrier;
        int frames = 120;
        while (boss.IsNestAwakening && frames++ < FangNestAwakening.MaximumTicks) Tick(boss, NetmodeID.Server);
        Check(!boss.IsNestPassive && frames < FangNestAwakening.MaximumTicks, "new construction stops translation without stalling the scene until its watchdog");
        Check(boss.NPC.Center.X <= barrier + .1f, "awakening cannot crawl through newly placed construction");
        Collision.Solid = null;
        Console.WriteLine("PASS new obstruction during awakening: stop translation, preserve turn and finish before watchdog");
    }

    private static void RunAwakeningSnapshot()
    {
        foreach (int tick in new[] { 12, 51, 110, 180 })
        {
            var boss = StartNest(); PullToWake(boss);
            for (int t = 0; t < tick; t++) Tick(boss, NetmodeID.Server);
            var client = Spawn(new(9000f)); Snapshot(boss, client);
            Check(client.IsNestAwakening && client.NPC.dontTakeDamage && client.NestWakeTick == boss.NestWakeTick, "late join restores the current awakening without replaying its start");
            var serverGait = Field<FangGait>(boss, "gait"); var clientGait = Field<FangGait>(client, "gait");
            for (int i = 0; i < 8; i++) Check(Vector2.Distance(serverGait.Foot(i), clientGait.Foot(i)) < .01f, "late join retains every planted and lifted contact");
            float maximum = 0f;
            for (int t = 0; t < 20; t++)
            {
                Tick(boss, NetmodeID.Server); Tick(client, NetmodeID.MultiplayerClient);
                maximum = Math.Max(maximum, Vector2.Distance(boss.NPC.Center, client.NPC.Center));
                Check(client.NPC.damage == 0 && !client.NPC.boss && client.NPC.dontTakeDamage, "predicted client stays harmless until authoritative handoff");
            }
            Check(maximum < 1.5f, "awakening snapshot continuation matches authoritative movement");
        }
        Console.WriteLine("PASS awakening late-join snapshots at pulse, unfolding and both relocation stages");
    }

    private static void RunNestPacketAuthority()
    {
        var boss = StartNest(); uint session = boss.NestSession;
        var pull = Field<FangNestPull>(boss, "nestPull");
        void Packet(int index, uint token, bool held, int sender)
        {
            using var stream = new MemoryStream();
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, true))
            { writer.Write((ushort)index); writer.Write(token); writer.Write(held); }
            stream.Position = 0; FleshSacrificedFang.ReceiveNestPull(new BinaryReader(stream), sender);
        }
        Packet(Main.maxNPCs, session, true, 0);
        Packet(boss.NPC.whoAmI, session, true, Main.maxPlayers);
        Packet(boss.NPC.whoAmI, session + 1, true, 0);
        Packet(boss.NPC.whoAmI, session, true, 1);
        Check(pull.Owner == -1, "invalid actor, sender, old token and absent player are rejected");
        Main.netMode = NetmodeID.MultiplayerClient; Packet(boss.NPC.whoAmI, session, true, 0);
        Check(pull.Owner == -1, "client receipt cannot start an authoritative hold");
        Main.netMode = NetmodeID.Server;
        for (int i = 0; i < 100; i++) Packet(boss.NPC.whoAmI, session, true, 0);
        Check(pull.Owner == 0 && pull.Ticks == 0, "valid repeated packets acquire only one lease without advancing time");
        Tick(boss, NetmodeID.Server); Check(pull.Ticks == 1, "one NPC update advances the lease exactly once");
        Packet(boss.NPC.whoAmI, session, false, 0); Tick(boss, NetmodeID.Server);
        Check(pull.Owner == -1 && boss.NestPullProgress == 0f, "release packet clears the synchronized progress");
        Console.WriteLine("PASS nest request authority: packet bounds, authenticated sender, actor session, client rejection and no packet-driven time");
    }
}

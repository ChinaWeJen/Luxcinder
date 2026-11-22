using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

internal static partial class RuntimeChecks
{
    private static void RunMotivation()
    {
        foreach (float gap in new[] { 160f, 700f, 950f })
        {
            Array.Clear(Main.player);
            Main.player[0] = new Player { Center = new(6000f, 7000f) };
            var boss = Spawn(Main.player[0].Center - new Vector2(0f, FangEncounter.HeadReach(1f) + gap));
            var encounter = Field<FangEncounter>(boss, "encounter"); encounter.Reset(123456789u);
            int firstAttack = -1, attacks = 0;
            uint lastAttack = 0;
            float travel = 0f;
            for (int t = 0; t < 1200; t++)
            {
                Tick(boss, NetmodeID.Server);
                CheckWalkingContacts(boss);
                travel += boss.NPC.velocity.Length();
                if (encounter.AttackId != lastAttack)
                {
                    lastAttack = encounter.AttackId; attacks++;
                    if (firstAttack < 0) firstAttack = t;
                }
                Check(float.IsFinite(boss.NPC.Center.X) && float.IsFinite(boss.NPC.rotation), "engagement stays finite");
            }
            Check(firstAttack >= 0, $"stationary player at gap {gap:F0}px is actively attacked instead of observed forever");
            Check(firstAttack <= FangEncounter.ArrivalTicks + 240, $"stationary player gets an attack within four seconds of arrival ({firstAttack}t)");
            Check(attacks >= 3, $"stationary player receives repeated attacks across twenty seconds ({attacks})");
            Check(travel > 500f, "boss creates and restores attack distance through actual movement");
            Console.WriteLine($"PASS active engagement: gap {gap:F0}px, first attack {firstAttack}t, {attacks} attacks / 20s, travel {travel:F0}px");
        }
        RunMovingEngagement();
        RunPersistentGaze();
        RunLandingLock();
    }

    private static void RunMovingEngagement()
    {
        foreach (float speed in new[] { 3f, 6f })
        {
            Array.Clear(Main.player);
            Main.player[0] = new Player { Center = new(5000f, 6000f), velocity = new(0f, speed) };
            var boss = Spawn(new(5000f, 5100f)); var encounter = Field<FangEncounter>(boss, "encounter");
            encounter.Reset(123456789u);
            int approaches = 0, hunts = 0; float travel = 0f, peak = 0f;
            for (int t = 0; t < 1800; t++)
            {
                Main.player[0].Center += Main.player[0].velocity;
                Tick(boss, NetmodeID.Server); travel += boss.NPC.velocity.Length(); peak = Math.Max(peak, boss.NPC.velocity.Length());
                CheckWalkingContacts(boss);
                if (encounter.Phase == FangEncounterPhase.Approach) approaches++;
                if (encounter.Phase == FangEncounterPhase.Hunt) hunts++;
            }
            Console.WriteLine($"ENGAGE fleeing {speed:F0}px/t: attacks {encounter.AttackId}, hunt {hunts}t, approach {approaches}t, peak {peak:F1}, travel {travel:F0}, remaining {Vector2.Distance(boss.NPC.Center, Main.player[0].Center):F0}px");
            Check(hunts > 30 && travel > 2000f, "retreat causes actual pursuing and hunting movement");
            Check(encounter.AttackId >= 2, "a continuously retreating target receives repeated attack attempts");
        }
    }

    private static void RunPersistentGaze()
    {
        Array.Clear(Main.player);
        Main.player[0] = new Player();
        var boss = Spawn(new(6000f)); boss.SetMode(FangMode.Crawl); boss.NPC.ai[0] = 100f;
        var articulation = Field<FangBodyArticulation>(boss, "articulation"); float maximumError = 0f;
        for (int t = 0; t < 360; t++)
        {
            Main.player[0].Center = boss.NPC.Center + FangRig.Direction(boss.NPC.rotation + MathHelper.PiOver2 + 0.35f) * 900f;
            Tick(boss, NetmodeID.Server);
            Vector2 hinge = articulation.Part(Body(boss), 2).Position;
            float desired = FangRig.Angle(Main.player[0].Center - hinge) - MathHelper.PiOver2;
            float error = MathF.Abs(PhysicsMotion2D.WrapAngle(desired - boss.NPC.rotation - articulation.HeadAngle));
            if (t > 50)
            {
                maximumError = Math.Max(maximumError, error);
                Check(error < 0.10f, "moving and turning retain world-space player gaze");
                Check(articulation.HeadAngle > 0.25f, "steps and speed changes do not force the head back to center");
            }
        }
        FangBodyArticulation held = new(); FangBodyPose root = new(Vector2.Zero, 0f, 1f);
        Vector2 point = new Vector2(0f, 81f) + FangRig.Direction(MathHelper.PiOver2 + 0.4f) * 1000f;
        for (int t = 0; t < 90; t++) held.Update(root, new(0f, 5f), point, 0f);
        for (int t = 0; t < 12; t++)
        {
            held.Update(root, Vector2.Zero, null, 0f);
            Check(MathF.Abs(held.HeadAngle - 0.4f) < 0.02f, "brief target loss holds gaze instead of visibly recentering");
        }
        Console.WriteLine($"PASS persistent moving gaze: maximum world-space error {MathHelper.ToDegrees(maximumError):F1} degrees; target-loss grace preserves aim");
        Array.Clear(Main.player); Main.player[0] = new Player();
        boss = Spawn(new(6000f)); articulation = Field<FangBodyArticulation>(boss, "articulation");
        var encounter = Field<FangEncounter>(boss, "encounter"); int eligible = 0, checkedFrames = 0; float combatError = 0f;
        for (int t = 0; t < 1500; t++)
        {
            float bearing = t * 0.003f;
            Main.player[0].Center = new Vector2(6000f, 6500f) + FangRig.Direction(bearing) * 500f;
            Main.player[0].velocity = new Vector2(-MathF.Sin(bearing), MathF.Cos(bearing)) * 1.5f;
            Tick(boss, NetmodeID.Server); CheckWalkingContacts(boss);
            Vector2 hinge = articulation.Part(Body(boss), 2).Position;
            float desired = PhysicsMotion2D.WrapAngle(FangRig.Angle(Main.player[0].Center - hinge) - MathHelper.PiOver2 - boss.NPC.rotation);
            if (!encounter.StrikePose && MathF.Abs(desired) < 0.40f && Vector2.Distance(hinge, Main.player[0].Center) > 64f) eligible++;
            else eligible = 0;
            if (eligible > 24)
            {
                float error = MathF.Abs(PhysicsMotion2D.WrapAngle(desired - articulation.HeadAngle));
                combatError = Math.Max(combatError, error); checkedFrames++;
                Check(error < 0.12f, $"combat gaze stays on the player across pursuit, planting and recovery (tick {t}, {encounter.Phase}/{encounter.Timer}, error {error:F3}, range {Vector2.Distance(hinge, Main.player[0].Center):F0})");
            }
        }
        Check(checkedFrames > 100, "combat gaze acceptance includes sustained tracking across normal phases");
        Check(encounter.AttackId >= 2, "a circling player still triggers repeated proactive attacks");
        Console.WriteLine($"PASS combat gaze across normal phase changes: {checkedFrames} frames, peak error {MathHelper.ToDegrees(combatError):F1} degrees");
    }

    private static void CheckWalkingContacts(FleshSacrificedFang boss)
    {
        var encounter = Field<FangEncounter>(boss, "encounter");
        if (encounter.Committed) return;
        var gait = Field<FangGait>(boss, "gait"); int count = 0;
        for (int i = 0; i < FangRig.LegCount; i++)
            if (!gait.IsStepping(i))
            {
                count++;
                Check(FangRig.CanReach(Body(boss), i, gait.Foot(i), gait.TipAngle(i)), "pursuit and backing keep planted contacts reachable");
            }
        Check(count >= 4, "pursuit and backing preserve at least four supports");
    }

    private static void RunLandingLock()
    {
        var boss = Windup(FangAttackKind.Pounce); var encounter = Field<FangEncounter>(boss, "encounter");
        float initial = encounter.Attack.Distance, locked = 0f; bool sawLock = false;
        while (encounter.Phase == FangEncounterPhase.Windup)
        {
            Main.player[0].velocity = new(0f, 3f); Main.player[0].Center += Main.player[0].velocity;
            Tick(boss, NetmodeID.Server);
            if (encounter.LandingLocked)
            {
                if (!sawLock) { locked = encounter.Attack.Distance; sawLock = true; }
                Check(encounter.Attack.Distance == locked, "final telegraph cannot move its landing marker");
            }
        }
        Check(sawLock && locked > initial + 20f, "pounce updates reachable range before its final fixed telegraph");
    }
}

using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

internal static partial class RuntimeChecks
{
    private static void RunCaptureFeel()
    {
        {
            var boss = LegWindup(FangAttackKind.Grab); var player = Main.player[0];
            var encounter = Field<FangEncounter>(boss, "encounter"); var capture = player.GetModPlayer<FangCapturePlayer>();
            for (int t = 0; t < 70 && !(capture.Held && encounter.Timer >= 20); t++)
            { Tick(boss, NetmodeID.Server); capture.PreUpdateMovement(); capture.PostUpdate(); }
            Check(capture.Held && MathF.Abs(player.fullRotation) > 0.05f, "capture reaches its visible held-player pose");
            player.controlLeft = player.controlRight = player.controlJump = player.controlHook = player.controlMount = true;
            capture.SetControls();
            Check(!player.controlLeft && !player.controlRight && !player.controlJump && !player.controlHook && !player.controlMount, "hold suppresses escape controls throughout the manipulation");
            boss.NPC.active = false; capture.PreUpdateMovement(); capture.PostUpdate();
            Check(!capture.Held && player.fullRotation == 0f && player.fullRotationOrigin == Vector2.Zero,
                "source loss during the squeeze restores both visual tilt and pivot");
        }
        foreach (int side in new[] { -1, 1 })
        {
            var boss = LegWindup(FangAttackKind.Grab); var player = Main.player[0];
            player.Center = boss.NPC.Center + new Vector2(side * 70f, 255f); player.velocity = new(-side * 4f, 0f);
            var capture = player.GetModPlayer<FangCapturePlayer>();
            for (int t = 0; t < 40 && !capture.Held; t++) { player.Center += player.velocity; Tick(boss, NetmodeID.Server); capture.PostUpdate(); }
            Check(capture.Held, "the tracked pincer catches a player crossing the front during its tell");
        }
        int frontHits = 0, rearHits = 0, sideHits = 0;
        foreach (float x in new[] { -140f, -75f, 0f, 75f, 140f })
        foreach (float y in new[] { 190f, 250f, 310f })
        {
            FangBodyPose root = new(Vector2.Zero, 0f, 1f); var gait = new FangGait(); gait.Reset(root);
            var strike = new FangAttack(); strike.Begin(root, gait, FangAttackKind.Grab, new(x, y));
            bool hit = false;
            for (int t = 1; t < FangAttack.GrabCloseTicks; t++) hit |= strike.CanCapture(root, new((int)x - 10, (int)y - 20, 20, 40), t);
            Check(hit, $"wide pincer sweeps a visible frontal target ({x},{y})"); frontHits++;
            strike.Latch(root, new(x, y), FangAttack.GrabCloseTicks - 1);
            Vector2 previous = new(x, y); float lifted = 0f, moved = 0f;
            for (int t = 0; t < FangAttack.GrabHoldTicks; t++)
            {
                Vector2 grip = strike.GripPoint(root, t); lifted = Math.Max(lifted, y - grip.Y); moved += Vector2.Distance(previous, grip);
                Check(Vector2.Distance(previous, grip) < 24f, "the held victim is reeled smoothly instead of teleported"); previous = grip;
                if (t >= FangAttack.GrabPullTicks) for (int i = 0; i < 2; i++)
                {
                    FangLegPose pose = strike.Leg(root, i, FangEncounterPhase.GrabHold, t);
                    Check(Vector2.Distance(pose.Foot, grip) < 45f, "both connected front claws surround the held victim");
                }
            }
            Check(lifted >= 27f && moved > 50f, "capture visibly lifts and manipulates the victim before its follow-up");
        }
        foreach (float x in new[] { -170f, 0f, 170f })
        foreach (float y in new[] { -180f, -270f, -330f })
        {
            if (x != 0f && y == -330f) continue;
            FangBodyPose root = new(Vector2.Zero, 0f, 1f); var gait = new FangGait(); gait.Reset(root);
            var strike = new FangAttack(); strike.Begin(root, gait, FangAttackKind.Kick, new(x, y));
            bool hit = false;
            for (int t = 0; t < FangAttack.KickTicks; t++) hit |= strike.KickIntersects(root, t, new((int)x - 10, (int)y - 20, 20, 40));
            Check(hit, $"expanded rear kick covers its near rear sector ({x},{y})"); rearHits++;
        }
        foreach (float x in new[] { -290f, -190f, 190f, 290f })
        foreach (float y in new[] { -135f, 75f })
        {
            FangBodyPose root = new(Vector2.Zero, 0f, 1f); var gait = new FangGait(); gait.Reset(root);
            var strike = new FangAttack(); strike.Begin(root, gait, FangAttackKind.SideKick, new(x, y));
            bool hit = false;
            for (int t = 0; t < FangAttack.KickTicks; t++) hit |= strike.KickIntersects(root, t, new((int)x - 10, (int)y - 20, 20, 40));
            Check(hit, $"a matching middle foot sweeps the circling player ({x},{y})"); sideHits++;
            for (int i = 0; i < 8; i++) if (strike.IsStrikingLeg(i)) Check((i & 1) == (x > 0 ? 1 : 0) && i >= 2 && i <= 5, "side reaction selects a nearby middle foot on the player's side");
            Check(strike.ImpactDirection.X * x > 0f, "side kick pushes outward from the spider");
        }
        foreach (int side in new[] { -1, 1 })
        {
            var tactics = new FangTactics(); tactics.Reset(); FangBodyPose root = new(Vector2.Zero, 0f, 1f);
            for (int t = 0; t < 5; t++) tactics.Update(root, new Vector2(side * 240f, 20f), new Vector2(0f, side * 4f), false, true);
            Check(tactics.Choose(root, new(side * 240f, 20f)) == FangAttackKind.SideKick, "close circling motion creates a middle-foot counter opportunity");
            tactics.Used(FangAttackKind.SideKick);
            for (int t = 0; t < 60; t++)
            {
                tactics.Update(root, new Vector2(0f, 250f), Vector2.Zero, true, true);
                Check(tactics.Choose(root, new(0f, 250f)) is not (FangAttackKind.Grab or FangAttackKind.Kick or FangAttackKind.SideKick), "shared leg interval prevents consecutive crowd-control chains");
            }
        }
        Console.WriteLine($"PASS broader front/rear sweeps ({frontHits}/{rearHits}), visible capture lift and squeeze, and {sideHits} middle-foot counters");
    }
}

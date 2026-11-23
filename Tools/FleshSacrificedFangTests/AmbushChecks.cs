using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

internal static partial class RuntimeChecks
{
    internal static readonly List<object> DrawSamples = new();
    private static void ApplyHit(FleshSacrificedFang boss, Player victim, Player.HurtInfo info)
    {
        info.DamageSource = new Terraria.DataStructures.PlayerDeathReason { SourceNPCIndex = boss.NPC.whoAmI };
        boss.OnHitPlayer(victim, info);
        // The real engine assigns vanilla velocity AFTER OnHitPlayer, then calls PostHurt.
        if (info.Knockback > 0f && !victim.noKnockback) victim.velocity = new(info.Knockback, info.Knockback * -7f / 9f);
        victim.GetModPlayer<FangImpactPlayer>().PostHurt(info);
    }
    private static FleshSacrificedFang Observed(FangAttackKind kind)
    {
        Array.Clear(Main.player);
        Main.player[0] = new Player { Center = new(5000f, 6000f), whoAmI = 0, immune = kind == FangAttackKind.Dash };
        var boss = Spawn(Main.player[0].Center - new Vector2(0f, FangEncounter.HeadReach(1f) + (kind == FangAttackKind.Pounce ? 560f : 160f)));
        var encounter = Field<FangEncounter>(boss, "encounter");
        encounter.Reset(kind == FangAttackKind.Pounce ? 123456789u : 97u);
        for (int t = 0; t < FangEncounter.ArrivalTicks; t++) Tick(boss, NetmodeID.Server);
        Check(encounter.Phase == FangEncounterPhase.Observe, "arrival hands off to a moving observation beat");
        Check(encounter.PreferClose == (kind == FangAttackKind.Dash), "seeded strategy is selected once on entering observation");
        return boss;
    }

    private static FleshSacrificedFang Windup(FangAttackKind kind)
    {
        var boss = Observed(kind);
        var encounter = Field<FangEncounter>(boss, "encounter");
        for (int t = 0; t < 300 && encounter.Phase != FangEncounterPhase.Windup; t++)
        {
            Tick(boss, NetmodeID.Server);
        }
        Check(encounter.Phase == FangEncounterPhase.Windup && encounter.Attack.Kind == kind, "stationary targets trigger a legal proactive strike");
        Main.player[0].velocity = Vector2.Zero; Main.player[0].immune = false;
        return boss;
    }

    private static void RunAmbush(Action<string, FangBodyPose, FangGait, FangBodyArticulation, FangEncounter, Vector2?> sample)
    {
        foreach (FangAttackKind kind in new[] { FangAttackKind.Pounce, FangAttackKind.Dash })
        {
            var boss = Windup(kind);
            var encounter = Field<FangEncounter>(boss, "encounter");
            var gait = Field<FangGait>(boss, "gait");
            var articulation = Field<FangBodyArticulation>(boss, "articulation");
            Vector2 lockedLanding = encounter.Attack.Landing;
            float heading = encounter.AttackHeading;
            Vector2[] lockedFeet = Enumerable.Range(0, FangRig.LegCount).Select(gait.Foot).ToArray();
            Vector2[] previousFeet = new Vector2[FangRig.LegCount];
            var reached = new HashSet<FangEncounterPhase>();
            int windupFrames = 0, airFrames = 0, slideFrames = 0, recoveryFrames = 0;
            float peak = 0f, peakHeight = 0f, maximumFootStep = 0f, slideAdvance = 0f;
            bool checkedHit = false, hadFeet = false;
            Vector2 slideStart = Vector2.Zero;
            Main.player[1] = new Player { Center = boss.NPC.Center + new Vector2(20f, 0f), whoAmI = 1 };
            for (int t = 0; t < 280; t++)
            {
                FangEncounterPhase old = encounter.Phase;
                Vector2 oldVelocity = boss.NPC.velocity;
                Tick(boss, NetmodeID.Server);
                FangBodyPose root = Body(boss);
                reached.Add(encounter.Phase);
                if (encounter.Committed)
                {
                    Check(encounter.AttackHeading == heading, "committed body heading stays planted");
                    if (encounter.LandingLocked) Check(encounter.Attack.Landing == lockedLanding, "landing stays fixed after the final aiming window");
                    else lockedLanding = encounter.Attack.Landing;
                    Check(boss.NPC.target == 0, "a closer second player cannot steal a committed attack");
                    Check(boss.NPC.velocity.Length() < 36f, "root trajectory remains continuous across phase boundaries");
                    for (int i = 0; i < FangRig.LegCount; i++)
                    {
                        FangLegPose leg = encounter.Attack.Leg(root, i, encounter.Phase, encounter.Timer);
                        for (int bone = 0; bone < 3; bone++)
                            Check(MathF.Abs(Vector2.Distance(leg.Joint(bone), leg.Joint(bone + 1)) - FangSkin.Segment(bone).Length) < 0.05f, "attack preserves all physical bone lengths");
                        if (hadFeet) maximumFootStep = Math.Max(maximumFootStep, Vector2.Distance(previousFeet[i], leg.Foot));
                        int plantAge = encounter.Timer - FangAttack.PouncePlantTick(FangRig.Leg(i).Pair);
                        if (kind == FangAttackKind.Pounce && encounter.Phase == FangEncounterPhase.Slide && plantAge is >= 1 and <= 4)
                            Check(Vector2.Distance(leg.Foot, previousFeet[i]) < .05f, "pounce toes hold their support while the thorax slides");
                        previousFeet[i] = leg.Foot;
                        if (encounter.Phase == FangEncounterPhase.Windup)
                            Check(Vector2.Distance(leg.Foot, lockedFeet[i]) < 0.05f, "windup pins every toe while the torso recoils");
                    }
                    hadFeet = true;
                    Check(boss.NPC.scale == 1f, "air projection never changes NPC physical scale");
                }
                if (encounter.Phase == FangEncounterPhase.Windup)
                {
                    windupFrames++;
                    if (windupFrames == 5) Main.player[0].Center += new Vector2(160f, 0f);
                    Check(!encounter.CanDamage && !boss.NPC.dontTakeDamage, "windup remains punishable and harmless");
                    Check(MathF.Abs(articulation.HeadAngle) <= FangBodyArticulation.HeadLimit, "windup gaze remains anatomically bounded");
                }
                if (encounter.Phase == FangEncounterPhase.Airborne)
                {
                    airFrames++;
                    peakHeight = Math.Max(peakHeight, encounter.Attack.Elevation(encounter.Phase, encounter.Timer));
                    Check(boss.NPC.dontTakeDamage && !encounter.CanDamage, "only airborne frames are invulnerable and deal no contact damage");
                }
                else Check(!boss.NPC.dontTakeDamage, "touchdown and all ground phases restore vulnerability");
                if (encounter.Phase == FangEncounterPhase.Slide)
                {
                    slideFrames++;
                    if (old != encounter.Phase)
                    {
                        slideStart = root.Center;
                        Check(Vector2.Distance(oldVelocity, boss.NPC.velocity) < 2.5f, "touchdown retains flight or dash velocity without a stop");
                    }
                    slideAdvance = Vector2.Distance(slideStart, root.Center);
                    Check(encounter.CanDamage == (encounter.Timer < (kind == FangAttackKind.Pounce ? 8 : 3)), "only initial slide frames can damage");
                }
                if (encounter.CanDamage && encounter.Committed && !checkedHit)
                {
                    var victim = new Player { Center = articulation.Part(root, 1).CenterPose.Center, whoAmI = 2 };
                    int slot = 0;
                    Check(boss.CanHitPlayer(victim, ref slot), "head/thorax contact is active in the strike window");
                    Player.HurtModifiers modifiers = new() { SourceDamage = 1f };
                    boss.ModifyHitPlayer(victim, ref modifiers);
                    Check(MathF.Abs(modifiers.SourceDamage - (kind == FangAttackKind.Pounce ? 2.35f : 1.95f)) < 0.001f, "attack uses its specified source damage multiplier");
                    ApplyHit(boss, victim, new Player.HurtInfo { Damage = 40, Knockback = 6f });
                    Check(!boss.CanHitPlayer(victim, ref slot), "one attack cannot damage the same player twice");
                    Snapshot(boss, boss);
                    Check(!boss.CanHitPlayer(victim, ref slot), "a network snapshot cannot erase local hit receipts");
                    if (kind == FangAttackKind.Dash)
                    {
                        Check(victim.velocity.Length() >= 10f, "close dash launches on one successful hit");
                        Check(victim.velocity.Y <= -8f, "a downward dash still launches a grounded victim upward");
                        var shield = new Player { Center = victim.Center, whoAmI = 3, noKnockback = true, velocity = new(2f, 3f) };
                        ApplyHit(boss, shield, new Player.HurtInfo { Damage = 40, Knockback = 6f });
                        Check(shield.velocity == new Vector2(2f, 3f), "dash respects knockback immunity");
                    }
                    checkedHit = true;
                }
                peak = Math.Max(peak, boss.NPC.velocity.Length());
                if (encounter.Phase == FangEncounterPhase.Recovery)
                {
                    Main.player[1].active = false;
                    Main.player[0].Center = root.Center + new Vector2(0f, 4000f);
                    recoveryFrames++;
                    Check(!encounter.CanDamage && !boss.NPC.dontTakeDamage, "full recovery is a vulnerable counterattack window");
                }
                if (t % 2 == 0 && encounter.Committed)
                    sample(kind.ToString().ToLowerInvariant() + "-" + t, root, gait, articulation, encounter, Main.player[0].Center);
                if (recoveryFrames > 0 && encounter.Phase != FangEncounterPhase.Recovery) break;
            }
            Check(windupFrames == encounter.Attack.WindupTicks - 1, "windup cannot skip its complete telegraph");
            Check(checkedHit && reached.Contains(FangEncounterPhase.Launch) && reached.Contains(FangEncounterPhase.Slide), "both attacks reach their strike and brake phases");
            Check(encounter.Attack.Recoil >= 10f, "planted torso has a visible backward charge");
            Check(slideFrames == encounter.Attack.SlideTicks && slideAdvance > 50f, "inertia carries the body forward before it stops");
            Check(recoveryFrames >= FangEncounter.RecoveryTicks, "a fleeing target cannot interrupt recovery with hunting");
            Check(maximumFootStep < 80f, $"attack joints have no one-frame pose teleport ({maximumFootStep:F1}px)");
            if (kind == FangAttackKind.Pounce) Check(airFrames == encounter.Attack.FlightTicks && peakHeight is >= 24f and <= 32f, "pounce retains a low visible air arc");
            else Check(airFrames == 0 && peak >= 21.9f, "ground dash reaches burst speed without invulnerability");
            Console.WriteLine($"PASS {kind}: windup {windupFrames + 1}t, air {airFrames}t, recoil {encounter.Attack.Recoil:F1}px, peak {peak:F1}px/t, slide {slideAdvance:F0}px, maximum foot step {maximumFootStep:F1}px");
        }
        RunAmbushSnapshots();
        RunAmbushCancellation();
        RunAmbushBearings();
        RunPounceSupports();
        RunAttackCollision();
        RunAttackDrawing();
    }

    private static void RunPounceSupports()
    {
        foreach (float distance in new[] { 220f, 500f, 760f })
        foreach (float heading in new[] { 0f, MathHelper.PiOver2, -2.2f })
        {
            FangBodyPose body = new(new(5000f), heading, 1f);
            var gait = new FangGait();
            gait.Reset(body);
            var attack = new FangAttack();
            attack.Begin(body, gait, FangAttackKind.Pounce, body.Transform(new(0f, distance + FangEncounter.HeadReach(1f))));
            for (int i = 0; i < FangRig.LegCount; i++)
            {
                int first = FangAttack.PouncePlantTick(FangRig.Leg(i).Pair);
                Vector2 contact = ToeAt(first);
                for (int t = first + 1; t <= first + 4; t++)
                    Check(Vector2.Distance(ToeAt(t), contact) < .05f, "all pounce ranges retain the staggered pair contacts");

                Vector2 ToeAt(int t)
                {
                    FangBodyPose root = new(attack.Position(FangEncounterPhase.Slide, t), heading, body.Scale);
                    return attack.Leg(root, i, FangEncounterPhase.Slide, t).Foot;
                }
            }
        }
    }

    private static void RunAmbushSnapshots()
    {
        foreach (FangAttackKind kind in new[] { FangAttackKind.Pounce, FangAttackKind.Dash })
        {
            var server = Windup(kind); var client = Spawn(new(9000f)); Snapshot(server, client);
            var phases = new HashSet<FangEncounterPhase>(); float maximumError = 0f;
            for (int t = 0; t < 170; t++)
            {
                Tick(server, NetmodeID.Server); Tick(client, NetmodeID.MultiplayerClient);
                maximumError = Math.Max(maximumError, Vector2.Distance(server.NPC.Center, client.NPC.Center));
                var encounter = Field<FangEncounter>(server, "encounter"); phases.Add(encounter.Phase);
                if (server.NPC.netUpdate || t % 12 == 0)
                {
                    Snapshot(server, client);
                    using var a = new MemoryStream(); using var b = new MemoryStream();
                    using (var w = new BinaryWriter(a)) server.SendExtraAI(w);
                    using (var w = new BinaryWriter(b)) client.SendExtraAI(w);
                    Check(a.ToArray().SequenceEqual(b.ToArray()), "full snapshots restore trajectory, all contacts, springs and random strategy state");
                    Check(server.NPC.dontTakeDamage == client.NPC.dontTakeDamage, "late join restores air immunity immediately");
                }
            }
            Check(phases.Contains(FangEncounterPhase.Slide) && maximumError < 25f, $"client predicts every committed phase ({maximumError:F1}px)");
            Console.WriteLine($"PASS {kind} actual NPC snapshot continuation: maximum difference {maximumError:F1}px");

            // No further snapshots are needed to finish a trajectory whose durations are already known.
            server = Windup(kind); client = Spawn(Vector2.Zero); Snapshot(server, client);
            var committed = Field<FangEncounter>(server, "encounter").Attack;
            int duration = committed.WindupTicks + FangAttack.LaunchTicks + committed.SlideTicks + 4
                + (kind == FangAttackKind.Pounce ? committed.FlightTicks : FangAttack.DashTicks);
            for (int t = 0; t < duration; t++) { Tick(server, NetmodeID.Server); Tick(client, NetmodeID.MultiplayerClient); }
            Check(!client.NPC.dontTakeDamage && !Field<FangEncounter>(client, "encounter").CanDamage
                && Vector2.Distance(server.NPC.Center, client.NPC.Center) < 1f,
                "delayed packets cannot prolong an attack or leave air immunity active");
        }
    }

    private static void RunAmbushBearings()
    {
        foreach (float heading in new[] { 0.75f, -1.5f, 2.9f })
        foreach (FangAttackKind kind in new[] { FangAttackKind.Pounce, FangAttackKind.Dash })
        {
            var boss = Observed(kind); var encounter = Field<FangEncounter>(boss, "encounter");
            Vector2 direction = FangRig.Direction(heading + MathHelper.PiOver2);
            boss.NPC.rotation = heading;
            Main.player[0].Center = boss.NPC.Center + direction * (FangEncounter.HeadReach(1f) + (kind == FangAttackKind.Pounce ? 560f : 160f));
            Field<FangGait>(boss, "gait").Reset(Body(boss));
            for (int t = 0; t < 300 && encounter.Phase != FangEncounterPhase.Windup; t++)
            {
                Main.player[0].velocity = Vector2.Zero;
                Tick(boss, NetmodeID.Server);
            }
            Check(encounter.Phase == FangEncounterPhase.Windup && encounter.Attack.Kind == kind, "ambush works at arbitrary world bearings");
            Main.player[0].velocity = Vector2.Zero;
            while (encounter.Phase != FangEncounterPhase.Recovery) Tick(boss, NetmodeID.Server);
            var gait = Field<FangGait>(boss, "gait");
            for (int i = 0; i < FangRig.LegCount; i++)
                if (!gait.IsStepping(i)) Check(FangRig.CanReach(Body(boss), i, gait.Foot(i), gait.TipAngle(i)), "attack returns reachable contacts at every bearing");
        }
        var observed = Observed(FangAttackKind.Pounce);
        Main.player[1] = new Player { Center = observed.NPC.Center + new Vector2(0f, 500f), whoAmI = 1 };
        Tick(observed, NetmodeID.Server);
        Check(Field<FangEncounter>(observed, "encounter").Phase == FangEncounterPhase.Observe, "retargeting to a stationary nearer player is not mistaken for approach");
    }

    private static void RunAmbushCancellation()
    {
        foreach (bool airborne in new[] { false, true })
        {
            var boss = Windup(FangAttackKind.Pounce); var encounter = Field<FangEncounter>(boss, "encounter");
            if (airborne) for (int t = 0; t < 80 && encounter.Phase != FangEncounterPhase.Airborne; t++) Tick(boss, NetmodeID.Server);
            Main.player[0].dead = true;
            Tick(boss, NetmodeID.Server);
            Check(encounter.Phase == (airborne ? FangEncounterPhase.Airborne : FangEncounterPhase.Replant), "target loss cancels a windup but finishes an airborne trajectory");
            for (int t = 0; t < 100; t++) Tick(boss, NetmodeID.Server);
            Check(!boss.NPC.dontTakeDamage && !encounter.CanDamage && boss.NPC.timeLeft <= 120, "target loss cannot leave a permanently invulnerable boss");
            boss.SetMode(FangMode.Pose);
            Check(!boss.NPC.dontTakeDamage, "preview reset clears attack immunity");
        }
        var observed = Observed(FangAttackKind.Pounce); var state = Field<FangEncounter>(observed, "encounter");
        for (int t = 0; t < 30; t++) { Main.player[0].Center += new Vector2(0f, 2f); Tick(observed, NetmodeID.Server); }
        Check(state.Phase is FangEncounterPhase.Observe or FangEncounterPhase.Approach, "retreat preserves the short observation then starts pursuit");
        Main.player[0].Center = observed.NPC.Center + new Vector2(0f, 2000f); Tick(observed, NetmodeID.Server);
        Check(state.Phase == FangEncounterPhase.Hunt, "excessive retreat starts existing hunting");
    }

    private static void RunAttackCollision()
    {
        FangBodyPose swept = new(new(600f, 0f), 0f, 1f);
        Check(!swept.IntersectsRectangle(new(295, -5, 10, 10), new(30f)), "sweep fixture misses at the final frame");
        Check(swept.IntersectsSweptRectangle(new(295, -5, 10, 10), new(30f), new(600f, 0f)), "continuous SAT detects a player between frames");
        Check(!swept.IntersectsSweptRectangle(new(295, 50, 10, 10), new(30f), new(600f, 0f)), "continuous SAT rejects players beside the path");
        var boss = Windup(FangAttackKind.Dash); var encounter = Field<FangEncounter>(boss, "encounter");
        while (encounter.Phase != FangEncounterPhase.Dash) Tick(boss, NetmodeID.Server);
        boss.NPC.Center = new(1600f, 2000f); boss.NPC.velocity = new(600f, 0f);
        var victim = new Player { Center = new(1300f, 2050f), whoAmI = 3 };
        int slot = 0; MultipliableFloat multiplier = new(); Rectangle incoming = boss.NPC.Hitbox, contact = incoming;
        Check(!incoming.Intersects(victim.Hitbox), "swept contact fixture is outside the ordinary NPC hitbox");
        boss.ModifyCollisionData(victim.Hitbox, ref slot, ref multiplier, ref contact);
        Check(contact.Intersects(victim.Hitbox) && boss.CanHitPlayer(victim, ref slot), "real dynamic contact broad phase includes the swept hit");
        Check(boss.NPC.Hitbox == incoming, "sweep does not enlarge the incoming projectile hurtbox");
    }

    private static void RunAttackDrawing()
    {
        bool checkedAir = false, checkedWarning = false, checkedLoad = false;
        foreach (FangAttackKind kind in new[] { FangAttackKind.Pounce, FangAttackKind.Dash })
        {
            var boss = Windup(kind); var encounter = Field<FangEncounter>(boss, "encounter");
            Main.netMode = NetmodeID.SinglePlayer; boss.Load();
            for (int t = 0; t < 140; t++)
            {
                Tick(boss, NetmodeID.SinglePlayer);
                var batch = new Microsoft.Xna.Framework.Graphics.SpriteBatch(); boss.PreDraw(batch, Vector2.Zero, Color.White);
                foreach (var command in batch.Commands.Where(c => c.Texture.Path == "MagicPixel"))
                    Check(command.Source == new Rectangle(0, 0, 1, 1) && command.Size.X < 250f && command.Size.Y <= 7f, "effects sample one MagicPixel texel and stay bounded");
                var art = batch.Commands.Where(c => c.Texture.Path != "MagicPixel").ToArray();
                if (encounter.Phase == FangEncounterPhase.Airborne && encounter.Timer == encounter.Attack.FlightTicks / 2)
                {
                    Check(art.Length == 27 && art.All(c => c.Scale == Vector2.One), "the airborne rig has one native-scale silhouette");
                    checkedAir = true;
                }
                if (encounter.Phase == FangEncounterPhase.Windup)
                {
                    Check(art.Length == 27 && art.Where(c => !c.Texture.Path.EndsWith("SpiderAbdomen") && !c.Texture.Path.EndsWith("SpiderThorax"))
                        .All(c => c.Scale == Vector2.One), "windup compression preserves limb and head scale");
                    checkedWarning = true;
                }
                if (kind == FangAttackKind.Pounce && encounter.Phase == FangEncounterPhase.Slide)
                {
                    Check(batch.Commands.Any(c => c.Texture.Path == "MagicPixel") == encounter.CanDamage,
                        "pounce corridor remains marked through every active slide frame");
                    if (encounter.Timer == 6)
                    {
                        var thorax = art.Single(c => c.Texture.Path.EndsWith("SpiderThorax"));
                        var abdomen = art.Single(c => c.Texture.Path.EndsWith("SpiderAbdomen"));
                        Check(thorax.Scale.Y < abdomen.Scale.Y && thorax.Scale.Y < .97f, "thorax absorbs touchdown before the abdomen");
                        checkedLoad = true;
                    }
                }
                if (t % 2 == 0) CaptureDrawing(boss, kind.ToString(), t, batch);
            }
            boss.Unload();
        }
        Check(checkedAir && checkedWarning && checkedLoad, "actual PreDraw exercises air projection, ground telegraphs and delayed load");
        Console.WriteLine("PASS continuous contact SAT, broad phase, immunity windows, full-rig draw commands and bounded warnings");
    }

    private static void CaptureDrawing(FleshSacrificedFang boss, string kind, int tick, Microsoft.Xna.Framework.Graphics.SpriteBatch batch = null)
    {
        if (batch == null) { batch = new(); boss.PreDraw(batch, Vector2.Zero, Color.White); }
        var encounter = Field<FangEncounter>(boss, "encounter");
        DrawSamples.Add(new { kind, phase = boss.IsNestDormant && kind == "NestActivation" ? "PullKnot"
                : boss.IsNestAwakening ? (boss.NestWakeTick <= 24 ? "WebPulse" : boss.NestWakeTick <= 96 ? "Unfold" : "Reposition") : encounter.Phase.ToString(),
            timer = boss.IsNestDormant && kind == "NestActivation" ? (int)boss.NPC.ai[2] : boss.IsNestAwakening ? boss.NestWakeTick : encounter.Timer, tick,
            victimRotation = Main.player[0].fullRotation, held = Main.player[0].GetModPlayer<FangCapturePlayer>().Held,
            center = new[] { boss.NPC.Center.X, boss.NPC.Center.Y }, anchor = new[] { encounter.Attack.Anchor.X, encounter.Attack.Anchor.Y },
            target = new[] { Main.player[0].Center.X, Main.player[0].Center.Y }, invulnerable = boss.NPC.dontTakeDamage,
            commands = batch.Commands.Select(c => new { texture = c.Texture.Path,
                position = new[] { c.Position.X, c.Position.Y }, origin = new[] { c.Origin.X, c.Origin.Y },
                rotation = c.Rotation, scale = new[] { c.Scale.X, c.Scale.Y }, color = new[] { (int)c.Color.R, c.Color.G, c.Color.B, c.Color.A },
                source = c.Source.HasValue ? new[] { c.Source.Value.X, c.Source.Value.Y, c.Source.Value.Width, c.Source.Value.Height } : null,
                flip = c.Effects == SpriteEffects.FlipHorizontally }).ToArray() });
    }
}

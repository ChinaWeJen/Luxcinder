using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Luxcinder.Common.Systems;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus;
using Luxcinder.Content.NPCs.Bosses.NightmaresNucleus.LinkedEntities;
using Luxcinder.Content.Projectiles.Bosses.NightmaresNucleusProjectiles;

namespace NightmareEncounterTests;

public sealed class NightmareEncounterTests : Mod { }

public sealed class EncounterChecks : ModSystem
{
    public override void PostWorldLoad()
    {
        // This probe is deliberately opt-in and must run in an isolated savedirectory.
        if (!Main.dedServ || Environment.GetEnvironmentVariable("LUXCINDER_NIGHTMARE_PROBE") != "1")
            return;
        int mode = Main.netMode;
        const int first = 190;
        NPC[] original = new NPC[5];
        Player[] originalPlayers = new[] { Main.player[0], Main.player[1] };
        for (int i = 0; i < original.Length; i++)
        { original[i] = Main.npc[first + i]; Main.npc[first + i] = new NPC { whoAmI = first + i }; }
        var passed = new List<string>();
        object movement = null;
        string error = null;
        void Check(bool value, string name)
        { if (!value) throw new InvalidOperationException(name); passed.Add(name); }
        NPC Create(int slot, int type)
        {
            NPC npc = new(); npc.SetDefaults(type); npc.whoAmI = slot; npc.active = true;
            npc.Center = new Vector2(4000, 3000); Main.npc[slot] = npc; return npc;
        }
        void Set(object instance, string name, object value)
            => instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(instance, value);
        try
        {
            if (NightmarePlaceCorruptionGen.BuildingBounds.IsEmpty)
            {
                // Generator-only fixtures store the same schema under the probe mod's namespace.
                using var stream = File.OpenRead(Path.ChangeExtension(Main.ActiveWorldFileData.Path, ".twld"));
                TagCompound saved = TagIO.FromStream(stream);
                foreach (TagCompound system in saved.GetList<TagCompound>("modData"))
                    if (system.GetString("mod") == "NightmareTerrainProbe" && system.GetString("name") == "NightmarePlaceCorruptionGen")
                    {
                        var metadata = ModContent.GetInstance<NightmarePlaceCorruptionGen>();
                        metadata.LoadWorldData(system.GetCompound("data"));
                        metadata.PostWorldLoad();
                        break;
                    }
            }
            int bossType = ModContent.NPCType<NightmaresNucleus>();
            int lairType = ModContent.NPCType<RottenLair>();
            int flowerType = ModContent.NPCType<NightmareFlower>();
            foreach (int childType in new[] { lairType, flowerType, ModContent.NPCType<RottenSpore>(), ModContent.NPCType<EyeballBat>() })
            {
                NPC child = Create(first, childType);
                int parentSlot = childType == flowerType ? 0 : childType == ModContent.NPCType<EyeballBat>() ? 3 : 1;
                child.ai[parentSlot] = first + 1;
                Main.npc[first + 1].active = false;
                NPC ownedFlower = Create(first + 2, flowerType);
                ownedFlower.ai[0] = first;
                Main.netMode = NetmodeID.MultiplayerClient;
                child.velocity = new Vector2(3, 2);
                child.ModNPC.AI();
                Check(child.active && child.velocity == Vector2.Zero,
                    child.ModNPC.Name + " waits when a parent spawn packet has not arrived");
                Check(ownedFlower.active, child.ModNPC.Name + " cannot retire another entity on the client");
                Main.netMode = NetmodeID.Server;
                child.ModNPC.AI();
                Check(!child.active, child.ModNPC.Name + " retires an orphan on the server");
                if (childType == lairType)
                    Check(!ownedFlower.active, "lair server cleanup also retires its flowers");
                ownedFlower.active = false;
            }
            var lair = Create(first, lairType);
            var blossom = Create(first + 1, flowerType);
            blossom.ai[0] = lair.whoAmI;
            blossom.life = blossom.lifeMax;
            var countFlowers = typeof(RottenLair).GetMethod("CountAliveFlowers", BindingFlags.Static | BindingFlags.NonPublic);
            Check((int)countFlowers.Invoke(null, new object[] { first }) == 1
                && (int)countFlowers.Invoke(null, new object[] { first + 2 }) == 0,
                "the flower count belongs to a single lair");
            blossom.life = 0;
            Check(!blossom.ModNPC.CheckDead() && blossom.life == 1 && blossom.dontTakeDamage
                && (int)countFlowers.Invoke(null, new object[] { first }) == 0,
                "a lethal hit knocks out a flower and immediately removes it from the living count");
            blossom.localAI[0] = 1799;
            blossom.ModNPC.AI();
            Check(blossom.life == blossom.lifeMax && !blossom.dontTakeDamage,
                "a knocked-out flower revives on its thirtieth second");
            lair.life = 0;
            Check(!lair.ModNPC.CheckDead() && lair.life == (lair.lifeMax + 1) / 2,
                "a large hit cannot skip the lair's first half-life gate");
            blossom.active = false;
            NPC boss = Create(first, bossType);
            boss.netUpdate = false;
            Set(boss.ModNPC, "_deathSequenceStarted", true);
            Main.netMode = NetmodeID.MultiplayerClient;
            boss.ModNPC.AI();
            Check(boss.ai[0] == 0 && boss.ai[1] == 0 && boss.Center == new Vector2(4000, 3000),
                "client waits for an authoritative boss anchor");
            Vector2 anchor = new(4400, 3100); boss.ai[0] = anchor.X; boss.ai[1] = anchor.Y;
            boss.ModNPC.AI();
            Check(boss.Center == anchor && !boss.netUpdate, "client preserves the received boss anchor");
            Main.netMode = NetmodeID.Server;
            boss = Create(first, bossType); Set(boss.ModNPC, "_deathSequenceStarted", true);
            boss.ModNPC.AI();
            Check(new Vector2(boss.ai[0], boss.ai[1]) == boss.Center && boss.netUpdate,
                "server initializes and synchronizes the boss anchor");
            NPC fruit = Create(first, ModContent.NPCType<RottenSpore>());
            var player = new Player { active = true, ghost = true }; player.Center = fruit.Center;
            MethodInfo interact = typeof(RottenSpore).GetMethod("TryInteract", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(!(bool)interact.Invoke(fruit.ModNPC, new object[] { player }) && fruit.ai[0] == 0,
                "ghost player cannot empty a spore");
            player.ghost = false;
            Check((bool)interact.Invoke(fruit.ModNPC, new object[] { player }) && fruit.ai[0] == 1,
                "living nearby player can still empty a spore");
            var beamNpc = new Projectile(); beamNpc.SetDefaults(ModContent.ProjectileType<NightmareLaserBeam>());
            var beam = (NightmareLaserBeam)beamNpc.ModProjectile;
            beamNpc.Center = new Vector2(5000, 4000); beamNpc.localAI[1] = 3600;
            foreach (bool empowered in new[] { false, true })
            {
                beam.BindToBoss(first, false, empowered);
                for (int degrees = 0; degrees < 360; degrees += 5)
                {
                    beamNpc.rotation = MathHelper.ToRadians(degrees);
                    Vector2 unit = beamNpc.rotation.ToRotationVector2();
                    foreach (int distance in new[] { 240, 1000, 1800 })
                    {
                        Vector2 target = beamNpc.Center + unit * distance;
                        Rectangle hit = new((int)target.X - 4, (int)target.Y - 4, 8, 8);
                        Check(beam.Colliding(beamNpc.Hitbox, hit) == true, "radial beam hit " + empowered + "/" + degrees + "/" + distance);
                        target += new Vector2(-unit.Y, unit.X) * 64;
                        Rectangle miss = new((int)target.X - 4, (int)target.Y - 4, 8, 8);
                        Check(beam.Colliding(beamNpc.Hitbox, miss) == false, "radial beam gap " + empowered + "/" + degrees + "/" + distance);
                    }
                }
            }
            Check(!beamNpc.tileCollide, "beam collision ignores solid arena decorations");
            int fourfoldTurnTicks = NightmareLaserBeam.GetRotationTicks(45f, 1.15f);
            Check(fourfoldTurnTicks is >= 30 and <= 38 && 52 - fourfoldTurnTicks >= 14,
                "fourfold has a slower turn and a readable stationary interval");
            beamNpc.localAI[1] = 0;
            Check(beam.Colliding(beamNpc.Hitbox, beamNpc.Hitbox) == false, "an undrawn beam cannot deal contact damage");
            beamNpc.timeLeft = 164;
            beamNpc.localAI[0] = 32;
            var beamReplica = new Projectile();
            beamReplica.SetDefaults(beamNpc.type);
            CopyExtraAI(beam, beamReplica.ModProjectile);
            Check(beamReplica.timeLeft == 164 && beamReplica.localAI[0] == 32,
                "beam packets keep authoritative rotation and growth ages");

            var warningNpc = new Projectile();
            warningNpc.SetDefaults(ModContent.ProjectileType<NightmareLaserTelegraph>());
            warningNpc.timeLeft = 45;
            var warning = (NightmareLaserTelegraph)warningNpc.ModProjectile;
            warning.BindToBoss(first, trackingTicks: 18);
            warningNpc.timeLeft = 27;
            var warningReplica = new Projectile();
            warningReplica.SetDefaults(warningNpc.type);
            CopyExtraAI(warning, warningReplica.ModProjectile);
            Check(warningReplica.timeLeft == 27, "short prefire cue retains the authoritative remaining time");
            MethodInfo getAlpha = typeof(NightmareLaserTelegraph).GetMethod("GetTelegraphAlpha", BindingFlags.Instance | BindingFlags.NonPublic);
            Check((float)getAlpha.Invoke(warning, null) == (float)getAlpha.Invoke(warningReplica.ModProjectile, null),
                "tracking to locked cue brightness survives a packet round trip");

            Rectangle chamber = NightmarePlaceCorruptionGen.BuildingBounds;
            Check(!chamber.IsEmpty, "encounter fixture contains a saved arena");
            boss = Create(first, bossType); boss.Center = chamber.Center.ToVector2() * 16;
            Main.player[0] = new Player { active = true }; Main.player[0].Center = new Vector2(400, 400);
            Main.player[1] = new Player { active = true }; Main.player[1].Center = boss.Center + new Vector2(200, 0);
            MethodInfo director = typeof(NightmaresNucleus).GetMethod("UpdateAttackDirector", BindingFlags.Instance | BindingFlags.NonPublic);
            director.Invoke(boss.ModNPC, null);
            Check(boss.target == 1, "arena boss selects a nearby encounter participant");
            Main.player[1].ghost = true;
            director.Invoke(boss.ModNPC, null);
            Check(!boss.HasValidTarget, "ghosts and distant players cannot keep an abandoned encounter active");
            Main.player[1].ghost = false;
            director.Invoke(boss.ModNPC, null);
            Check(boss.target == 1 && (int)typeof(NightmaresNucleus).GetField("_targetlessTimer", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(boss.ModNPC) == 0,
                "returning encounter participant resets the retreat countdown");
            Main.player[1].Center = new Vector2(600, 600);
            Set(boss.ModNPC, "_targetlessTimer", 599); director.Invoke(boss.ModNPC, null);
            Check(!boss.active, "abandoned arena boss retires after its existing ten-second grace period");
            boss = Create(first, bossType); boss.Center = new Vector2(800, 800);
            director.Invoke(boss.ModNPC, null);
            Check(boss.HasValidTarget, "bosses spawned outside the saved arena keep normal world targeting");
            boss.Center = chamber.Center.ToVector2() * 16; Set(boss.ModNPC, "_awakeningComplete", true);
            var nucleus = (NightmaresNucleus)boss.ModNPC;
            Vector2 eye = boss.Center - new Vector2(0f, 73f);
            var fighter = new Player { active = true };
            fighter.Center = eye + new Vector2(140f, 0f);
            var melee = new NightmareNucleusMeleeCollision();
            Rectangle swing = new((int)eye.X + 70, (int)eye.Y - 12, 65, 24);
            var sword = new Item(ItemID.CopperBroadsword);
            Check(nucleus.CanBeHitByItem(fighter, sword) != false
                && melee.CanMeleeAttackCollideWithNPC(sword, swing, boss) != false,
                "a real melee reach can hit without the player entering the contact region");
            swing.Offset(90, 0);
            Check(melee.CanMeleeAttackCollideWithNPC(sword, swing, boss) == false, "a swing outside the core misses");
            int contactSlot = 0;
            fighter.Center = eye;
            Set(nucleus, "_awakeningComplete", false);
            Check(!nucleus.CanHitPlayer(fighter, ref contactSlot), "closed core does not deal contact damage");
            Set(nucleus, "_awakeningComplete", true);
            int finalLife = (int)(boss.lifeMax * 0.2f);
            boss.life = 0;
            Check(!nucleus.CheckDead() && boss.life == finalLife, "lethal damage cannot skip the final transition");
            var phaseUpdate = typeof(NightmaresNucleus).GetMethod("UpdateCombatPhase", BindingFlags.Instance | BindingFlags.NonPublic);
            phaseUpdate.Invoke(nucleus, null);
            Set(nucleus, "_directorTimer", 179);
            Main.player[1].Center = new Vector2(600, 600);
            director.Invoke(nucleus, null);
            Check(nucleus.CanBeHitByItem(fighter, sword) != false, "the final transition resumes combat after a brief absence");
            foreach (NPC npc in Main.npc)
                if (npc.active && npc.ModNPC is NightmaresNucleusGrasp && (int)npc.ai[0] == first)
                    npc.active = false;

            var graspNpc = Create(first + 1, ModContent.NPCType<NightmaresNucleusGrasp>());
            var grasp = (NightmaresNucleusGrasp)graspNpc.ModNPC;
            graspNpc.ai[0] = first;
            graspNpc.localAI[0] = 74;
            Check(!grasp.CanHitPlayer(fighter, ref contactSlot) && !grasp.CheckActive(),
                "grasp contact waits for the end of emergence and its lifetime follows its parent");
            graspNpc.localAI[0] = 75;
            Check(grasp.CanHitPlayer(fighter, ref contactSlot), "grasp contact starts on the established orbit");
            var recordPose = typeof(NightmaresNucleusGrasp).GetMethod("RecordPose", BindingFlags.Instance | BindingFlags.NonPublic);
            var samplePose = typeof(NightmaresNucleusGrasp).GetMethod("TryGetSegmentPose", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (Vector2 point in new[] { new Vector2(0, 0), new Vector2(40, 0), new Vector2(80, 0), new Vector2(80, 40) })
                recordPose.Invoke(grasp, new object[] { point });
            object[] pose = { 0, 22, default(Vector2), default(Vector2) };
            Check((bool)samplePose.Invoke(grasp, pose) && Math.Abs(((Vector2)pose[2]).Y) < 0.01f && (Vector2)pose[3] == Vector2.UnitX,
                "grasp segments follow the head's arc length through corners");
            var graspBody = Create(first + 2, ModContent.NPCType<NightmaresNucleusGraspBody>());
            graspBody.ai[0] = first + 1;
            graspBody.realLife = -1;
            Main.netMode = NetmodeID.MultiplayerClient;
            graspBody.ModNPC.AI();
            Check(graspBody.active && graspBody.Center == (Vector2)pose[2],
                "a receiving grasp body finds its head using synchronized AI alone");
            Main.netMode = NetmodeID.Server;
            typeof(NightmaresNucleus).GetMethod("ClearNightmareGrasps", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(nucleus, null);
            Check(!graspNpc.active && !graspBody.active, "ending the encounter retires the grasp and its segments together");

            var dazed = Create(first + 1, ModContent.NPCType<NucleusDazedGrasp>());
            dazed.ai[1] = first;
            var dazedBody = Create(first + 2, ModContent.NPCType<NucleusDazedGraspBody>());
            dazedBody.ai[0] = first + 1;
            dazedBody.ai[3] = first + 1;
            Main.netMode = NetmodeID.MultiplayerClient;
            dazedBody.ModNPC.AI();
            Check(dazedBody.active && dazedBody.realLife == first + 1 && !dazedBody.ModNPC.CheckActive(),
                "receiving dazed grasp segments restore ownership and stay present off screen");
            Main.netMode = NetmodeID.Server;
            var enforceArena = typeof(NightmaresNucleus).GetMethod("EnforceArenaBounds", BindingFlags.Instance | BindingFlags.NonPublic);
            var arenaBoss = Create(first + 3, bossType);
            arenaBoss.Center = boss.Center;
            Main.player[1].Center = boss.Center;
            Main.player[1].ghost = true;
            Check((bool)enforceArena.Invoke(arenaBoss.ModNPC, null) && !arenaBoss.active,
                "a ghost inside the strict arena cannot keep the encounter alive");
            Main.player[1].ghost = false;

            var montage = Create(first + 3, bossType);
            var awakeningReplica = Create(first + 4, bossType);
            var phase = typeof(NightmaresNucleus).GetNestedType("NucleusPhase", BindingFlags.NonPublic);
            Set(montage.ModNPC, "_combatPhase", (int)Enum.Parse(phase, "NightmareAwakening"));
            Set(montage.ModNPC, "_awakeningTicks", 342);
            using (var state = new MemoryStream())
            using (var writer = new BinaryWriter(state))
            using (var reader = new BinaryReader(state))
            {
                montage.ModNPC.SendExtraAI(writer);
                state.Position = 0;
                Main.netMode = NetmodeID.MultiplayerClient;
                awakeningReplica.ModNPC.ReceiveExtraAI(reader);
                Check((bool)typeof(NightmaresNucleus).GetProperty("IsAwakeningCinematicActive").GetValue(awakeningReplica.ModNPC)
                    && (int)typeof(NightmaresNucleus).GetField("_awakeningTicks", BindingFlags.Instance | BindingFlags.NonPublic)
                        .GetValue(awakeningReplica.ModNPC) == 342,
                    "a joining client resumes awakening at the authoritative frame");
                Main.netMode = NetmodeID.Server;
            }
            var getSweepSpeed = typeof(NightmaresNucleus).GetMethod("CalculateTwoFrontsSpeedMultiplier", BindingFlags.Static | BindingFlags.NonPublic);
            foreach (bool final in new[] { false, true })
            {
                int near = NightmareLaserBeam.GetRotationTicks(105, (float)getSweepSpeed.Invoke(null, new object[] { 500f, final }));
                int outer = NightmareLaserBeam.GetRotationTicks(105, (float)getSweepSpeed.Invoke(null, new object[] { 850f, final }));
                Check(near < 240 && outer > near && outer * 500 > near * 820,
                    "the joint sweep has a shorter arc and comparable tangential speed on outer platforms");
            }

            MethodInfo poisonActive = typeof(NightmarePoisonGasSystem).GetMethod("IsNucleusEyeAwake", BindingFlags.Static | BindingFlags.NonPublic);
            Check((bool)poisonActive.Invoke(null, null), "awake arena boss activates the poison hazard");
            Set(boss.ModNPC, "_deathSequenceStarted", true);
            Check(!(bool)poisonActive.Invoke(null, null), "death cinematic immediately disables the poison hazard");
            Set(boss.ModNPC, "_deathSequenceStarted", false); boss.Center = new Vector2(800, 800);
            Check(!(bool)poisonActive.Invoke(null, null), "an outside debug boss cannot activate the saved arena poison");
            movement = NightmareTerrainProbe.NativeMovementChecks.Run();
            Check(JsonSerializer.SerializeToElement(movement).GetProperty("routeComplete").GetBoolean(),
                "base jump and native collision can traverse the chamber ring and root bridge");
        }
        catch (Exception ex) { error = ex.ToString(); }
        finally
        {
            Main.netMode = mode;
            for (int i = 0; i < original.Length; i++) Main.npc[first + i] = original[i];
            for (int i = 0; i < originalPlayers.Length; i++) Main.player[i] = originalPlayers[i];
        }
        string path = Path.Combine(Main.SavePath, "nightmare-encounter-checks.json");
        ModLoader.TryGetMod("Luxcinder", out Mod arenaMod);
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        File.WriteAllText(path, JsonSerializer.Serialize(new {
            passed = passed.Count, success = error == null, error, movement,
            packageSha256 = Hash(File.ReadAllBytes(Path.Combine(Main.SavePath, "Mods", "Luxcinder.tmod"))),
            nebulaShaderSha256 = Hash(arenaMod.GetFileBytes("Assets/Shaders/NightmareNebula.xnb")),
            environmentShaderSha256 = Hash(arenaMod.GetFileBytes("Assets/Shaders/NightmareEnvironment.xnb")),
            checks = passed
        }));
        Mod.Logger.Info($"Nightmare encounter probe: {passed.Count} checks; success={error == null}; report={path}");
    }

    private static void CopyExtraAI(ModProjectile source, ModProjectile receiver)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        source.SendExtraAI(writer);
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        receiver.ReceiveExtraAI(reader);
    }
}

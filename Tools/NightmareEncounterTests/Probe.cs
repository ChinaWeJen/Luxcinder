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
            foreach (int childType in new[] { lairType, ModContent.NPCType<RottenSpore>(), ModContent.NPCType<EyeballBat>() })
            {
                NPC child = Create(first, childType);
                child.ai[childType == ModContent.NPCType<EyeballBat>() ? 3 : 1] = first + 1;
                Main.npc[first + 1].active = false;
                NPC spore = Create(first + 2, ModContent.NPCType<RottenSpore>()); spore.ai[1] = first;
                Main.netMode = NetmodeID.MultiplayerClient;
                child.velocity = new Vector2(3, 2);
                child.ModNPC.AI();
                Check(child.active && child.velocity == Vector2.Zero,
                    child.ModNPC.Name + " waits when a parent spawn packet has not arrived");
                Check(spore.active, child.ModNPC.Name + " cannot retire another entity on the client");
                Main.netMode = NetmodeID.Server;
                child.ModNPC.AI();
                Check(!child.active, child.ModNPC.Name + " retires an orphan on the server");
                if (childType == lairType)
                    Check(!spore.active, "lair server cleanup also retires its spores");
            }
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
}

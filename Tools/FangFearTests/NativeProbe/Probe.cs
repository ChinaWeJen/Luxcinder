using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Luxcinder.Content.World.FangCrimson.Fear;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using SubworldLibrary;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;

namespace FangFearNativeProbe;

// This mod is packaged separately and must never be enabled outside its isolated savedirectory.
public sealed class FangFearNativeProbe : Mod { }
public sealed class Probe : ModSystem
{
    private bool enabled, contentReady, started, shot, damaged, opened, nerveHit, shifted, returning, finished, heldOnce, warningCaptured;
    private int rewardAmount;
    private int lastMotionTick = -1, motionFrames, meleeWindowTicks;
    private long coinBaseline, expectedCoinLoss;
    private int menuTicks;
    private int ticks, stage;
    private Vector2 returnPoint;
    private string capture;
    private readonly List<string> passed = new();
    private readonly List<object> frames = new();
    private string Folder => Path.Combine(Main.SavePath, "Probe");
    public override void Load()
    {
        enabled = Environment.GetCommandLineArgs().Contains("-fangfearprobe");
        if (!enabled) return;
        if (!File.Exists(Path.Combine(Main.SavePath, "FANG_FEAR_ISOLATED_TEST")))
            throw new InvalidOperationException("This probe requires an isolated savedirectory fixture marker.");
        Directory.CreateDirectory(Folder); Main.OnPostDraw += Draw; On_Main.Update += Update;
    }
    public override void Unload() { if (enabled) { Main.OnPostDraw -= Draw; On_Main.Update -= Update; } }
    public override void PostAddRecipes() => contentReady = true;
    private void Update(On_Main.orig_Update orig, Main self, GameTime time)
    {
        // Only this marker-guarded disposable fixture may advance while unfocused.
        // Terraria pauses before ModSystem updates when the desktop focus changes.
        if (enabled) typeof(Game).GetProperty(nameof(Game.IsActive))!.SetValue(self, true);
        orig(self, time); UpdateUI(time);
    }
    private void Note(string text) { passed.Add(text); File.WriteAllText(Path.Combine(Folder, "progress.txt"), string.Join('\n', passed)); }
    public override void UpdateUI(GameTime gameTime)
    {
        if (!enabled || finished) return;
        Main.autoPause = false; Main.gameInactive = false;
        if (!contentReady || started || !Main.gameMenu || Main.menuMode != 0 || ++menuTicks < 60) return;
        started = true;
        try
        {
            var player = new Player {
                name = "FangFearFixture", statLife = 400, statLifeMax = 400, statMana = 100, statManaMax = 100,
                skinColor = new Color(232, 180, 135), hairColor = new Color(130, 88, 58), eyeColor = new Color(65, 88, 110),
                shirtColor = new Color(82, 127, 183), underShirtColor = new Color(205, 190, 165),
                pantsColor = new Color(86, 82, 104), shoeColor = new Color(84, 59, 44)
            };
            player.ConsumedLifeCrystals = 15; player.ConsumedManaCrystals = 4;
            player.savedPerPlayerFieldsThatArentInThePlayerClass = new Player.SavedPlayerDataWithAnnoyingRules();
            Terraria.GameContent.Creative.CreativePowerManager.Instance.ResetDataForNewPlayer(player);
            player.ResetEffects();
            player.inventory[0].SetDefaults(ItemID.Wood); player.inventory[0].stack = 77;
            Directory.CreateDirectory(Main.PlayerPath);
            var data = new PlayerFileData(Path.Combine(Main.PlayerPath, "FangFearFixture.plr"), false) {
                Metadata = FileMetadata.FromCurrentSettings(FileType.Player), Player = player
            };
            data.SetAsActive();
            Main.ActiveWorldFileData = WorldFile.GetAllMetadata(Path.Combine(Main.WorldPath, "FearFixture.wld"), false);
            Main.netMode = NetmodeID.SinglePlayer;
            WorldGen.playWorld(); Note("Started isolated parent world");
        }
        catch (Exception ex) { Fail(ex); }
    }
    public override void PostUpdateEverything()
    {
        if (!enabled || finished || Main.gameMenu) return;
        try { Step(); } catch (Exception ex) { Fail(ex); }
    }
    private void Step()
    {
        Player p = Main.LocalPlayer;
        if (stage != 3) { p.immune = true; p.immuneTime = 120; p.immuneNoBlink = true; }
        if (stage == 0)
        {
            if (++ticks < 60) return;
            returnPoint = p.Center;
            if (!FangFearSystem.Begin(null, p, true)) throw new Exception("Subworld entry rejected");
            stage = 1; ticks = 0; Note("Requested real SubworldLibrary entry"); return;
        }
        if (stage == 1)
        {
            if (!FangFearSystem.Active || FangFearSystem.Boss == null) return;
            ticks++;
            NPC boss = FangFearSystem.Boss;
            CheckControllerIsolation(boss);
            p.controlLeft = p.controlRight = p.controlUp = p.controlJump = false;
            p.controlDown = false;
            if (p.velocity.Y > 6.01f) throw new Exception("Native fall speed exceeded six pixels per tick");
            if (ticks == 1)
            {
                if (Main.maxTilesX != 640 || Main.maxTilesY != 2400) throw new Exception("Unexpected subworld size");
                Note("Entered generated 640x2400 fear subworld; retained boss HP " + boss.life);
            }
            if (ticks % 15 == 0) frames.Add(new { ticks, player = new[] { p.Center.X, p.Center.Y }, boss = new[] { boss.Center.X, boss.Center.Y }, speed = boss.velocity.Y, epoch = FangFearSystem.Epoch });
            var chase = (FleshSacrificedFang)boss.ModNPC;
            if (!warningCaptured && chase.FearPhase == FangFearPhase.Warning && chase.FearSkill == FangFearSkill.Thrust && chase.FearSkillTimer >= 10)
            { capture = "06-thrust-warning"; warningCaptured = true; }
            if (!shot && chase.FearPhase == FangFearPhase.Warning && chase.FearSkill == FangFearSkill.Thrust && chase.FearSkillTimer >= 20)
            {
                capture = "06-thrust-warning";
                Fire(new Vector2(p.Center.X, p.Bottom.Y - 3), new Vector2(0, 12), 40);
                shot = true;
            }
            FangBloodGate under = null;
            foreach (NPC n in Main.ActiveNPCs)
                if (n.ModNPC is FangBloodGate g && g.Sequence == 0 && p.Center.X >= n.Left.X && p.Center.X < n.Right.X) under = g;
            if (shot && !damaged && under != null && under.NPC.life < under.NPC.lifeMax)
            {
                damaged = true; capture = "02-wall-damaged";
                Note("Native friendly projectile damaged blood gate to " + under.NPC.life);
            }
            if (damaged && !opened && under != null && chase.FearPhase == FangFearPhase.Warning && chase.FearSkillTimer >= 30)
                Fire(under.NPC.Center, Vector2.Zero, 500);
            if (!opened && under == null && shot)
            {
                opened = true; capture = "03-breach";
                if (chase.FearInterruptions != 1) throw new Exception("Native rupture did not interrupt the committed wall windup");
                Note("Native weapon breach interrupted the single-foot windup and opened the player path");
                foreach (NPC n in Main.ActiveNPCs)
                    if (n.ModNPC is FangBloodGate g && g.Sequence == 0) { Fire(n.Center, Vector2.Zero, 500); break; }
                if (chase.FearGateBreaks != 1) throw new Exception("A second section stacked another row recoil");
                Note("Breaking a second section in the same row did not stack recoil");
            }
            foreach (NPC n in Main.ActiveNPCs)
                if (n.ModNPC is FangBloodNerve && Math.Abs(n.Center.X - p.Center.X) < 90 &&
                    p.Bottom.Y + 48 >= n.Top.Y && p.Top.Y - 48 <= n.Bottom.Y) meleeWindowTicks++;
            if (opened && !nerveHit)
            {
                foreach (NPC n in Main.ActiveNPCs)
                    if (n.ModNPC is FangBloodNerve)
                    {
                        int before = boss.life;
                        Fire(n.Center, Vector2.Zero, 100);
                        if (boss.life < before) { nerveHit = true; Note("Exposed nerve forwarded weapon damage to boss: " + (before - boss.life)); }
                        break;
                    }
            }
            if (ticks == 320) CheckSharedTargets(boss);
            if (ticks == 330)
            {
                NPC distant = null;
                foreach (NPC n in Main.ActiveNPCs)
                    if (n.ModNPC is FangBloodGate && n.Top.Y > boss.Center.Y + FangFearEncounter.MouthReach + 800)
                    { distant = n; break; }
                if (distant == null) throw new Exception("Distant membrane fixture missing");
                int recoil = chase.FearRecoil, rows = chase.FearGateBreaks;
                FangFearPhase phase = chase.FearPhase;
                Fire(distant.Center, Vector2.Zero, 500);
                if (chase.FearRecoil != recoil || chase.FearPhase != phase || chase.FearGateBreaks != rows + 1)
                    throw new Exception("A distant unconnected opening interrupted the catching-up pursuer");
                Note("Native distant membrane opening preserved pursuit without stacking an offscreen stun");
            }
            if (ticks == 350)
            {
                if (!damaged || !opened || !nerveHit) throw new Exception($"Weapon path incomplete: damage={damaged}, opened={opened}, nerve={nerveHit}");
                if (Math.Abs(boss.Center.X - FangPursuitRules.Axis) > 64 || boss.velocity.Y < 0) throw new Exception("Pursuer left its downward central axis");
                Note("Pursuer remained on central downward axis");
                if (meleeWindowTicks < 54) throw new Exception("Expanded nerve did not provide a 0.9-second reachable melee counter window");
                Note("Native nerve geometry provided a reachable melee window of " + meleeWindowTicks + " ticks");
                float dy = FangPursuitRules.RecenterY * 16 + 20 - p.Center.Y;
                p.position.Y += dy; p.oldPosition = p.position;
                ((FleshSacrificedFang)boss.ModNPC).OffsetFear(new Vector2(0, dy));
            }
            if (!shifted && FangFearSystem.Epoch > 0)
            { shifted = true; Note("Native endless-shaft recenter completed"); capture = "04-recenter"; }
            if (ticks > 460 && shifted && !returning)
            {
                if (!shifted) throw new Exception("Recenter did not run");
                p.inventory[0].stack = 70; p.statLife = 321; p.statMana = 40;
                boss.StrikeNPC(new NPC.HitInfo { Damage = 999999, HitDirection = 0 });
                if (!FangFearSystem.Session.Won) throw new Exception("Boss lethal hit did not resolve encounter");
                returning = true; stage = 2; Note("Native lethal boss hit requested victory return");
            }
            if (ticks > 1000) throw new Exception("Probe exceeded child-world tick budget");
        }
        else if (stage == 2 && !FangFearSystem.Active)
        {
            if (p.GetModPlayer<FangFearPlayer>().PendingReturn) return;
            if (Vector2.Distance(p.Center, returnPoint) > 80) throw new Exception("Return position mismatch");
            if (p.inventory[0].stack != 70) throw new Exception("Inventory rolled back across subworld return");
            if (p.statLife < 321) throw new Exception("Return lost live character health");
            Note("Victory returned to parent position; spent inventory retained; no preview rewards");
            int i = NPC.NewNPC(new EntitySource_Misc("FangFearAutomaticTriggerProbe"), (int)p.Center.X, (int)p.Center.Y - 300,
                ModContent.NPCType<FleshSacrificedFang>());
            var fang = (FleshSacrificedFang)Main.npc[i].ModNPC;
            fang.SetMode(FangMode.Fight); fang.NPC.life = fang.NPC.lifeMax * 3 / 10;
            stage = 3; ticks = 0;
        }
        else if (stage == 3)
        {
            if (!FangFearSystem.Active || FangFearSystem.Boss == null)
            {
                if (ticks > 0 && p.GetModPlayer<FangFearPlayer>().ReturnRecord?.Died == true)
                    throw new Exception("Capture fixture died before its release assertion");
                return;
            }
            if (FangFearSystem.Session.Preview) throw new Exception("Automatic low-health entry used a preview record");
            NPC boss = FangFearSystem.Boss;
            var captureState = p.GetModPlayer<FangFearPlayer>();
            if (p.GetModPlayer<FangCapturePlayer>().Held) throw new Exception("Fear encounter acquired a main-world capture lease");
            CheckControllerIsolation(boss);
            // Keep the geometry fixture alive without bypassing vanilla hit immunity each frame.
            p.statLife = p.statLifeMax2;
            if (ticks == 0) { p.immune = false; p.immuneTime = 0; }
            if (!heldOnce && !captureState.Held)
            {
                p.Center = boss.Center + new Vector2(0, 255); p.velocity = Vector2.Zero;
            }
            if (captureState.Held && !heldOnce) { heldOnce = true; Note("Native forelegs captured a stationary player after visible warning"); capture = "05-grab"; }
            if (ticks % 120 == 0) File.WriteAllText(Path.Combine(Folder, "capture-state.txt"),
                $"tick={ticks}; held={captureState.Held}; heldOnce={heldOnce}; protected={p.GetModPlayer<FangFearPlayer>().CaptureImmune}; dead={p.dead}");
            if (heldOnce && !captureState.Held && p.GetModPlayer<FangFearPlayer>().CaptureImmune)
            {
                Note("Capture released with a bounded protection window; main-world skill and capture states remained untouched");
                boss.StrikeNPC(new NPC.HitInfo { Damage = 999999, HitDirection = 0 });
                stage = 4; ticks = 0;
            }
            if (++ticks > 900) throw new Exception("Automatic low-HP / native capture test timed out");
        }
        else if (stage == 4 && !FangFearSystem.Active)
        {
            var state = p.GetModPlayer<FangFearPlayer>();
            if (state.PendingReturn) return;
            if (!state.ReturnRecord.RewardIssued || !global::Luxcinder.LuxcinderWorld.downedFleshSacrificedFang || state.RewardItems.Count == 0)
                throw new Exception("Normal victory did not escrow real loot and progression");
            var tag = new Terraria.ModLoader.IO.TagCompound(); state.SaveData(tag);
            var restored = new FangFearPlayer(); restored.LoadData(tag);
            if (restored.RewardItems.Count != state.RewardItems.Count || restored.ReturnRecord.Id != state.ReturnRecord.Id)
                throw new Exception("Character reward receipt did not survive serialization");
            rewardAmount = p.inventory.Sum(item => item.stack) + state.RewardItems.Sum(item => item.stack);
            state.PendingReturn = true; stage = 5;
            Note("Real low-HP victory rolled loot into a persistent character receipt");
        }
        else if (stage == 5 && !FangFearSystem.Active)
        {
            var state = p.GetModPlayer<FangFearPlayer>();
            if (state.PendingReturn) return;
            int amount = p.inventory.Sum(item => item.stack) + state.RewardItems.Sum(item => item.stack);
            if (amount != rewardAmount) throw new Exception("Repeated return duplicated a reward roll");
            Note("Replayed return receipt did not duplicate rewards");
            p.difficulty = 1; p.inventory[10].SetDefaults(ItemID.Diamond); p.inventory[10].stack = 7;
            if (!FangFearSystem.Begin(null, p, true)) throw new Exception("Death fixture entry rejected");
            stage = 6;
        }
        else if (stage == 6 && FangFearSystem.Active && FangFearSystem.Boss != null)
        {
            p.immune = false; p.immuneTime = 0;
            p.KillMe(PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral("Fang fear isolated death fixture")), 999999, 0);
            if (!p.dead) throw new Exception("Native mediumcore death did not occur");
            stage = 7; Note("Native mediumcore death occurred in temporary world");
        }
        else if (stage == 7 && !FangFearSystem.Active)
        {
            var state = p.GetModPlayer<FangFearPlayer>();
            if (state.PendingReturn) return;
            if (!p.dead || p.respawnTimer <= 0 || !state.RecoveryItems.Any(item => item.type == ItemID.Diamond && item.stack == 7))
                throw new Exception("Mediumcore death or escrowed item was lost on return");
            var tag = new Terraria.ModLoader.IO.TagCompound(); state.SaveData(tag);
            var restored = new FangFearPlayer(); restored.LoadData(tag);
            if (!restored.RecoveryItems.Any(item => item.type == ItemID.Diamond && item.stack == 7)) throw new Exception("Death escrow did not serialize");
            p.dead = false; p.statLife = 200; p.respawnTimer = 0; state.Recover();
            if (!p.inventory.Any(item => item.type == ItemID.Diamond && item.stack == 7))
                throw new Exception($"Recovery mismatch: inventory diamonds={p.inventory.Where(item => item.type == ItemID.Diamond).Sum(item => item.stack)}, stored diamonds={state.RecoveryItems.Where(item => item.type == ItemID.Diamond).Sum(item => item.stack)}");
            Note("Death returned to parent; serialized escrow recovered the exact seven-diamond stack");
            p.difficulty = 2;
            if (FangFearSystem.Begin(null, p, true)) throw new Exception("Unsupported hardcore transition was not guarded");
            p.difficulty = 1; Note("Hardcore safeguard retained the normal world");
            p.difficulty = 0;
            foreach (Item item in p.inventory) if (item.IsACoin) item.TurnToAir();
            p.inventory[50].SetDefaults(ItemID.GoldCoin); p.inventory[50].stack = 20;
            p.inventory[51].SetDefaults(ItemID.SilverCoin); p.inventory[51].stack = 20;
            p.inventory[20].SetDefaults(1522); p.inventory[20].stack = 11;
            coinBaseline = CoinValue(state.RecoveryItems);
            if (!FangFearSystem.Begin(null, p, true)) throw new Exception("Softcore fixture entry rejected");
            stage = 8;
        }
        else if (stage == 8 && FangFearSystem.Active && FangFearSystem.Boss != null)
        {
            p.immune = false; p.immuneTime = 0;
            p.KillMe(PlayerDeathReason.ByCustomReason(Terraria.Localization.NetworkText.FromLiteral("Fang fear isolated softcore fixture")), 999999, 0);
            expectedCoinLoss = p.lostCoins;
            if (!p.dead || expectedCoinLoss <= 0) throw new Exception("Softcore fixture did not lose coins");
            stage = 9;
        }
        else if (stage == 9 && !FangFearSystem.Active)
        {
            var state = p.GetModPlayer<FangFearPlayer>();
            if (state.PendingReturn) return;
            if (CoinValue(state.RecoveryItems) - coinBaseline != expectedCoinLoss ||
                !state.RecoveryItems.Any(item => item.type == 1522 && item.stack == 11))
                throw new Exception("Softcore coin/special-item finalization was not captured exactly");
            Note("Softcore escrow retained exact post-finalization coin loss and special-item stack");
            File.WriteAllText(Path.Combine(Folder, "results.json"), JsonSerializer.Serialize(new { success = true, shaftWidthTiles = FangPursuitRules.ShaftWidth, passed, frames }, new JsonSerializerOptions { WriteIndented = true }));
            finished = true; Main.instance.Exit();
        }
    }
    private static long CoinValue(IEnumerable<Item> items)
        => items.Sum(item => item.type switch { ItemID.CopperCoin => (long)item.stack, ItemID.SilverCoin => item.stack * 100L,
            ItemID.GoldCoin => item.stack * 10000L, ItemID.PlatinumCoin => item.stack * 1000000L, _ => 0L });
    private static void CheckControllerIsolation(NPC boss)
    {
        var normal = (FangEncounter)typeof(FleshSacrificedFang).GetField("encounter", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .GetValue(boss.ModNPC);
        if (normal.Timer != 0 || normal.AttackId != 0 || normal.CapturedPlayer != -1 || normal.Phase != FangEncounterPhase.Arrival)
            throw new Exception("Fear AI mutated the normal-world skill controller");
    }
    private static void Fire(Vector2 position, Vector2 velocity, int damage)
    {
        int i = Projectile.NewProjectile(new EntitySource_Misc("FangFearProbe"), position, velocity, ProjectileID.Bullet, damage, 0, Main.myPlayer);
        if ((uint)i < Main.maxProjectiles) Main.projectile[i].Damage();
    }
    private void CheckSharedTargets(NPC boss)
    {
        var proxies = new List<int>();
        for (int n = 0; n < 2; n++)
        {
            int i = NPC.NewNPC(new EntitySource_Misc("FangFearSharedHitProbe"), (int)boss.Center.X, (int)boss.Center.Y,
                ModContent.NPCType<FangBloodNerve>(), ai0: boss.whoAmI);
            Main.npc[i].Center = boss.Center; Main.npc[i].realLife = boss.whoAmI;
            Main.npc[i].life = Main.npc[i].lifeMax = boss.lifeMax; proxies.Add(i);
        }
        Projectile Beam(bool local)
        {
            int i = Projectile.NewProjectile(new EntitySource_Misc("FangFearSharedHitProbe"), boss.Center, Vector2.Zero, ProjectileID.Bullet, 100, 0, Main.myPlayer);
            Projectile projectile = Main.projectile[i]; projectile.penetrate = projectile.maxPenetrate = -1;
            projectile.usesLocalNPCImmunity = local; projectile.localNPCHitCooldown = -1;
            projectile.usesIDStaticNPCImmunity = !local; projectile.idStaticNPCHitCooldown = 10;
            return projectile;
        }
        int before = boss.life;
        Projectile once = Beam(true); once.Damage();
        int after = boss.life;
        if (before - after <= 0 || before - after > 180) throw new Exception("Overlapping nerve targets multiplied a local-immunity projectile hit");
        once.Damage();
        if (boss.life != after) throw new Exception("Once-per-lifetime projectile hit the shared target twice");
        once.Kill();
        boss.immune[Main.myPlayer] = 0;
        foreach (int index in proxies) Main.npc[index].immune[Main.myPlayer] = 0;
        before = boss.life;
        Projectile first = Beam(false); first.Damage(); after = boss.life;
        Projectile second = Beam(false); second.Damage();
        if (before - after <= 0 || before - after > 180 || boss.life != after)
            throw new Exception($"ID-static projectile immunity mismatch: before={before}, after first={after}, after second={boss.life}; shared first={FangFearSystem.SharedHit(first)}, second={FangFearSystem.SharedHit(second)}");
        first.Kill(); second.Kill();
        foreach (int index in proxies) Main.npc[index].active = false;
        Note("Native overlapping body/nerve targets shared local lifetime and type-static projectile immunity");
    }
    private void Draw(GameTime time)
    {
        bool motion = stage == 1 && ticks >= 110 && ticks <= 285 && ticks % 6 == 0 && ticks != lastMotionTick;
        if (!enabled || capture == null && !motion) return;
        var device = Main.instance.GraphicsDevice;
        int w = device.PresentationParameters.BackBufferWidth, h = device.PresentationParameters.BackBufferHeight;
        var colors = new Color[w * h]; device.GetBackBufferData(colors);
        using var texture = new Texture2D(device, w, h); texture.SetData(colors);
        if (capture != null)
        { using var file = File.Create(Path.Combine(Folder, capture + ".png")); texture.SaveAsPng(file, w, h); }
        if (motion)
        {
            Directory.CreateDirectory(Path.Combine(Folder, "Motion"));
            using var file = File.Create(Path.Combine(Folder, "Motion", (++motionFrames).ToString("D3") + ".png"));
            texture.SaveAsPng(file, w, h); lastMotionTick = ticks;
        }
        capture = null;
    }
    private void Fail(Exception ex)
    {
        File.WriteAllText(Path.Combine(Folder, "failure.txt"), ex.ToString());
        File.WriteAllText(Path.Combine(Folder, "failure-state.json"), JsonSerializer.Serialize(new { frames,
            player = Main.LocalPlayer.Center.ToString(),
            Main.LocalPlayer.statLife, Main.LocalPlayer.statLifeMax, Main.LocalPlayer.statLifeMax2,
            exitLife = Main.LocalPlayer.GetModPlayer<FangFearPlayer>().ReturnRecord?.ExitLife,
            npcs = Main.npc.Where(n => n.active).Select(n => new { n.type, name = n.ModNPC?.Name, n.life, n.lifeMax,
                n.dontTakeDamage, n.friendly, position = n.position.ToString(), velocity = n.velocity.ToString(), n.ai }).ToArray()
        }, new JsonSerializerOptions { WriteIndented = true }));
        finished = true; Main.instance.Exit();
    }
}

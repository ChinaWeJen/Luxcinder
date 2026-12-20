using System;
using System.Collections.Generic;
using System.Linq;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
// using SubworldLibrary;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.IO;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.FangCrimson.Fear;

public sealed class FangFearSystem : ModSystem
{
    internal static FangFearSession Session { get; private set; }
    // 子世界接入已停用：不再通过 SubworldLibrary 切换世界，避免加载世界打断战斗。
    internal static bool Active => false;
    internal static bool Running => Active && Session?.Valid == true && !Session.Won && endTicks == 0;
    internal static long ShiftPixels { get; private set; }
    internal static int Epoch { get; private set; }
    internal static int Clock { get; private set; }
    internal static int BossIndex { get; private set; } = -1;
    internal static Player CollectingRewardFor;
    internal static ModKeybind TearKey { get; private set; }
    private static int readyTicks, endTicks, emptyTicks;
    private static bool loaded;
    private static readonly HashSet<long> OpenSegments = new();
    private static readonly HashSet<int> BreachedRows = new();
    private static readonly Dictionary<int, Rectangle> PendingNerves = new();
    private static readonly HashSet<string> Completed = new();
    private static readonly Dictionary<(int slot, ulong generation), ulong> ProjectileReceipts = new();
    private static readonly Dictionary<int, ulong> MeleeReceipts = new();
    private static readonly Dictionary<int, ulong> StaticProjectileReceipts = new();
    internal static NPC Boss => (uint)BossIndex < Main.maxNPCs && Main.npc[BossIndex].active ? Main.npc[BossIndex] : null;

    public override bool IsLoadingEnabled(Mod mod) => global::Luxcinder.Content.NPCs.Bosses.BossContentAvailability.FleshSacrificedFang;
    public override void Load() { if (!Main.dedServ) TearKey = KeybindLoader.RegisterKeybind(Mod, "FangTear", "V"); }
    public override void Unload() { TearKey = null; Session = null; /* FangFearSubworld.ResetTemplate(); */ }
    public override void ClearWorld()
    {
        Completed.Clear(); OpenSegments.Clear(); BreachedRows.Clear(); PendingNerves.Clear(); ProjectileReceipts.Clear(); MeleeReceipts.Clear(); StaticProjectileReceipts.Clear();
        FangFearItemEscrow.ClearPending();
        ShiftPixels = 0; Epoch = Clock = readyTicks = endTicks = emptyTicks = 0; BossIndex = -1; loaded = false;
        // The library's copy callbacks replace Session after world data is cleared.
    }
    public override void OnWorldUnload() { loaded = false; CollectingRewardFor = null; }
    internal static void SetSession(FangFearSession session) => Session = session;
    internal static void OnFearWorldLoaded() { loaded = true; readyTicks = 60; }
    internal static bool Begin(NPC boss, Player player, bool preview = false)
    {
        // 子世界入口已停用：以下原 SubworldLibrary 进入流程整体注释。
        // 该流程会 Main.gameMenu = true -> 保存主世界 -> WorldGen.clearWorld -> 生成恐惧世界，
        // 期间游戏停更，战斗会被打断。保留签名供 Boss 与调试命令调用，直接返回失败。
        /*
        if (Main.netMode != NetmodeID.SinglePlayer || SubworldSystem.AnyActive() || player.dead || player.difficulty == 2) return false;
        var record = new FangFearSession {
            ParentWorld = Main.ActiveWorldFileData.UniqueId.ToString(), ReturnCenter = player.Center,
            Life = Math.Max(1, boss?.life ?? FleshSacrificedFang.ClassicLife * 3 / 10),
            MaximumLife = Math.Max(1, boss?.lifeMax ?? FleshSacrificedFang.ClassicLife),
            Seed = Main.rand.Next(), Preview = preview
        };
        Session = record;
        var state = player.GetModPlayer<FangFearPlayer>();
        state.ReturnRecord = record; state.PendingReturn = true;
        if (!SubworldSystem.Enter<FangFearSubworld>())
        { state.PendingReturn = false; state.ReturnRecord = null; Session = null; return false; }
        if (boss != null) boss.active = false;
        return true;
        */
        return false;
    }

    public override void PostUpdateEverything()
    {
        if (Main.netMode != NetmodeID.SinglePlayer || Main.gameMenu) return;
        FangFearItemEscrow.CaptureDeathDrops();
        if (!Active) { HandleReturn(Main.LocalPlayer); return; }
        if (!loaded) return;
        if (Session?.Valid != true) { /* SubworldSystem.Exit(); */ return; }
        Player player = Main.LocalPlayer;
        if (endTicks > 0) { if (--endTicks == 0) /* SubworldSystem.Exit(); */ return; }
        if (player.dead)
        {
            Session.Died = true; Session.RespawnTicks = Math.Max(60, player.respawnTimer);
            PreparePlayerReturn(); endTicks = 2; return;
        }
        if (!player.active) { if (++emptyTicks > 300) /* SubworldSystem.Exit(); */ return; }
        emptyTicks = 0;
        if (readyTicks > 0) { readyTicks--; return; }
        Clock++;
        if (Boss == null)
        {
            if (BossIndex >= 0) { PreparePlayerReturn(); endTicks = 30; return; }
            Vector2 spawn = player.Center - new Vector2(0, FangFearEncounter.MouthReach + FangPursuitRules.StartingGap);
            int index = NPC.NewNPC(new EntitySource_Misc("FangFear"), (int)FangPursuitRules.Axis, (int)spawn.Y,
                ModContent.NPCType<FleshSacrificedFang>(), Target: player.whoAmI);
            if ((uint)index >= Main.maxNPCs) { PreparePlayerReturn(); endTicks = 2; return; }
            BossIndex = index; Main.npc[index].Center = new Vector2(FangPursuitRules.Axis, spawn.Y);
            ((FleshSacrificedFang)Main.npc[index].ModNPC).BeginFear(Session.Life, Session.MaximumLife);
        }
        EnsureGates(player);
        foreach (var pending in PendingNerves)
        {
            Rectangle box = pending.Value;
            float x = Math.Abs(player.Center.X - box.Left) < Math.Abs(player.Center.X - box.Right) ? box.Left + 20 : box.Right - 20;
            int nerve = NPC.NewNPC(new EntitySource_Misc("FangBloodNerve"), (int)x, box.Bottom + 160,
                ModContent.NPCType<FangBloodNerve>(), ai0: BossIndex);
            if ((uint)nerve < Main.maxNPCs) Main.npc[nerve].Center = new Vector2(x, box.Bottom + 160);
        }
        PendingNerves.Clear();
        if (Clock % 120 == 0)
        {
            foreach (var key in ProjectileReceipts.Keys.ToArray())
                if (!Main.projectile[key.slot].active || Main.projectile[key.slot].GetGlobalProjectile<FangFearProjectileIdentity>().Generation != key.generation ||
                    Main.GameUpdateCount >= ProjectileReceipts[key]) ProjectileReceipts.Remove(key);
            foreach (int key in MeleeReceipts.Keys.ToArray())
                if (Main.GameUpdateCount >= MeleeReceipts[key]) MeleeReceipts.Remove(key);
            foreach (int key in StaticProjectileReceipts.Keys.ToArray())
                if (Main.GameUpdateCount >= StaticProjectileReceipts[key]) StaticProjectileReceipts.Remove(key);
        }
        if (player.Center.Y >= FangPursuitRules.RecenterY * 16f && Boss?.ModNPC is FleshSacrificedFang fang && fang.CanShiftFear)
            Recenter(player, fang);
    }

    private static long SegmentKey(int sequence, int segment) => (long)sequence * FangPursuitRules.Segments + segment;
    private static void EnsureGates(Player player)
    {
        int first = FangPursuitRules.FirstGate(player.Center.Y - 96f, ShiftPixels);
        for (int sequence = first; sequence <= first + 2 && sequence < FangPursuitRules.ChaseChambers; sequence++)
            for (int segment = 0; segment < FangPursuitRules.Segments; segment++)
            {
                if (!FangFearTerrain.HasMembrane(sequence, segment) || OpenSegments.Contains(SegmentKey(sequence, segment))) continue;
                bool exists = false;
                foreach (NPC existing in Main.ActiveNPCs)
                    if (existing.ModNPC is FangBloodGate gate && gate.Sequence == sequence && gate.Segment == segment)
                    { exists = true; break; }
                if (exists) continue;
                Rectangle bounds = FangPursuitRules.GateBounds(sequence, segment, ShiftPixels);
                if (bounds.Top < player.Center.Y - 240 || bounds.Top > player.Center.Y + 2500) continue;
                int index = NPC.NewNPC(new EntitySource_Misc("FangBloodGate"), bounds.Center.X, bounds.Top, ModContent.NPCType<FangBloodGate>(),
                    ai0: sequence, ai1: segment);
                if ((uint)index < Main.maxNPCs)
                { Main.npc[index].width = bounds.Width; Main.npc[index].position = new Vector2(bounds.X, bounds.Y); }
            }
        foreach (NPC npc in Main.ActiveNPCs)
            if ((npc.ModNPC is FangBloodGate || npc.ModNPC is FangBloodNerve) && npc.Bottom.Y < player.Center.Y - 1200) npc.active = false;
        if (OpenSegments.Count > 256) OpenSegments.RemoveWhere(key => key / FangPursuitRules.Segments < first - 8);
        if (BreachedRows.Count > 64) BreachedRows.RemoveWhere(row => row < first - 8);
    }

    internal static void Open(FangBloodGate gate)
    {
        if (!Running || !OpenSegments.Add(SegmentKey(gate.Sequence, gate.Segment))) return;
        Rectangle box = FangPursuitRules.GateBounds(gate.Sequence, gate.Segment, ShiftPixels);
        bool first = BreachedRows.Add(gate.Sequence);
        if (first) FangFearArt.Rupture(new Vector2(box.Center.X, box.Top));
        if (first || PendingNerves.ContainsKey(gate.Sequence))
            if (!PendingNerves.TryGetValue(gate.Sequence, out Rectangle previous) || Math.Abs(box.Center.X - Main.LocalPlayer.Center.X) < Math.Abs(previous.Center.X - Main.LocalPlayer.Center.X))
                PendingNerves[gate.Sequence] = box;
    }
    internal static void EraseResidual(FangBloodGate gate)
    { OpenSegments.Add(SegmentKey(gate.Sequence, gate.Segment)); gate.NPC.active = false; }

    internal static bool SharedHit(Projectile projectile)
    {
        var key = (projectile.whoAmI, projectile.GetGlobalProjectile<FangFearProjectileIdentity>().Generation);
        if (ProjectileReceipts.TryGetValue(key, out ulong until) && Main.GameUpdateCount < until) return false;
        if (projectile.usesIDStaticNPCImmunity)
            return !StaticProjectileReceipts.TryGetValue(projectile.type, out until) || Main.GameUpdateCount >= until;
        if (projectile.usesLocalNPCImmunity && projectile.localNPCHitCooldown != -2 ||
            projectile.maxPenetrate == 1 && !projectile.appliesImmunityTimeOnSingleHits) return true;
        return !MeleeReceipts.TryGetValue(projectile.owner, out until) || Main.GameUpdateCount >= until;
    }
    internal static void NoteSharedHit(Projectile projectile)
    {
        int cooldown = projectile.usesIDStaticNPCImmunity ? projectile.idStaticNPCHitCooldown :
            projectile.usesLocalNPCImmunity && projectile.localNPCHitCooldown != -2 ? projectile.localNPCHitCooldown : 10;
        ulong until = cooldown < 0 ? ulong.MaxValue : Main.GameUpdateCount + (ulong)Math.Clamp(cooldown, 1, 600);
        ProjectileReceipts[(projectile.whoAmI, projectile.GetGlobalProjectile<FangFearProjectileIdentity>().Generation)] = until;
        if (projectile.usesIDStaticNPCImmunity) StaticProjectileReceipts[projectile.type] = until;
        else if ((!projectile.usesLocalNPCImmunity || projectile.localNPCHitCooldown == -2) &&
            (projectile.maxPenetrate != 1 || projectile.appliesImmunityTimeOnSingleHits)) MeleeReceipts[projectile.owner] = until;
    }
    internal static bool SharedMelee(Player player) => !MeleeReceipts.TryGetValue(player.whoAmI, out ulong until) || Main.GameUpdateCount >= until;
    internal static void NoteSharedMelee(Player player)
        => MeleeReceipts[player.whoAmI] = Math.Max(MeleeReceipts.GetValueOrDefault(player.whoAmI), Main.GameUpdateCount + 6);

    internal static void Win()
    {
        if (!Running) return;
        Session.Won = true;
        PreparePlayerReturn(); endTicks = 72;
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is FangBloodGate || npc.ModNPC is FangBloodNerve) npc.active = false;
    }
    internal static float VictoryFade => Active && Session?.Won == true ? Math.Clamp((48 - endTicks) / 48f, 0, 1) : 0;
    internal static void PreparePlayerReturn()
    {
        if ((!Active && !loaded) || Session?.Valid != true || Main.netMode != NetmodeID.SinglePlayer) return;
        FangFearItemEscrow.CaptureDeathDrops();
        var player = Main.LocalPlayer;
        Session.ExitLife = player.statLife; Session.ExitMana = player.statMana;
        Session.Died |= player.dead;
        var state = player.GetModPlayer<FangFearPlayer>(); state.ReturnRecord = Session; state.PendingReturn = true;
    }
    internal static void Exit()
    {
        if (!Active || Main.netMode != NetmodeID.SinglePlayer) return;
        PreparePlayerReturn(); endTicks = 1;
    }

    private static void Recenter(Player player, FleshSacrificedFang fang)
    {
        Vector2 delta = new(0, -FangPursuitRules.RecenterTiles * 16f);
        player.position += delta; player.oldPosition += delta; player.fallStart = (int)(player.position.Y / 16f);
        Main.screenPosition += delta;
        fang.OffsetFear(delta);
        foreach (NPC npc in Main.ActiveNPCs)
            if (npc.ModNPC is FangBloodGate || npc.ModNPC is FangBloodNerve) { npc.position += delta; npc.oldPosition += delta; }
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.aiStyle == ProjAIStyleID.Hook) { projectile.Kill(); continue; }
            projectile.position += delta; projectile.oldPosition += delta;
            for (int i = 0; i < projectile.oldPos.Length; i++) if (projectile.oldPos[i] != Vector2.Zero) projectile.oldPos[i] += delta;
        }
        foreach (Item item in Main.ActiveItems) { item.position += delta; item.oldPosition += delta; }
        ShiftPixels += FangPursuitRules.RecenterTiles * 16L; Epoch++;
        player.GetModPlayer<FangFearPlayer>().ResetSweep();
    }

    private static void HandleReturn(Player player)
    {
        var state = player.GetModPlayer<FangFearPlayer>();
        FangFearSession record = state.ReturnRecord;
        if (!state.PendingReturn || record?.Valid != true || Main.ActiveWorldFileData.UniqueId.ToString() != record.ParentWorld) return;
        Vector2 center = FindReturn(player, record.ReturnCenter);
        player.Teleport(center - player.Size * .5f, TeleportationStyleID.RodOfDiscord);
        player.velocity = Vector2.Zero; player.fullRotation = 0; player.fallStart = (int)(player.position.Y / 16);
        if (record.Died) { player.dead = true; player.statLife = 0; player.respawnTimer = Math.Max(60, record.RespawnTicks); }
        else
        {
            player.statLife = Math.Clamp(record.ExitLife > 0 ? record.ExitLife : player.statLife, 1, player.statLifeMax2);
            player.statMana = Math.Clamp(record.ExitMana, 0, player.statManaMax2);
            player.immune = true; player.immuneTime = Math.Max(player.immuneTime, 90);
        }
        if (record.Won && !record.Preview && !record.RewardIssued && !Completed.Contains(record.Id))
        {
            if (!CollectReward(player, center)) return;
            record.RewardIssued = true; Completed.Add(record.Id);
            LuxcinderWorld.downedFleshSacrificedFang = true;
        }
        state.PendingReturn = false; Session = null;
        Player.SavePlayer(Main.ActivePlayerFileData);
        WorldFile.SaveWorld();
        Main.NewText(Language.GetTextValue(record.Won ? "Mods.Luxcinder.FangFear.ReturnWon" : "Mods.Luxcinder.FangFear.Returned"), 230, 190, 160);
    }
    private static Vector2 FindReturn(Player player, Vector2 original)
    {
        for (int r = 0; r <= 20; r++)
            for (int dx = -r; dx <= r; dx++)
                for (int dy = -r; dy <= r; dy++)
                {
                    if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                    Vector2 center = original + new Vector2(dx, dy) * 16f;
                    if (WorldGen.InWorld((int)(center.X / 16), (int)(center.Y / 16), 10) && !Collision.SolidCollision(center - player.Size * .5f, player.width, player.height)) return center;
                }
        return new Vector2(Main.spawnTileX * 16 + 8, Main.spawnTileY * 16 - 32);
    }
    private static bool CollectReward(Player player, Vector2 center)
    {
        int i = NPC.NewNPC(new EntitySource_Misc("FangFearVictory"), (int)center.X, (int)center.Y, ModContent.NPCType<FleshSacrificedFang>());
        if ((uint)i >= Main.maxNPCs) return false;
        CollectingRewardFor = player;
        try { Main.npc[i].NPCLoot(); }
        finally { CollectingRewardFor = null; Main.npc[i].active = false; }
        return true;
    }
    public override void SaveWorldData(TagCompound tag) { if (!Active && Completed.Count > 0) tag["FangFearCompleted"] = Completed.ToList(); }
    public override void LoadWorldData(TagCompound tag)
    {
        Completed.Clear();
        if (tag.ContainsKey("FangFearCompleted")) foreach (string id in tag.GetList<string>("FangFearCompleted")) if (Guid.TryParseExact(id, "N", out _)) Completed.Add(id);
    }
}

using System;
using System.Collections.Generic;
using Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Luxcinder.Content.World.FangCrimson.Fear;

public sealed class FangFearPlayer : ModPlayer
{
    internal FangFearSession ReturnRecord;
    internal bool PendingReturn;
    internal readonly List<Item> RewardItems = new(), RecoveryItems = new();
    private float previousBottom, originalGravity = 1;
    private Vector2 previousCenter;
    private bool sweepReady, inFear, tearing;
    private int tearTarget = -1, tearTicks, controlImmunity, tetherTicks;
    private int gripNpc = -1, gripTicks;
    private uint gripAttack;
    private bool gripPosed;
    private float gripRotation;
    private Vector2 gripOrigin;
    internal bool Held => gripTicks > 0;
    internal bool StandingOnGate { get; private set; }
    internal int BlockingRow { get; private set; } = -1;

    public override void SaveData(TagCompound tag)
    {
        if (ReturnRecord?.Valid == true) { tag["return"] = ReturnRecord.Save(); tag["pending"] = PendingReturn; }
        if (RewardItems.Count > 0) tag["rewardItems"] = RewardItems.ConvertAll(ItemIO.Save);
        if (RecoveryItems.Count > 0) tag["recoveryItems"] = RecoveryItems.ConvertAll(ItemIO.Save);
    }
    public override void LoadData(TagCompound tag)
    {
        ReturnRecord = tag.ContainsKey("return") ? FangFearSession.Load(tag.GetCompound("return")) : null;
        PendingReturn = tag.GetBool("pending");
        RewardItems.Clear(); RecoveryItems.Clear();
        if (tag.ContainsKey("rewardItems")) foreach (TagCompound item in tag.GetList<TagCompound>("rewardItems")) RewardItems.Add(ItemIO.Load(item));
        if (tag.ContainsKey("recoveryItems")) foreach (TagCompound item in tag.GetList<TagCompound>("recoveryItems")) RecoveryItems.Add(ItemIO.Load(item));
    }
    public override void OnEnterWorld()
    {
        ResetSweep();
        if (FangFearSystem.Active && Main.netMode == NetmodeID.SinglePlayer)
        {
            originalGravity = Player.gravDir;
            Player.Center = new Vector2(FangPursuitRules.SpawnX, FangPursuitRules.StartY * 16f);
            Player.velocity = Vector2.Zero; Player.fallStart = FangPursuitRules.StartY;
            Player.immune = true; Player.immuneTime = 90;
        }
    }
    public override void ProcessTriggers(TriggersSet triggersSet)
        => tearing = FangFearSystem.TearKey?.Current == true;

    public override void PreUpdateMovement()
    {
        if (!FangFearSystem.Active) return;
        if (Held)
        {
            gripTicks--;
            if (!TryGrip(out _)) ReleaseHold();
            else Player.velocity = Vector2.Zero;
        }
        if (!inFear) { originalGravity = Player.gravDir; inFear = true; }
        previousBottom = Player.Bottom.Y; previousCenter = Player.Center; sweepReady = true;
        Player.noFallDmg = true; Player.gravDir = 1f;
        Player.maxFallSpeed = Player.controlDown ? FangPursuitRules.FastFallSpeed : FangPursuitRules.PlayerFallSpeed;
        Player.velocity.Y = Math.Min(Player.velocity.Y, Player.maxFallSpeed);
        if (tetherTicks > 0 && !Held)
            Player.velocity.X = MathHelper.Lerp(Player.velocity.X, Math.Clamp((FangPursuitRules.Axis - Player.Center.X) * .025f, -2f, 2f), .18f);
        if (!FangFearSystem.Running) Player.velocity *= .75f;
    }
    public override void PostUpdate()
    {
        StandingOnGate = false; BlockingRow = FangFearSystem.Active ? FangPursuitRules.FirstGate(Player.Center.Y, FangFearSystem.ShiftPixels) : -1;
        if (controlImmunity > 0) controlImmunity--;
        if (tetherTicks > 0) tetherTicks--;
        if (!FangFearSystem.Active)
        {
            if (inFear) { Player.gravDir = originalGravity; Player.fullRotation = 0; inFear = false; tetherTicks = 0; ReleaseHold(); }
            if (!Player.dead && Main.netMode == NetmodeID.SinglePlayer && Main.GameUpdateCount % 120 == 0) Claim(RewardItems);
            return;
        }
        if (Player.dead || Main.netMode != NetmodeID.SinglePlayer) return;
        Player.noFallDmg = true; Player.fallStart = (int)(Player.position.Y / 16f);
        if (Held)
        {
            if (!TryGrip(out Vector2 grip)) ReleaseHold();
            else
            {
                if (!gripPosed) { gripRotation = Player.fullRotation; gripOrigin = Player.fullRotationOrigin; gripPosed = true; }
                Player.fullRotationOrigin = Player.Size * .5f;
                Player.fullRotation = MathF.Sin((FangFearEncounter.HoldTicks - gripTicks) * .25f) * .14f;
                Player.Center = grip; Player.velocity = Vector2.Zero;
            }
        }
        float minimum = FangPursuitRules.ShaftLeft * 16 + Player.width * .5f + 2;
        float maximum = (FangPursuitRules.ShaftLeft + FangPursuitRules.ShaftWidth) * 16 - Player.width * .5f - 2;
        if (Player.Center.X < minimum || Player.Center.X > maximum)
        { Player.Center = new Vector2(Math.Clamp(Player.Center.X, minimum, maximum), Player.Center.Y); Player.velocity.X = 0; }
        if (!Held && FangFearSystem.Boss is NPC pursuer)
        {
            float web = pursuer.Center.Y + FangFearEncounter.MouthReach + 12;
            if (Player.Top.Y < web)
            {
                if (Player.Center.Y < previousCenter.Y - 96) FangFearSystem.Exit();
                else
                {
                    Vector2 belowWeb = new(Player.position.X, web);
                    Player.position = Collision.SolidCollision(belowWeb, Player.width, Player.height)
                        ? previousCenter - Player.Size * .5f : belowWeb;
                    Player.velocity.Y = Math.Max(0, Player.velocity.Y);
                }
            }
            foreach (Projectile hook in Main.ActiveProjectiles)
                if (hook.owner == Player.whoAmI && hook.aiStyle == ProjAIStyleID.Hook && hook.Center.Y < web) hook.Kill();
        }
        if (sweepReady && FangFearSystem.Running && !Held)
        {
            FangBloodGate blocking = null;
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.ModNPC is FangBloodGate gate && FangPursuitRules.Blocks(npc.Hitbox, previousBottom, Player.Hitbox)
                    && (blocking == null || npc.Top.Y < blocking.NPC.Top.Y)) blocking = gate;
            if (blocking != null)
            {
                StandingOnGate = true; BlockingRow = blocking.Sequence;
                Player.position.Y = blocking.NPC.Top.Y - Player.height;
                Player.velocity.Y = 0;
                if (tearing)
                {
                    if (tearTarget != blocking.NPC.whoAmI) { tearTarget = blocking.NPC.whoAmI; tearTicks = 0; }
                    if (++tearTicks >= 84) { blocking.Tear(); tearTicks = 0; }
                }
                else { tearTarget = -1; tearTicks = 0; }
            }
            else { tearTarget = -1; tearTicks = 0; }
            CheckBloodVent();
            // Long upward recall is a retreat, not a way to skip the pursuing spider.
            if (FangFearSystem.Clock > 120 && (Player.Center.Y < previousCenter.Y - 640 ||
                Vector2.DistanceSquared(Player.Center, previousCenter) > 3000f * 3000f)) FangFearSystem.Exit();
        }
    }

    private void CheckBloodVent()
    {
        if (Player.immune) return;
        int row = FangFearTerrain.RowTop((int)(Player.Center.Y / 16));
        Rectangle vent = FangFearTerrain.VentBounds(row);
        if (!vent.Intersects(Player.Hitbox) ||
            FangFearTerrain.VentPhase(row, FangFearSystem.ShiftPixels, FangFearSystem.Clock) != FangFearVentPhase.Firing) return;

        int damage = Main.masterMode ? 96 : Main.expertMode ? 76 : 58;
        int direction = Player.Center.X < vent.Center.X ? -1 : 1;
        Player.Hurt(PlayerDeathReason.ByCustomReason(NetworkText.FromKey("Mods.Luxcinder.FangFear.VentDeath", Player.name)), damage, direction);
    }
    public override void ModifyScreenPosition()
    {
        if (!FangFearSystem.Active || Player.dead) return;
        // Player below centre: retain the pursuer above and the next obstacle below.
        Main.screenPosition.Y -= Main.screenHeight * .10f;
    }
    internal bool CaptureImmune => controlImmunity > 0;
    internal void ProtectAfterCapture() { controlImmunity = FangPursuitRules.ControlImmunityTicks; tetherTicks = 0; }
    internal void SilkHit()
    {
        if (!CaptureImmune) tetherTicks = 24;
        controlImmunity = Math.Max(controlImmunity, 72);
    }
    internal bool Tethered => tetherTicks > 0;
    internal void Hold(int npc, uint attack)
    { gripNpc = npc; gripAttack = attack; gripTicks = FangFearEncounter.HoldTicks + 3; }
    internal void ReleaseHold()
    {
        if (gripNpc >= 0) ProtectAfterCapture();
        gripTicks = 0; gripNpc = -1;
        if (gripPosed) { Player.fullRotation = gripRotation; Player.fullRotationOrigin = gripOrigin; gripPosed = false; }
    }
    private bool TryGrip(out Vector2 point)
    {
        point = Player.Center;
        return FangFearSystem.Running && !Player.dead && (uint)gripNpc < Main.maxNPCs && Main.npc[gripNpc].active &&
            Main.npc[gripNpc].ModNPC is FleshSacrificedFang boss && boss.TryFearGrip(Player.whoAmI, gripAttack, out point) &&
            ClearGripPath(Player, point);
    }
    internal static bool ClearGripPath(Player player, Vector2 point)
    {
        if (!FangPursuitRules.ValidPosition(point)) return false;
        Vector2 from = player.Center;
        int steps = (int)MathF.Ceiling(Vector2.Distance(from, point) / 8f);
        if (steps > 80) return false;
        for (int i = 0; i <= steps; i++)
        {
            Vector2 position = Vector2.Lerp(from, point, steps == 0 ? 0 : i / (float)steps) - player.Size * .5f;
            if (Collision.SolidCollision(position, player.width, player.height)) return false;
            Rectangle box = new((int)position.X, (int)position.Y, player.width, player.height);
            foreach (NPC npc in Main.ActiveNPCs)
                if (npc.ModNPC is FangBloodGate gate && !gate.Crumbling && npc.Hitbox.Intersects(box)) return false;
        }
        return true;
    }
    internal void ResetSweep() { sweepReady = false; tearTicks = 0; tearTarget = -1; }
    internal float TearProgress => tearTicks / 84f;
    internal void Recover() { if (!FangFearSystem.Active && !Player.dead) Claim(RecoveryItems); }
    private void Claim(List<Item> items)
    {
        if (items.Count == 0 || Main.gameMenu || Main.netMode != NetmodeID.SinglePlayer) return;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            // Stored death drops are owned inventory claims, not ground items waiting to be picked up.
            items[i].noGrabDelay = 0;
            Item remainder = Player.GetItem(Player.whoAmI, items[i], GetItemSettings.InventoryEntityToPlayerInventorySettings);
            if (remainder.IsAir) items.RemoveAt(i); else items[i] = remainder;
        }
        Player.SavePlayer(Main.ActivePlayerFileData);
    }
}

/// <summary>Death drops and reward rolls are saved on the character before leaving the temporary world.</summary>
public sealed class FangFearItemEscrow : GlobalItem
{
    private static readonly Dictionary<Item, Player> PendingDeathDrops = new();
    internal static void ClearPending() => PendingDeathDrops.Clear();
    internal static void CaptureDeathDrops()
    {
        foreach (var entry in PendingDeathDrops)
            if (entry.Key.active && !entry.Key.IsAir)
            {
                entry.Value.GetModPlayer<FangFearPlayer>().RecoveryItems.Add(entry.Key.Clone());
                entry.Key.TurnToAir();
            }
        PendingDeathDrops.Clear();
    }
    public override void OnSpawn(Item item, IEntitySource source)
    {
        if (Main.netMode != NetmodeID.SinglePlayer || item.IsAir) return;
        if (FangFearSystem.CollectingRewardFor is Player recipient)
        { recipient.GetModPlayer<FangFearPlayer>().RewardItems.Add(item.Clone()); item.TurnToAir(); }
        else if (FangFearSystem.Active && source is EntitySource_Death death && death.Entity is Player player)
            // Vanilla finalizes death coin stacks and special item prefixes after OnSpawn.
            PendingDeathDrops[item] = player;
    }
    public override bool CanUseItem(Item item, Player player)
        => !FangFearSystem.Active || item.createTile < 0 && item.createWall < 0;
}

public sealed class FangFearTileProtection : GlobalTile
{
    public override bool CanKillTile(int i, int j, int type, ref bool blockDamaged) => !FangFearSystem.Active;
    public override bool CanExplode(int i, int j, int type) => !FangFearSystem.Active;
    public override bool CanPlace(int i, int j, int type) => !FangFearSystem.Active;
}

public sealed class FangFearSpawnProtection : GlobalNPC
{
    public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
    { if (FangFearSystem.Active) { spawnRate = int.MaxValue; maxSpawns = 0; } }
}

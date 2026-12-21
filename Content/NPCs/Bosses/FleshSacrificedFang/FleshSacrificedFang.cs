using System;
using System.IO;
using Luxcinder.Content.Achievements;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

internal enum FangMode { Fight, Pose, Crawl, Nest, Awakening }

[AutoloadBossHead]
public partial class FleshSacrificedFang : ModNPC
{
    internal const int ClassicLife = 6800, ClassicDamage = 30, ClassicDefense = 12;
    private readonly FangGait gait = new();
    private readonly FangBodyArticulation articulation = new();
    private readonly FangEncounter encounter = new();
    private Player _nestAwakener;
    private float angularVelocity;
    private Vector2 movementIntent;
    // Player hurt hooks run on that player's client; these receipts must survive NPC snapshots.
    private readonly uint[] hitAttacks = new uint[Main.maxPlayers];

    public override bool IsLoadingEnabled(Mod mod) => BossContentAvailability.FleshSacrificedFang;
    private FangMode Mode => (FangMode)(int)NPC.ai[1];
    private bool UsesFearController { get { bool value = false; GetFearMode(ref value); return value; } }
    private FangBodyPose BodyPose => new(NPC.Center, NPC.rotation, FangRig.WorldScale * NPC.scale);

    public override void SetStaticDefaults()
    {
        Main.npcFrameCount[Type] = 1;
        NPCID.Sets.MPAllowedEnemies[Type] = true;
        NPCID.Sets.MustAlwaysDraw[Type] = true;
    }

    public override void SetDefaults()
    {
        NPC.width = (int)MathF.Ceiling(FangRig.BodySize.X * FangRig.WorldScale);
        NPC.height = (int)MathF.Ceiling(FangRig.BodySize.Y * FangRig.WorldScale);
        NPC.damage = NPC.defDamage = ClassicDamage;
        NPC.defense = ClassicDefense;
        NPC.lifeMax = ClassicLife;
        NPC.HitSound = SoundID.NPCHit1;
        NPC.DeathSound = SoundID.NPCDeath1;
        NPC.knockBackResist = 0f;
        NPC.noGravity = true;
        NPC.noTileCollide = true;
        NPC.boss = true;
        NPC.aiStyle = -1;
        NPC.scale = 1f;
        NPC.npcSlots = 10f;
        NPC.value = Item.buyPrice(gold: 5);
        Music = MusicID.Boss1;
        angularVelocity = 0f;
        movementIntent = Vector2.Zero;
        Array.Clear(hitAttacks);
        NPC.dontTakeDamage = false;
        presentedPhase = FangEncounterPhase.Arrival;
        presentedAttack = 0;
        gait.Clear();
        ResetNest();
        encounter.Reset((uint)Main.rand.Next(1, int.MaxValue));
        articulation.Reset(0f, Vector2.Zero);
    }

    public override void ApplyDifficultyAndPlayerScaling(int numPlayers, float balance, float bossAdjustment)
    {
        int life = Main.masterMode ? 10500 : Main.expertMode ? 8600 : ClassicLife;
        int damage = Main.masterMode ? 48 : Main.expertMode ? 40 : ClassicDamage;
        float party = 1f + Math.Clamp(numPlayers - 1, 0, 7) * .40f;
        NPC.lifeMax = (int)MathF.Round(life * party);
        NPC.defense = Main.masterMode ? 16 : Main.expertMode ? 14 : ClassicDefense;
        NPC.defDamage = damage;
        NPC.damage = IsNestPassive ? 0 : damage;
    }

    public override void AI()
    {
        if (IsNestPassive) { UpdateNest(); return; }
        bool fearHandled = false;
        UpdateFearPhase(ref fearHandled);
        if (fearHandled) return;
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        NPC.ai[0]++;
        FangBodyPose pose = BodyPose;
        if (!gait.Initialized)
            gait.Reset(pose);
        if (authority && !encounter.Committed)
        {
            int previousTarget = NPC.target;
            NPC.TargetClosest(false);
            if (previousTarget != NPC.target)
            {
                encounter.TargetChanged();
                NPC.netUpdate = true;
            }
        }
        bool hasTarget = NPC.HasValidTarget;
        Vector2? target = hasTarget ? Main.player[NPC.target].Center : null;
        if (hasTarget) NPC.DiscourageDespawn(120);
        else NPC.EncourageDespawn(120);

        bool fight = Mode == FangMode.Fight;
        FangEncounterPhase previousPhase = encounter.Phase;
        int previousTimer = encounter.Timer;
        int previousCaptive = encounter.CapturedPlayer;
        Vector2 targetVelocity = hasTarget ? Main.player[NPC.target].velocity : Vector2.Zero;
        if (authority && fight && (int)NPC.ai[0] % 8 == 0) ReadThreats();
        if (fight)
        {
            if (authority)
            {
                if (encounter.Update(pose, NPC.velocity, target, gait.Settled, angularVelocity, gait, targetVelocity,
                    hasTarget && Main.player[NPC.target].itemAnimation > 0, hasTarget && !Main.player[NPC.target].immune, !NestFightOpening))
                    NPC.netUpdate = true;
            }
            else encounter.PredictTimer(target, targetVelocity, pose.Scale, pose);
        }
        if (fight && FangAttack.Controls(previousPhase) && !encounter.Committed)
            encounter.Attack.Release(gait, pose, previousPhase, previousTimer);
        Vector2 desired = Vector2.Zero;
        float? facing = null;
        if (fight)
        {
            desired = encounter.DesiredVelocity(pose, target, targetVelocity);
            facing = encounter.Facing(pose, target, targetVelocity);
        }
        else if (Mode == FangMode.Crawl && hasTarget && NPC.ai[0] > FangEncounter.ArrivalTicks)
        {
            Vector2 offset = target.Value - NPC.Center;
            float distance = offset.Length();
            if (distance > 40f) desired = offset / distance * Math.Min(FangEncounter.ChaseSpeed, (distance - 40f) * 0.018f);
        }

        bool hunting = fight && encounter.Phase == FangEncounterPhase.Hunt;
        bool approaching = fight && encounter.Phase == FangEncounterPhase.Approach;
        bool maneuvering = approaching || fight && encounter.Phase == FangEncounterPhase.Observe;
        bool planting = fight && encounter.Phase == FangEncounterPhase.Prepare;
        float acceleration = hunting ? (encounter.Hunt.Stage == FangHuntStage.Sprint ? FangHunt.Acceleration : FangHunt.Braking)
            : maneuvering ? 0.22f : fight ? 0.65f : FangLocomotion.Acceleration;
        if (fight && encounter.Committed)
        {
            NPC.velocity = encounter.Attack.Position(encounter.Phase, encounter.Timer) - NPC.Center;
            NPC.rotation = encounter.AttackHeading;
            angularVelocity = 0f;
            movementIntent = NPC.velocity;
        }
        else
        {
            FangMotionPlan plan = FangLocomotion.Plan(pose, NPC.velocity, angularVelocity, desired, facing, acceleration,
                hunting ? FangHunt.TurnRate : fight ? FangEncounter.ApproachTurnRate : FangLocomotion.MaximumTurnRate,
                hunting ? (encounter.Hunt.Stage == FangHuntStage.Sprint ? FangHunt.TurnAcceleration : FangHunt.BrakeTurnAcceleration)
                    : planting ? 0.003f : maneuvering ? 0.00085f : fight ? FangEncounter.ApproachTurnAcceleration : FangLocomotion.TurnAcceleration,
                approaching && encounter.Retreating, fight && !hunting, maneuvering);
            movementIntent = plan.Intent;
            gait.Update(pose, plan.Velocity(pose.Rotation), plan.Turn, movementIntent, fight ? encounter.Cadence : 1f,
                hunting ? FangHunt.MaximumCadence : approaching ? 5.5f : 4f, maneuvering);
            float fraction = gait.LimitPlanMotion(pose, plan);
            NPC.velocity = plan.Velocity(pose.Rotation, fraction);
            angularVelocity = plan.Turn * fraction;
            NPC.rotation = PhysicsMotion2D.WrapAngle(pose.Rotation + angularVelocity);
        }
        if (authority && (int)NPC.ai[0] % 12 == 0)
            NPC.netUpdate = true;

        NPC.dontTakeDamage = fight && encounter.Invulnerable;
        if (fight && authority) UpdateCapture(previousCaptive);
        Vector2? gaze = fight && encounter.Holding ? encounter.Attack.GripPoint(BodyPose, encounter.Timer)
            : fight && encounter.StrikePose ? NPC.Center + encounter.Attack.Direction * 1000f : target;
        if (Mode == FangMode.Pose) articulation.Reset(NPC.rotation, NPC.velocity);
        else articulation.Update(BodyPose, NPC.velocity, gaze, encounter.Committed && fight ? 0f : gait.LateralLoad);
        UpdateAttackEffects();
        UpdateBodyBounds();
    }

    private void UpdateBodyBounds()
    {
        Vector2 center = NPC.Center;
        Vector2 size = articulation.BoundsSize(BodyPose);
        NPC.width = (int)MathF.Ceiling(size.X);
        NPC.height = (int)MathF.Ceiling(size.Y);
        NPC.Center = center;
    }

    public override bool CanHitPlayer(Player target, ref int cooldownSlot)
        => !UsesFearController && Mode == FangMode.Fight && !NestFightOpening && encounter.CanDamage && NPC.HasValidTarget && target.active && !target.dead
            && (!encounter.Committed || hitAttacks[target.whoAmI] != encounter.AttackId)
            && ContactIntersects(target.Hitbox);

    private bool ContactIntersects(Rectangle victim)
    {
        if (!encounter.Committed) return articulation.Intersects(BodyPose, victim);
        if (encounter.Phase == FangEncounterPhase.KickStrike) return encounter.Attack.KickIntersects(BodyPose, encounter.Timer, victim);
        for (int i = 1; i < FangSkin.BodyPartCount; i++)
        {
            FangBodyPartPose part = articulation.Part(BodyPose, i);
            if (part.CenterPose.IntersectsSweptRectangle(victim, part.Binding.Size, NPC.velocity)) return true;
        }
        return false;
    }

    public override bool ModifyCollisionData(Rectangle victimHitbox, ref int immunityCooldownSlot,
        ref MultipliableFloat damageMultiplier, ref Rectangle npcHitbox)
    {
        if (Mode != FangMode.Fight || !encounter.Committed || !encounter.CanDamage) return true;
        if (encounter.Phase == FangEncounterPhase.KickStrike)
        {
            Rectangle bounds = NPC.Hitbox;
            for (int i = 0; i < 8; i++)
            {
                if (!encounter.Attack.IsStrikingLeg(i)) continue;
                for (int t = Math.Max(0, encounter.Timer - 1); t <= encounter.Timer; t++)
                {
                    FangLegPose leg = encounter.Attack.Leg(BodyPose, i, encounter.Phase, t);
                    bounds = Rectangle.Union(bounds, new((int)leg.Foot.X - 36, (int)leg.Foot.Y - 36, 72, 72));
                    bounds = Rectangle.Union(bounds, new((int)leg.Ankle.X - 24, (int)leg.Ankle.Y - 24, 48, 48));
                    bounds = Rectangle.Union(bounds, new((int)leg.Knee.X - 18, (int)leg.Knee.Y - 18, 36, 36));
                }
            }
            npcHitbox = bounds; return false;
        }
        // Enlarge contact broad phase only. Incoming attacks keep the actual articulated body bounds.
        Rectangle current = NPC.Hitbox;
        int left = (int)MathF.Floor(Math.Min(current.Left, current.Left - NPC.velocity.X));
        int top = (int)MathF.Floor(Math.Min(current.Top, current.Top - NPC.velocity.Y));
        int right = (int)MathF.Ceiling(Math.Max(current.Right, current.Right - NPC.velocity.X));
        int bottom = (int)MathF.Ceiling(Math.Max(current.Bottom, current.Bottom - NPC.velocity.Y));
        npcHitbox = new(left, top, right - left, bottom - top);
        return false;
    }

    public override void ModifyHitPlayer(Player target, ref Player.HurtModifiers modifiers)
    {
        if (UsesFearController || !encounter.Committed) return;
        modifiers.SourceDamage *= encounter.DamageMultiplier;
        Vector2 direction = encounter.Attack.ImpactDirection;
        if (MathF.Abs(direction.X) > 0.1f)
            modifiers.HitDirectionOverride = Math.Sign(direction.X);
    }

    public override void OnHitPlayer(Player target, Player.HurtInfo hurtInfo)
    {
        if (UsesFearController || !encounter.Committed || hurtInfo.Damage <= 0) return;
        hitAttacks[target.whoAmI] = encounter.AttackId;
        if (encounter.Attack.Kind is FangAttackKind.Dash or FangAttackKind.Grab or FangAttackKind.Kick or FangAttackKind.SideKick && hurtInfo.Knockback > 0f && !target.noKnockback)
        {
            Vector2 direction = encounter.Attack.ImpactDirection;
            // Downward attacks still lift a grounded victim instead of driving all impulse into tiles.
            float lateral = encounter.Attack.Kind == FangAttackKind.SideKick ? 18f : 15f;
            Vector2 impulse = new(direction.X * lateral, Math.Clamp(direction.Y * 15f - 5f, -14f, -8f));
            float strength = Math.Clamp(hurtInfo.Knockback / 4.5f, 0f, 1.5f);
            target.GetModPlayer<FangImpactPlayer>().Queue(NPC.whoAmI, impulse * strength);
        }
    }

    public override bool? CanCollideWithPlayerMeleeAttack(Player player, Item item, Rectangle meleeAttackHitbox)
        => articulation.Intersects(BodyPose, meleeAttackHitbox) ? null : false;

    public override void BossHeadSlot(ref int index)
    {
        if (IsNestPassive) index = -1;
    }

    public override void BossHeadRotation(ref float rotation) => rotation = NPC.rotation + articulation.HeadAngle;

    internal void SetMode(FangMode mode, bool preservePose = false)
    {
        ReleaseCapture();
        NPC.ai[0] = 0f;
        NPC.ai[1] = (float)mode;
        NPC.ai[2] = NPC.ai[3] = 0f;
        ResetNest();
        NPC.velocity = Vector2.Zero;
        angularVelocity = 0f;
        movementIntent = Vector2.Zero;
        NPC.boss = !IsNestPassive;
        NPC.damage = IsNestPassive ? 0 : NPC.defDamage;
        NPC.dontTakeDamage = IsNestPassive;
        NPC.dontCountMe = IsNestPassive;
        NPC.chaseable = !IsNestPassive;
        Music = IsNestPassive ? -1 : MusicID.Boss1;
        Array.Clear(hitAttacks);
        presentedPhase = FangEncounterPhase.Arrival;
        presentedAttack = 0;
        if (mode is FangMode.Pose or FangMode.Nest) NPC.rotation = 0f;
        if (!preservePose) articulation.Reset(NPC.rotation, NPC.velocity);
        encounter.Reset((uint)Main.rand.Next(1, int.MaxValue));
        UpdateBodyBounds();
        if (!preservePose) gait.Reset(BodyPose);
        if (mode == FangMode.Nest) PlantNest();
        NPC.netUpdate = true;
    }

    internal void PreviewStrike(FangAttackKind kind, Vector2 target)
    {
        NPC.Center = target - (kind == FangAttackKind.SideKick ? new Vector2(250f, 20f)
            : new Vector2(0f, kind == FangAttackKind.Grab ? 255f : -270f));
        NPC.rotation = 0f;
        SetMode(FangMode.Fight);
        encounter.PreviewStrike(BodyPose, gait, kind, target);
    }

    public override void OnKill()
    {
        ReleaseCapture();
        if (Main.netMode == NetmodeID.MultiplayerClient || Mode != FangMode.Fight) return;
        foreach (Player player in Main.ActivePlayers)
        {
            if (!LuxAchievementProgress.InRange(player, NPC.Center, 1800f) ||
                (!NPC.playerInteraction[player.whoAmI] && player != _nestAwakener))
                continue;
            LuxAchievementProgress.Grant(player, AchievementEvent.EvilBossVictory, 1);
            if (_nestAwakener != null)
                LuxAchievementProgress.Grant(player, AchievementEvent.NestVictory);
        }
        LuxcinderWorld.downedFleshSacrificedFang = true;
        if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.WorldData);
    }

    public override void SendExtraAI(BinaryWriter writer)
    {
        writer.Write(UsesFearController);
        if (UsesFearController) { WriteFearState(writer); return; }
        writer.Write(NPC.Center.X);
        writer.Write(NPC.Center.Y);
        writer.Write(NPC.rotation);
        writer.Write(angularVelocity);
        writer.Write(movementIntent.X);
        writer.Write(movementIntent.Y);
        encounter.Write(writer);
        gait.Write(writer);
        articulation.Write(writer);
        nestWake.Write(writer);
    }

    public override void ReceiveExtraAI(BinaryReader reader)
    {
        if (reader.ReadBoolean()) { ReadFearState(reader); return; }
        Vector2 center = new(reader.ReadSingle(), reader.ReadSingle());
        NPC.rotation = reader.ReadSingle();
        angularVelocity = reader.ReadSingle();
        movementIntent = new(reader.ReadSingle(), reader.ReadSingle());
        encounter.Read(reader);
        gait.Read(reader);
        articulation.Read(reader);
        nestWake.Read(reader);
        NPC.boss = !IsNestPassive;
        NPC.damage = IsNestPassive ? 0 : NPC.defDamage;
        NPC.dontCountMe = IsNestPassive;
        NPC.chaseable = !IsNestPassive;
        Music = IsNestPassive ? -1 : MusicID.Boss1;
        NPC.dontTakeDamage = IsNestPassive || Mode == FangMode.Fight && encounter.Invulnerable;
        UpdateBodyBounds();
        NPC.Center = center;
        if (encounter.Holding && (uint)encounter.CapturedPlayer < Main.maxPlayers)
        {
            int ticks = encounter.Phase == FangEncounterPhase.GrabHold ? FangAttack.GrabHoldTicks - encounter.Timer
                : FangAttack.GrabHoldTicks + FangAttack.GrabCloseTicks - encounter.Timer;
            Main.player[encounter.CapturedPlayer].GetModPlayer<FangCapturePlayer>().Start(NPC.whoAmI, encounter.SessionId, encounter.AttackId, encounter.Attack.GripPoint(BodyPose, encounter.Timer), Math.Max(1, ticks));
        }
    }

    internal bool SessionMatches(uint session, uint attack) => encounter.SessionId == session && encounter.AttackId == attack;
    internal bool TryGrip(int player, uint session, uint attack, out Vector2 point)
    {
        point = encounter.Attack.GripPoint(BodyPose, encounter.Timer);
        return Mode == FangMode.Fight && SessionMatches(session, attack) && encounter.Holding && encounter.CapturedPlayer == player;
    }

    private void UpdateCapture(int previousCaptive)
    {
        if (encounter.Phase == FangEncounterPhase.GrabClose && encounter.Timer >= 1
            && encounter.CapturedPlayer < 0 && NPC.HasValidTarget)
        {
            Player player = Main.player[NPC.target];
            if (!player.immune && !player.GetModPlayer<FangCapturePlayer>().Held && encounter.Attack.CanCapture(BodyPose, player.Hitbox, encounter.Timer)
                && FangCapturePlayer.ClearPath(player.Center, player.Center, player.width, player.height))
            {
                encounter.Attack.Latch(BodyPose, player.Center, encounter.Timer);
                encounter.Capture(NPC.target); NPC.netUpdate = true;
                // The source snapshot precedes the lease on the same ordered connection, so the
                // victim never receives a lease referring to an uncaptured local NPC snapshot.
                if (Main.netMode == NetmodeID.Server) NetMessage.SendData(MessageID.SyncNPC, number: NPC.whoAmI);
                FangCapturePlayer.Notify(Mod, NPC.target, NPC.whoAmI, encounter.SessionId, encounter.AttackId, true, encounter.Attack.GripPoint(BodyPose), FangAttack.GrabHoldTicks + 2);
            }
        }
        if (encounter.Holding)
        {
            Player player = Main.player[encounter.CapturedPlayer]; Vector2 grip = encounter.Attack.GripPoint(BodyPose, encounter.Timer);
            if (!player.active || player.dead || Vector2.Distance(player.Center, grip) > 160f
                || !FangCapturePlayer.ClearPath(player.Center, grip, player.width, player.height))
            { ReleaseCapture(); encounter.AbortCapture(BodyPose); NPC.netUpdate = true; }
        }
        else if (previousCaptive >= 0) ReleaseCapture();
    }

    private void ReleaseCapture()
    {
        int captive = encounter.CapturedPlayer;
        if ((uint)captive < Main.maxPlayers && Main.player[captive]?.active == true)
            FangCapturePlayer.Notify(Mod, captive, NPC.whoAmI, encounter.SessionId, encounter.AttackId, false, Vector2.Zero, 0);
        encounter.ClearCapture();
    }

    private void ReadThreats()
    {
        encounter.Tactics.ClearThreats();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (!p.active || !p.friendly || p.damage <= 0 || Vector2.DistanceSquared(p.Center, NPC.Center) > 1200f * 1200f) continue;
            encounter.Tactics.AddThreat(new(p.Center, p.velocity, new(p.width, p.height), Math.Clamp(p.damage / 40f, 0.25f, 3f)));
        }
    }

    public override void OnHitByItem(Player player, Item item, NPC.HitInfo hit, int damageDone)
    { if (!UsesFearController) encounter.Tactics.NoteInjury(); NoteFearMelee(player); }
    public override void OnHitByProjectile(Projectile projectile, NPC.HitInfo hit, int damageDone)
    { if (!UsesFearController) encounter.Tactics.NoteInjury(); NoteFearProjectile(projectile); }

    partial void GetFearMode(ref bool value);
    partial void UpdateFearPhase(ref bool handled);
    partial void WriteFearState(BinaryWriter writer);
    partial void ReadFearState(BinaryReader reader);
    partial void NoteFearMelee(Player player);
    partial void NoteFearProjectile(Projectile projectile);
}

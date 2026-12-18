using System;
using System.IO;
using Luxcinder.Common.Systems;
using Luxcinder.Core.Physics;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    internal bool IsNestDormant => Mode == FangMode.Nest;
    internal bool IsNestAwakening => Mode == FangMode.Awakening;
    internal bool IsNestPassive => IsNestDormant || IsNestAwakening;
    internal bool NestFightOpening => Mode == FangMode.Fight && NPC.ai[2] == 1f && NPC.ai[0] <= FangEncounter.ArrivalTicks + FangEncounter.ObserveTicks;
    internal uint NestSession => encounter.SessionId;
    internal float NestPullProgress => IsNestDormant ? Math.Clamp(NPC.ai[2] / FangNestPull.RequiredTicks, 0f, 1f) : 1f;
    internal int NestPuller => IsNestDormant ? (int)NPC.ai[3] - 1 : -1;
    internal int NestWakeTick => nestWake.Timer;
    internal Vector2 NestSilkAttachment => gait.Initialized ? gait.Foot(FangArenaSystem.Mirrored ? 7 : 6) : NPC.Center;
    private readonly FangNestPull nestPull = new();
    private readonly FangNestAwakening nestWake = new();
    private int nestAttention;
    private bool nestNoticed;

    public override void OnSpawn(IEntitySource source)
    {
        // NewNPC assigns ai1 before OnSpawn; initialize before the first visible frame.
        if (IsNestDormant) SetMode(FangMode.Nest);
    }

    public override bool CheckActive() => !IsNestPassive;

    private void ResetNest()
    {
        nestPull.Reset(); nestWake.Clear(); nestAttention = 0; nestNoticed = false;
        ResetNestEffects();
    }

    private FangLegPose NestLeg(FangBodyPose root, int index)
    {
        FangLegDefinition leg = FangRig.Leg(index);
        Vector2 foot = gait.Initialized ? gait.Foot(index)
            : root.Transform(leg.Hip + (leg.Foot - leg.Hip) * (leg.Pair is 0 or 3 ? 0.83f : 0.91f));
        float angle = gait.Initialized ? gait.TipAngle(index) : root.Rotation + leg.TipAngle;
        if (nestAttention > 0 && leg.Pair == 0)
        {
            float flex = MathF.Sin((36 - nestAttention) / 36f * MathF.PI);
            Vector2 inward = root.Transform(leg.Hip) - foot;
            if (inward.LengthSquared() > .001f) inward.Normalize();
            foot += inward * (7f * flex); angle -= leg.BendSign * .05f * flex;
        }
        return FangRig.Solve(root, index, foot, angle);
    }

    private void PlantNest()
    {
        for (int i = 0; i < FangRig.LegCount; i++)
        {
            FangLegDefinition leg = FangRig.Leg(i);
            Vector2 foot = leg.Hip + (leg.Foot - leg.Hip) * (leg.Pair is 0 or 3 ? 0.83f : 0.91f);
            FangLegPose pose = FangRig.Solve(BodyPose, i, BodyPose.Transform(foot), NPC.rotation + leg.TipAngle);
            gait.Adopt(i, pose.Foot, FangRig.Angle(pose.Foot - pose.Ankle));
        }
    }

    private void UpdateNest()
    {
        NPC.boss = false; NPC.damage = 0; NPC.dontTakeDamage = true;
        NPC.dontCountMe = true; NPC.chaseable = false; Music = -1;
        if (!gait.Initialized) { gait.Reset(BodyPose); PlantNest(); }
        bool authority = Main.netMode != NetmodeID.MultiplayerClient;
        if (authority)
        {
            int previousTarget = NPC.target;
            NPC.TargetClosest(false);
            if (previousTarget != NPC.target) NPC.netUpdate = true;
        }
        if (IsNestAwakening)
        {
            if (!nestWake.Initialized) { if (authority) SetMode(FangMode.Nest); else NPC.velocity = Vector2.Zero; return; }
            if (authority && !FangArenaSystem.HasNestWitness)
            {
                NPC.Center = nestWake.Origin; SetMode(FangMode.Nest); return;
            }
            UpdateAwakening(authority);
            return;
        }
        NPC.velocity = Vector2.Zero; angularVelocity = 0f; movementIntent = Vector2.Zero;
        if (authority)
        {
            int owner = nestPull.Owner;
            bool completed = nestPull.Advance(Main.GameUpdateCount,
                (uint)owner < Main.maxPlayers && FangArenaSystem.CanPull(Main.player[owner], NPC));
            if (NPC.ai[2] != nestPull.Ticks || NPC.ai[3] != nestPull.Owner + 1)
            {
                NPC.ai[2] = nestPull.Ticks; NPC.ai[3] = nestPull.Owner + 1;
                if (nestPull.Ticks % FangNestPull.HeartbeatTicks == 0) NPC.netUpdate = true;
            }
            if (completed) { BeginAwakening(Main.player[owner]); return; }
        }
        float knotDistance = float.MaxValue;
        if (FangArenaSystem.HasArena)
            for (int i = 0; i < Main.maxPlayers; i++)
                if (Main.player[i]?.active == true && !Main.player[i].dead)
                    knotDistance = Math.Min(knotDistance, Vector2.DistanceSquared(Main.player[i].Center, FangArenaSystem.KnotWorld));
        if (nestAttention > 0) nestAttention--;
        if (!nestNoticed && knotDistance < 220f * 220f) { nestNoticed = true; nestAttention = 36; }
        if (knotDistance > 300f * 300f) nestNoticed = false;
        Vector2? gaze = NPC.HasValidTarget && Vector2.DistanceSquared(NPC.Center, Main.player[NPC.target].Center) < 1400f * 1400f
            ? Main.player[NPC.target].Center : null;
        articulation.Update(BodyPose, Vector2.Zero, gaze, 0f);
        UpdateBodyBounds();
        NPC.timeLeft = 600;
        UpdateNestEffects();
    }

    internal bool ReceiveNestInput(int player, uint session, bool held)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient || !IsNestDormant || session != NestSession || (uint)player >= Main.maxPlayers) return false;
        bool eligible = FangArenaSystem.CanPull(Main.player[player], NPC);
        if (held && !eligible) { nestPull.Input(player, false, Main.GameUpdateCount); return false; }
        nestPull.Input(player, held, Main.GameUpdateCount);
        return true;
    }

    internal static void ReceiveNestPull(BinaryReader reader, int sender)
    {
        int index = reader.ReadUInt16(); uint session = reader.ReadUInt32(); bool held = reader.ReadBoolean();
        if (Main.netMode != NetmodeID.Server || (uint)sender >= Main.maxPlayers || (uint)index >= Main.maxNPCs) return;
        if (Main.npc[index]?.active == true && Main.npc[index].ModNPC is FleshSacrificedFang fang)
            fang.ReceiveNestInput(sender, session, held);
    }

    private static bool NestClearAt(Vector2 center)
        => !Collision.SolidCollision(center - new Vector2(320f, 384f), 640, 768);

    private void BeginAwakening(Player player)
    {
        _nestAwakener = player;
        Vector2 origin = NPC.Center, destination = origin + new Vector2(FangArenaSystem.Mirrored ? -72f : 72f, -6f);
        for (int i = 1; i <= 12; i++)
            if (!NestClearAt(Vector2.Lerp(origin, destination, i / 12f))) { destination = origin - new Vector2(0f, 6f); break; }
        SetMode(FangMode.Awakening, preservePose: true);
        NPC.target = player.whoAmI;
        nestWake.Begin(BodyPose, gait, destination, player.Center);
        NPC.netUpdate = true;
    }

    private void UpdateAwakening(bool authority)
    {
        if (!nestWake.Initialized) { NPC.velocity = Vector2.Zero; return; }
        nestWake.Advance();
        Vector2 before = NPC.Center;
        if (nestWake.Unfolding)
        {
            NPC.velocity = Vector2.Zero;
            if (NestClearAt(nestWake.UnfoldCenter)) NPC.Center = nestWake.UnfoldCenter;
            nestWake.Unfold(BodyPose, gait);
        }
        else
        {
            FangBodyPose root = BodyPose;
            Vector2 delta = nestWake.Destination - NPC.Center;
            Vector2 desired = delta.LengthSquared() < 4f ? Vector2.Zero : delta * Math.Min(.08f, 2f / Math.Max(1f, delta.Length()));
            float heading = MathF.Abs(PhysicsMotion2D.WrapAngle(nestWake.Heading - NPC.rotation)) < .025f ? NPC.rotation : nestWake.Heading;
            FangMotionPlan plan = FangLocomotion.Plan(root, NPC.velocity, angularVelocity, desired, heading, .18f, .024f, .0015f, allowStrafe: true);
            if (!NestClearAt(NPC.Center + plan.Velocity(root.Rotation)))
            {
                nestWake.StopTranslation(NPC.Center);
                if (authority) NPC.netUpdate = true;
                plan = FangLocomotion.Plan(root, NPC.velocity, angularVelocity, Vector2.Zero, heading, .3f, .024f, .0015f, allowStrafe: true);
            }
            gait.Update(root, plan.Velocity(root.Rotation), plan.Turn, plan.Intent, 2f, 2f);
            float fraction = gait.LimitPlanMotion(root, plan);
            NPC.velocity = plan.Velocity(root.Rotation, fraction);
            if (!NestClearAt(NPC.Center + NPC.velocity)) NPC.velocity = Vector2.Zero;
            angularVelocity = plan.Turn * fraction;
            NPC.rotation = PhysicsMotion2D.WrapAngle(root.Rotation + angularVelocity);
            bool settled = gait.Settled && NPC.velocity.LengthSquared() < .01f && MathF.Abs(angularVelocity) < .001f;
            bool positioned = delta.LengthSquared() < 9f && MathF.Abs(PhysicsMotion2D.WrapAngle(nestWake.Heading - NPC.rotation)) < .045f;
            if (authority && nestWake.Timer >= FangNestAwakening.MinimumTicks
                && (settled && positioned || nestWake.Timer == FangNestAwakening.MaximumTicks))
            {
                SetMode(FangMode.Fight, preservePose: true);
                NPC.ai[2] = 1f; // A short first-observation guard, never a permanent change to attack selection.
                return;
            }
        }
        Vector2? gaze = NPC.HasValidTarget ? Main.player[NPC.target].Center : null;
        articulation.Update(BodyPose, nestWake.Unfolding ? NPC.Center - before : NPC.velocity, gaze, gait.LateralLoad);
        UpdateBodyBounds(); NPC.timeLeft = 600;
        if (authority && nestWake.Timer % 12 == 0) NPC.netUpdate = true;
        UpdateNestEffects();
    }
}

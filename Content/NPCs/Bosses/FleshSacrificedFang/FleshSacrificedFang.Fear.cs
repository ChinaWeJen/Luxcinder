using System;
using System.IO;
using Luxcinder.Content.World.FangCrimson.Fear;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.ID;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private bool fearPursuit, fearAttempted;
    private readonly FangPursuitMotor fearMotor = new();
    private readonly FangFearEncounter fearEncounter = new();
    private byte fearFeet;
    private int fearFootSoundCooldown;
    internal bool CanShiftFear => fearPursuit && fearEncounter.CanShift;
    internal int FearWarningTicks => fearEncounter.WarningTicks;
    internal int FearRecoil => fearMotor.RecoilTicks;
    internal FangFearPhase FearPhase => fearEncounter.Phase;
    internal FangFearSkill FearSkill => fearEncounter.Skill;
    internal int FearInterruptions => fearEncounter.Interruptions;
    internal int FearGateBreaks => fearEncounter.GateBreaks;
    internal int FearSkillTimer => fearEncounter.Timer;
    internal Vector2 FearAim => fearEncounter.AimPoint;
    internal string FearWarningKey => fearEncounter.Skill == FangFearSkill.Thrust ? "ThrustWarning" : fearEncounter.Skill == FangFearSkill.Needle ? "SilkWarning" : "CaptureWarning";

    internal void BeginFear(int life, int maximumLife)
    {
        fearPursuit = fearAttempted = true;
        NPC.scale = 1.0f; NPC.rotation = 0; NPC.velocity = Vector2.Zero; angularVelocity = 0;
        movementIntent = Vector2.Zero; NPC.ai[0] = 0; NPC.ai[1] = (float)FangMode.Fight;
        articulation.Reset(0, Vector2.Zero); gait.Reset(BodyPose); fearEncounter.Reset();
        NPC.lifeMax = maximumLife; NPC.life = Math.Clamp(life, 1, maximumLife);
        NPC.dontTakeDamage = false; NPC.netUpdate = true;
    }
    internal void FearGateRecoil(float membraneY)
    {
        bool connected = FangPursuitRules.ControlsMembrane(NPC.Center.Y + FangFearEncounter.MouthReach, membraneY);
        fearEncounter.Breach(BodyPose, gait, connected);
        if (connected) fearMotor.Recoil();
        NPC.netUpdate = true;
    }
    internal void OffsetFear(Vector2 delta)
    {
        NPC.position += delta; NPC.oldPosition += delta; gait.OffsetWorld(delta);
        for (int i = 0; i < NPC.oldPos.Length; i++) if (NPC.oldPos[i] != Vector2.Zero) NPC.oldPos[i] += delta;
    }
    internal bool TryFearGrip(int player, uint attack, out Vector2 point)
    {
        point = fearEncounter.GripPoint(BodyPose);
        return fearPursuit && fearEncounter.Phase == FangFearPhase.Holding &&
            fearEncounter.CapturedPlayer == player && fearEncounter.AttackId == attack;
    }
    private void ReleaseFearCapture()
    {
        int player = fearEncounter.CapturedPlayer;
        if ((uint)player < Main.maxPlayers) Main.player[player].GetModPlayer<FangFearPlayer>().ReleaseHold();
        fearEncounter.Recover(BodyPose);
    }
    partial void GetFearMode(ref bool value) => value = fearPursuit;
    partial void UpdateFearPhase(ref bool handled)
    {
        if (!fearPursuit)
        {
            // This boundary reads normal-world commitment only before creating a new fear-world NPC.
            if (!fearAttempted && Mode == FangMode.Fight && !encounter.Committed && NPC.life > 0 &&
                NPC.life <= NPC.lifeMax * .30f && Main.netMode == NetmodeID.SinglePlayer && !Main.gameMenu &&
                !FangFearSystem.Active && Main.LocalPlayer.active && !Main.LocalPlayer.dead && Main.LocalPlayer.difficulty != 2)
            {
                fearAttempted = true;
                ReleaseCapture();
                if (FangFearSystem.Begin(NPC, Main.LocalPlayer)) handled = true;
            }
            return;
        }
        handled = true;
        if (!FangFearSystem.Running || Main.LocalPlayer.dead)
        { ReleaseFearCapture(); NPC.velocity = Vector2.Zero; return; }
        NPC.ai[0]++;
        NPC.target = Main.myPlayer; NPC.DiscourageDespawn(600);
        Player player = Main.LocalPlayer;
        FangBodyPose pose = BodyPose;
        if (!gait.Initialized) gait.Reset(pose);
        var victim = player.GetModPlayer<FangFearPlayer>();
        int previousCaptive = fearEncounter.CapturedPlayer;
        FangFearPhase previousPhase = fearEncounter.Phase;
        fearEncounter.Update(pose, player.Center, !victim.CaptureImmune && !player.immune, gait,
            victim.StandingOnGate, victim.BlockingRow, player.velocity.Y, NPC.life / (float)NPC.lifeMax);
        if (fearEncounter.Finished)
            for (int i = 0; i < 2; i++)
                if (fearEncounter.Skill != FangFearSkill.Needle) gait.Adopt(i, fearEncounter.RestFoot(i), fearEncounter.RestAngle(i));
        if (!player.immune && fearEncounter.ThrustHits(pose, player.Hitbox))
        {
            fearEncounter.NoteThrustHit();
            player.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), NPC.damage, 0);
        }
        if (fearEncounter.Phase == FangFearPhase.Closing && !player.immune && !victim.Held && !victim.CaptureImmune &&
            fearEncounter.CanCapture(pose, player.Hitbox) && FangFearPlayer.ClearGripPath(player, player.Center))
        {
            fearEncounter.Capture(pose, player.whoAmI, player.Center);
            victim.Hold(NPC.whoAmI, fearEncounter.AttackId);
        }
        if (fearEncounter.Phase == FangFearPhase.Holding)
        {
            if (!victim.Held || !FangFearPlayer.ClearGripPath(player, fearEncounter.GripPoint(pose)))
                ReleaseFearCapture();
            else if (fearEncounter.Hurt)
                player.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), (int)(NPC.damage * 1.5f), 0);
        }
        if (previousCaptive >= 0 && fearEncounter.CapturedPlayer < 0)
        { victim.ReleaseHold(); victim.ProtectAfterCapture(); fearMotor.Recoil(); }
        if (fearEncounter.ShootSilk)
        {
            Vector2 mouth = NPC.Center + new Vector2(0, FangFearEncounter.MouthReach * pose.Scale);
            Vector2 direction = fearEncounter.AimPoint - mouth;
            if (direction.LengthSquared() > 1) direction.Normalize(); else direction = Vector2.UnitY;
            Projectile.NewProjectile(new EntitySource_Parent(NPC), mouth, direction * 10.5f,
                Terraria.ModLoader.ModContent.ProjectileType<FangFearSilk>(), Math.Max(1, NPC.damage / 2), 0, Main.myPlayer);
        }
        if (fearEncounter.Phase != previousPhase)
        {
            NPC.netUpdate = true;
            if (!Main.dedServ && fearEncounter.Phase == FangFearPhase.Warning)
            {
                if (fearEncounter.Skill == FangFearSkill.Needle) SoundEngine.PlaySound(SoundID.Item17 with { Volume = .45f, Pitch = -.3f }, NPC.Center);
                else if (fearEncounter.Skill == FangFearSkill.Thrust) SoundEngine.PlaySound(SoundID.Item1 with { Volume = .5f, Pitch = -.45f }, NPC.Center);
                else SoundEngine.PlaySound(SoundID.NPCHit1 with { Volume = .6f, Pitch = -.5f }, NPC.Center);
            }
            if (!Main.dedServ && fearEncounter.Phase is FangFearPhase.Striking or FangFearPhase.Closing)
                SoundEngine.PlaySound(SoundID.Item1 with { Volume = .5f, Pitch = .1f }, NPC.Center);
        }
        float motion = fearEncounter.MotionScale;
        float gap = player.Center.Y - (NPC.Center.Y + FangFearEncounter.MouthReach * pose.Scale);
        float speed = fearMotor.Tick(gap, motion <= 0) * motion;
        if (motion <= 0)
        {
            NPC.velocity = Vector2.Zero; angularVelocity = 0;
            gait.Update(pose, Vector2.Zero, 0, Vector2.Zero, 4f, 8f);
        }
        else
        {
            Vector2 intent = new(Math.Clamp((FangPursuitRules.Axis - NPC.Center.X) * .035f, -.6f, .6f), speed);
            FangMotionPlan plan = FangLocomotion.Plan(pose, NPC.velocity, angularVelocity, intent, 0, .35f, .012f, .001f, false, true);
            movementIntent = plan.Intent;
            gait.Update(pose, plan.Velocity(pose.Rotation), plan.Turn, movementIntent, 4f, 8f);
            for (int i = 0; i < 2; i++)
                if (fearEncounter.AnimatedLeg(i))
                { FangLegPose leg = fearEncounter.Leg(pose, i, fearEncounter.Timer); gait.Adopt(i, leg.Foot, FangRig.Angle(leg.Foot - leg.Ankle)); }
            float fraction = gait.LimitPlanMotion(pose, plan);
            NPC.velocity = plan.Velocity(pose.Rotation, fraction);
            angularVelocity = plan.Turn * fraction;
            NPC.rotation = Math.Clamp(pose.Rotation + angularVelocity, -.10f, .10f);
        }
        NPC.dontTakeDamage = false;
        if (!Main.dedServ)
        {
            byte feet = MovingFeet();
            int landed = fearFeet & ~feet;
            if (fearFootSoundCooldown > 0) fearFootSoundCooldown--;
            if (landed != 0 && fearFootSoundCooldown == 0 && motion > .5f)
            {
                SoundEngine.PlaySound(SoundID.Dig with { Volume = .22f, Pitch = -.62f }, FootfallPosition(landed));
                fearFootSoundCooldown = 14;
            }
            fearFeet = feet;
        }
        articulation.Update(BodyPose, NPC.velocity, player.Center, motion > .5f ? gait.LateralLoad : 0);
        UpdateBodyBounds();
        if (FangFearSystem.Session != null) FangFearSystem.Session.Life = Math.Max(1, NPC.life);
    }
    partial void DrawFearLegs(FangBodyPose pose, ref bool handled)
    {
        if (!fearPursuit) return;
        handled = true;
        for (int i = 0; i < drawLegs.Length; i++)
            drawLegs[i] = fearEncounter.AnimatedLeg(i) ? fearEncounter.Leg(pose, i, fearEncounter.Timer)
                : FangRig.Solve(pose, i, gait.Foot(i), gait.TipAngle(i));
    }
    partial void ApplyFearBodyLight(Vector2 position, int part, ref Color tint)
    {
        if (!fearPursuit) return;
        tint = FangFearLighting.Body(position, part);
        if (part == 2 && fearEncounter.Phase == FangFearPhase.Warning)
            tint = Color.Lerp(tint, new Color(195, 133, 108), .35f * (1 - FearWarningTicks / (float)FangPursuitRules.TellTicks));
    }
    partial void ApplyFearLegLight(int leg, ref Color tint)
    {
        if (!fearPursuit) return;
        tint = new Color(Math.Max(tint.R, (byte)61), Math.Max(tint.G, (byte)48), Math.Max(tint.B, (byte)48));
        if (fearEncounter.AnimatedLeg(leg))
        {
            float active = fearEncounter.Phase is FangFearPhase.Striking or FangFearPhase.Closing or FangFearPhase.Holding ? .7f : fearEncounter.Warning * .5f;
            tint = Color.Lerp(tint, new Color(174, 100, 85), active);
        }
    }
    partial void DrawFearCues(SpriteBatch batch, Vector2 screenPos)
    {
        if (!fearPursuit) return;
        for (int i = 0; i < 8; i++)
            if (!gait.IsStepping(i) && !fearEncounter.AnimatedLeg(i))
            {
                Vector2 foot = gait.Foot(i);
                float wall = (FangRig.Leg(i).Right ? FangPursuitRules.ShaftLeft + FangPursuitRules.ShaftWidth : FangPursuitRules.ShaftLeft) * 16;
                FearLine(batch, new Vector2(wall, foot.Y - 9), foot, new Color(42, 28, 31), 1, screenPos);
            }
        if (fearEncounter.Phase != FangFearPhase.Warning) return;
        Vector2 aim = fearEncounter.AimPoint;
        Color warning = new Color(185, 124, 100) * (.32f + .35f * fearEncounter.Warning);
        if (fearEncounter.Skill == FangFearSkill.Thrust)
        {
            float side = fearEncounter.ActiveLeg == 0 ? -1 : 1;
            Vector2 start = NPC.Center + new Vector2(side * 45, 95);
            for (int i = 0; i < 6; i++)
                FearLine(batch, Vector2.Lerp(start, aim, i / 6f), Vector2.Lerp(start, aim, (i + .45f) / 6f), warning * .65f, 1, screenPos);
            FearLine(batch, aim + new Vector2(-20, 10), aim + new Vector2(-20, -3), warning, 2, screenPos);
            FearLine(batch, aim + new Vector2(20, 10), aim + new Vector2(20, -3), warning, 2, screenPos);
            FearLine(batch, aim + new Vector2(-20, 10), aim + new Vector2(20, 10), warning, 1, screenPos);
        }
        else if (fearEncounter.Skill == FangFearSkill.Needle)
        {
            Vector2 mouth = NPC.Center + new Vector2(0, FangFearEncounter.MouthReach);
            Vector2 direction = aim - mouth;
            if (direction.LengthSquared() > 1) direction.Normalize();
            FearLine(batch, mouth, mouth + direction * 55, warning, 1.5f, screenPos);
        }
    }
    private static void FearLine(SpriteBatch batch, Vector2 from, Vector2 to, Color color, float width, Vector2 screenPos)
    {
        Vector2 delta = to - from;
        batch.Draw(TextureAssets.MagicPixel.Value, from - screenPos, new Rectangle(0, 0, 1, 1), color, MathF.Atan2(delta.Y, delta.X),
            Vector2.Zero, new Vector2(delta.Length(), width), SpriteEffects.None, 0);
    }
    public override bool CheckDead()
    {
        if (!fearPursuit) return true;
        ReleaseFearCapture(); FangFearSystem.Win(); NPC.active = false; return false;
    }
    public override bool PreKill() => !fearPursuit;
    public override bool? CanBeHitByProjectile(Projectile projectile)
        => fearPursuit && !FangFearSystem.SharedHit(projectile) ? false : null;
    public override bool? CanBeHitByItem(Player player, Item item)
        => fearPursuit && !FangFearSystem.SharedMelee(player) ? false : null;
    partial void NoteFearProjectile(Projectile projectile) { if (fearPursuit) FangFearSystem.NoteSharedHit(projectile); }
    partial void NoteFearMelee(Player player) { if (fearPursuit) FangFearSystem.NoteSharedMelee(player); }
    partial void WriteFearState(BinaryWriter writer)
    {
        writer.Write(NPC.Center.X); writer.Write(NPC.Center.Y); writer.Write(NPC.rotation);
        writer.Write(NPC.velocity.X); writer.Write(NPC.velocity.Y); writer.Write(angularVelocity);
        fearMotor.Write(writer); fearEncounter.Write(writer); gait.Write(writer); articulation.Write(writer);
    }
    partial void ReadFearState(BinaryReader reader)
    {
        fearPursuit = fearAttempted = true;
        Vector2 center = new(reader.ReadSingle(), reader.ReadSingle()); NPC.rotation = reader.ReadSingle();
        NPC.velocity = new(reader.ReadSingle(), reader.ReadSingle()); angularVelocity = reader.ReadSingle();
        if (!FangPursuitRules.ValidPosition(center) || !FangPursuitRules.ValidPosition(NPC.velocity) ||
            !float.IsFinite(NPC.rotation) || !float.IsFinite(angularVelocity)) throw new InvalidDataException("Invalid fear root snapshot.");
        fearMotor.Read(reader); fearEncounter.Read(reader); gait.Read(reader); articulation.Read(reader);
        NPC.dontTakeDamage = false; UpdateBodyBounds(); NPC.Center = center;
    }
}

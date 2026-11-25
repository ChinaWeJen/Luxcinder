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
    private readonly FangFearEncounter fearEncounter = new();
    private byte fearFeet;
    private int fearFootSoundCooldown;
    internal bool CanShiftFear => fearPursuit && fearEncounter.CanShift;
    internal int FearWarningTicks => fearEncounter.WarningTicks;
    internal FangFearPhase FearPhase => fearEncounter.Phase;
    internal FangFearSkill FearSkill => fearEncounter.Skill;
    internal int FearSkillTimer => fearEncounter.Timer;
    internal string FearWarningKey => fearEncounter.Skill == FangFearSkill.Crush ? "CrushWarning" : "CaptureWarning";
    internal bool FearAtEnd => NPC.Center.Y >= FangPursuitRules.TerminalBossY(FangFearSystem.ShiftPixels) - .1f;

    internal void BeginFear(int life, int maximumLife)
    {
        fearPursuit = fearAttempted = true;
        NPC.scale = 1.0f; NPC.rotation = 0; NPC.velocity = Vector2.Zero; angularVelocity = 0;
        movementIntent = Vector2.Zero; NPC.ai[0] = 0; NPC.ai[1] = (float)FangMode.Fight;
        articulation.Reset(0, Vector2.Zero); gait.Reset(BodyPose); fearEncounter.Reset();
        NPC.lifeMax = maximumLife; NPC.life = Math.Clamp(life, 1, maximumLife);
        NPC.dontTakeDamage = false; NPC.netUpdate = true;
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
        NPC.rotation = angularVelocity = 0;
        FangBodyPose pose = BodyPose;
        if (!gait.Initialized) gait.Reset(pose);
        var victim = player.GetModPlayer<FangFearPlayer>();
        bool wasHolding = fearEncounter.Charging;
        FangFearPhase previousPhase = fearEncounter.Phase;
        bool vulnerable = !victim.CaptureImmune && !player.immune;
        bool occupying = MathF.Abs(player.velocity.X) < 1.6f && MathF.Abs(player.velocity.Y) < 1.6f;
        fearEncounter.Update(pose, player.Hitbox, occupying, vulnerable, gait, FearAtEnd);
        if (vulnerable && fearEncounter.CanCapture(pose, player.Hitbox) && FearContactClear(player, pose))
        {
            fearEncounter.Capture(pose, player.whoAmI, player.Center);
            victim.Hold(NPC.whoAmI, fearEncounter.AttackId);
            player.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), (int)(NPC.damage * 1.5f), 0);
            if (!Main.dedServ) SoundEngine.PlaySound(SoundID.NPCHit1 with { Volume = .8f, Pitch = -.65f }, NPC.Center);
        }
        float speed = FangPursuitRules.DescentSpeed(pose.Center.Y, FangFearSystem.ShiftPixels, fearEncounter.Charging);
        if (fearEncounter.Charging)
        {
            Vector2 nextGrip = fearEncounter.GripPoint(pose) + new Vector2(0, speed);
            if (!victim.Held || player.dead || speed == 0f || !FangFearPlayer.ClearGripPath(player, nextGrip))
            {
                ReleaseFearCapture();
                speed = FangPursuitRules.DescentSpeed(pose.Center.Y, FangFearSystem.ShiftPixels, false);
            }
        }
        if (wasHolding && !fearEncounter.Charging)
            victim.ReleaseHold();
        if (vulnerable && fearEncounter.CrushHits(pose, player.Hitbox) && FearContactClear(player, pose))
        {
            fearEncounter.NoteCrushHit();
            int side = player.Center.X < pose.Center.X ? -1 : 1;
            if (!FangFearPlayer.ClearGripPath(player, player.Center + new Vector2(side * 28, 0)) &&
                FangFearPlayer.ClearGripPath(player, player.Center - new Vector2(side * 28, 0)))
                side = -side;
            player.Hurt(PlayerDeathReason.ByNPC(NPC.whoAmI), NPC.damage, side);
            victim.ProtectAfterCapture();
        }
        if (fearEncounter.Phase != previousPhase)
        {
            NPC.netUpdate = true;
            if (!Main.dedServ && fearEncounter.Phase == FangFearPhase.Warning)
                SoundEngine.PlaySound(fearEncounter.Skill == FangFearSkill.Crush
                    ? SoundID.Dig with { Volume = .8f, Pitch = -.82f }
                    : SoundID.Item1 with { Volume = .55f, Pitch = -.45f }, NPC.Center);
        }
        NPC.velocity = new Vector2(0, speed);
        gait.FollowFearDescent(pose, NPC.velocity);
        for (int i = 0; i < 2; i++)
            if (fearEncounter.AnimatedLeg(i))
            {
                FangLegPose leg = fearEncounter.Leg(pose, i, fearEncounter.Timer);
                gait.Adopt(i, leg.Foot, FangRig.Angle(leg.Foot - leg.Ankle));
            }
        NPC.dontTakeDamage = false;
        if (!Main.dedServ)
        {
            byte feet = MovingFeet();
            int landed = fearFeet & ~feet;
            if (fearFootSoundCooldown > 0) fearFootSoundCooldown--;
            if (landed != 0 && fearFootSoundCooldown == 0 && speed > 0)
            {
                SoundEngine.PlaySound(SoundID.Dig with { Volume = .22f, Pitch = -.62f }, FootfallPosition(landed));
                fearFootSoundCooldown = 14;
            }
            fearFeet = feet;
        }
        articulation.Update(BodyPose, NPC.velocity, player.Center, speed > 0 ? gait.LateralLoad : 0);
        UpdateBodyBounds();
        if (FangFearSystem.Session != null) FangFearSystem.Session.Life = Math.Max(1, NPC.life);
    }

    private static bool FearContactClear(Player player, FangBodyPose pose)
    {
        Vector2 mouth = pose.Transform(new Vector2(0, FangFearEncounter.MouthReach));
        return FangFearPlayer.ClearGripPath(player, player.Center) &&
            Collision.CanHitLine(mouth - new Vector2(2), 4, 4, player.position, player.width, player.height);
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
            tint = Color.Lerp(tint, new Color(195, 133, 108), .35f * fearEncounter.Warning);
    }
    partial void ApplyFearLegLight(int leg, ref Color tint)
    {
        if (!fearPursuit) return;
        tint = new Color(Math.Max(tint.R, (byte)61), Math.Max(tint.G, (byte)48), Math.Max(tint.B, (byte)48));
        if (fearEncounter.AnimatedLeg(leg))
        {
            float active = fearEncounter.Phase is FangFearPhase.Crushing or FangFearPhase.Closing or FangFearPhase.Holding ? .7f : fearEncounter.Warning * .5f;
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
        Vector2 aim = fearEncounter.AimPoint(BodyPose);
        Color warning = new Color(226, 157, 111) * (.32f + .55f * fearEncounter.Warning);
        if (fearEncounter.Skill == FangFearSkill.Crush)
        {
            float y = 22f * (1 - fearEncounter.Warning) + 46;
            float half = FangFearEncounter.CrushHalfWidth;
            FearLine(batch, aim + new Vector2(-half, -14), aim + new Vector2(-half, y + 54), warning, 2, screenPos);
            FearLine(batch, aim + new Vector2(half, -14), aim + new Vector2(half, y + 54), warning, 2, screenPos);
            FearLine(batch, aim + new Vector2(-half, y + 38), aim + new Vector2(0, y + 54), warning, 2, screenPos);
            FearLine(batch, aim + new Vector2(0, y + 54), aim + new Vector2(half, y + 38), warning, 2, screenPos);
        }
        else
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float reach = 44 - 22 * fearEncounter.Warning;
                FearLine(batch, aim + new Vector2(side * reach, -13), aim + new Vector2(side * (reach - 12), 0), warning, 2, screenPos);
                FearLine(batch, aim + new Vector2(side * (reach - 12), 0), aim + new Vector2(side * reach, 13), warning, 2, screenPos);
            }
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
        fearEncounter.Write(writer); gait.Write(writer); articulation.Write(writer);
    }
    partial void ReadFearState(BinaryReader reader)
    {
        fearPursuit = fearAttempted = true;
        Vector2 center = new(reader.ReadSingle(), reader.ReadSingle()); NPC.rotation = reader.ReadSingle();
        NPC.velocity = new(reader.ReadSingle(), reader.ReadSingle()); angularVelocity = reader.ReadSingle();
        if (!FangPursuitRules.ValidPosition(center) || !FangPursuitRules.ValidPosition(NPC.velocity) ||
            !float.IsFinite(NPC.rotation) || !float.IsFinite(angularVelocity)) throw new InvalidDataException("Invalid fear root snapshot.");
        fearEncounter.Read(reader); gait.Read(reader); articulation.Read(reader);
        NPC.dontTakeDamage = false; UpdateBodyBounds(); NPC.Center = center;
    }
}

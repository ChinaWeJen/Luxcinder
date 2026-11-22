using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Luxcinder.Content.NPCs.Bosses.FleshSacrificedFang;

public partial class FleshSacrificedFang
{
    private static Asset<Texture2D>[] segmentTextures;
    private static Asset<Texture2D>[] bodyTextures;
    private readonly FangLegPose[] drawLegs = new FangLegPose[FangRig.LegCount];
    private FangEncounterPhase presentedPhase;
    private uint presentedAttack;
    private int presentedGripCue;
    private int presentedNestTick = -1, nestFootSoundCooldown;
    private byte presentedNestFeet;
    partial void DrawFearLegs(FangBodyPose pose, ref bool handled);
    partial void ApplyFearBodyLight(Vector2 position, int part, ref Color tint);
    partial void ApplyFearLegLight(int leg, ref Color tint);
    partial void DrawFearCues(SpriteBatch batch, Vector2 screenPos);

    public override string Texture => FangSkin.BodyTexture;
    public override string BossHeadTexture => FangSkin.Root + "FleshSacrificedFang_Head_Boss";

    public override void Load()
    {
        if (Main.dedServ) return;
        segmentTextures = new Asset<Texture2D>[FangSkin.SegmentCount];
        for (int i = 0; i < segmentTextures.Length; i++)
            segmentTextures[i] = ModContent.Request<Texture2D>(FangSkin.Root + FangSkin.Segment(i).Texture);
        bodyTextures = new Asset<Texture2D>[FangSkin.BodyPartCount];
        for (int i = 0; i < bodyTextures.Length; i++)
            bodyTextures[i] = ModContent.Request<Texture2D>(FangSkin.Root + FangSkin.BodyPart(i).Texture);
    }

    public override void Unload() { segmentTextures = null; bodyTextures = null; }

    public override bool PreDraw(SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
    {
        FangBodyPose body = BodyPose;
        bool attacking = !UsesFearController && Mode == FangMode.Fight && encounter.Committed;
        bool fearLegs = false;
        DrawFearLegs(body, ref fearLegs);
        for (int i = 0; !fearLegs && i < FangRig.LegCount; i++)
        {
            FangLegDefinition leg = FangRig.Leg(i);
            drawLegs[i] = IsNestDormant ? NestLeg(body, i)
                : attacking ? encounter.Attack.Leg(body, i, encounter.Phase, encounter.Timer)
                : FangRig.Solve(body, i, gait.Initialized ? gait.Foot(i) : body.Transform(leg.Foot),
                    gait.Initialized ? gait.TipAngle(i) : body.Rotation + leg.TipAngle);
        }
        float height = attacking ? encounter.Attack.Elevation(encounter.Phase, encounter.Timer) : 0f;
        float projectionScale = attacking ? encounter.Attack.VisualScale(encounter.Phase, encounter.Timer) : 1f;
        if (height > 0f) DrawShadow(spriteBatch, screenPos, body, height);
        DrawAttackWarning(spriteBatch, screenPos, body);
        DrawFearCues(spriteBatch, screenPos);
        Vector2 lift = new(0f, -height);
        if (height > 0f)
        {
            Vector2 behind = -encounter.Attack.Direction;
            // A small directional multi-tap blur covers the whole rig, including all joints and limbs.
            for (int tap = 3; tap >= 1; tap--)
                DrawRig(spriteBatch, screenPos, body, drawColor, projectionScale,
                    lift + behind * (tap * 3f), (0.06f + height / 48f * 0.025f));
        }
        DrawRig(spriteBatch, screenPos, body, drawColor, projectionScale, lift, height > 0f ? 0.86f : 1f);
        return false;
    }

    private void DrawRig(SpriteBatch batch, Vector2 screenPos, FangBodyPose root, Color color, float scale, Vector2 offset, float opacity)
    {
        foreach (FangDrawPart part in FangRig.DrawOrder)
        {
            if (part.IsBody)
            {
                foreach (int i in FangSkin.BodyDrawOrder)
                {
                    FangBodyPartPose pose = articulation.Part(root, i);
                    if (IsNestPassive && i != 2)
                    {
                        float rest = IsNestDormant ? 1f : 1f - Math.Clamp((NestWakeTick - 24f) / 72f, 0f, 1f);
                        float breath = MathF.Sin((float)Main.GlobalTimeWrappedHourly * 1.2f) * .008f * rest;
                        pose = new FangBodyPartPose(pose.Position, pose.Rotation, pose.Scale * (1f + breath), pose.Binding);
                    }
                    Color tint = i == 2 && !UsesFearController && Mode == FangMode.Fight
                        ? Color.Lerp(color, new Color(255, 110, 80), encounter.Warning * 0.65f) : color;
                    ApplyFearBodyLight(pose.Position, i, ref tint);
                    if (IsNestPassive)
                    {
                        float rest = IsNestDormant ? 1f : 1f - Math.Clamp((NestWakeTick - 24f) / 72f, 0f, 1f);
                        tint = Color.Lerp(tint, new Color(0, 0, 0, tint.A),
                            (0.28f - MathF.Sin((float)Main.GlobalTimeWrappedHourly * 1.2f) * 0.035f) * rest);
                    }
                    batch.Draw(bodyTextures[i].Value, Project(pose.Position, root, scale, offset) - screenPos, null,
                        NPC.GetAlpha(tint) * opacity, pose.Rotation, pose.Binding.Origin, UsesFearController ? 1.0f : pose.Scale * scale, SpriteEffects.None, 0f);
                }
            }
            else
            {
                FangLegDefinition leg = FangRig.Leg(part.Leg);
                FangLegPose pose = drawLegs[part.Leg];
                FangSegmentBinding binding = FangSkin.Segment(part.Segment);
                Vector2 start = pose.Joint(part.Segment), sample = (start + pose.Joint(part.Segment + 1)) * 0.5f;
                Color tint = NPC.GetAlpha(Lighting.GetColor((int)(sample.X / 16f), (int)(sample.Y / 16f))) * opacity;
                bool strikingLeg = !UsesFearController && encounter.Committed && encounter.Attack.IsStrikingLeg(part.Leg);
                if (Mode == FangMode.Fight && strikingLeg)
                    tint = Color.Lerp(tint, new Color(255, 150, 105) * opacity,
                        encounter.Phase is FangEncounterPhase.GrabClose or FangEncounterPhase.KickStrike ? 0.60f
                            : encounter.Phase == FangEncounterPhase.GrabHold ? 0.40f + MathF.Sin(encounter.Timer * 0.28f) * 0.16f : encounter.Warning * 0.45f);
                ApplyFearLegLight(part.Leg, ref tint);
                if (IsNestPassive)
                {
                    float rest = IsNestDormant ? 1f : 1f - Math.Clamp((NestWakeTick - 24f) / 72f, 0f, 1f);
                    tint = Color.Lerp(tint, new Color(0, 0, 0, tint.A), 0.28f * rest);
                }
                batch.Draw(segmentTextures[part.Segment].Value, Project(start, root, scale, offset) - screenPos, null,
                    tint, pose.SegmentRotation(part.Segment, leg.Right), binding.MirroredOrigin(leg.Right), UsesFearController ? 1.0f : root.Scale * scale,
                    leg.Right ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }
    }

    private static Vector2 Project(Vector2 point, FangBodyPose root, float scale, Vector2 offset)
        => root.Center + (point - root.Center) * scale + offset;

    private void ResetNestEffects() { presentedNestTick = -1; nestFootSoundCooldown = 0; presentedNestFeet = 0; }
    private void UpdateNestEffects()
    {
        if (Main.dedServ) return;
        if (!IsNestAwakening) { ResetNestEffects(); return; }
        int tick = NestWakeTick;
        if (presentedNestTick < 0)
        {
            presentedNestTick = tick;
            if (tick <= 2) SoundEngine.PlaySound(SoundID.NPCHit1 with { Volume = .32f, Pitch = -.55f }, NPC.Center);
        }
        for (int pair = 0; pair < 4; pair++)
        {
            int landing = FangNestAwakening.PulseTicks + (pair + 1) * 18;
            if (presentedNestTick < landing && tick >= landing)
                SoundEngine.PlaySound(SoundID.Dig with { Volume = .20f + pair * .035f, Pitch = -.35f }, NPC.Center);
        }
        byte feet = 0;
        for (int i = 0; i < FangRig.LegCount; i++) if (gait.IsStepping(i)) feet |= (byte)(1 << i);
        if (nestFootSoundCooldown > 0) nestFootSoundCooldown--;
        if (tick > FangNestAwakening.UnfoldTicks && (presentedNestFeet & ~feet) != 0 && nestFootSoundCooldown == 0)
        {
            SoundEngine.PlaySound(SoundID.Dig with { Volume = .22f, Pitch = -.25f }, NPC.Center);
            nestFootSoundCooldown = 8;
        }
        presentedNestFeet = feet; presentedNestTick = Math.Max(presentedNestTick, tick);
    }

    private void DrawShadow(SpriteBatch batch, Vector2 screenPos, FangBodyPose body, float height)
    {
        for (int row = -4; row <= 4; row++)
        {
            float normalized = row / 5f;
            float width = MathF.Sqrt(1f - normalized * normalized) * (115f - height * 0.35f);
            Vector2 center = body.Center + new Vector2(0f, row * 7f);
            batch.Draw(TextureAssets.MagicPixel.Value, center - screenPos, new Rectangle(0, 0, 1, 1),
                Color.Black * (0.10f + 0.06f * (1f - height / 48f)), 0f, new Vector2(0.5f), new Vector2(width * 2f, 7f), SpriteEffects.None, 0f);
        }
    }

    private void DrawAttackWarning(SpriteBatch batch, Vector2 screenPos, FangBodyPose root)
    {
        if (UsesFearController || Mode != FangMode.Fight || encounter.Phase is not (FangEncounterPhase.Windup or FangEncounterPhase.Launch or FangEncounterPhase.Airborne)) return;
        FangAttack attack = encounter.Attack;
        if (attack.IsLegAttack) return;
        Vector2 direction = attack.Direction;
        Color color = new Color(255, 110, 80) * (0.26f + encounter.Warning * 0.42f);
        Vector2 start = root.Center + direction * FangEncounter.HeadReach(root.Scale);
        float length = attack.Kind == FangAttackKind.Pounce ? MathF.Max(0f, Vector2.Dot(attack.Landing + direction * 140f - start, direction)) : 290f;
        if (encounter.Phase != FangEncounterPhase.Airborne)
            for (float distance = 0f; distance < length; distance += 30f)
                batch.Draw(TextureAssets.MagicPixel.Value, start + direction * distance - screenPos, new Rectangle(0, 0, 1, 1), color,
                    FangRig.Angle(direction), new Vector2(0f, 0.5f), new Vector2(18f, 3f + encounter.Warning * 2f), SpriteEffects.None, 0f);
        if (attack.Kind != FangAttackKind.Pounce) return;
        Vector2 center = attack.Landing + direction * (106f * root.Scale);
        for (int i = 0; i < 32; i++)
        {
            float a = i * MathHelper.TwoPi / 32f, b = (i + 0.72f) * MathHelper.TwoPi / 32f;
            Vector2 from = center + FangRig.Rotate(new Vector2(MathF.Cos(a) * 72f, MathF.Sin(a) * 115f) * root.Scale, attack.Heading);
            Vector2 to = center + FangRig.Rotate(new Vector2(MathF.Cos(b) * 72f, MathF.Sin(b) * 115f) * root.Scale, attack.Heading);
            batch.Draw(TextureAssets.MagicPixel.Value, from - screenPos, new Rectangle(0, 0, 1, 1), color,
                FangRig.Angle(to - from), Vector2.Zero, new Vector2(Vector2.Distance(from, to), 3f), SpriteEffects.None, 0f);
        }
    }

    private void UpdateAttackEffects()
    {
        if (Main.dedServ || Mode != FangMode.Fight) return;
        bool changed = presentedPhase != encounter.Phase || presentedAttack != encounter.AttackId;
        presentedPhase = encounter.Phase; presentedAttack = encounter.AttackId;
        if (changed && encounter.Phase == FangEncounterPhase.Windup)
            SoundEngine.PlaySound(SoundID.NPCHit1 with { Volume = 0.5f, Pitch = -0.35f }, NPC.Center);
        if (changed && encounter.Phase == FangEncounterPhase.Launch)
            SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.7f, Pitch = -0.5f }, NPC.Center);
        if (changed && encounter.Phase is FangEncounterPhase.GrabClose or FangEncounterPhase.KickStrike)
            SoundEngine.PlaySound(SoundID.Item1 with { Volume = 0.85f, Pitch = 0.15f }, NPC.Center);
        if (changed && encounter.Phase == FangEncounterPhase.GrabHold)
        {
            presentedGripCue = 0;
            SoundEngine.PlaySound(SoundID.NPCHit1 with { Volume = 0.85f, Pitch = -0.15f }, encounter.Attack.GripPoint(BodyPose));
        }
        if (encounter.Phase == FangEncounterPhase.GrabHold)
        {
            int cue = encounter.Timer >= 36 ? 2 : encounter.Timer >= 20 ? 1 : 0;
            if (cue > presentedGripCue)
            {
                presentedGripCue = cue;
                SoundEngine.PlaySound(SoundID.Dig with { Volume = 0.45f, Pitch = 0.25f }, encounter.Attack.GripPoint(BodyPose, encounter.Timer));
            }
        }
        if (changed && encounter.Phase == FangEncounterPhase.Slide && encounter.Attack.Kind == FangAttackKind.Pounce)
            SoundEngine.PlaySound(SoundID.Dig with { Volume = 1f, Pitch = -0.5f }, NPC.Center);
        if (encounter.Phase == FangEncounterPhase.Slide && NPC.velocity.LengthSquared() > 1f && encounter.Timer % 3 == 0)
            for (int i = 0; i < 2; i++)
            {
                FangLegPose leg = encounter.Attack.Leg(BodyPose, i, encounter.Phase, encounter.Timer);
                Dust dust = Dust.NewDustPerfect(leg.Foot, DustID.Blood, -NPC.velocity * 0.12f, 100, default, 0.9f);
                dust.noGravity = true;
            }
    }
}

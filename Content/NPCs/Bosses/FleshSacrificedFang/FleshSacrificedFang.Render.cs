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
        bool attacking = Mode == FangMode.Fight && encounter.Committed;
        for (int i = 0; i < FangRig.LegCount; i++)
        {
            FangLegDefinition leg = FangRig.Leg(i);
            drawLegs[i] = attacking ? encounter.Attack.Leg(body, i, encounter.Phase, encounter.Timer)
                : FangRig.Solve(body, i, gait.Initialized ? gait.Foot(i) : body.Transform(leg.Foot),
                    gait.Initialized ? gait.TipAngle(i) : body.Rotation + leg.TipAngle);
        }
        float height = attacking ? encounter.Attack.Elevation(encounter.Phase, encounter.Timer) : 0f;
        float projectionScale = attacking ? encounter.Attack.VisualScale(encounter.Phase, encounter.Timer) : 1f;
        if (height > 0f) DrawShadow(spriteBatch, screenPos, body, height);
        DrawAttackWarning(spriteBatch, screenPos, body);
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
                    Color tint = i == 2 && Mode == FangMode.Fight
                        ? Color.Lerp(color, new Color(255, 110, 80), encounter.Warning * 0.65f) : color;
                    batch.Draw(bodyTextures[i].Value, Project(pose.Position, root, scale, offset) - screenPos, null,
                        NPC.GetAlpha(tint) * opacity, pose.Rotation, pose.Binding.Origin, pose.Scale * scale, SpriteEffects.None, 0f);
                }
            }
            else
            {
                FangLegDefinition leg = FangRig.Leg(part.Leg);
                FangLegPose pose = drawLegs[part.Leg];
                FangSegmentBinding binding = FangSkin.Segment(part.Segment);
                Vector2 start = pose.Joint(part.Segment), sample = (start + pose.Joint(part.Segment + 1)) * 0.5f;
                Color tint = NPC.GetAlpha(Lighting.GetColor((int)(sample.X / 16f), (int)(sample.Y / 16f))) * opacity;
                batch.Draw(segmentTextures[part.Segment].Value, Project(start, root, scale, offset) - screenPos, null,
                    tint, pose.SegmentRotation(part.Segment, leg.Right), binding.MirroredOrigin(leg.Right), root.Scale * scale,
                    leg.Right ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }
    }

    private static Vector2 Project(Vector2 point, FangBodyPose root, float scale, Vector2 offset)
        => root.Center + (point - root.Center) * scale + offset;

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
        if (Mode != FangMode.Fight || encounter.Phase is not (FangEncounterPhase.Windup or FangEncounterPhase.Launch or FangEncounterPhase.Airborne)) return;
        FangAttack attack = encounter.Attack;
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

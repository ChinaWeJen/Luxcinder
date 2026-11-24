using System;
using Luxcinder.Common.Systems;
using Luxcinder.Content.Effects;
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
    private int footSoundCooldown;
    private byte presentedNestFeet, presentedFightFeet;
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
        if (height > 0f) DrawShadow(spriteBatch, screenPos, body, height);
        DrawAttackWarning(spriteBatch, screenPos, body);
        DrawFearCues(spriteBatch, screenPos);
        float nestLight = NestLightWeight(body.Center);
        DrawRig(spriteBatch, screenPos + new Vector2(0f, height), body, drawColor, attacking, nestLight);
        return false;
    }

    private void DrawRig(SpriteBatch batch, Vector2 screenPos, FangBodyPose root, Color color, bool attacking, float nestLight)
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
                    Color tint = color;
                    if (nestLight > 0f)
                    {
                        Color minimum = i == 2 ? new Color(173, 148, 137) : new Color(148, 127, 122);
                        tint = Color.Lerp(color, LightFloor(SceneLight(pose.CenterPose.Center), minimum), nestLight);
                    }
                    if (i == 2 && !UsesFearController && Mode == FangMode.Fight)
                        tint = Color.Lerp(tint, new Color(255, 110, 80), encounter.Warning * 0.65f);
                    ApplyFearBodyLight(pose.Position, i, ref tint);
                    if (IsNestPassive)
                    {
                        float rest = NestShade(i == 0 ? 62 : 44);
                        tint = Color.Lerp(tint, new Color(0, 0, 0, tint.A),
                            (0.43f - MathF.Sin((float)Main.GlobalTimeWrappedHourly * 1.2f) * 0.035f) * rest);
                    }
                    float load = attacking ? encounter.Attack.PounceLoad(encounter.Phase, encounter.Timer, i) : 0f;
                    Vector2 scale = new Vector2(1f + load * .045f, 1f - load * (i == 0 ? .085f : .045f))
                        * (UsesFearController ? 1f : pose.Scale);
                    batch.Draw(bodyTextures[i].Value, pose.Position - screenPos, null,
                        NPC.GetAlpha(tint), pose.Rotation, pose.Binding.Origin, scale, SpriteEffects.None, 0f);
                }
            }
            else
            {
                FangLegDefinition leg = FangRig.Leg(part.Leg);
                FangLegPose pose = drawLegs[part.Leg];
                FangSegmentBinding binding = FangSkin.Segment(part.Segment);
                Vector2 start = pose.Joint(part.Segment), sample = (start + pose.Joint(part.Segment + 1)) * 0.5f;
                Color tint = SceneLight(sample);
                if (nestLight > 0f)
                {
                    Color minimum = part.Segment == 2 ? new Color(110, 91, 86) : new Color(132, 113, 110);
                    tint = Color.Lerp(tint, LightFloor(tint, minimum), nestLight);
                }
                tint = NPC.GetAlpha(tint);
                bool strikingLeg = !UsesFearController && encounter.Committed && encounter.Attack.IsStrikingLeg(part.Leg);
                if (Mode == FangMode.Fight && strikingLeg)
                    tint = Color.Lerp(tint, new Color(255, 150, 105),
                        encounter.Phase is FangEncounterPhase.GrabClose or FangEncounterPhase.KickStrike ? 0.60f
                            : encounter.Phase == FangEncounterPhase.GrabHold ? 0.40f + MathF.Sin(encounter.Timer * 0.28f) * 0.16f : encounter.Warning * 0.45f);
                ApplyFearLegLight(part.Leg, ref tint);
                if (IsNestPassive)
                {
                    int reveal = FangNestAwakening.PulseTicks + leg.Pair * 12 + (2 - part.Segment) * 7;
                    tint = Color.Lerp(tint, new Color(0, 0, 0, tint.A), 0.36f * NestShade(reveal));
                }
                batch.Draw(segmentTextures[part.Segment].Value, start - screenPos, null,
                    tint, pose.SegmentRotation(part.Segment, leg.Right), binding.MirroredOrigin(leg.Right), UsesFearController ? 1f : root.Scale,
                    leg.Right ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
            }
        }
    }

    private float NestShade(int reveal)
        => IsNestDormant ? 1f : 1f - FangAttack.Smooth((NestWakeTick - reveal) / 34f);

    private static Color SceneLight(Vector2 world)
        => Lighting.GetColor((int)(world.X / 16f), (int)(world.Y / 16f));

    private float NestLightWeight(Vector2 world)
    {
        if (UsesFearController || !FangArenaSystem.HasArena) return 0f;
        Rectangle bounds = FangArenaSystem.ArenaBounds;
        Vector2 tile = world / 16f;
        float outsideX = Math.Max(bounds.Left - tile.X, tile.X - bounds.Right);
        float outsideY = Math.Max(bounds.Top - tile.Y, tile.Y - bounds.Bottom);
        return 1f - FangAttack.Smooth(Math.Max(outsideX, outsideY) / 12f);
    }

    private static Color LightFloor(Color light, Color minimum)
        => new(Math.Max(light.R, minimum.R), Math.Max(light.G, minimum.G), Math.Max(light.B, minimum.B), light.A);

    private byte MovingFeet()
    {
        byte moving = 0;
        for (int i = 0; i < FangRig.LegCount; i++)
            if (gait.IsStepping(i)) moving |= (byte)(1 << i);
        return moving;
    }

    private Vector2 FootfallPosition(int landed)
    {
        Vector2 sum = Vector2.Zero;
        int count = 0;
        for (int i = 0; i < FangRig.LegCount; i++)
        {
            if ((landed & (1 << i)) == 0) continue;
            sum += gait.Foot(i);
            count++;
        }
        return sum / count;
    }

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
        byte feet = MovingFeet();
        int landed = presentedNestFeet & ~feet;
        if (nestFootSoundCooldown > 0) nestFootSoundCooldown--;
        if (tick > FangNestAwakening.UnfoldTicks && landed != 0 && nestFootSoundCooldown == 0)
        {
            SoundEngine.PlaySound(SoundID.Dig with { Volume = .26f, Pitch = -.48f }, FootfallPosition(landed));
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
                Color.Black * (0.13f + 0.07f * (1f - height / FangAttack.PounceHeight)), 0f, new Vector2(0.5f), new Vector2(width * 2f, 7f), SpriteEffects.None, 0f);
        }
    }

    private void DrawAttackWarning(SpriteBatch batch, Vector2 screenPos, FangBodyPose root)
    {
        if (UsesFearController || Mode != FangMode.Fight) return;
        FangAttack attack = encounter.Attack;
        bool pounce = attack.Kind == FangAttackKind.Pounce;
        bool strike = pounce && encounter.Phase == FangEncounterPhase.Slide && encounter.CanDamage;
        if (!strike && encounter.Phase is not (FangEncounterPhase.Windup or FangEncounterPhase.Launch or FangEncounterPhase.Airborne)) return;
        if (attack.IsLegAttack) return;
        Vector2 direction = attack.Direction;
        Color color = pounce
            ? new Color(255, 139, 98) * (encounter.LandingLocked ? .76f : .25f + encounter.Warning * .45f)
            : new Color(255, 110, 80) * (.26f + encounter.Warning * .42f);
        Vector2 start = root.Center + direction * FangEncounter.HeadReach(root.Scale);
        if (encounter.Phase is FangEncounterPhase.Windup or FangEncounterPhase.Launch)
        {
            float length = pounce ? Math.Max(0f, Vector2.Dot(attack.Landing - start, direction)) : 290f;
            DrawWarningEdge(batch, start - screenPos, start - screenPos + direction * length,
                pounce ? color * .65f : color, pounce ? 2f : 3f + encounter.Warning * 2f);
        }
        if (!pounce) return;

        // Match the head and thorax sweep through the final damaging slide frame, including allowed head yaw.
        FangBodyBinding head = FangSkin.BodyPart(2), thorax = FangSkin.BodyPart(1);
        float halfHead = head.Size.X * .5f, tip = head.Size.Y - head.Origin.Y;
        float yaw = Math.Min(FangBodyArticulation.HeadLimit, MathF.Atan2(tip, halfHead));
        float halfWidth = Math.Max(thorax.Size.X * .5f, halfHead * MathF.Cos(yaw) + tip * MathF.Sin(yaw));
        float forwardReach = head.Attachment.Y + MathF.Sqrt(halfHead * halfHead + tip * tip);
        Vector2 side = FangRig.Direction(attack.Heading) * (halfWidth * root.Scale);
        Vector2 bevel = direction * (14f * root.Scale);
        Vector2 cap = side * .86f;
        Vector2 entry = attack.Position(FangEncounterPhase.Airborne, attack.FlightTicks - 1)
            - direction * (thorax.Origin.Y * root.Scale) - screenPos;
        Vector2 exit = attack.Position(FangEncounterPhase.Slide, FangAttack.PounceDamageTicks - 1)
            + direction * (forwardReach * root.Scale) - screenPos;
        Span<Vector2> edge = stackalloc Vector2[]
        {
            entry - cap, entry + cap, entry + side + bevel, exit + side - bevel,
            exit + cap, exit - cap, exit - side - bevel, entry - side + bevel
        };
        for (int i = 0; i < edge.Length; i++)
            DrawWarningEdge(batch, edge[i], edge[(i + 1) % edge.Length], color, 2.5f);
    }

    private static void DrawWarningEdge(SpriteBatch batch, Vector2 from, Vector2 to, Color color, float thickness)
    {
        Vector2 delta = to - from;
        float length = delta.Length();
        if (length < 1f) return;
        Vector2 direction = delta / length;
        float heading = FangRig.Angle(delta);
        int segments = Math.Max(1, (int)MathF.Ceiling(length / 30f));
        float stride = length / segments;
        for (int i = 0; i < segments; i++)
            batch.Draw(TextureAssets.MagicPixel.Value, from + direction * (i * stride), new Rectangle(0, 0, 1, 1), color,
                heading, new Vector2(0f, .5f), new Vector2(stride * .72f, thickness), SpriteEffects.None, 0f);
    }

    private void UpdateAttackEffects()
    {
        if (Main.dedServ || Mode != FangMode.Fight) return;
        byte feet = encounter.Committed ? (byte)0 : MovingFeet();
        int contacts = presentedFightFeet & ~feet;
        presentedFightFeet = feet;
        if (footSoundCooldown > 0) footSoundCooldown--;
        if (!encounter.Committed && contacts != 0 && footSoundCooldown == 0
            && (NPC.velocity.LengthSquared() > .25f || MathF.Abs(angularVelocity) > .004f))
        {
            float volume = encounter.Phase == FangEncounterPhase.Hunt ? .32f : .23f;
            SoundEngine.PlaySound(SoundID.Dig with { Volume = volume, Pitch = -.50f }, FootfallPosition(contacts));
            footSoundCooldown = 9;
        }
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
        if (encounter.Phase != FangEncounterPhase.Slide || encounter.Attack.Kind != FangAttackKind.Pounce) return;
        PresentPounceLanding(changed);
    }

    private void PresentPounceLanding(bool enteredSlide)
    {
        FangAttack attack = encounter.Attack;
        int tick = encounter.Timer;
        bool impact = enteredSlide && tick <= 2;
        if (!impact && (tick == 0 || tick > 18 || tick % 2 != 0)) return;
        int lastPlant = FangAttack.PouncePlantTick(FangRig.PairCount - 1);
        int pair = impact || tick > lastPlant ? 0 : tick / 2;
        // Effects use the end-of-tick pose so they stay on the toes rendered after movement.
        FangBodyPose root = new(NPC.Center + NPC.velocity, NPC.rotation, BodyPose.Scale);
        Vector2 left = attack.Leg(root, pair * 2, encounter.Phase, tick).Foot;
        Vector2 right = attack.Leg(root, pair * 2 + 1, encounter.Phase, tick).Foot;
        Vector2 center = (left + right) * .5f;
        if (impact)
        {
            SoundEngine.PlaySound(SoundID.Item14 with { Volume = .48f, Pitch = -.62f }, center);
            SoundEngine.PlaySound(SoundID.Dig with { Volume = .78f, Pitch = -.47f }, center);
            ScreenShakeSystem.ShakeAt(center, 3.2f, 900f);
        }
        else if (tick == lastPlant)
            SoundEngine.PlaySound(SoundID.Dig with { Volume = .35f, Pitch = -.38f }, center);

        for (int side = 0; side < 2; side++)
        {
            Vector2 foot = side == 0 ? left : right;
            Vector2 outwards = FangRig.Direction(root.Rotation) * (side == 0 ? -1f : 1f);
            bool stone = Collision.SolidCollision(foot - new Vector2(12f), 24, 24);
            for (int i = 0; i < (impact ? 4 : 1); i++)
            {
                Vector2 drift = outwards * (1.2f + i * .6f) - attack.Direction * (2.8f - i * .45f);
                Dust grit = Dust.NewDustPerfect(foot, stone ? DustID.Stone : DustID.Blood,
                    drift, 110, default, impact ? 1.12f : .74f);
                grit.noGravity = true;
            }
        }
    }
}
